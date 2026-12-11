using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CUE4Parse_Conversion;
using CUE4Parse_Conversion.Dto;
using CUE4Parse_Conversion.Exporters;
using CUE4Parse_Conversion.Options;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Material;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.PhysicsEngine;
using CUE4Parse.UE4.Objects.UObject;
using ValorantPorting.AppUtils;
using ValorantPorting.Views.Controls;

namespace ValorantPorting.Export.Unreal;

// Native Unreal map reconstruction. The USD scene remains the visual reference; this exporter writes a manifest of
// the source level/actor/component tree plus the mesh assets, and import_map_native.py spawns native actors from it.
public static class UnrealMapExport
{
    private static readonly ExportOptions Options = new(
        meshFormat: EMeshFormat.Gltf2,
        meshQuality: EMeshQuality.All,
        texturePlatform: ETexturePlatform.DesktopMobile,
        textureFormat: ETextureFormat.Png,
        exportMaterials: true,
        exportMorphTargets: true);

    private sealed class MeshRecord
    {
        public string SourcePath;
        public string Name;
        public string Destination;
        public int LodCount = 1;
        public List<ExportMaterial> Materials = new();
        public Dictionary<int, string> Gltf = new();
        public List<string> Textures = new();
        public List<ExportManifest.ManifestCollisionElement> Collision = new();
        public List<string> CollisionFiles = new();
        public bool ComplexCollision;
    }

    public static async Task<string?> ExportNative(MapItem map, int maxActors = 0, string levelFilter = null)
    {
        UWorld world;
        try
        {
            world = await AppVM.CUE4ParseVM.Provider.LoadPackageObjectAsync<UWorld>(map.ObjectPath);
        }
        catch (Exception ex)
        {
            AppLog.Error($"Could not load map {map.Name} ({map.ObjectPath}): {ex.Message}");
            return null;
        }

        var mapName = ExportManifest.SafeName(map.Name);
        var root = Path.Combine(App.ExportsFolder.FullName, "Unreal", "Maps", mapName, "Native");
        var meshesFolder = Path.Combine(root, "Meshes");
        var collisionFolder = Path.Combine(root, "Collision");
        Directory.CreateDirectory(meshesFolder);
        if (Directory.Exists(collisionFolder)) Directory.Delete(collisionFolder, recursive: true);
        Directory.CreateDirectory(collisionFolder);

        var manifest = new ExportManifest
        {
            Destination = "unreal",
            Name = map.Name,
            AssetType = "MapNative",
            SourceAsset = map.ObjectPath,
            Map = new ExportManifest.ManifestMap
            {
                SourceWorld = world.GetPathName(),
                LevelPath = "/Game/ValorantPorting/Maps/" + mapName + "_Native",
            },
        };
        var mapData = manifest.Map;

        var worlds = new List<(UWorld World, bool Persistent)>();
        var visitedWorlds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddActorWorlds(ActorDto actor)
        {
            if (actor.StreamingLevels is { Count: > 0 } levels)
            {
                foreach (var level in levels)
                {
                    if (MapExport.IsVisualSubLevel(level.World.Name)) AddWorld(level.World, level.IsPersistent);
                }
            }
            if (actor.RootComponent is { } root) AddComponentWorlds(root);
        }
        void AddComponentWorlds(SceneComponentDto component)
        {
            foreach (var child in component.Children) AddComponentWorlds(child);
            foreach (var actor in component.AttachedActors) AddActorWorlds(actor);
        }
        void AddWorld(UWorld levelWorld, bool persistent)
        {
            if (!visitedWorlds.Add(levelWorld.GetPathName())) return;
            worlds.Add((levelWorld, persistent));
            using var dto = new WorldDto(levelWorld);
            foreach (var level in dto.StreamingLevels)
            {
                if (MapExport.IsVisualSubLevel(level.World.Name)) AddWorld(level.World, level.IsPersistent);
            }
            foreach (var actor in dto.Actors) AddActorWorlds(actor);
        }
        AddWorld(world, true);

        var actors = 0;
        foreach (var (levelWorld, persistent) in worlds)
        {
            if (!string.IsNullOrEmpty(levelFilter) &&
                !levelWorld.Name.Contains(levelFilter, StringComparison.OrdinalIgnoreCase)) continue;
            using var dto = new WorldDto(levelWorld);
            mapData.Levels.Add(new ExportManifest.ManifestMapLevel
            {
                Name = levelWorld.Name,
                SourcePath = levelWorld.GetPathName(),
                Persistent = persistent,
            });
            foreach (var actor in dto.Actors)
            {
                if (maxActors > 0 && actors >= maxActors) break;
                if (BuildActor(actor, levelWorld.Name, FTransform.Identity, mapData, manifest)) actors++;
            }
            if (maxActors > 0 && actors >= maxActors) break;
        }

        CollectOverrides(mapData, manifest);

        var meshPaths = mapData.Actors
            .SelectMany(actor => actor.Components)
            .Select(component => component.MeshPath)
            .Where(path => !string.IsNullOrEmpty(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var records = new Dictionary<string, MeshRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var meshPath in meshPaths)
        {
            if (!AppVM.CUE4ParseVM.Provider.TryLoadPackageObject(meshPath, out UObject meshObject))
            {
                manifest.Missing.Add("mesh:" + meshPath);
                continue;
            }
            var record = new MeshRecord
            {
                SourcePath = meshPath,
                Name = meshObject.Name,
                Destination = "/Game/ValorantPorting/" + mapName + "/Meshes/" + ExportManifest.SafeName(meshObject.Name),
            };
            switch (meshObject)
            {
                case UStaticMesh staticMesh:
                    record.LodCount = Math.Max(1, staticMesh.RenderData?.LODs?.Length ?? 1);
                    record.Materials = Materials(staticMesh.Materials);
                    record.Collision = Collision(staticMesh);
                    record.ComplexCollision = record.Collision.Count == 0 && HasCookedCollision(staticMesh);
                    break;
                case USkeletalMesh skeletalMesh:
                    record.LodCount = Math.Max(1, skeletalMesh.LODModels?.Count(lod => !lod.SkipLod && lod.NumVertices > 0) ?? 1);
                    record.Materials = Materials(skeletalMesh.Materials);
                    break;
                default:
                    manifest.Unsupported.Add("mesh:" + meshPath + " unsupported type " + meshObject.ExportType);
                    continue;
            }
            records[meshPath] = record;
        }

        await ExportMeshes(records, meshesFolder, collisionFolder, manifest, mapData);
        foreach (var actor in mapData.Actors)
        {
            foreach (var component in actor.Components)
            {
                if (string.IsNullOrEmpty(component.MeshPath)) continue;
                if (records.TryGetValue(component.MeshPath, out var record))
                {
                    component.MeshDestination = record.Destination;
                    component.MeshName = record.Name;
                    component.LodCount = record.LodCount;
                }
            }
        }

        mapData.StaticMeshComponents = mapData.Actors.Sum(a => a.Components.Count(c => c.Type == "StaticMesh"));
        mapData.InstancedComponents = mapData.Actors.Sum(a => a.Components.Count(c => c.Type == "InstancedStaticMesh"));
        mapData.InstanceCount = mapData.Actors.Sum(a => a.Components.Sum(c => c.Instances.Count));
        mapData.LightComponents = mapData.Actors.Sum(a => a.Components.Count(c => c.Light is not null));
        mapData.SkeletalMeshComponents = mapData.Actors.Sum(a => a.Components.Count(c => c.Type == "SkeletalMesh"));

        manifest.Files["lod_gltf"] = records.Values
            .SelectMany(record => record.Gltf.Where(pair => pair.Key > 0).Select(pair => pair.Value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        manifest.Files["collision_gltf"] = records.Values
            .SelectMany(record => record.CollisionFiles)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        manifest.Files["textures"] = records.Values.SelectMany(record => record.Textures)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        manifest.Write(root);
        AppLog.Information($"Native map manifest: {manifest.Files["manifest"][0]}");
        return manifest.Files["manifest"][0];
    }

    private static bool BuildActor(ActorDto actor, string level, FTransform parentWorld,
        ExportManifest.ManifestMap mapData, ExportManifest manifest)
    {
        var entry = new ExportManifest.ManifestMapActor
        {
            Name = actor.Name,
            Label = actor.Name,
            SourcePath = actor.Path,
            Level = level,
            Folder = level,
            Visible = actor.IsVisible,
        };
        if (actor.RootComponent is not { } root)
        {
            mapData.Actors.Add(entry);
            return true;
        }

        var rootWorld = parentWorld * root.Transform;
        entry.Transform = ToManifest(rootWorld);
        Walk(root, rootWorld, null, entry, level, mapData, manifest);
        if (entry.Components.Count == 0) return false;
        mapData.Actors.Add(entry);
        return true;
    }

    private static void Walk(SceneComponentDto component, FTransform world, string parentName,
        ExportManifest.ManifestMapActor actor, string level, ExportManifest.ManifestMap mapData,
        ExportManifest manifest)
    {
        var target = new ExportManifest.ManifestMapComponent
        {
            Name = component.Name,
            Parent = parentName,
            Transform = ToManifest(world),
            Visible = component is PrimitiveComponentDto primitive ? primitive.IsVisible : true,
            CastShadow = component is PrimitiveComponentDto shadow ? shadow.CastShadow : true,
        };

        switch (component)
        {
            case InstancedStaticMeshComponentDto instanced:
                target.Type = "InstancedStaticMesh";
                target.Instances = instanced.Transforms.Select(ToManifest).ToList();
                target.InstanceWorldTransforms = instanced.Transforms.Select(transform => ToManifest(world * transform)).ToList();
                AddMesh(target, instanced.MeshPtr, instanced.OverrideMaterials, mapData, manifest);
                break;
            case StaticMeshComponentDto mesh:
                target.Type = "StaticMesh";
                AddMesh(target, mesh.MeshPtr, mesh.OverrideMaterials, mapData, manifest);
                break;
            case SkeletalMeshComponentDto skeletal:
                target.Type = "SkeletalMesh";
                AddMesh(target, skeletal.MeshPtr, skeletal.OverrideMaterials, mapData, manifest);
                break;
            case LightComponentBaseDto light:
                target.Type = LightKind(light);
                target.Light = ToLight(light);
                break;
            case LandscapeMeshComponentDto:
                target.Type = "Landscape";
                manifest.Unsupported.Add("map-component:landscape:" + actor.Name + "/" + component.Name);
                mapData.UnsupportedComponents++;
                break;
            case ShapeComponentDto:
                target.Type = "Shape";
                manifest.Unsupported.Add("map-component:shape:" + actor.Name + "/" + component.Name);
                mapData.UnsupportedComponents++;
                break;
            case BrushComponentDto:
                target.Type = "Brush";
                manifest.Unsupported.Add("map-component:brush:" + actor.Name + "/" + component.Name);
                mapData.UnsupportedComponents++;
                break;
            case MeshComponentDto mesh:
                target.Type = "Mesh";
                AddMesh(target, mesh.MeshPtr, mesh.OverrideMaterials, mapData, manifest);
                manifest.Unsupported.Add("map-component:" + mesh.GetType().Name + ":" + actor.Name + "/" + component.Name);
                mapData.UnsupportedComponents++;
                break;
        }

        if (target.Type is not null) actor.Components.Add(target);
        foreach (var child in component.Children)
            Walk(child, world * child.Transform, component.Name, actor, level, mapData, manifest);
        foreach (var attached in component.AttachedActors)
            BuildActor(attached, level, world, mapData, manifest);
    }

    private static void AddMesh(ExportManifest.ManifestMapComponent target, FPackageIndex? ptr,
        FPackageIndex?[] overrides, ExportManifest.ManifestMap mapData, ExportManifest manifest)
    {
        if (ptr is null || ptr.IsNull) return;
        target.MeshName = ptr.Name;
        target.MeshPath = ptr.TryLoad<UObject>(out var mesh) ? mesh.GetPathName() : ptr.Name;
        foreach (var item in overrides ?? [])
        {
            if (item is null || item.IsNull) continue;
            target.OverrideMaterials.Add(item.TryLoad<UMaterialInterface>(out var material)
                ? material.GetPathName()
                : item.Name);
        }
    }

    private static List<ExportMaterial> Materials(FPackageIndex?[] pointers)
    {
        var result = new List<ExportMaterial>();
        for (var slot = 0; slot < pointers.Length; slot++)
        {
            var pointer = pointers[slot];
            if (pointer is null || pointer.IsNull) continue;
            if (!pointer.TryLoad<UMaterialInterface>(out var material)) continue;
            var item = new ExportMaterial { MaterialName = material.Name, SlotIndex = slot };
            try
            {
                ExportHelpers.DescribeMaterial(material, item);
            }
            catch (Exception)
            {
                // keep the material name/slot even when its parameters cannot be read
            }
            result.Add(item);
        }
        return result;
    }

    private static void CollectOverrides(ExportManifest.ManifestMap mapData, ExportManifest manifest)
    {
        var paths = mapData.Actors.SelectMany(actor => actor.Components)
            .SelectMany(component => component.OverrideMaterials)
            .Where(path => !string.IsNullOrEmpty(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (var path in paths)
        {
            try
            {
                if (!AppVM.CUE4ParseVM.Provider.TryLoadPackageObject(path, out UMaterialInterface material))
                {
                    manifest.Missing.Add("override-material:" + path);
                    continue;
                }
                var item = new ExportMaterial { MaterialName = material.Name, MaterialPath = path };
                try
                {
                    ExportHelpers.DescribeMaterial(material, item);
                }
                catch (Exception)
                {
                    // keep the record so the importer can report it
                }
                var record = new ExportManifest.ManifestMaterial
                {
                    Name = item.MaterialName,
                    SourceMaterialPath = item.MaterialPath,
                    Parent = item.ParentName,
                    BlendMode = item.BlendMode,
                    Scalars = item.Scalars.Select(scalar => scalar.Name + "=" + scalar.Value).ToList(),
                    Vectors = item.Vectors.Select(vector => vector.Name + "=" + vector.Value).ToList(),
                    Switches = item.Switches.Select(switchItem => switchItem.Name + "=" + switchItem.Value).ToList(),
                };
                foreach (var parameter in item.Textures)
                {
                    var info = ExportManifest.TextureInfo(parameter);
                    if (AppVM.CUE4ParseVM.Provider.TryLoadPackageObject(parameter.Value, out UTexture2D texture))
                    {
                        try
                        {
                            var disk = ExportHelpers.TexturePath(texture);
                            ExportHelpers.SaveTextureMips(texture, disk);
                            info.DiskPath = disk;
                        }
                        catch (Exception)
                        {
                            // metadata only; the native instance keeps the source parameter path
                        }
                    }
                    record.Textures.Add(info);
                }
                mapData.OverrideMaterials.Add(record);
            }
            catch (Exception ex)
            {
                manifest.Missing.Add("override-material:" + path + ":" + ex.Message);
            }
        }
    }

    private static async Task ExportMeshes(Dictionary<string, MeshRecord> records, string meshesFolder,
        string collisionFolder, ExportManifest manifest, ExportManifest.ManifestMap mapData)
    {
        foreach (var record in records.Values)
        {
            if (!AppVM.CUE4ParseVM.Provider.TryLoadPackageObject(record.SourcePath, out UObject meshObject)) continue;
            ExporterBase? exporter = meshObject switch
            {
                USkeletalMesh skeletal => new SkinnedAssetExporter(skeletal),
                UStaticMesh mesh => new StaticMeshExporter(mesh),
                _ => null,
            };
            if (exporter is null) continue;

            var session = new ExportSession { MaxDegreeOfParallelism = 1 };
            session.Add(exporter);
            var results = await session.RunAsync(meshesFolder, Options);
            var files = results.Where(result => result.Success)
                .SelectMany(result => result.DiskFilePaths ?? [])
                .ToList();
            foreach (var failure in results.Where(result => !result.Success))
                manifest.Missing.Add("gltf:" + record.Name + ":" + (failure.Error?.Message ?? "export failed"));

            var glbs = files.Where(file => file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var glb in glbs)
            {
                var match = Regex.Match(Path.GetFileNameWithoutExtension(glb), @"_LOD(\d+)$", RegexOptions.IgnoreCase);
                var lod = match.Success ? int.Parse(match.Groups[1].Value) : 0;
                record.Gltf[lod] = glb;
            }
            if (!record.Gltf.TryGetValue(0, out var lod0) && record.Gltf.Count > 0)
                lod0 = record.Gltf.OrderBy(pair => pair.Key).First().Value;
            if (lod0 is null)
            {
                manifest.Missing.Add("gltf:" + record.Name + ":no LOD0 file");
                continue;
            }
            var sourceLods = record.LodCount;
            record.LodCount = record.Gltf.Count == 0 ? 1 : record.Gltf.Keys.Max() + 1;
            if (sourceLods > record.LodCount)
                manifest.Unsupported.Add("mesh:" + record.Name + " source LODs=" + sourceLods +
                                         " exported=" + record.LodCount);

            manifest.Files.TryGetValue("gltf", out var gltfFiles);
            gltfFiles ??= new List<string>();
            gltfFiles.Add(lod0);
            manifest.Files["gltf"] = gltfFiles;
            manifest.GltfDestinations[lod0] = record.Destination;
            record.Textures.AddRange(files.Where(file =>
                file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)));

            foreach (var item in record.Materials)
            foreach (var parameter in item.Textures)
            {
                var topMip = Path.Combine(meshesFolder, UnrealGltfExport.TextureRelativePath(parameter.Value));
                if (!File.Exists(topMip)) continue;
                if (!AppVM.CUE4ParseVM.Provider.TryLoadPackageObject(parameter.Value, out UTexture2D texture)) continue;
                ExportHelpers.SaveTextureMips(texture, topMip, includeTop: false);
            }

            WriteCollisionHulls(record, collisionFolder, manifest);

            manifest.Parts.Add(new ExportManifest.ManifestPart
            {
                MeshName = record.Name,
                SourceMeshPath = record.SourcePath,
                LodIndex = 0,
                LodCount = record.LodCount,
                Materials = record.Materials.Select(item => new ExportManifest.ManifestMaterial
                {
                    Name = item.MaterialName,
                    SourceMaterialPath = item.MaterialPath,
                    Parent = item.ParentName,
                    BlendMode = item.BlendMode,
                    Textures = item.Textures.Select(ExportManifest.TextureInfo).ToList(),
                    Scalars = item.Scalars.Select(scalar => scalar.Name + "=" + scalar.Value).ToList(),
                    Vectors = item.Vectors.Select(vector => vector.Name + "=" + vector.Value).ToList(),
                    Switches = item.Switches.Select(switchItem => switchItem.Name + "=" + switchItem.Value).ToList(),
                }).ToList(),
                Collision = record.Collision,
                ComplexCollision = record.ComplexCollision,
            });
        }
    }

    private static List<ExportManifest.ManifestCollisionElement> Collision(UStaticMesh mesh)
    {
        var result = new List<ExportManifest.ManifestCollisionElement>();
        try
        {
            if (mesh.BodySetup.IsNull) return result;
            if (!mesh.BodySetup.TryLoad<UBodySetup>(out var body) || body.AggGeom is not { } agg) return result;
            foreach (var box in agg.BoxElems)
                result.Add(new ExportManifest.ManifestCollisionElement
                {
                    Kind = "box",
                    CenterX = box.Center.X,
                    CenterY = box.Center.Y,
                    CenterZ = box.Center.Z,
                    RotationPitch = box.Rotation.Pitch,
                    RotationYaw = box.Rotation.Yaw,
                    RotationRoll = box.Rotation.Roll,
                    SizeX = box.X,
                    SizeY = box.Y,
                    SizeZ = box.Z,
                });
            foreach (var sphere in agg.SphereElems)
                result.Add(new ExportManifest.ManifestCollisionElement
                {
                    Kind = "sphere",
                    CenterX = sphere.Center.X,
                    CenterY = sphere.Center.Y,
                    CenterZ = sphere.Center.Z,
                    Radius = sphere.Radius,
                });
            foreach (var capsule in agg.SphylElems)
                result.Add(new ExportManifest.ManifestCollisionElement
                {
                    Kind = "capsule",
                    CenterX = capsule.Center.X,
                    CenterY = capsule.Center.Y,
                    CenterZ = capsule.Center.Z,
                    RotationPitch = capsule.Rotation.Pitch,
                    RotationYaw = capsule.Rotation.Yaw,
                    RotationRoll = capsule.Rotation.Roll,
                    Radius = capsule.Radius,
                    Length = capsule.Length,
                });
            foreach (var capsule in agg.TaperedCapsuleElems)
                result.Add(new ExportManifest.ManifestCollisionElement
                {
                    Kind = "taperedcapsule",
                    CenterX = capsule.Center.X,
                    CenterY = capsule.Center.Y,
                    CenterZ = capsule.Center.Z,
                    RotationPitch = capsule.Rotation.Pitch,
                    RotationYaw = capsule.Rotation.Yaw,
                    RotationRoll = capsule.Rotation.Roll,
                    Radius0 = capsule.Radius0,
                    Radius1 = capsule.Radius1,
                    Length = capsule.Length,
                });
            foreach (var convex in agg.ConvexElems)
            {
                if (convex.VertexData.Length < 3 || convex.IndexData.Length < 3) continue;
                var element = new ExportManifest.ManifestCollisionElement
                {
                    Kind = "convex",
                    TranslationX = convex.Transform.Translation.X,
                    TranslationY = convex.Transform.Translation.Y,
                    TranslationZ = convex.Transform.Translation.Z,
                    ScaleX = convex.Transform.Scale3D.X,
                    ScaleY = convex.Transform.Scale3D.Y,
                    ScaleZ = convex.Transform.Scale3D.Z,
                    QX = convex.Transform.Rotation.X,
                    QY = convex.Transform.Rotation.Y,
                    QZ = convex.Transform.Rotation.Z,
                    QW = convex.Transform.Rotation.W,
                };
                foreach (var vertex in convex.VertexData)
                {
                    element.Vertices.Add(vertex.X);
                    element.Vertices.Add(vertex.Y);
                    element.Vertices.Add(vertex.Z);
                }
                element.Indices.AddRange(convex.IndexData);
                result.Add(element);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warning($"Collision data for {mesh.Name} could not be read: {ex.Message}");
        }
        return result;
    }

    private static bool HasCookedCollision(UStaticMesh mesh)
    {
        try
        {
            return !mesh.BodySetup.IsNull &&
                   mesh.BodySetup.TryLoad<UBodySetup>(out var body) &&
                   body.CookedFormatData is { Formats.Count: > 0 };
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void WriteCollisionHulls(MeshRecord record, string folder, ExportManifest manifest)
    {
        if (record.Collision.Count == 0) return;
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(record.SourcePath)))[..8];
        for (var index = 0; index < record.Collision.Count; index++)
        {
            var element = record.Collision[index];
            try
            {
                var geometry = CollisionGeometry(element);
                if (geometry.Points.Count < 3 || geometry.Indices.Count < 3)
                    throw new InvalidOperationException("collision hull has too few points");
                element.HullVertices.Clear();
                foreach (var point in geometry.Points)
                {
                    element.HullVertices.Add(point.X);
                    element.HullVertices.Add(point.Y);
                    element.HullVertices.Add(point.Z);
                }
                element.HullIndices = geometry.Indices.ToList();
                var name = ExportManifest.SafeName(record.Name) + "_" + hash + "_C" + index;
                var path = Path.Combine(folder, name + ".glb");
                CollisionHullGltf.Write(path, geometry.Points, geometry.Indices);
                element.Gltf = path;
                record.CollisionFiles.Add(path);
            }
            catch (Exception ex)
            {
                manifest.Unsupported.Add("collision:" + record.Name + "#" + index + ": " + ex.Message);
            }
        }
    }

    private static (List<(double X, double Y, double Z)> Points, List<int> Indices) CollisionGeometry(
        ExportManifest.ManifestCollisionElement element)
    {
        switch (element.Kind)
        {
            case "box":
                return BoxGeometry(element);
            case "sphere":
                return SphereGeometry(element);
            case "capsule":
                return CapsuleGeometry(element, element.Radius, element.Radius, element.Length);
            case "taperedcapsule":
                return CapsuleGeometry(element, element.Radius0, element.Radius1, element.Length);
            case "convex":
                return ConvexGeometry(element);
            default:
                throw new InvalidOperationException("unknown collision kind " + element.Kind);
        }
    }

    private static (List<(double X, double Y, double Z)> Points, List<int> Indices) ConvexGeometry(
        ExportManifest.ManifestCollisionElement element)
    {
        var points = new List<(double X, double Y, double Z)>();
        var transform = new FTransform
        {
            Rotation = new FQuat((float)element.QX, (float)element.QY, (float)element.QZ, (float)element.QW),
            Translation = new FVector((float)element.TranslationX, (float)element.TranslationY,
                (float)element.TranslationZ),
            Scale3D = new FVector((float)element.ScaleX, (float)element.ScaleY, (float)element.ScaleZ),
        };
        for (var index = 0; index + 2 < element.Vertices.Count; index += 3)
        {
            var vertex = transform.TransformPosition(new FVector((float)element.Vertices[index],
                (float)element.Vertices[index + 1], (float)element.Vertices[index + 2]));
            points.Add((vertex.X, vertex.Y, vertex.Z));
        }
        return (points, element.Indices.ToList());
    }

    private static (List<(double X, double Y, double Z)> Points, List<int> Indices) BoxGeometry(
        ExportManifest.ManifestCollisionElement element)
    {
        var rotation = new FRotator((float)element.RotationPitch, (float)element.RotationYaw,
            (float)element.RotationRoll).Quaternion();
        var center = new FVector((float)element.CenterX, (float)element.CenterY, (float)element.CenterZ);
        var half = new FVector((float)(element.SizeX * 0.5), (float)(element.SizeY * 0.5),
            (float)(element.SizeZ * 0.5));
        var signs = new[]
        {
            (-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1),
            (-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1),
        };
        var points = new List<(double X, double Y, double Z)>(8);
        foreach (var (x, y, z) in signs)
        {
            var vertex = rotation.RotateVector(new FVector((float)(x * half.X), (float)(y * half.Y),
                (float)(z * half.Z))) + center;
            points.Add((vertex.X, vertex.Y, vertex.Z));
        }
        var indices = new List<int>
        {
            0, 2, 1, 0, 3, 2,
            4, 5, 6, 4, 6, 7,
            0, 1, 5, 0, 5, 4,
            2, 3, 7, 2, 7, 6,
            3, 0, 4, 3, 4, 7,
            1, 2, 6, 1, 6, 5,
        };
        return (points, indices);
    }

    private static (List<(double X, double Y, double Z)> Points, List<int> Indices) SphereGeometry(
        ExportManifest.ManifestCollisionElement element)
    {
        var center = new FVector((float)element.CenterX, (float)element.CenterY, (float)element.CenterZ);
        var radius = element.Radius;
        const int slices = 12;
        const int stacks = 8;
        var points = new List<(double X, double Y, double Z)>
        {
            (center.X, center.Y, center.Z + radius),
        };
        for (var stack = 1; stack < stacks; stack++)
        {
            var theta = Math.PI * stack / stacks;
            var ringRadius = radius * Math.Sin(theta);
            var z = center.Z + radius * Math.Cos(theta);
            for (var slice = 0; slice < slices; slice++)
            {
                var phi = 2 * Math.PI * slice / slices;
                points.Add((center.X + ringRadius * Math.Cos(phi), center.Y + ringRadius * Math.Sin(phi), z));
            }
        }
        var south = points.Count;
        points.Add((center.X, center.Y, center.Z - radius));
        var indices = new List<int>();
        var firstRing = 1;
        for (var slice = 0; slice < slices; slice++)
        {
            var next = (slice + 1) % slices;
            indices.Add(0);
            indices.Add(firstRing + next);
            indices.Add(firstRing + slice);
        }
        for (var stack = 1; stack < stacks - 1; stack++)
        {
            var ring = firstRing + (stack - 1) * slices;
            var nextRing = ring + slices;
            ConnectRings(indices, ring, nextRing, slices);
        }
        var lastRing = firstRing + (stacks - 2) * slices;
        for (var slice = 0; slice < slices; slice++)
        {
            var next = (slice + 1) % slices;
            indices.Add(lastRing + slice);
            indices.Add(lastRing + next);
            indices.Add(south);
        }
        return (points, indices);
    }

    private static (List<(double X, double Y, double Z)> Points, List<int> Indices) CapsuleGeometry(
        ExportManifest.ManifestCollisionElement element, double radius0, double radius1, double length)
    {
        var rotation = new FRotator((float)element.RotationPitch, (float)element.RotationYaw,
            (float)element.RotationRoll).Quaternion();
        var center = new FVector((float)element.CenterX, (float)element.CenterY, (float)element.CenterZ);
        const int slices = 12;
        const int capRings = 4;
        var points = new List<(double X, double Y, double Z)>();
        var indices = new List<int>();
        var halfLength = Math.Max(0, length) * 0.5;
        var bottomPole = points.Count;
        points.Add(ToWorld(rotation, center, 0, 0, -halfLength - radius0));
        var bottomRings = new List<int>();
        for (var ring = 1; ring <= capRings; ring++)
        {
            var phi = Math.PI * 0.5 * ring / capRings;
            bottomRings.Add(AddRing(points, rotation, center, radius0 * Math.Sin(phi),
                -halfLength - radius0 * Math.Cos(phi), slices));
        }
        var topRings = new List<int>();
        topRings.Add(AddRing(points, rotation, center, radius1, halfLength, slices));
        for (var ring = 1; ring < capRings; ring++)
        {
            var phi = Math.PI * 0.5 * ring / capRings;
            topRings.Add(AddRing(points, rotation, center, radius1 * Math.Cos(phi),
                halfLength + radius1 * Math.Sin(phi), slices));
        }
        var topPole = points.Count;
        points.Add(ToWorld(rotation, center, 0, 0, halfLength + radius1));

        for (var slice = 0; slice < slices; slice++)
        {
            var next = (slice + 1) % slices;
            indices.Add(bottomPole);
            indices.Add(bottomRings[0] + slice);
            indices.Add(bottomRings[0] + next);
        }
        for (var ring = 0; ring < bottomRings.Count - 1; ring++)
            ConnectRings(indices, bottomRings[ring], bottomRings[ring + 1], slices);
        ConnectRings(indices, bottomRings[^1], topRings[0], slices);
        for (var ring = 0; ring < topRings.Count - 1; ring++)
            ConnectRings(indices, topRings[ring], topRings[ring + 1], slices);
        var lastTop = topRings[^1];
        for (var slice = 0; slice < slices; slice++)
        {
            var next = (slice + 1) % slices;
            indices.Add(lastTop + slice);
            indices.Add(lastTop + next);
            indices.Add(topPole);
        }
        return (points, indices);
    }

    private static int AddRing(List<(double X, double Y, double Z)> points, FQuat rotation, FVector center,
        double radius, double z, int slices)
    {
        var start = points.Count;
        for (var slice = 0; slice < slices; slice++)
        {
            var phi = 2 * Math.PI * slice / slices;
            points.Add(ToWorld(rotation, center, radius * Math.Cos(phi), radius * Math.Sin(phi), z));
        }
        return start;
    }

    private static (double X, double Y, double Z) ToWorld(FQuat rotation, FVector center, double x, double y,
        double z)
    {
        var vertex = rotation.RotateVector(new FVector((float)x, (float)y, (float)z)) + center;
        return (vertex.X, vertex.Y, vertex.Z);
    }

    private static void ConnectRings(List<int> indices, int ringA, int ringB, int slices)
    {
        for (var slice = 0; slice < slices; slice++)
        {
            var next = (slice + 1) % slices;
            var a0 = ringA + slice;
            var a1 = ringA + next;
            var b0 = ringB + slice;
            var b1 = ringB + next;
            indices.Add(a0);
            indices.Add(b0);
            indices.Add(a1);
            indices.Add(a1);
            indices.Add(b0);
            indices.Add(b1);
        }
    }

    private static string LightKind(LightComponentBaseDto light) => light switch
    {
        SpotLightComponentDto => "SpotLight",
        PointLightComponentDto => "PointLight",
        RectLightComponentDto => "RectLight",
        DirectionalLightComponentDto => "DirectionalLight",
        SkyLightComponentDto => "SkyLight",
        _ => "Light",
    };

    private static ExportManifest.ManifestLight ToLight(LightComponentBaseDto light)
    {
        var local = light as LocalLightComponentDto;
        var lightDto = light as LightComponentDto;
        var result = new ExportManifest.ManifestLight
        {
            Kind = LightKind(light),
            Intensity = light.Intensity,
            Red = light.Color.R,
            Green = light.Color.G,
            Blue = light.Color.B,
            Alpha = light.Color.A,
            Temperature = lightDto?.Temperature ?? 0,
            UseTemperature = lightDto?.UseTemperature ?? false,
            AttenuationRadius = local?.AttenuationRadius ?? 0,
            IntensityUnits = local?.IntensityUnits.ToString(),
        };
        switch (light)
        {
            case SpotLightComponentDto spot:
                result.InnerConeAngle = spot.InnerConeAngle;
                result.OuterConeAngle = spot.OuterConeAngle;
                result.SourceRadius = spot.SourceRadius;
                result.UseInverseSquaredFalloff = spot.UseInverseSquaredFalloff;
                break;
            case PointLightComponentDto point:
                result.SourceRadius = point.SourceRadius;
                result.UseInverseSquaredFalloff = point.UseInverseSquaredFalloff;
                break;
            case RectLightComponentDto rect:
                result.SourceWidth = rect.SourceWidth;
                result.SourceHeight = rect.SourceHeight;
                break;
            case DirectionalLightComponentDto directional:
                result.LightSourceAngle = directional.LightSourceAngle;
                break;
        }
        return result;
    }

    private static ExportManifest.ManifestTransform ToManifest(FTransform transform) => new()
    {
        X = transform.Translation.X,
        Y = transform.Translation.Y,
        Z = transform.Translation.Z,
        QX = transform.Rotation.X,
        QY = transform.Rotation.Y,
        QZ = transform.Rotation.Z,
        QW = transform.Rotation.W,
        SX = transform.Scale3D.X,
        SY = transform.Scale3D.Y,
        SZ = transform.Scale3D.Z,
    };
}
