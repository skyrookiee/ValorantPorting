using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CUE4Parse.UE4.Assets.Exports.Texture;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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
    // Destination-neutral folder hints for the Unreal importer. GltfDestinations maps each .glb to the content
    // folder it belongs in (scenes use a stable Shared/<mesh> path so later scenes reuse the same skeleton).
    public Dictionary<string, string> GltfDestinations = new();
    public string AnimationDestination;
    // Native Unreal map reconstruction: placed actors/components, lights, instancing and source level names. The
    // USD scene stays the visual reference; this block is what import_map_native.py rebuilds as native actors.
    public ManifestMap Map;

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
        Files["manifest"] = new List<string> { path };
        File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
    }

    public static string SafeName(string? name)
    {
        var value = string.IsNullOrWhiteSpace(name) ? "export" : name;
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
        return value;
    }
}
