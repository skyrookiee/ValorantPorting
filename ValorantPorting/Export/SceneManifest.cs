using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ValorantPorting.Export;

// Builds the destination-neutral part of a scene manifest. Both the Blender and Unreal scene paths use it, so the
// source models, materials, animation steps and recoverable animation metadata are recorded identically; each
// destination then adds the files it actually wrote (scene.json/PSA for Blender, glTF/FBX for Unreal).
public static class SceneManifest
{
    public static ExportManifest Build(string name, string destination, IReadOnlyList<ExportData> models,
        IReadOnlyList<object> steps, string? sourceAsset = null)
    {
        var first = models.Count > 0 ? models[0] : new ExportData { Name = name, Type = "Scene" };
        var manifest = ExportManifest.From(first, destination, sourceAsset ?? name);
        manifest.Name = name;
        manifest.AssetType = "Scene";
        foreach (var model in models.Skip(1)) manifest.Append(model);
        manifest.AnimationSteps.AddRange(AnimationSteps(steps));
        manifest.AnimationSources.AddRange(AnimationSources(steps)
            .DistinctBy(source => source.ObjectPath + "|" + source.Name));
        manifest.Sounds.AddRange(Sounds(steps));
        manifest.Effects.AddRange(Effects(steps));
        return manifest;
    }

    // The scene's animation steps, in application order, with their mode and additive flag.
    public static List<ExportManifest.ManifestAnimationStep> AnimationSteps(IReadOnlyList<object> steps)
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
            // the caller still has the destination files; step details are a bonus
        }
        return result;
    }

    // The source properties the app attached to each animation step (notifies, sections, curves, root motion).
    public static List<ExportManifest.ManifestAnimationSource> AnimationSources(IReadOnlyList<object> steps)
    {
        var result = new List<ExportManifest.ManifestAnimationSource>();
        try
        {
            foreach (var step in JArray.FromObject(steps))
            {
                var metadata = step["Data"]?["Metadata"];
                if (metadata is null || metadata.Type == JTokenType.Null) continue;
                if (metadata.ToObject<List<ExportManifest.ManifestAnimationSource>>() is { } sources)
                {
                    var stepName = step["Data"]?["Name"]?.ToString() ?? "";
                    var target = (step["SceneTarget"] ?? step["Settings"]?["SceneTarget"])?.ToString() ?? "";
                    foreach (var source in sources)
                    {
                        source.StepName = stepName;
                        source.Target = target;
                    }
                    result.AddRange(sources);
                }
            }
        }
        catch (JsonException)
        {
            // the step records remain; source metadata is a bonus
        }
        return result;
    }

    // The scene's WAV cues, in application order, with their timing and target.
    public static List<ExportManifest.ManifestSound> Sounds(IReadOnlyList<object> steps)
    {
        var result = new List<ExportManifest.ManifestSound>();
        try
        {
            foreach (var step in JArray.FromObject(steps))
            {
                var data = step["Data"];
                if (data?["Type"]?.ToString() != "Animation") continue;
                var target = (step["SceneTarget"] ?? step["Settings"]?["SceneTarget"])?.ToString() ?? "";
                foreach (var sound in data["Sounds"] as JArray ?? new JArray())
                {
                    result.Add(new ExportManifest.ManifestSound
                    {
                        Name = sound["Name"]?.ToString() ?? "",
                        Path = sound["Path"]?.ToString() ?? "",
                        Time = sound["Time"]?.ToObject<double>() ?? 0,
                        Loop = sound["Loop"]?.ToObject<bool>() ?? false,
                        Voice = sound["Voice"]?.ToObject<bool>() ?? false,
                        Target = target,
                        MaxAttenuationRadius = sound["MaxAttenuationRadius"]?.ToObject<double>() ?? 0,
                        Duration = sound["Duration"]?.ToObject<double>() ?? 0,
                        Infinite = sound["Infinite"]?.ToObject<bool>() ?? false,
                    });
                }
            }
        }
        catch (JsonException)
        {
            // the scene still has its files; sound cues are a bonus
        }
        return result;
    }

    // The particle/effect spawns attached to animation steps, with their full emitter module data.
    public static List<ExportManifest.ManifestEffect> Effects(IReadOnlyList<object> steps)
    {
        var result = new List<ExportManifest.ManifestEffect>();
        try
        {
            foreach (var step in JArray.FromObject(steps))
            {
                if (step["Data"]?["Effects"] is not JArray effects) continue;
                if (effects.ToObject<List<ExportManifest.ManifestEffect>>() is { } parsed)
                    result.AddRange(parsed);
            }
        }
        catch (JsonException)
        {
            // effects are a bonus; the animation files remain
        }
        return result;
    }

    // Every PSA the scene applies, for the Blender manifest's file list.
    public static List<string> PsaFiles(IEnumerable<ExportManifest.ManifestAnimationStep> steps)
    {
        return steps
            .SelectMany(step => new[] { step.SourcePsa, step.UpperPsa, step.GunPsa }.Concat(step.SequencePsas))
            .Where(path => !string.IsNullOrEmpty(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
