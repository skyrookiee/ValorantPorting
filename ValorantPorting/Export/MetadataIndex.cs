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

// One header-level discovery pass over the pak. It reads package headers only (never payloads) and exposes:
//   - package count / top-level asset count
//   - export-class counts (blueprint classes included, as source data)
//   - every animation asset, including animations outside /anim
//   - a stable cache stamp for game/parser updates
//
// Dependency closure remains in AssetIndex (it stores imports/soft paths/depends edges for a selected root); this
// index is the catalog source used by the tabs and animation discovery. Both are header-only and can share the same
// package-key list without decoding payloads.
public static class MetadataIndex
{
    public const string Schema = "valorantporting.metadata-index/3";

    public sealed class Entry
    {
        public string Package = "";
        public string Name = "";
        public string Class = "";
        public string ObjectPath => Package + "." + Name;
    }

    public sealed class Index
    {
        public string SchemaName = Schema;
        public string Stamp = "";
        public int Packages;
        public long Assets;
        public long ProviderBytes;
        public int Classes;
        public Dictionary<string, int> ClassCounts = new(StringComparer.OrdinalIgnoreCase);
        public List<Entry> Animations = new();
    }

    public sealed class BuildResult
    {
        public Index Index = new();
        public bool FromCache;
        public int Scanned;
        public int Failed;
        public List<string> Failures = new();
        public string CachePath = "";
        public long ElapsedMilliseconds;
    }

    private static readonly HashSet<string> AnimationClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "AnimSequence", "AnimMontage", "AnimComposite", "BlendSpace", "BlendSpace1D",
        "AimOffsetBlendSpace", "AimOffsetBlendSpace1D", "PoseAsset",
    };

    public static bool IsAnimationClass(string className) => AnimationClasses.Contains(className);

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
        var started = Environment.TickCount64;
        var stamp = BuildStamp(provider, gameUpdate);
        var cached = TryLoad(cachePath);
        if (cached is { } existing && existing.Stamp == stamp)
        {
            return new BuildResult
            {
                Index = existing,
                FromCache = true,
                CachePath = cachePath,
                ElapsedMilliseconds = Environment.TickCount64 - started,
            };
        }

        var keys = provider.Files.Keys
            .Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) ||
                          key.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
            .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var classCounts = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var animations = new ConcurrentDictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        var failures = new ConcurrentBag<string>();
        var scanned = 0;
        long assets = 0;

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
                    className = string.IsNullOrEmpty(className) ? "Unknown" : className;
                    classCounts.AddOrUpdate(className, 1, (_, count) => count + 1);
                    Interlocked.Increment(ref assets);
                    if (!AnimationClasses.Contains(className)) return;
                    var objectPath = packagePath + "." + name;
                    animations.TryAdd(objectPath, new Entry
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
                            var className = ioPackage.ResolveObjectIndex(export.ClassIndex)?.Name.Text ?? "Unknown";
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
            if (progress != null && (done % 10000 == 0 || done == keys.Count)) progress(done, keys.Count);
        });

        var index = new Index
        {
            Stamp = stamp,
            Packages = keys.Count,
            Assets = assets,
            ProviderBytes = provider.Files.Values.Sum(file => file?.Size ?? 0),
            Classes = classCounts.Count,
            ClassCounts = classCounts.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase),
            Animations = animations.Values
                .OrderBy(entry => entry.Package, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
        };
        WriteAtomic(cachePath, index);

        return new BuildResult
        {
            Index = index,
            FromCache = false,
            Scanned = scanned,
            Failed = failures.Count,
            Failures = failures.Take(40).ToList(),
            CachePath = cachePath,
            ElapsedMilliseconds = Environment.TickCount64 - started,
        };
    }

    private static void WriteAtomic(string path, Index index)
    {
        try
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(index, Formatting.None));
            File.Move(temp, path, true);
        }
        catch (Exception)
        {
            // The caller still gets the in-memory index; the next run rebuilds.
        }
    }

    private static string BuildStamp(IFileProvider provider, DateTime? gameUpdate)
    {
        var game = gameUpdate?.ToUniversalTime().Ticks ?? 0;
        var version = typeof(MetadataIndex).Assembly.GetName().Version;
        var bytes = provider.Files.Values.Sum(file => file?.Size ?? 0);
        return Schema + "|" + version + "|" + game + "|" + provider.Files.Count + "|" + bytes;
    }
}
