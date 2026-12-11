using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets;
using Newtonsoft.Json;

namespace ValorantPorting.Export;

// Package-header index of every animation asset, including animations stored outside the conventional /anim folders
// (live-narrative clips, finisher VFX montages, skin-specific gun montages, buddy totem clips, environmental props).
// The scan reads export headers only, never animation payloads. The result is cached by game update, so the app can
// use the complete catalog on later starts without a full pak scan.
public static class AnimationIndex
{
    public const string Schema = "valorantporting.animation-index/1";

    public sealed class Entry
    {
        public string Package = "";
        public string Name = "";
        public string Class = "";
    }

    public sealed class Index
    {
        public string SchemaName = Schema;
        public string Stamp = "";
        public List<Entry> Entries = new();
    }

    public sealed class BuildResult
    {
        public Index Index = new();
        public int Packages;
        public int Scanned;
        public int Failed;
        public bool FromCache;
        public List<string> Failures = new();
    }

    private static readonly HashSet<string> AnimationClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "AnimSequence", "AnimMontage", "AnimComposite", "BlendSpace", "BlendSpace1D",
        "AimOffsetBlendSpace", "AimOffsetBlendSpace1D", "PoseAsset",
    };

    public static Index? TryLoad(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var index = JsonConvert.DeserializeObject<Index>(File.ReadAllText(path));
            return index is { SchemaName: Schema } ? index : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static Index? TryLoadCurrent(string path, IFileProvider provider, DateTime? gameUpdate)
    {
        var index = TryLoad(path);
        return index != null && index.Stamp == BuildStamp(provider, gameUpdate) ? index : null;
    }

    public static BuildResult LoadOrBuild(IFileProvider provider, string cachePath, DateTime? gameUpdate,
        Action<int, int>? progress = null)
    {
        var stamp = BuildStamp(provider, gameUpdate);
        var cached = TryLoad(cachePath);
        if (cached is { } existing && existing.Stamp == stamp)
            return new BuildResult { Index = existing, FromCache = true };

        var keys = provider.Files.Keys
            .Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
            .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var entries = new ConcurrentDictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        var failures = new ConcurrentBag<string>();
        var scanned = 0;
        Parallel.ForEach(keys, new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2),
        }, key =>
        {
            try
            {
                if (!provider.TryLoadPackage(key, out var loaded) || loaded == null)
                {
                    failures.Add(key);
                    return;
                }
                var packagePath = AssetIndex.NormalizePackagePath(key);
                void Add(string className, string name)
                {
                    if (!AnimationClasses.Contains(className)) return;
                    var objectPath = packagePath + "." + name;
                    entries.TryAdd(objectPath, new Entry
                    {
                        Package = packagePath,
                        Name = name,
                        Class = className,
                    });
                }

                switch (loaded)
                {
                    case Package package:
                        foreach (var export in package.ExportMap)
                        {
                            if (!export.IsAsset) continue;
                            Add(export.ClassName, export.ObjectName.Text);
                        }
                        break;
                    case IoPackage ioPackage:
                        foreach (var export in ioPackage.ExportMap)
                        {
                            if (!export.OuterIndex.IsNull) continue;
                            var className = ioPackage.ResolveObjectIndex(export.ClassIndex)?.Name.Text ?? "";
                            Add(className, ioPackage.CreateFNameFromMappedName(export.ObjectName).Text);
                        }
                        break;
                    default:
                        failures.Add(key);
                        break;
                }
            }
            catch (Exception)
            {
                failures.Add(key);
            }

            var done = Interlocked.Increment(ref scanned);
            if (progress != null && (done % 5000 == 0 || done == keys.Count)) progress(done, keys.Count);
        });

        var index = new Index
        {
            Stamp = stamp,
            Entries = entries.Values
                .OrderBy(entry => entry.Package, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
        };
        try
        {
            var folder = Path.GetDirectoryName(cachePath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            var temp = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(index, Formatting.None));
            File.Move(temp, cachePath, true);
        }
        catch (Exception)
        {
            // The caller still gets the in-memory index; the next run rescans.
        }

        return new BuildResult
        {
            Index = index,
            Packages = keys.Count,
            Scanned = scanned,
            Failed = failures.Count,
            FromCache = false,
            Failures = failures.Take(40).ToList(),
        };
    }

    private static string BuildStamp(IFileProvider provider, DateTime? gameUpdate)
    {
        var game = gameUpdate?.ToUniversalTime().Ticks ?? 0;
        var version = typeof(AnimationIndex).Assembly.GetName().Version;
        return Schema + "|" + version + "|" + game + "|" + provider.Files.Count;
    }
}
