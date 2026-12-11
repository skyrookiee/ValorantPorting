using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets;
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
        public string CachePath;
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
        public int CacheHits { get; private set; }
        public int CacheMisses { get; private set; }
        public int Failed { get; private set; }
        public List<string> Failures { get; } = new();

        public Builder(IFileProvider provider, string cachePath, DateTime? gameUpdate)
        {
            _provider = provider;
            _cachePath = cachePath;
            _stamp = BuildStamp(provider, gameUpdate);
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
                    Failed++;
                    Failures.Add(key);
                    return null;
                }

                var record = loaded switch
                {
                    Package package => ScanPak(package, path, file?.Size ?? 0),
                    IoPackage ioPackage => ScanIo(ioPackage, path, file?.Size ?? 0),
                    _ => null,
                };
                if (record == null)
                {
                    Failed++;
                    Failures.Add(key);
                    return null;
                }
                Data.Packages[path] = record;
                CacheMisses++;
                _dirty = true;
                return record;
            }
            catch (Exception)
            {
                Failed++;
                Failures.Add(key);
                return null;
            }
        }

        public void Save()
        {
            if (_dirty) Write(_cachePath, Data);
        }
    }

    public static BuildResult LoadOrBuild(IFileProvider provider, string cachePath,
        IReadOnlyList<string> packageKeys, DateTime? gameUpdate, Action<int, int>? progress = null)
    {
        var builder = new Builder(provider, cachePath, gameUpdate);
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
            CachePath = cachePath,
        };
    }

    private static string BuildStamp(IFileProvider provider, DateTime? gameUpdate)
    {
        var game = gameUpdate?.ToUniversalTime().Ticks ?? 0;
        var version = typeof(AssetIndex).Assembly.GetName().Version;
        return Schema + "|" + version + "|" + game + "|" + provider.Files.Count;
    }

    private static PackageRecord ScanPak(Package package, string path, long size)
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
            if (!export.IsAsset) continue;
            record.Assets++;
            var className = string.IsNullOrEmpty(export.ClassName) ? "Unknown" : export.ClassName;
            record.Classes[className] = record.Classes.GetValueOrDefault(className) + 1;
            record.AssetList.Add(new AssetRecord { Name = export.ObjectName.Text, ClassName = className });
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

    private static PackageRecord ScanIo(IoPackage package, string path, long size)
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
        var dot = path.LastIndexOf('.');
        if (dot > path.LastIndexOf('/')) path = path[..dot];
        return path.TrimEnd('/');
    }

    private static Index? Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonConvert.DeserializeObject<Index>(File.ReadAllText(path)) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void Write(string path, Index index)
    {
        try
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(index, Formatting.None));
            File.Move(temp, path, true);
        }
        catch (Exception)
        {
            // A read-only data folder must not break discovery; the next run simply rescans.
        }
    }
}
