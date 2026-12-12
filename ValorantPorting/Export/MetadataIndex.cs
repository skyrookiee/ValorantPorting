using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets;
using Newtonsoft.Json;

namespace ValorantPorting.Export;

// One header-only, versioned discovery pass over the pak, with views:
//   - packages: count, bytes, per-package size/header fingerprint
//   - classes: export-class counts and one example object per class
//   - animations: every animation asset, including assets outside /anim
//   - dependencies: import/soft/depends reference counts (the package-level closure is materialized on demand by
//     AssetIndex.PlanMany through the same AssetIndex.ScanPak/ScanIo header reader, so headers are decoded in one place)
//
// The scan never decodes payloads and never retains edges. That keeps the catalog cache small enough for a warm start;
// the edge view stays a bounded, on-demand view rather than a 378 MB full-graph dump.
public static class MetadataIndex
{
    public const string Schema = "valorantporting.metadata-index/6";

    public sealed class Entry
    {
        public string Package = "";
        public string Name = "";
        public string Class = "";
        public string ObjectPath => Package + "." + Name;
    }

    public sealed class PackageFingerprint
    {
        public string Path = "";
        public long Size;
        public long HeaderHash;
    }

    public sealed class Index
    {
        public string SchemaName = Schema;
        public string Stamp = "";
        public DateTime BuiltAtUtc;
        public long GameUpdateTicks;
        public int Packages;
        public long Assets;
        public long ProviderBytes;
        public int Classes;
        public Dictionary<string, int> ClassCounts = new(StringComparer.OrdinalIgnoreCase);
        public List<Entry> Animations = new();
        // Particle/effect assets (metadata-only VFX browser).
        public List<Entry> Particles = new();
        // Dependency view summary. Package-level closures are computed on demand by AssetIndex.PlanMany.
        public long ImportRefs;
        public long SoftPathRefs;
        public long DependsRefs;
        public int PackagesWithImports;
        // Last build's structured failures. Kept in the cache so a warm start still shows the failure count/reason.
        public int Failed;
        public bool Stopped;
        public List<AssetError> Errors = new();
    }

    public sealed class ScanResult
    {
        public int Packages;
        public int Scanned;
        public int Failed;
        public long Assets;
        public long ProviderBytes;
        public Dictionary<string, int> ClassCounts = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> ClassExamples = new(StringComparer.OrdinalIgnoreCase);
        public List<Entry> Animations = new();
        public List<Entry> Particles = new();
        public List<PackageFingerprint> Fingerprints = new();
        public long ImportRefs;
        public long SoftPathRefs;
        public long DependsRefs;
        public int PackagesWithImports;
        public bool Stopped;
        public List<string> Failures = new();
        public List<AssetError> Errors = new();
    }

    public sealed class BuildResult
    {
        public Index Index = new();
        public bool FromCache;
        public int Scanned;
        public int Failed;
        public bool Stopped;
        public int Added;
        public int Changed;
        public int Deleted;
        public int FingerprintCount;
        public long ElapsedMilliseconds;
        public List<string> Failures = new();
        public List<AssetError> Errors = new();
        public string CachePath = "";
        public string FingerprintPath = "";
    }

    private static readonly HashSet<string> AnimationClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "AnimSequence", "AnimMontage", "AnimComposite", "BlendSpace", "BlendSpace1D",
        "AimOffsetBlendSpace", "AimOffsetBlendSpace1D", "PoseAsset",
    };

    private static readonly HashSet<string> ParticleClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "ParticleSystem", "NiagaraSystem", "NiagaraEmitter",
    };

    public static bool IsAnimationClass(string className) => AnimationClasses.Contains(className);

    public static Index? TryLoad(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return TryParse(File.ReadAllText(path), path);
        }
        catch (Exception)
        {
            Quarantine(path);
            return null;
        }
    }

    public static Index? TryParse(string json, string path)
    {
        try
        {
            var index = JsonConvert.DeserializeObject<Index>(json);
            if (index is { SchemaName: Schema }) return index;
            Quarantine(path);
            return null;
        }
        catch (Exception)
        {
            Quarantine(path);
            return null;
        }
    }

    private static void Quarantine(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            File.Move(path, path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), true);
        }
        catch (Exception)
        {
            // Leaving the file in place is safer than deleting user data.
        }
    }

    public static Index? TryLoadCurrent(string path, IFileProvider provider, DateTime? gameUpdate)
    {
        var index = TryLoad(path);
        return index != null && index.Stamp == BuildStamp(provider, gameUpdate) ? index : null;
    }

    public static BuildResult LoadOrBuild(IFileProvider provider, string cachePath, DateTime? gameUpdate,
        Action<int, int>? progress = null, AssetLoadMode mode = AssetLoadMode.BestEffort)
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
                Failed = existing.Failed,
                Stopped = existing.Stopped,
                Errors = existing.Errors ?? new List<AssetError>(),
                CachePath = cachePath,
                FingerprintPath = FingerprintPathFor(cachePath),
                ElapsedMilliseconds = Environment.TickCount64 - started,
            };
        }

        var keys = PackageKeys(provider, null);
        var fingerprintPath = FingerprintPathFor(cachePath);
        var previous = TryLoadFingerprints(fingerprintPath);
        var scan = Scan(provider, keys, true, progress, mode);
        var (added, changed, deleted) = CompareFingerprints(previous,
            QuickFingerprints(provider, keys), false);
        var index = new Index
        {
            Stamp = stamp,
            BuiltAtUtc = DateTime.UtcNow,
            GameUpdateTicks = gameUpdate?.ToUniversalTime().Ticks ?? 0,
            Packages = keys.Count,
            Assets = scan.Assets,
            ProviderBytes = scan.ProviderBytes,
            Classes = scan.ClassCounts.Count,
            ClassCounts = scan.ClassCounts,
            Animations = scan.Animations,
            Particles = scan.Particles,
            ImportRefs = scan.ImportRefs,
            SoftPathRefs = scan.SoftPathRefs,
            DependsRefs = scan.DependsRefs,
            PackagesWithImports = scan.PackagesWithImports,
            Failed = scan.Failed,
            Stopped = scan.Stopped,
            Errors = scan.Errors,
        };
        WriteAtomic(cachePath, index);
        WriteFingerprints(fingerprintPath, scan.Fingerprints);

        return new BuildResult
        {
            Index = index,
            FromCache = false,
            Scanned = scan.Scanned,
            Failed = scan.Failed,
            Stopped = scan.Stopped,
            Added = added,
            Changed = changed,
            Deleted = deleted,
            FingerprintCount = scan.Fingerprints.Count,
            Failures = scan.Failures,
            Errors = scan.Errors,
            CachePath = cachePath,
            FingerprintPath = fingerprintPath,
            ElapsedMilliseconds = Environment.TickCount64 - started,
        };
    }

    public static string FingerprintPathFor(string cachePath) => cachePath + ".packages.gz";

    public static void WriteFingerprints(string path, List<PackageFingerprint> fingerprints)
    {
        try
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var file = File.Create(temp))
            using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
            using (var writer = new StreamWriter(gzip))
                writer.Write(JsonConvert.SerializeObject(fingerprints, Formatting.None));
            File.Move(temp, path, true);
        }
        catch (Exception)
        {
            // Fingerprints only power change reports; a failed write must not break the catalog.
        }
    }

    public static List<PackageFingerprint>? TryLoadFingerprints(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            return JsonConvert.DeserializeObject<List<PackageFingerprint>>(reader.ReadToEnd());
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static IReadOnlyList<string> PackageKeys(IFileProvider provider, string? filter)
    {
        return provider.Files.Keys
            .Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) ||
                          key.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
            .Where(key => string.IsNullOrEmpty(filter) || key.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // The single implementation of the header pass. classscan calls it for a filtered key set; the catalog build calls
    // it for all packages. Both aggregate the same AssetIndex header records, so there is no second scanner to drift.
    public static ScanResult Scan(IFileProvider provider, IReadOnlyList<string> keys, bool fingerprints,
        Action<int, int>? progress = null, AssetLoadMode mode = AssetLoadMode.BestEffort)
    {
        var classCounts = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var classExamples = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var animations = new ConcurrentDictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        var particles = new ConcurrentDictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        var fingerprintList = fingerprints
            ? new ConcurrentDictionary<string, PackageFingerprint>(StringComparer.OrdinalIgnoreCase)
            : null;
        var failures = new ConcurrentBag<string>();
        var errors = new ConcurrentBag<AssetError>();
        var stopped = 0;
        var scanned = 0;
        long assets = 0;
        long importRefs = 0;
        long softPathRefs = 0;
        long dependsRefs = 0;
        var packagesWithImports = 0;

        Parallel.ForEach(keys, new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2),
        }, (key, state) =>
        {
            var done = Interlocked.Increment(ref scanned);
            try
            {
                if (!provider.TryLoadPackage(key, out var loaded) || loaded == null)
                {
                    failures.Add(key);
                    errors.Add(new AssetError
                    {
                        Package = AssetIndex.NormalizePackagePath(key),
                        Stage = AssetErrorStage.PackageHeader,
                        Kind = AssetErrorKind.MissingDependency,
                        Message = "provider could not load package",
                    });
                    if (mode == AssetLoadMode.Strict)
                    {
                        Interlocked.Exchange(ref stopped, 1);
                        state.Stop();
                    }
                    return;
                }
                var packagePath = AssetIndex.NormalizePackagePath(key);
                var size = provider.Files[key]?.Size ?? 0;
                var defects = AssetDiagnostics.CheckPackage(loaded, packagePath, size)
                    .Where(item => item.Kind != AssetErrorKind.Unknown)
                    .ToList();
                if (defects.Count > 0)
                {
                    foreach (var defect in defects) errors.Add(defect);
                    if (mode == AssetLoadMode.Strict)
                    {
                        Interlocked.Exchange(ref stopped, 1);
                        state.Stop();
                        return;
                    }
                }
                var record = loaded switch
                {
                    Package package => AssetIndex.ScanPak(package, packagePath, size, false),
                    IoPackage ioPackage => AssetIndex.ScanIo(ioPackage, packagePath, size, false),
                    _ => null,
                };
                if (record == null)
                {
                    failures.Add(key);
                    errors.Add(new AssetError
                    {
                        Package = packagePath,
                        Stage = AssetErrorStage.PackageHeader,
                        Kind = AssetErrorKind.UnsupportedClass,
                        Message = "provider returned an unsupported package type",
                    });
                    if (mode == AssetLoadMode.Strict)
                    {
                        Interlocked.Exchange(ref stopped, 1);
                        state.Stop();
                    }
                    return;
                }

                Interlocked.Add(ref assets, record.Assets);
                Interlocked.Add(ref importRefs, record.Imports);
                Interlocked.Add(ref softPathRefs, record.SoftPaths);
                Interlocked.Add(ref dependsRefs, record.Depends);
                if (record.Imports > 0) Interlocked.Increment(ref packagesWithImports);

                foreach (var (className, count) in record.Classes)
                    classCounts.AddOrUpdate(className, count, (_, existing) => existing + count);
                foreach (var asset in record.AssetList)
                {
                    classExamples.TryAdd(asset.ClassName, packagePath + "." + asset.Name);
                    var objectPath = packagePath + "." + asset.Name;
                    if (AnimationClasses.Contains(asset.ClassName))
                    {
                        animations.TryAdd(objectPath, new Entry
                        {
                            Package = packagePath,
                            Name = asset.Name,
                            Class = asset.ClassName,
                        });
                    }
                    if (ParticleClasses.Contains(asset.ClassName))
                    {
                        particles.TryAdd(objectPath, new Entry
                        {
                            Package = packagePath,
                            Name = asset.Name,
                            Class = asset.ClassName,
                        });
                    }
                }
                fingerprintList?.TryAdd(packagePath, new PackageFingerprint
                {
                    Path = packagePath,
                    Size = size,
                    HeaderHash = HeaderHash(record),
                });
            }
            catch (Exception ex)
            {
                failures.Add(key);
                errors.Add(AssetDiagnostics.Classify(AssetIndex.NormalizePackagePath(key), null, null,
                    AssetErrorStage.PackageHeader, ex));
                if (mode == AssetLoadMode.Strict)
                {
                    Interlocked.Exchange(ref stopped, 1);
                    state.Stop();
                }
            }

            if (progress != null && (done % 10000 == 0 || done == keys.Count)) progress(done, keys.Count);
        });

        return new ScanResult
        {
            Packages = keys.Count,
            Scanned = scanned,
            Failed = failures.Count,
            Assets = assets,
            ProviderBytes = provider.Files.Values.Sum(file => file?.Size ?? 0),
            ClassCounts = classCounts.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase),
            ClassExamples = classExamples.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase),
            Animations = animations.Values
                .OrderBy(entry => entry.Package, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            Particles = particles.Values
                .OrderBy(entry => entry.Package, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            Fingerprints = fingerprintList?.Values
                .OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<PackageFingerprint>(),
            ImportRefs = importRefs,
            SoftPathRefs = softPathRefs,
            DependsRefs = dependsRefs,
            PackagesWithImports = packagesWithImports,
            Stopped = stopped != 0,
            Failures = failures.Take(40).ToList(),
            Errors = errors.Take(200).ToList(),
        };
    }

    // Fingerprints without loading packages: a changed size is detectable on a warm start; a same-size change is caught
    // when the header is rescanned (HeaderHash) or when the archive timestamp changes (stamp).
    public static List<PackageFingerprint> QuickFingerprints(IFileProvider provider, IEnumerable<string> keys)
    {
        var list = new List<PackageFingerprint>();
        foreach (var key in keys)
        {
            var packagePath = AssetIndex.NormalizePackagePath(key);
            if (packagePath.Length == 0) continue;
            list.Add(new PackageFingerprint
            {
                Path = packagePath,
                Size = provider.Files[key]?.Size ?? 0,
            });
        }
        return list;
    }

    // Compares cached and current fingerprints by path. HeaderHash lets tests (and future incremental rescans) prove
    // that a same-size package whose header changed is treated as changed; production warm starts only have sizes.
    public static (int Added, int Changed, int Deleted) CompareFingerprints(
        IEnumerable<PackageFingerprint>? cached, IEnumerable<PackageFingerprint>? current, bool compareHeaderHash = true)
    {
        var oldByPath = (cached ?? Enumerable.Empty<PackageFingerprint>())
            .Where(item => !string.IsNullOrEmpty(item.Path))
            .GroupBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var newByPath = (current ?? Enumerable.Empty<PackageFingerprint>())
            .Where(item => !string.IsNullOrEmpty(item.Path))
            .GroupBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var added = newByPath.Keys.Count(path => !oldByPath.ContainsKey(path));
        var deleted = oldByPath.Keys.Count(path => !newByPath.ContainsKey(path));
        var changed = 0;
        foreach (var (path, fresh) in newByPath)
        {
            if (!oldByPath.TryGetValue(path, out var old)) continue;
            if (old.Size != fresh.Size) changed++;
            else if (compareHeaderHash && fresh.HeaderHash != 0 && old.HeaderHash != fresh.HeaderHash) changed++;
        }
        return (added, changed, deleted);
    }

    private static long HeaderHash(AssetIndex.PackageRecord record)
    {
        // FNV-1a over the header facts the catalog exposes. Payload-only changes do not affect catalog answers.
        var hash = 14695981039346656037UL;
        void Mix(string value)
        {
            foreach (var c in value)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            hash ^= 0xff;
            hash *= 1099511628211UL;
        }
        Mix(record.Path);
        Mix(record.Exports.ToString());
        Mix(record.Imports.ToString());
        Mix(record.Assets.ToString());
        Mix(record.SoftPaths.ToString());
        Mix(record.Depends.ToString());
        foreach (var asset in record.AssetList)
        {
            Mix(asset.ClassName);
            Mix(asset.Name);
        }
        return unchecked((long) hash);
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

    // The stamp is O(package count) over path+size and includes the newest archive timestamp, so a patch that changes
    // package contents invalidates the cache even when the total package count and byte total happen to match.
    private static string BuildStamp(IFileProvider provider, DateTime? gameUpdate)
    {
        var game = gameUpdate?.ToUniversalTime().Ticks ?? 0;
        var version = typeof(MetadataIndex).Assembly.GetName().Version;
        ulong hash = 14695981039346656037UL;
        long bytes = 0;
        var count = 0;
        foreach (var (key, file) in provider.Files
                     .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                !key.EndsWith(".umap", StringComparison.OrdinalIgnoreCase)) continue;
            count++;
            var size = file?.Size ?? 0;
            bytes += size;
            foreach (var c in key)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            hash ^= (ulong) size;
            hash *= 1099511628211UL;
        }
        return Schema + "|" + version + "|" + game + "|" + count + "|" + bytes + "|" + hash;
    }

    public static string StampFor(IFileProvider provider, DateTime? gameUpdate) => BuildStamp(provider, gameUpdate);

    public static string AgeText(DateTime builtAtUtc)
    {
        if (builtAtUtc == default) return "";
        var age = DateTime.UtcNow - builtAtUtc;
        if (age < TimeSpan.Zero) age = TimeSpan.Zero;
        if (age.TotalMinutes < 1) return "just now";
        if (age.TotalHours < 1) return $"{(int) age.TotalMinutes}m old";
        if (age.TotalDays < 1) return $"{(int) age.TotalHours}h old";
        return $"{(int) age.TotalDays}d old";
    }
}
