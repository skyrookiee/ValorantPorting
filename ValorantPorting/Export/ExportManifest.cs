using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CUE4Parse.UE4.Assets.Exports.Texture;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ValorantPorting.AppUtils;

namespace ValorantPorting.Export;

// Destination-neutral record of what an export contains and where it came from. Both the Blender and Unreal
// destinations write this next to their files; it is the basis for fidelity reports and dependency checks.
public sealed class ExportManifest
{
    public string Schema = "valorantporting.export/1";
    public string GeneratedUtc = DateTime.UtcNow.ToString("O");
    public string Destination;
    public string Name;
    public string AssetType;
    public string SourceAsset;
    // Weapon-only selection provenance: the 0-based level override that was exported (null = max level) and the
    // chroma class whose materials/attachments were applied.
    public int? SelectedWeaponLevel;
    public string SelectedWeaponChroma = "";
    // Buddy/flex metadata that has no mesh slot in the destination: source animation and idle/fire/inspect/viewer FX.
    public ExportData.CollectibleInfo? Collectible;
    public List<ManifestPart> Parts = new();
    public List<string> Animations = new();
    public List<ManifestAnimationClip> AnimationClips = new();
    // The scene's source animation steps, in application order: mode, additive flag and PSA paths. AnimationClips
    // below describe the composed action that was written for the destination.
    public List<ManifestAnimationStep> AnimationSteps = new();
    // Recoverable source animation properties (length, rate, additive/root-motion flags, notifies, sections, slot
    // segments and curves) for the animations behind those steps.
    public List<ManifestAnimationSource> AnimationSources = new();
    // The scene's WAVs with their timing; Blender places them in the sequencer, Unreal imports them as SoundWaves.
    public List<ManifestSound> Sounds = new();
    // Source particle/effect spawns on animation steps. Blender rebuilds them as particle proxies; Unreal keeps the
    // full spawn/module data here until a Niagara adapter exists.
    public List<ManifestEffect> Effects = new();
    public string AudioDestination;
    public List<string> Missing = new();
    public List<string> Unsupported = new();
    public Dictionary<string, List<string>> Files = new();
    // SEC-05: every file the manifest claims, checked on disk (size always, SHA-256 for files under 8 MB).
    public List<ManifestFileCheck> FileChecks = new();
    public sealed class ManifestFileCheck
    {
        public string Path = "";
        public bool Exists;
        public long Bytes;
        public string Sha256 = "";
    }
    // Destination-neutral folder hints for the Unreal importer. GltfDestinations maps each .glb to the content
    // folder it belongs in (scenes use a stable Shared/<mesh> path so later scenes reuse the same skeleton).
    public Dictionary<string, string> GltfDestinations = new();
    public string AnimationDestination;
    // Native Unreal map reconstruction: placed actors/components, lights, instancing and source level names. The
    // USD scene stays the visual reference; this block is what import_map_native.py rebuilds as native actors.
    public ManifestMap Map;
    // Source-side dependency closure for provenance. Built from the cached package index when the export is written;
    // a missing/unknown root leaves it null instead of failing the export.
    public ManifestDependencies? Dependencies;

    public sealed class ManifestDependencies
    {
        public string Root = "";
        public List<string> Roots = new();
        public List<string> MissingRoots = new();
        public int Packages;
        public int Assets;
        public int Edges;
        public int MissingProjectPackages;
        public int MissingEnginePackages;
        public int BackEdges;
        public bool Truncated;
        public int CacheHits;
        public int CacheMisses;
        public int FailedPackages;
        public List<string> Errors = new();
        public List<ManifestClassCount> Classes = new();
    }

    public sealed class ManifestClassCount
    {
        public string Class = "";
        public int Count;
    }

    public sealed class ManifestPart
    {
        public string MeshName;
        public string SourceMeshPath;
        public string Part;
        public int LodIndex;
        public int LodCount = 1;
        public List<string> Attachments = new();
        public List<ManifestSocket> Sockets = new();
        public List<ManifestMaterial> Materials = new();
        // Source simple-collision shapes from the mesh BodySetup. Empty when the cooked asset has no AggGeom; the
        // Unreal importer then uses cooked complex collision (render-mesh proxy) or its box approximation.
        public List<ManifestCollisionElement> Collision = new();
        // True when the source BodySetup has cooked collision data but no simple AggGeom. The importer can use the
        // render mesh as complex-as-simple collision; the cooked PhysX trimesh itself is not decoded.
        public bool ComplexCollision;
    }

    // One source simple-collision shape. Convex elements keep their source vertices/indices plus the element
    // transform; primitive elements keep their center/rotation/dimensions so the importer can rebuild an exact
    // convex hull for the UE Python collision API (which only accepts a hull mesh).
    public sealed class ManifestCollisionElement
    {
        public string Kind;
        public double CenterX;
        public double CenterY;
        public double CenterZ;
        public double RotationPitch;
        public double RotationYaw;
        public double RotationRoll;
        public double SizeX;
        public double SizeY;
        public double SizeZ;
        public double Radius;
        public double Radius0;
        public double Radius1;
        public double Length;
        public double TranslationX;
        public double TranslationY;
        public double TranslationZ;
        public double ScaleX = 1;
        public double ScaleY = 1;
        public double ScaleZ = 1;
        public double QX;
        public double QY;
        public double QZ;
        public double QW = 1;
        public List<double> Vertices = new();
        public List<int> Indices = new();
        // Convex hull in mesh-local space, produced for every element (including boxes/capsules) so a native
        // importer can add it without re-tessellating the primitive. Also written as a GLB for inspection.
        public List<double> HullVertices = new();
        public List<int> HullIndices = new();
        // Rebuilt hull asset written by the exporter and imported by import_map_native.py.
        public string Gltf;
    }

    public sealed class ManifestSocket
    {
        public string Name;
        public string Bone;
        public double LocationX;
        public double LocationY;
        public double LocationZ;
        public double RotationPitch;
        public double RotationYaw;
        public double RotationRoll;
        public double ScaleX = 1;
        public double ScaleY = 1;
        public double ScaleZ = 1;
        public bool ForceAlwaysAnimated;
    }

    public sealed class ManifestMaterial
    {
        public string Name;
        public string SourceMaterialPath;
        public string Parent;
        public string BlendMode;
        public List<ManifestTexture> Textures = new();
        public List<string> Scalars = new();
        public List<string> Vectors = new();
        public List<string> Switches = new();
    }

    public sealed class ManifestTexture
    {
        public string Parameter;
        public string SourcePath;
        public int Width;
        public int Height;
        public int Mips;
        public int FirstMip;
        public string Format;
        public bool Srgb;
        public string Compression;
        public string DiskPath; // decoded PNG written by the map override exporter
    }

    // One animation clip written for a destination. SourcePsa is the intermediate the clip was built from;
    // SkeletonHint is the destination mesh/armature the clip belongs to (used to find the UE skeleton).
    public sealed class ManifestAnimationClip
    {
        public string Name;
        public string Armature;
        public string SkeletonHint;
        public string DestinationPath;
        public string SourcePsa;
        public string Fbx;
        public double FrameStart;
        public double FrameEnd;
        public double Fps;
        public double LengthSeconds;
        public bool Loop;
        public bool Additive;
        public string Mode;
    }

    public sealed class ManifestAnimationStep
    {
        public string Name;
        public string Target;
        public string Mode;
        public bool Additive;
        public string SourcePsa;
        public string? UpperPsa;
        public string? GunPsa;
        public List<string> SequencePsas = new();
    }

    public sealed class ManifestMap
    {
        public string SourceWorld;
        public string LevelPath;
        public List<ManifestMapLevel> Levels = new();
        public List<ManifestMapActor> Actors = new();
        // Per-component override materials that the mesh's own glTF material list does not contain. They are kept
        // separately so import_map_native.py can create native instances for visual variants (apple colours, decals).
        public List<ManifestMaterial> OverrideMaterials = new();
        public int StaticMeshComponents;
        public int InstancedComponents;
        public int InstanceCount;
        public int LightComponents;
        public int SkeletalMeshComponents;
        public int UnsupportedComponents;
    }

    public sealed class ManifestMapLevel
    {
        public string Name;
        public string SourcePath;
        public bool Persistent;
    }

    public sealed class ManifestMapActor
    {
        public string Name;
        public string Label;
        public string Class;
        public string SourcePath;
        public string Level;
        public string Folder;
        public bool Visible = true;
        public ManifestTransform Transform = new();
        public List<ManifestMapComponent> Components = new();
    }

    public sealed class ManifestMapComponent
    {
        public string Name;
        public string Type;
        public string Parent;
        public ManifestTransform Transform = new(); // world transform
        public bool Visible = true;
        public bool CastShadow = true;
        public string MeshPath; // source mesh object path
        public string MeshName; // base name used to find the imported mesh
        public string MeshDestination; // /Game/... folder the glTF importer writes to
        public int LodCount = 1;
        public List<string> OverrideMaterials = new(); // source material paths, slot order
        public List<ManifestTransform> Instances = new(); // component-local (ISM metadata)
        public List<ManifestTransform> InstanceWorldTransforms = new(); // exact placements for native spawning
        public ManifestLight Light;
    }

    public sealed class ManifestLight
    {
        public string Kind;
        public double Intensity;
        public double Red;
        public double Green;
        public double Blue;
        public double Alpha = 1;
        public float Temperature;
        public bool UseTemperature;
        public float AttenuationRadius;
        public float InnerConeAngle;
        public float OuterConeAngle;
        public float SourceRadius;
        public float SourceWidth;
        public float SourceHeight;
        public float LightSourceAngle;
        public bool UseInverseSquaredFalloff = true;
        public string IntensityUnits;
    }

    public sealed class ManifestTransform
    {
        public double X;
        public double Y;
        public double Z;
        public double QX;
        public double QY;
        public double QZ;
        public double QW = 1;
        public double SX = 1;
        public double SY = 1;
        public double SZ = 1;
    }

    public sealed class ManifestSound
    {
        public string Name;
        public string Path;
        public double Time;
        public bool Loop;
        public bool Voice;
        public string Target;
        // Source Wwise event data: 0 radius means the event is not attenuated.
        public double MaxAttenuationRadius;
        public double Duration;
        public bool Infinite;
    }

    public sealed class ManifestEffect
    {
        public string Effect;
        public string System;
        public string Socket;
        public JObject Offset;
        public JObject Rotation;
        public double Delay;
        public List<JObject> Emitters = new();
        public double Boost;
        public bool On;
        public bool FirstPerson;
        public bool Held;
        public bool Timed;
        public double Repeat;
    }

    public sealed class ManifestAnimationSource
    {
        public string Name;
        public string ObjectPath;
        public string Type;
        // The scene step this source was attached to. The Unreal importer uses it to associate the source montage or
        // sequence with the composed clip that Blender wrote for the same step.
        public string StepName;
        public string Target;
        public double SequenceLength;
        public int NumFrames;
        public double RateScale;
        public bool Loop;
        public bool RootMotion;
        public string RootMotionRootLock;
        public bool ForceRootLock;
        public string AdditiveAnimType;
        public string RefPoseType;
        public string RefPoseSequence;
        public int RefFrameIndex;
        public string RetargetSource;
        public List<string> CompressedCurveNames = new();
        public List<ManifestCurve> Curves = new();
        public List<ManifestNotify> Notifies = new();
        public List<ManifestSection> Sections = new();
        public List<ManifestSlot> Slots = new();
    }

    public sealed class ManifestNotify
    {
        public string Name;
        public string Class;
        public string ClassPath;
        public double Time;
        public double Duration;
        public int TrackIndex;
        public string TickType;
        public double TriggerChance;
        public string FilterType;
        public int FilterLOD;
        public bool TriggerOnDedicatedServer;
        public bool TriggerOnFollower;
        public bool ConvertedFromBranchingPoint;
    }

    public sealed class ManifestSection
    {
        public string Name;
        public string NextSection;
        public double Time;
        public string LinkMethod;
    }

    public sealed class ManifestSlot
    {
        public string Name;
        public List<ManifestSegment> Segments = new();
    }

    public sealed class ManifestSegment
    {
        public string Animation;
        public string AnimationPath;
        public double StartPos;
        public double AnimStartTime;
        public double AnimEndTime;
        public double PlayRate;
        public int LoopingCount;
    }

    public sealed class ManifestCurve
    {
        public string Name;
        public List<ManifestCurveKey> Keys = new();
    }

    public sealed class ManifestCurveKey
    {
        public double Time;
        public double Value;
        public double ArriveTangent;
        public double LeaveTangent;
        public string InterpMode;
        public string TangentMode;
    }

    public static ExportManifest From(ExportData data, string destination, string? sourceAsset = null,
        IEnumerable<string>? animations = null)
    {
        var manifest = new ExportManifest
        {
            Destination = destination,
            Name = data.Name,
            AssetType = data.Type,
            SourceAsset = sourceAsset ?? "",
            SelectedWeaponLevel = data.WeaponLevel,
            SelectedWeaponChroma = data.WeaponChroma,
            Collectible = data.Collectible,
        };
        if (animations is not null) manifest.Animations.AddRange(animations);
        manifest.Append(data);
        return manifest;
    }

    // Adds one asset's geometry/material records. Scenes call this for the agent, gun and ability so the scene
    // manifest keeps every source path in one place.
    public void Append(ExportData data)
    {
        foreach (var part in data.Parts)
        {
            var entry = new ManifestPart
            {
                MeshName = part.MeshName,
                SourceMeshPath = part.MeshPath,
                Part = part.Part,
                LodIndex = part.LodIndex,
                LodCount = part.LodCount,
                Attachments = part.Attatchments.Select(a => a.AttatchmentName).ToList(),
                Sockets = part.Sockets.Select(s => new ManifestSocket
                {
                    Name = s.Name,
                    Bone = s.Bone,
                    LocationX = s.Location.X,
                    LocationY = s.Location.Y,
                    LocationZ = s.Location.Z,
                    RotationPitch = s.Rotation.Pitch,
                    RotationYaw = s.Rotation.Yaw,
                    RotationRoll = s.Rotation.Roll,
                    ScaleX = s.Scale.X,
                    ScaleY = s.Scale.Y,
                    ScaleZ = s.Scale.Z,
                    ForceAlwaysAnimated = s.ForceAlwaysAnimated,
                }).ToList(),
            };
            if (string.IsNullOrEmpty(part.MeshPath)) Missing.Add("mesh:" + part.MeshName);
            foreach (var material in part.Materials.Concat(part.OverrideMaterials).Concat(part.StyleMaterials))
            {
                var item = new ManifestMaterial
                {
                    Name = material.MaterialName,
                    SourceMaterialPath = material.MaterialPath,
                    Parent = material.ParentName,
                    BlendMode = material.BlendMode,
                    Textures = material.Textures.Select(t => TextureInfo(t)).ToList(),
                    Scalars = material.Scalars.Select(s => s.Name + "=" + s.Value).ToList(),
                    Vectors = material.Vectors.Select(v => v.Name + "=" + v.Value).ToList(),
                    Switches = material.Switches.Select(s => s.Name + "=" + s.Value).ToList(),
                };
                if (string.IsNullOrEmpty(material.MaterialPath)) Missing.Add("material:" + material.MaterialName);
                foreach (var texture in material.Textures)
                    if (string.IsNullOrEmpty(texture.Value)) Missing.Add("texture:" + texture.Name);
                entry.Materials.Add(item);
            }
            Parts.Add(entry);
        }
    }

    public static ManifestTexture TextureInfo(TextureParameter parameter)
    {
        var info = new ManifestTexture { Parameter = parameter.Name, SourcePath = parameter.Value };
        try
        {
            if (!string.IsNullOrEmpty(parameter.Value) &&
                AppVM.CUE4ParseVM.Provider.TryLoadPackageObject(parameter.Value, out UTexture2D texture))
            {
                info.Width = texture.PlatformData?.SizeX ?? texture.ImportedSize.X;
                info.Height = texture.PlatformData?.SizeY ?? texture.ImportedSize.Y;
                info.Mips = texture.PlatformData?.Mips?.Length ?? 0;
                info.FirstMip = texture.GetFirstMipIndex();
                info.Format = texture.Format.ToString();
                info.Srgb = texture.SRGB;
                info.Compression = texture.CompressionSettings.ToString();
            }
        }
        catch (Exception)
        {
            // leave the source path in the manifest even when the texture cannot be read
        }
        return info;
    }

    public void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, SafeName(Name) + ".manifest.json");
        var report = Path.Combine(folder, SafeName(Name) + ".fidelity.md");
        Files["manifest"] = new List<string> { path };
        Files["report"] = new List<string> { report };
        BuildDependencies();
        File.WriteAllText(report, BuildReport());
        File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));

        // SEC-05: validate the files this manifest claims, then rewrite it with the result. This catches deleted or
        // truncated outputs instead of reporting a successful export.
        FileChecks = ValidateFiles();
        foreach (var check in FileChecks.Where(check => !check.Exists))
            if (!Missing.Contains("file:" + check.Path)) Missing.Add("file:" + check.Path);
        File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
    }

    public List<ManifestFileCheck> ValidateFiles()
    {
        var checks = new List<ManifestFileCheck>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Files.Values.SelectMany(list => list))
        {
            if (string.IsNullOrWhiteSpace(file) || !seen.Add(file)) continue;
            var check = new ManifestFileCheck { Path = file, Exists = File.Exists(file) };
            if (check.Exists)
            {
                var info = new FileInfo(file);
                check.Bytes = info.Length;
                if (info.Length <= 8 * 1024 * 1024)
                {
                    try
                    {
                        using var stream = File.OpenRead(file);
                        check.Sha256 = Convert.ToHexString(SHA256.HashData(stream));
                    }
                    catch (Exception) { }
                }
            }
            checks.Add(check);
        }
        return checks;
    }

    // Best-effort provenance: walk the source package's dependency closure through the cached index. The export is
    // already complete at this point, so a missing provider/root or a scan error must not fail it.
    private void BuildDependencies()
    {
        if (Dependencies != null || string.IsNullOrWhiteSpace(SourceAsset)) return;
        var provider = AppVM.CUE4ParseVM?.Provider;
        if (provider == null) return;
        try
        {
            var roots = new List<string> { SourceAsset };
            if (Map is { } map)
                roots.AddRange(map.Levels.Select(level => level.SourcePath)
                    .Where(path => !string.IsNullOrWhiteSpace(path)));
            var strict = AppSettings.Current?.StrictAssetValidation == true;
            var plan = AssetIndex.PlanMany(provider, Path.Combine(App.DataFolder.FullName, "asset-index.json"),
                roots, 6, 2000, MapExport.LastGameUpdate(),
                strict ? AssetLoadMode.Strict : AssetLoadMode.BestEffort);
            if (!plan.RootFound) return;
            Dependencies = new ManifestDependencies
            {
                Root = plan.Root,
                Roots = plan.Roots,
                MissingRoots = plan.MissingRoots,
                Packages = plan.Packages.Count,
                Assets = plan.Assets.Count,
                Edges = plan.Packages.Sum(package => package.Edges.Count),
                MissingProjectPackages = plan.Missing.Keys.Count(path =>
                    !path.StartsWith("/Engine", StringComparison.OrdinalIgnoreCase) &&
                    !path.StartsWith("/Script", StringComparison.OrdinalIgnoreCase)),
                MissingEnginePackages = plan.Missing.Keys.Count(path =>
                    path.StartsWith("/Engine", StringComparison.OrdinalIgnoreCase)),
                BackEdges = plan.BackEdges,
                Truncated = plan.Truncated,
                CacheHits = plan.CacheHits,
                CacheMisses = plan.CacheMisses,
                FailedPackages = plan.Failed,
                Errors = plan.Errors.Take(20).Select(error => error.Describe()).ToList(),
                Classes = plan.Classes.Select(item => new ManifestClassCount { Class = item.Class, Count = item.Count }).ToList(),
            };
        }
        catch (AssetLoadException)
        {
            // Strict mode must fail before a manifest can claim a complete export.
            throw;
        }
        catch (Exception ex)
        {
            Unsupported.Add("dependencies: " + ex.Message);
        }
    }

    // Human-readable coverage/limitations report. Derived only from the manifest so it can also be regenerated for
    // an export written before reports existed.
    public string BuildReport()
    {
        var lines = new List<string>
        {
            "# Fidelity report: " + Name,
            "",
            "- Schema: `" + Schema + "`",
            "- Destination: **" + Destination + "**",
            "- Asset type: " + AssetType,
            "- Source: `" + SourceAsset + "`",
            "- Generated: " + GeneratedUtc,
            "",
            "## Coverage",
            "",
            "| Item | Count |",
            "| --- | ---: |",
            "| Parts / mesh entries | " + Parts.Count + " |",
        };
        var materials = Parts.SelectMany(part => part.Materials).ToList();
        var textures = materials.SelectMany(material => material.Textures).ToList();
        lines.Add("| Materials | " + materials.Count + " |");
        lines.Add("| Material textures | " + textures.Count + " |");
        lines.Add("| Animation clips | " + AnimationClips.Count + " |");
        lines.Add("| Animation steps | " + AnimationSteps.Count + " |");
        lines.Add("| Animation sources | " + AnimationSources.Count + " |");
        lines.Add("| Sounds | " + Sounds.Count + " |");
        lines.Add("| Effects | " + Effects.Count + " |");
        if (Map is { } map)
        {
            lines.Add("| Map levels | " + map.Levels.Count + " |");
            lines.Add("| Map actors | " + map.Actors.Count + " |");
            lines.Add("| Static components | " + map.StaticMeshComponents + " |");
            lines.Add("| Instanced components | " + map.InstancedComponents + " |");
            lines.Add("| Instances | " + map.InstanceCount + " |");
            lines.Add("| Lights | " + map.LightComponents + " |");
            lines.Add("| Skeletal components | " + map.SkeletalMeshComponents + " |");
            lines.Add("| Override materials | " + map.OverrideMaterials.Count + " |");
            lines.Add("| Source collision meshes | " + Parts.Where(part => part.Collision.Count > 0)
                .Select(part => part.SourceMeshPath).Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() + " |");
            lines.Add("| Source collision elements | " + Parts.Sum(part => part.Collision.Count) + " |");
            lines.Add("| Complex-collision meshes | " + Parts.Where(part => part.ComplexCollision)
                .Select(part => part.SourceMeshPath).Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() + " |");
        }
        lines.Add("");
        lines.Add("## Source dependencies");
        lines.Add("");
        if (Dependencies is { } dependencies)
        {
            lines.Add("- Root: `" + dependencies.Root + "`");
            lines.Add("- Roots: " + dependencies.Roots.Count);
            if (dependencies.MissingRoots.Count > 0)
                lines.Add("- Missing roots: " + dependencies.MissingRoots.Count + " (`" +
                          string.Join("`, `", dependencies.MissingRoots.Take(5)) + "`)");
            lines.Add("- Packages: " + dependencies.Packages);
            lines.Add("- Assets: " + dependencies.Assets);
            lines.Add("- Dependency edges: " + dependencies.Edges);
            lines.Add("- Missing project packages: " + dependencies.MissingProjectPackages);
            lines.Add("- Missing engine packages: " + dependencies.MissingEnginePackages);
            lines.Add("- Back edges (cycles/revisits): " + dependencies.BackEdges);
            if (dependencies.Truncated) lines.Add("- Scan truncated at the export limit; counts are a lower bound.");
            if (dependencies.Classes.Count > 0)
            {
                lines.Add("");
                lines.Add("| Asset class | Count |");
                lines.Add("| --- | ---: |");
                foreach (var item in dependencies.Classes.Take(15))
                    lines.Add("| " + item.Class + " | " + item.Count + " |");
            }
        }
        else
        {
            lines.Add("Not recorded (the source root was not found in the package index).");
        }
        lines.Add("");
        lines.Add("## Files");
        lines.Add("");
        foreach (var (kind, files) in Files.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
            lines.Add("- `" + kind + "`: " + files.Count);
        lines.Add("");
        lines.Add("## Missing dependencies");
        lines.Add("");
        if (Missing.Count == 0) lines.Add("None recorded.");
        else
            foreach (var item in Missing.Take(50)) lines.Add("- " + item);
        if (Missing.Count > 50) lines.Add("- ... " + (Missing.Count - 50) + " more");
        lines.Add("");
        lines.Add("## Unsupported / metadata-only");
        lines.Add("");
        if (Unsupported.Count == 0) lines.Add("None recorded.");
        else
            foreach (var item in Unsupported.Take(50)) lines.Add("- " + item);
        if (Unsupported.Count > 50) lines.Add("- ... " + (Unsupported.Count - 50) + " more");
        lines.Add("");
        lines.Add("## Known approximations");
        lines.Add("");
        var notes = Approximations();
        if (notes.Count == 0) lines.Add("None declared by the exporter.");
        else foreach (var note in notes) lines.Add("- " + note);
        lines.Add("");
        lines.Add("This report describes what the export contains. It does not claim 1:1 parity with the original game");
        lines.Add("where the notes above identify an approximation or an unrecoverable source structure.");
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    private List<string> Approximations()
    {
        var notes = new List<string>();
        if (Destination.Equals("unreal", StringComparison.OrdinalIgnoreCase) && Effects.Count > 0)
            notes.Add("VFX: source spawn/module data is preserved as manifest metadata; no Niagara/Cascade reconstruction.");
        if (Map is { } map)
        {
            if (map.InstancedComponents > 0)
                notes.Add("Map ISM: source instances are preserved; import_map_native uses native ISM components when " +
                          "the ValorantPortingEditor plugin is built, otherwise it flattens them to StaticMeshActors " +
                          "because Python-created ISM components are not serialized by UE 5.8.");
            var collisionMeshes = Parts.Where(part => part.Collision.Count > 0)
                .Select(part => part.SourceMeshPath).Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var collisionElements = Parts.Sum(part => part.Collision.Count);
            var complexMeshes = Parts.Where(part => part.ComplexCollision)
                .Select(part => part.SourceMeshPath).Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var boxMeshes = Parts.Where(part => part.Collision.Count == 0 && !part.ComplexCollision)
                .Select(part => part.SourceMeshPath).Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).Count();
            if (collisionMeshes > 0 || complexMeshes > 0)
                notes.Add("Map collision: source simple-collision AggGeom is preserved for " + collisionMeshes +
                          " meshes (" + collisionElements + " elements) and exported as GLB hulls. " +
                          "import_map_native.py applies them through the optional ValorantPortingEditor C++ " +
                          "plugin. " + complexMeshes + " meshes without AggGeom have cooked collision and use the " +
                          "render mesh as complex-as-simple collision; the cooked PhysX trimesh itself is not " +
                          "decoded. The remaining " + boxMeshes + " meshes use box simple collision. Without the " +
                          "plugin the native level falls back to boxes.");
            else
                notes.Add("Map collision: box simple collision per unique mesh; no source simple-collision AggGeom " +
                          "or cooked collision data was available, so this is an approximation.");
            if (Unsupported.Any(item => item.StartsWith("mesh:", StringComparison.OrdinalIgnoreCase)))
                notes.Add("Map LODs: source LODs that the glTF writer did not emit are listed in Unsupported rather than fabricated.");
            if (map.OverrideMaterials.Count > 0)
                notes.Add("Map materials: override variants are rebuilt on portable PBR masters; the original Valorant material functions/static-switch branches are not recovered.");
        }
        if (Parts.SelectMany(part => part.Materials).Any(material => material.Switches.Count > 0))
            notes.Add("Materials: static-switch values are preserved, but the portable master graph does not branch on them.");
        if (AnimationClips.Any(clip => clip.Additive))
            notes.Add("Animations: self-base additive composition is experimental pending an authorized visual reference.");
        if (AnimationSources.Any(source => source.Sections.Count > 0))
            notes.Add("Animations: source montage section names/next links/times and slot names are applied through " +
                      "the optional ValorantPortingEditor plugin; per-segment slot layout remains metadata-only " +
                      "because the native montage uses the composed clip.");
        if (Parts.Any(part => part.LodCount > 1))
            notes.Add("Meshes: higher LODs are imported as a native LOD chain; source LODs omitted by the glTF writer are reported.");
        if (Dependencies is { Truncated: true })
            notes.Add("Dependencies: the source closure scan was truncated at the export limit; package/asset counts are a lower bound.");
        if (Dependencies is { MissingProjectPackages: > 0 } missing)
            notes.Add("Dependencies: " + missing.MissingProjectPackages + " project package(s) referenced by the source were not found in the pak.");
        if (Dependencies is { MissingRoots.Count: > 0 } missingRoots)
            notes.Add("Dependencies: " + missingRoots.MissingRoots.Count + " source root(s) were not found in the pak.");
        return notes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string SafeName(string? name)
    {
        var value = string.IsNullOrWhiteSpace(name) ? "export" : name;
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
        return value;
    }
}
