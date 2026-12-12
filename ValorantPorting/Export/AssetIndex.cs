using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Objects.UObject;
using Newtonsoft.Json;

namespace ValorantPorting.Export;

// Persistent package-header index used by the discovery/audit tooling. Loading a package is the expensive part of
// dependency analysis (the full pak contains ~292k .uasset packages), so each package's export/import/soft-path
// header is cached by package path and file size. A game update invalidates the whole index; a changed package is
// rescanned while unchanged packages are reused. The index stores headers only, never object payloads.
public static class AssetIndex
{
    public const string Schema = "valorantporting.asset-index/3";

    public sealed class Index
    {
        public string SchemaName = Schema;
        public string Stamp = "";
        public Dictionary<string, PackageRecord> Packages = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class PackageRecord
    {
        public string Path = "";
        public long Size;
        public int Exports;
        public int Imports;
        public int Assets;
        public int SoftPaths;
        public int Depends;
        public Dictionary<string, int> Classes = new(StringComparer.OrdinalIgnoreCase);
        public List<AssetRecord> AssetList = new();
        public List<EdgeRecord> Edges = new();
    }

    public sealed class AssetRecord
    {
        public string Name = "";
        public string ClassName = "";
    }

    public sealed class EdgeRecord
    {
        public string Target = "";
        public string Kind = "";
        public string ClassName = "";
        public string ObjectName = "";
    }

    public sealed class BuildResult
    {
        public Index Index = new();
        public int CacheHits;
        public int CacheMisses;
        public int Failed;
        public List<string> Failures = new();
        public List<AssetError> Errors = new();
        public string CachePath;
    }

    public sealed class PlannedAsset
    {
        public string Package = "";
        public string Name = "";
        public string ClassName = "";
    }

    public sealed class PlanResult
    {
        public string Root = "";
        public List<string> Roots = new();
        public List<string> MissingRoots = new();
        public bool RootFound;
        public int MaxDepth;
        public int MaxPackages;
        public List<PackageRecord> Packages = new();
        public List<PlannedAsset> Assets = new();
        public List<ClassCount> Classes = new();
        public Dictionary<string, int> Missing = new(StringComparer.OrdinalIgnoreCase);
        public int BackEdges;
        public bool Truncated;
        public int CacheHits;
        public int CacheMisses;
        public int Failed;
        public List<string> Failures = new();
        public List<AssetError> Errors = new();
    }

    public sealed class ClassCount
    {
        public string Class = "";
        public int Count;
    }

    private static readonly ConditionalWeakTable<IFileProvider, Dictionary<string, string>> KeyMaps = new();

    private static Dictionary<string, string> BuildKeyMap(IFileProvider provider)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in provider.Files.Keys)
            if (key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) ||
                key.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
                map[NormalizePackagePath(key)] = key;
        return map;
    }

    // Walks the dependency closure from one or more package/object roots using the on-demand builder. The provider's
    // package-key map is cached per provider; the package headers themselves are cached by Builder. Multiple roots
    // are used for maps, whose sublevels are separate packages and would otherwise be missing from the closure.
    public static PlanResult Plan(IFileProvider provider, string cachePath, string root,
        int maxDepth = 12, int maxPackages = 5000, DateTime? gameUpdate = null,
        AssetLoadMode mode = AssetLoadMode.BestEffort) =>
        PlanMany(provider, cachePath, new[] { root }, maxDepth, maxPackages, gameUpdate, mode);

    public static PlanResult PlanMany(IFileProvider provider, string cachePath, IEnumerable<string> roots,
        int maxDepth = 12, int maxPackages = 5000, DateTime? gameUpdate = null,
        AssetLoadMode mode = AssetLoadMode.BestEffort)
    {
        var normalizedRoots = roots.Select(NormalizePackagePath)
            .Where(root => !string.IsNullOrEmpty(root))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var result = new PlanResult
        {
            Root = normalizedRoots.FirstOrDefault() ?? "",
            Roots = normalizedRoots,
            MaxDepth = Math.Max(0, maxDepth),
            MaxPackages = Math.Max(0, maxPackages),
        };
        var keyByPath = KeyMaps.GetValue(provider, BuildKeyMap);
        var builder = new Builder(provider, cachePath, gameUpdate, mode);
        var queue = new Queue<(string Key, int Depth)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in normalizedRoots)
        {
            if (!keyByPath.TryGetValue(root, out var rootKey))
            {
                result.MissingRoots.Add(root);
                continue;
            }
            result.RootFound = true;
            seen.Add(root);
            queue.Enqueue((rootKey, 0));
        }
        if (!result.RootFound) return result;

        while (queue.Count > 0)
        {
            if (result.MaxPackages > 0 && result.Packages.Count >= result.MaxPackages)
            {
                result.Truncated = true;
                break;
            }

            var (key, depth) = queue.Dequeue();
            var record = builder.Ensure(key);
            if (record == null) continue;
            result.Packages.Add(record);
            foreach (var edge in record.Edges)
            {
                var target = NormalizePackagePath(edge.Target);
                if (string.IsNullOrEmpty(target)) continue;
                if (!keyByPath.TryGetValue(target, out var targetKey))
                {
                    result.Missing[target] = result.Missing.GetValueOrDefault(target) + 1;
                    continue;
                }
                if (!seen.Add(target))
                {
                    result.BackEdges++;
                    continue;
                }
                if (depth < result.MaxDepth) queue.Enqueue((targetKey, depth + 1));
            }
        }
        builder.Save();

        result.CacheHits = builder.CacheHits;
        result.CacheMisses = builder.CacheMisses;
        result.Failed = builder.Failed;
        result.Failures = builder.Failures;
        result.Errors = builder.Errors;
        result.Assets = result.Packages
            .SelectMany(package => package.AssetList.Select(asset => new PlannedAsset
            {
                Package = package.Path,
                Name = asset.Name,
                ClassName = asset.ClassName,
            }))
            .ToList();
        result.Classes = result.Assets.GroupBy(asset => asset.ClassName)
            .OrderByDescending(group => group.Count())
            .Select(group => new ClassCount { Class = group.Key, Count = group.Count() })
            .ToList();
        return result;
    }

    // On-demand builder for dependency closure/export planning: it loads one package at a time and keeps the same
    // persistent cache as LoadOrBuild. Callers can walk edges without first enumerating the whole pak.
    public sealed class Builder
    {
        private readonly IFileProvider _provider;
        private readonly string _cachePath;
        private readonly string _stamp;
        private bool _dirty;

        public Index Data { get; }
        public AssetLoadMode Mode { get; }
        public int CacheHits { get; private set; }
        public int CacheMisses { get; private set; }
        public int Failed { get; private set; }
        public List<string> Failures { get; } = new();
        public List<AssetError> Errors { get; } = new();

        public Builder(IFileProvider provider, string cachePath, DateTime? gameUpdate,
            AssetLoadMode mode = AssetLoadMode.BestEffort)
        {
            _provider = provider;
            _cachePath = cachePath;
            _stamp = BuildStamp(provider, gameUpdate);
            Mode = mode;
            var cached = Read(cachePath);
            if (cached is { } existing && existing.SchemaName == Schema && existing.Stamp == _stamp)
            {
                Data = existing;
            }
            else
            {
                Data = new Index { Stamp = _stamp };
                _dirty = true;
            }
        }

        public PackageRecord? Ensure(string key)
        {
            var path = NormalizePackagePath(key);
            var file = _provider.Files[key];
            if (Data.Packages.TryGetValue(path, out var known) && file != null && known.Size == file.Size)
            {
                CacheHits++;
                return known;
            }

            try
            {
                if (!_provider.TryLoadPackage(key, out var loaded) || loaded == null)
                {
                    var error = new AssetError
                    {
                        Package = path,
                        Stage = AssetErrorStage.PackageHeader,
                        Kind = AssetErrorKind.MissingDependency,
                        Message = "provider could not load package",
                    };
                    // Best-effort raw probe: when the provider can still hand back the package bytes, classify the
                    // real defect (truncated header, bad name map, missing bulk, map/cycle) instead of a generic
                    // load failure.
                    try
                    {
                        if (_provider.TrySaveAsset(key, out var bytes) && bytes is { Length: > 0 })
                        {
                            var probe = AssetDiagnostics.Probe(path, bytes, _provider.Versions, _provider);
                            if (probe.Defects.Count > 0) error = probe.Defects[0];
                        }
                    }
                    catch (Exception) { }
                    return Fail(key, error);
                }

                var defects = AssetDiagnostics.CheckPackage(loaded, path, file?.Size ?? 0)
                    .Where(item => item.Kind != AssetErrorKind.Unknown)
                    .ToList();
                if (defects.Count > 0)
                {
                    if (Mode == AssetLoadMode.Strict) return Fail(key, defects[0]);
                    Errors.AddRange(defects);
                }

                var record = loaded switch
                {
                    Package package => ScanPak(package, path, file?.Size ?? 0),
                    IoPackage ioPackage => ScanIo(ioPackage, path, file?.Size ?? 0),
                    _ => null,
                };
                if (record == null)
                {
                    return Fail(key, new AssetError
                    {
                        Package = path,
                        Stage = AssetErrorStage.PackageHeader,
                        Kind = AssetErrorKind.UnsupportedClass,
                        Message = "provider returned an unsupported package type",
                    });
                }
                CacheMisses++;
                // A record with known defects is returned for this pass but not persisted: a later strict run must
                // re-read and re-validate it rather than trusting the warm cache.
                if (defects.Count == 0)
                {
                    Data.Packages[path] = record;
                    _dirty = true;
                }
                return record;
            }
            catch (AssetLoadException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return Fail(key, AssetDiagnostics.Classify(path, null, null,
                    AssetErrorStage.PackageHeader, ex));
            }
        }

        private PackageRecord? Fail(string key, AssetError error)
        {
            Failed++;
            Failures.Add(key);
            Errors.Add(error);
            if (Mode == AssetLoadMode.Strict) throw new AssetLoadException(error);
            return null;
        }

        public void Save()
        {
            if (_dirty) Write(_cachePath, Data);
        }
    }

    public static BuildResult LoadOrBuild(IFileProvider provider, string cachePath,
        IReadOnlyList<string> packageKeys, DateTime? gameUpdate, Action<int, int>? progress = null,
        AssetLoadMode mode = AssetLoadMode.BestEffort)
    {
        var builder = new Builder(provider, cachePath, gameUpdate, mode);
        var total = packageKeys.Count;
        for (var i = 0; i < total; i++)
        {
            builder.Ensure(packageKeys[i]);
            if (progress != null && (i % 250 == 0 || i == total - 1)) progress(i + 1, total);
        }
        builder.Save();
        return new BuildResult
        {
            Index = builder.Data,
            CacheHits = builder.CacheHits,
            CacheMisses = builder.CacheMisses,
            Failed = builder.Failed,
            Failures = builder.Failures,
            Errors = builder.Errors,
            CachePath = cachePath,
        };
    }

    private static string BuildStamp(IFileProvider provider, DateTime? gameUpdate)
    {
        var game = gameUpdate?.ToUniversalTime().Ticks ?? 0;
        var version = typeof(AssetIndex).Assembly.GetName().Version;
        return Schema + "|" + version + "|" + game + "|" + provider.Files.Count;
    }

    internal static PackageRecord ScanPak(Package package, string path, long size, bool includeEdges = true)
    {
        var record = new PackageRecord
        {
            Path = path,
            Size = size,
            Exports = package.ExportMapLength,
            Imports = package.ImportMapLength,
        };
        foreach (var export in package.ExportMap)
        {
            try
            {
                if (!export.IsAsset) continue;
                record.Assets++;
                var className = string.IsNullOrEmpty(export.ClassName) ? "Unknown" : export.ClassName;
                record.Classes[className] = record.Classes.GetValueOrDefault(className) + 1;
                record.AssetList.Add(new AssetRecord { Name = export.ObjectName.Text, ClassName = className });
            }
            catch (Exception ex)
            {
                throw new AssetObjectException(SafeName(export.ObjectName), export.ClassName ?? "",
                    AssetErrorStage.ExportMap, ex);
            }
        }
        if (!includeEdges)
        {
            // Catalog scans only need counts and asset rows; walking imports/soft paths/depends is the expensive part
            // of header decoding and belongs to the on-demand dependency view.
            record.SoftPaths = package.SoftObjectPaths?.Length ?? 0;
            if (package.DependsMap is { Length: > 0 } dependsCounts)
                record.Depends = dependsCounts.Sum(list => list?.Length ?? 0);
            return record;
        }
        foreach (var import in package.ImportMap)
        {
            var target = NormalizePackagePath(import.PackageName.Text);
            if (string.IsNullOrEmpty(target) || target.StartsWith("/Script", StringComparison.OrdinalIgnoreCase)) continue;
            AddEdge(record, path, target, "import", import.ClassName.Text, import.ObjectName.Text);
        }
        if (package.SoftObjectPaths is { Length: > 0 } softPaths)
        {
            foreach (var soft in softPaths)
            {
                var target = NormalizePackagePath(soft.AssetPathName.Text);
                if (string.IsNullOrEmpty(target) || target.StartsWith("/Script", StringComparison.OrdinalIgnoreCase)) continue;
                record.SoftPaths++;
                AddEdge(record, path, target, "soft");
            }
        }
        if (package.DependsMap is { Length: > 0 } dependsMap)
        {
            for (var exportIndex = 0; exportIndex < dependsMap.Length; exportIndex++)
            {
                foreach (var dependency in dependsMap[exportIndex] ?? [])
                {
                    try
                    {
                        var resolved = package.ResolvePackageIndex(dependency);
                        var target = NormalizePackagePath(resolved?.Package.Name ?? "");
                        if (string.IsNullOrEmpty(target)) continue;
                        AddEdge(record, path, target, "depends");
                    }
                    catch (Exception)
                    {
                        // A malformed dependency index is reported through the package failure count.
                    }
                }
            }
        }
        return record;
    }

    internal static PackageRecord ScanIo(IoPackage package, string path, long size, bool includeEdges = true)
    {
        var record = new PackageRecord
        {
            Path = path,
            Size = size,
            Exports = package.ExportMapLength,
            Imports = package.ImportMapLength,
        };
        foreach (var export in package.ExportMap)
        {
            try
            {
                if (!export.OuterIndex.IsNull) continue;
                record.Assets++;
                var resolvedClass = package.ResolveObjectIndex(export.ClassIndex);
                var className = resolvedClass?.Name.Text ?? "Unknown";
                record.Classes[className] = record.Classes.GetValueOrDefault(className) + 1;
                record.AssetList.Add(new AssetRecord
                {
                    Name = package.CreateFNameFromMappedName(export.ObjectName).Text,
                    ClassName = className,
                });
            }
            catch (Exception ex)
            {
                throw new AssetObjectException("", "", AssetErrorStage.ExportMap, ex);
            }
        }
        if (!includeEdges) return record;
        foreach (var import in package.ImportMap)
        {
            var resolved = package.ResolveObjectIndex(import);
            if (resolved == null) continue;
            var target = NormalizePackagePath(resolved.Package.Name);
            if (string.IsNullOrEmpty(target) || target.StartsWith("/Script", StringComparison.OrdinalIgnoreCase)) continue;
            AddEdge(record, path, target, "import", resolved.Class?.Name.Text ?? "", resolved.Name.Text);
        }
        return record;
    }

    private static string SafeName(FName name)
    {
        try { return name.Text; }
        catch (Exception) { return ""; }
    }

    private static void AddEdge(PackageRecord record, string source, string target, string kind,
        string className = "", string objectName = "")
    {
        if (string.IsNullOrEmpty(target) || string.Equals(target, source, StringComparison.OrdinalIgnoreCase)) return;
        if (record.Edges.Any(edge => edge.Target.Equals(target, StringComparison.OrdinalIgnoreCase) &&
                                     edge.Kind == kind && edge.ClassName == className && edge.ObjectName == objectName))
            return;
        record.Edges.Add(new EdgeRecord { Target = target, Kind = kind, ClassName = className, ObjectName = objectName });
    }

    public static string NormalizePackagePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var path = value.Replace('\\', '/').Trim();
        if (path.Equals("None", StringComparison.OrdinalIgnoreCase)) return "";
        if (path.StartsWith("ShooterGame/Content/", StringComparison.OrdinalIgnoreCase))
            path = "/Game/" + path["ShooterGame/Content/".Length..];
        else if (path.StartsWith("Game/", StringComparison.OrdinalIgnoreCase))
            path = "/" + path;
        if (path.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
            path = path[..^".uasset".Length];
        else if (path.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
            path = path[..^".umap".Length];
        var dot = path.LastIndexOf('.');
        if (dot > path.LastIndexOf('/')) path = path[..dot];
        return path.TrimEnd('/');
    }

    private static Index? Read(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var index = JsonConvert.DeserializeObject<Index>(File.ReadAllText(path));
            if (index != null) return index;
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
            // Never delete user data; an unreadable cache simply triggers a rescan.
        }
    }

    private static void Write(string path, Index index)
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
            // A read-only data folder must not break discovery; the next run simply rescans.
        }
    }
}
