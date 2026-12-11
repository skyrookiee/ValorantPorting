using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        Directory.CreateDirectory(meshesFolder);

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

        await ExportMeshes(records, meshesFolder, manifest, mapData);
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
        ExportManifest manifest, ExportManifest.ManifestMap mapData)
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
            });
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
