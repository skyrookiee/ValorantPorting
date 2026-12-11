using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ValorantPorting.AppUtils;
using ValorantPorting.Export.Blender;
using ValorantPorting.Services;
using JsonException = Newtonsoft.Json.JsonException;

namespace ValorantPorting.Export.Unreal;

// A scene export for Unreal: the agent/gun/ability meshes go through the glTF exporter as usual, while a headless
// Blender run rebuilds the same coordinated scene and writes one FBX per armature. The FBX files carry the composed
// actions (all layers/chains, paired gun clips) and are imported onto the skeletons the glTF import created.
public static class UnrealSceneExport
{
    public sealed record Piece(ExportData Data, BlenderExportSettings Settings);

    public sealed record Result(string Folder, string Manifest, List<string> Gltf, List<string> Textures,
        List<string> Fbx, List<string> Animations, List<string> Failures);

    private sealed class FbxReport
    {
        public int Fps = 24;
        [JsonProperty("rigs")] public List<FbxRig> Rigs = new();
        [JsonProperty("errors")] public List<string> Errors = new();
    }

    private sealed class FbxRig
    {
        [JsonProperty("role")] public string Role = "";
        [JsonProperty("armature")] public string Armature = "";
        [JsonProperty("action")] public string? Action;
        [JsonProperty("fbx")] public string? Fbx;
        [JsonProperty("frame_start")] public double FrameStart;
        [JsonProperty("frame_end")] public double FrameEnd;
        [JsonProperty("length_seconds")] public double LengthSeconds;
        [JsonProperty("loop")] public bool Loop;
        [JsonProperty("bones")] public int Bones;
        [JsonProperty("skipped")] public string? Skipped;
    }

    public static async Task<Result> Export(string name, IReadOnlyList<Piece> pieces, IReadOnlyList<object> steps)
    {
        var folder = Path.Combine(App.ExportsFolder.FullName, "Unreal", ExportManifest.SafeName(name));
        Directory.CreateDirectory(folder);

        var sceneJson = Path.Combine(folder, "scene.json");
        var message = new
        {
            AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/"),
            Data = new { Name = name, Type = "Scene", Steps = steps }
        };
        File.WriteAllText(sceneJson, JsonConvert.SerializeObject(message, Formatting.Indented), new UTF8Encoding(false));

        var gltf = new List<string>();
        var textures = new List<string>();
        var failures = new List<string>();
        foreach (var piece in pieces)
        {
            var exported = await UnrealGltfExport.Export(piece.Data);
            gltf.AddRange(exported.Meshes);
            textures.AddRange(exported.Textures);
            failures.AddRange(exported.Failures.Select(f => piece.Data.Name + ": " + f));
        }

        var fbx = new List<string>();
        var animations = new List<string>();
        var unsupported = new List<string>();
        FbxReport? report = null;
        var blender = FindBlender();
        var addon = FindAddon();
        if (blender is null || addon is null)
        {
            unsupported.Add(blender is null
                ? "animation: no Blender executable found (set VP_BLENDER to blender.exe)"
                : "animation: the ValorantPorting Blender add-on is not installed (use \"Update add-on in Blender\")");
        }
        else
        {
            var output = Path.Combine(folder, ExportManifest.SafeName(name));
            var reportPath = output + ".fbx.json";
            AppLog.Information("Rebuilding the scene in Blender for Unreal animation FBX...");
            var run = await RunBlender(blender, addon, sceneJson, output, reportPath, 60);
            report = ReadReport(reportPath);
            if (run.Error is { } error) failures.Add("blender: " + error);
            if (report is null)
            {
                unsupported.Add("animation: Blender did not write the FBX report (see " + output + ".blender.log)");
            }
            else
            {
                unsupported.AddRange(report.Errors.Select(e => "blender: " + e));
                foreach (var rig in report.Rigs)
                {
                    if (rig.Fbx is not null && File.Exists(rig.Fbx)) fbx.Add(rig.Fbx);
                    if (rig.Action is not null) animations.Add(rig.Action);
                    if (rig.Skipped is not null)
                        unsupported.Add($"animation:{rig.Role}:{rig.Armature}: {rig.Skipped}");
                }
            }
        }

        var first = pieces.FirstOrDefault(p => p.Settings.SceneRole == "agent") ?? pieces.First();
        var manifest = ExportManifest.From(first.Data, "unreal", name);
        manifest.Name = name;
        manifest.AssetType = "Scene";
        foreach (var piece in pieces.Where(p => !ReferenceEquals(p, first))) manifest.Append(piece.Data);
        manifest.Files["gltf"] = gltf;
        manifest.Files["textures"] = textures;
        manifest.Files["fbx"] = fbx;
        manifest.Files["scene"] = new List<string> { sceneJson };
        // Stable library destinations: every scene that uses the same mesh imports/replaces the same assets, so the
        // glTF skeleton is reused and only new animations are added. Mesh file names include the agent/skin.
        foreach (var file in gltf)
        {
            var mesh = Path.GetFileNameWithoutExtension(file);
            manifest.GltfDestinations[file] = "/Game/ValorantPorting/Shared/" + ExportManifest.SafeName(mesh);
        }
        manifest.AnimationDestination = "/Game/ValorantPorting/Shared/Animations";
        manifest.Animations.AddRange(animations);
        manifest.Missing.AddRange(failures.Select(f => "export:" + f));
        manifest.Unsupported.AddRange(unsupported);

        var sourceSteps = AnimationSteps(steps);
        manifest.AnimationSteps.AddRange(sourceSteps);
        manifest.AnimationSources.AddRange(AnimationSources(steps)
            .DistinctBy(source => source.ObjectPath + "|" + source.Name));
        var psas = sourceSteps
            .SelectMany(s => new[] { s.SourcePsa, s.UpperPsa, s.GunPsa }.Concat(s.SequencePsas))
            .Where(p => !string.IsNullOrEmpty(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (var rig in report?.Rigs.Where(r => r.Fbx is not null) ?? Enumerable.Empty<FbxRig>())
        {
            var hint = pieces.SelectMany(p => p.Data.Parts).Select(p => MeshHint(p.MeshName))
                .FirstOrDefault(mesh => rig.Armature.StartsWith(mesh, StringComparison.OrdinalIgnoreCase)) ??
                pieces.SelectMany(p => p.Data.Parts).Select(p => MeshHint(p.MeshName))
                    .FirstOrDefault(mesh => rig.Armature.Contains(mesh.Replace("_Skelmesh", ""), StringComparison.OrdinalIgnoreCase)) ?? "";
            var action = rig.Action ?? "";
            var psa = psas.FirstOrDefault(p => action.Contains(Path.GetFileNameWithoutExtension(p), StringComparison.OrdinalIgnoreCase));
            manifest.AnimationClips.Add(new ExportManifest.ManifestAnimationClip
            {
                Name = action,
                Armature = rig.Armature,
                SkeletonHint = hint,
                DestinationPath = "/Game/ValorantPorting/Shared/" + ExportManifest.SafeName(hint),
                SourcePsa = psa ?? "",
                Fbx = rig.Fbx,
                FrameStart = rig.FrameStart,
                FrameEnd = rig.FrameEnd,
                Fps = report?.Fps ?? 60,
                LengthSeconds = rig.LengthSeconds,
                Loop = rig.Loop,
                Additive = false,
                Mode = "Composed"
            });
        }

        manifest.Write(folder);
        return new Result(folder, manifest.Files["manifest"][0], gltf, textures, fbx, animations,
            failures.Concat(unsupported).ToList());
    }

    // The PSA/glTF mesh name without its LOD and object suffix, matching the skeleton the glTF importer creates.
    private static string MeshHint(string meshName)
    {
        var name = meshName;
        var dot = name.IndexOf('.');
        if (dot >= 0) name = name[..dot];
        var lod = System.Text.RegularExpressions.Regex.Match(name, @"_LOD\d+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return lod.Success ? name[..lod.Index] : name;
    }

    // The scene's animation steps, in application order, with their mode and additive flag. The FBX clips are the
    // composed result; this list keeps the source composition traceable in the manifest.
    private static List<ExportManifest.ManifestAnimationStep> AnimationSteps(IReadOnlyList<object> steps)
    {
        var result = new List<ExportManifest.ManifestAnimationStep>();
        try
        {
            foreach (var step in JArray.FromObject(steps))
            {
                var data = step["Data"];
                if (data?["Type"]?.ToString() != "Animation") continue;
                result.Add(new ExportManifest.ManifestAnimationStep
                {
                    Name = data["Name"]?.ToString() ?? "",
                    Target = (step["SceneTarget"] ?? step["Settings"]?["SceneTarget"])?.ToString() ?? "",
                    Mode = data["Mode"]?.ToString() ?? "Replace",
                    Additive = data["Additive"]?.Type == JTokenType.Object,
                    SourcePsa = data["AnimationPath"]?.ToString() ?? "",
                    UpperPsa = data["UpperAnimationPath"]?.ToString(),
                    GunPsa = data["GunAnimationPath"]?.ToString(),
                    SequencePsas = (data["SequencePaths"] as JArray)?.Select(clip => clip.ToString()).ToList() ?? new(),
                });
            }
        }
        catch (JsonException)
        {
            // the manifest still records the action names; source step details are a bonus
        }
        return result;
    }

    // The source properties the app attached to each animation step (notifies, sections, curves, root motion).
    private static List<ExportManifest.ManifestAnimationSource> AnimationSources(IReadOnlyList<object> steps)
    {
        var result = new List<ExportManifest.ManifestAnimationSource>();
        try
        {
            foreach (var step in JArray.FromObject(steps))
            {
                var metadata = step["Data"]?["Metadata"];
                if (metadata is null || metadata.Type == JTokenType.Null) continue;
                if (metadata.ToObject<List<ExportManifest.ManifestAnimationSource>>() is { } sources)
                    result.AddRange(sources);
            }
        }
        catch (JsonException)
        {
            // the step/clip records remain; source metadata is a bonus
        }
        return result;
    }

    private static FbxReport? ReadReport(string path)
    {
        try
        {
            return File.Exists(path) ? JsonConvert.DeserializeObject<FbxReport>(File.ReadAllText(path)) : null;
        }
        catch (Exception ex)
        {
            AppLog.Warning($"Could not read the Blender FBX report ({ex.Message}).");
            return null;
        }
    }

    private static async Task<(string? Error, string Log)> RunBlender(string blender, string addon, string scene,
        string output, string report, int fps)
    {
        var script = EnsureScript();
        var start = new ProcessStartInfo
        {
            FileName = blender,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in new[]
                 {
                     "-b", "--factory-startup", "--python", script, "--", "--addon", addon, "--scene", scene,
                     "--out", output, "--report", report, "--fps", fps.ToString()
                 })
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Blender.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(30));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(true); } catch { /* already gone */ }
            var log = await stdout + await stderr;
            File.WriteAllText(output + ".blender.log", log);
            return ("Blender timed out after 30 minutes", log);
        }

        var outputLog = await stdout + await stderr;
        File.WriteAllText(output + ".blender.log", outputLog);
        if (process.ExitCode != 0)
            return ($"Blender exited with code {process.ExitCode}; see {output}.blender.log", outputLog);
        return (null, outputLog);
    }

    private static string EnsureScript()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ValorantPorting");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, "unreal_export_scene_fbx.py");
        var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("unreal_export_scene_fbx.py");
        if (resource is not null)
        {
            using var file = File.Create(target);
            resource.CopyTo(file);
            return target;
        }

        // developer build without the embedded script: use the repository copy when it is above the binary
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var repo = Path.Combine(dir.FullName, "unreal", "export_scene_fbx.py");
            if (File.Exists(repo)) return repo;
        }
        throw new FileNotFoundException("The Unreal scene FBX script is missing from this build.", target);
    }

    private static string? FindAddon()
    {
        var installed = BlenderAddonInstaller.FindBlenders().LastOrDefault();
        if (installed is not null)
        {
            var path = Path.Combine(installed.AddonsFolder, "ValorantPortingBlender");
            if (Directory.Exists(path)) return path;
        }
        var local = Path.Combine(AppContext.BaseDirectory, "ValorantPortingBlender");
        if (Directory.Exists(local)) return local;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var repo = Path.Combine(dir.FullName, "ValorantPortingBlender");
            if (Directory.Exists(repo)) return repo;
        }
        return null;
    }

    public static string? FindBlender()
    {
        var configured = Environment.GetEnvironmentVariable("VP_BLENDER");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured)) return configured;

        var roots = new List<string>
        {
            @"C:\Program Files\Blender Foundation",
            @"C:\Program Files (x86)\Blender Foundation",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs",
                "Blender Foundation"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam", "steamapps",
                "common", "Blender"),
        };
        foreach (var root in roots.Where(Directory.Exists))
        {
            var candidates = Directory.GetDirectories(root)
                .Select(dir => Path.Combine(dir, "blender.exe"))
                .Where(File.Exists)
                .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase);
            if (candidates.FirstOrDefault() is { } found) return found;
        }

        return null;
    }
}
