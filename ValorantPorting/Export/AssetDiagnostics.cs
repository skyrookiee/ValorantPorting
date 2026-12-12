using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace ValorantPorting.Export;

// Structured failures for package/object parsing. Header scans are best-effort by default: one malformed package is
// recorded and the rest of the catalog keeps loading. Strict mode turns the same record into an exception so an
// explicit export can refuse to produce a manifest that silently lost a requested object.
public enum AssetErrorKind
{
    Unknown,
    Truncated,
    CorruptHeader,
    BadNameMap,
    MissingBulkData,
    ClassMismatch,
    CyclicReference,
    MissingDependency,
    UnsupportedClass,
}

public enum AssetErrorStage
{
    PackageHeader,
    NameMap,
    ImportMap,
    ExportMap,
    BulkData,
    ObjectPayload,
    DependencyClosure,
}

public enum AssetLoadMode
{
    BestEffort,
    Strict,
}

public sealed class AssetError
{
    public string Package = "";
    public string Object = "";
    public string ClassName = "";
    public AssetErrorStage Stage;
    public AssetErrorKind Kind;
    public string Message = "";
    public string ExceptionType = "";

    public string Describe() =>
        $"{Kind} at {Stage}: {Package}" +
        (string.IsNullOrEmpty(Object) ? "" : "." + Object) +
        (string.IsNullOrEmpty(ClassName) ? "" : " [" + ClassName + "]") +
        (string.IsNullOrEmpty(Message) ? "" : " - " + Message);

    public override string ToString() => Describe();
}

public sealed class AssetLoadException : Exception
{
    public AssetError Error { get; }

    public AssetLoadException(AssetError error, Exception? inner = null) : base(error.Describe(), inner)
    {
        Error = error;
    }
}

public sealed class AssetObjectException : Exception
{
    public string ObjectName { get; }
    public string ClassName { get; }
    public AssetErrorStage Stage { get; }

    public AssetObjectException(string objectName, string className, AssetErrorStage stage, Exception inner)
        : base(inner.Message, inner)
    {
        ObjectName = objectName ?? "";
        ClassName = className ?? "";
        Stage = stage;
    }
}

public sealed class PackageProbeResult
{
    public string Package = "";
    public int Bytes;
    public bool SummaryParsed;
    public int NameCount;
    public int NameOffset;
    public int ImportCount;
    public int ExportCount;
    public long BulkDataStartOffset;
    public List<AssetError> Defects = new();
}

public sealed class PackageMapView
{
    public int ImportCount;
    public int ExportCount;
    public List<int> ExportClassIndices = new();
    public List<int> ExportOuterIndices = new();
    public List<int> ImportOuterIndices = new();
}

public static class AssetDiagnostics
{
    public static AssetError Classify(string package, string? objectName, string? className,
        AssetErrorStage stage, Exception exception)
    {
        var original = exception;
        if (exception is AssetObjectException objectException)
        {
            objectName = string.IsNullOrEmpty(objectName) ? objectException.ObjectName : objectName;
            className = string.IsNullOrEmpty(className) ? objectException.ClassName : className;
            stage = objectException.Stage;
            exception = objectException.InnerException ?? exception;
        }
        if (exception is AssetLoadException loadException && !ReferenceEquals(loadException, original))
            return loadException.Error;

        var text = (exception.Message + " " + exception.GetType().Name).ToLowerInvariant();
        var isCycle = text.Contains("cycle") || text.Contains("cyclic") ||
                      text.Contains("recursive") || text.Contains("stack overflow");
        var isMissing = text.Contains("not found") || text.Contains("could not find") ||
                        text.Contains("missing") || text.Contains("does not exist");
        var isUnsupported = text.Contains("unsupported");
        var isEnd = text.Contains("end of stream") || text.Contains("unexpected end") ||
                    text.Contains("truncat") || text.Contains("read past") ||
                    text.Contains("past the end");
        var isBulk = text.Contains("bulk");
        var isName = text.Contains("name map") || text.Contains("namemap") ||
                     text.Contains("name entry") || text.Contains("fname");
        var isClass = text.Contains("class") && (text.Contains("mismatch") || text.Contains("cast") ||
                                                 text.Contains("resolve") || text.Contains("index"));
        var kind = isCycle ? AssetErrorKind.CyclicReference
            : isMissing ? AssetErrorKind.MissingDependency
            : isUnsupported ? AssetErrorKind.UnsupportedClass
            : isBulk ? AssetErrorKind.MissingBulkData
            : isName ? AssetErrorKind.BadNameMap
            : stage == AssetErrorStage.NameMap ? AssetErrorKind.BadNameMap
            : stage == AssetErrorStage.BulkData ? AssetErrorKind.MissingBulkData
            : stage is AssetErrorStage.ExportMap or AssetErrorStage.ImportMap
                ? isEnd ? AssetErrorKind.Truncated : AssetErrorKind.ClassMismatch
            : isEnd ? AssetErrorKind.Truncated
            : isClass ? AssetErrorKind.ClassMismatch
            : text.Contains("header") || text.Contains("summary") || text.Contains("magic")
                ? AssetErrorKind.CorruptHeader
            : stage == AssetErrorStage.PackageHeader ? AssetErrorKind.CorruptHeader
            : AssetErrorKind.Unknown;

        return new AssetError
        {
            Package = package ?? "",
            Object = objectName ?? "",
            ClassName = className ?? "",
            Stage = stage,
            Kind = kind,
            Message = exception.Message,
            ExceptionType = exception.GetType().Name,
        };
    }

    // Summary-level bounds that do not need the export/import maps. Every check is independent so a corrupt package
    // reports all visible defects instead of only the first one.
    public static List<AssetError> CheckSummary(string package, FPackageFileSummary summary, long fileSize)
    {
        var defects = new List<AssetError>();
        void Add(AssetErrorKind kind, AssetErrorStage stage, string message) => defects.Add(new AssetError
        {
            Package = package,
            Stage = stage,
            Kind = kind,
            Message = message,
        });

        if (fileSize <= 0)
        {
            Add(AssetErrorKind.Truncated, AssetErrorStage.PackageHeader, "package is empty");
            return defects;
        }
        if (summary.TotalHeaderSize <= 0 || summary.TotalHeaderSize > fileSize)
            Add(AssetErrorKind.Truncated, AssetErrorStage.PackageHeader,
                $"header size {summary.TotalHeaderSize} exceeds file size {fileSize}");
        if (summary.NameCount < 0 || summary.NameOffset < 0)
            Add(AssetErrorKind.BadNameMap, AssetErrorStage.NameMap,
                $"negative name count/offset ({summary.NameCount}/{summary.NameOffset})");
        else if (summary.NameCount > 0 &&
                 (summary.NameOffset >= fileSize ||
                  summary.NameOffset + (long)summary.NameCount * 5 > fileSize))
            Add(AssetErrorKind.BadNameMap, AssetErrorStage.NameMap,
                $"name map {summary.NameOffset}+{summary.NameCount} exceeds file size {fileSize}");
        if (summary.BulkDataStartOffset > 0 && summary.BulkDataStartOffset > fileSize)
            Add(AssetErrorKind.MissingBulkData, AssetErrorStage.BulkData,
                $"bulk data starts at {summary.BulkDataStartOffset}, past file size {fileSize}");
        if (summary.ImportCount < 0 || summary.ExportCount < 0)
            Add(AssetErrorKind.CorruptHeader, AssetErrorStage.PackageHeader,
                $"negative import/export count ({summary.ImportCount}/{summary.ExportCount})");
        if (summary.ExportCount > 0 && (summary.ExportOffset <= 0 || summary.ExportOffset >= fileSize))
            Add(AssetErrorKind.CorruptHeader, AssetErrorStage.ExportMap,
                $"export map offset {summary.ExportOffset} is outside the file");
        if (summary.ImportCount > 0 && (summary.ImportOffset <= 0 || summary.ImportOffset >= fileSize))
            Add(AssetErrorKind.CorruptHeader, AssetErrorStage.ImportMap,
                $"import map offset {summary.ImportOffset} is outside the file");
        return defects;
    }

    // Map-level checks: an export's class index must resolve inside the import/export maps, and outer chains must
    // terminate. A self/cyclic outer chain is a data cycle, not an infinite parser recursion.
    public static List<AssetError> CheckMaps(string package, PackageMapView view)
    {
        var defects = new List<AssetError>();
        void Add(AssetErrorKind kind, AssetErrorStage stage, string message) => defects.Add(new AssetError
        {
            Package = package,
            Stage = stage,
            Kind = kind,
            Message = message,
        });

        for (var i = 0; i < view.ExportClassIndices.Count; i++)
        {
            var raw = view.ExportClassIndices[i];
            if (raw == 0) continue;
            var valid = raw > 0
                ? raw <= view.ExportCount
                : -raw - 1 < view.ImportCount;
            if (!valid)
                Add(AssetErrorKind.ClassMismatch, AssetErrorStage.ExportMap,
                    $"export {i} class index {raw} is outside the maps");
        }

        if (HasOuterCycle(view.ImportOuterIndices, view.ImportCount, imports: true))
            Add(AssetErrorKind.CyclicReference, AssetErrorStage.ImportMap,
                "import outer-index chain contains a cycle");
        if (HasOuterCycle(view.ExportOuterIndices, view.ExportCount, imports: false))
            Add(AssetErrorKind.CyclicReference, AssetErrorStage.ExportMap,
                "export outer-index chain contains a cycle");

        for (var i = 0; i < view.ExportOuterIndices.Count; i++)
        {
            var raw = view.ExportOuterIndices[i];
            if (raw == 0) continue;
            var valid = raw > 0 ? raw <= view.ExportCount : -raw - 1 < view.ImportCount;
            if (!valid)
                Add(AssetErrorKind.ClassMismatch, AssetErrorStage.ExportMap,
                    $"export {i} outer index {raw} is outside the maps");
        }
        for (var i = 0; i < view.ImportOuterIndices.Count; i++)
        {
            var raw = view.ImportOuterIndices[i];
            if (raw == 0) continue;
            var valid = raw > 0 ? raw <= view.ExportCount : -raw - 1 < view.ImportCount;
            if (!valid)
                Add(AssetErrorKind.ClassMismatch, AssetErrorStage.ImportMap,
                    $"import {i} outer index {raw} is outside the maps");
        }
        return defects;
    }

    private static bool HasOuterCycle(IReadOnlyList<int> outers, int count, bool imports)
    {
        for (var start = 0; start < count && start < outers.Count; start++)
        {
            var seen = new HashSet<int>();
            var current = imports ? -(start + 1) : start + 1;
            while (current != 0)
            {
                if (!seen.Add(current)) return true;
                var index = current > 0 ? current - 1 : -current - 1;
                if (index < 0 || index >= outers.Count) break;
                var outer = outers[index];
                if (outer == 0) break;
                // Import and export outer chains are separate namespaces; stop when crossing over.
                if (imports && outer > 0) break;
                if (!imports && outer < 0) break;
                current = outer;
            }
        }
        return false;
    }

    public static List<AssetError> CheckNameMap(IPackage package, string packagePath)
    {
        var defects = new List<AssetError>();
        try
        {
            var names = package.NameMap;
            if (names == null || names.Length != package.Summary.NameCount)
                defects.Add(new AssetError
                {
                    Package = packagePath,
                    Stage = AssetErrorStage.NameMap,
                    Kind = AssetErrorKind.BadNameMap,
                    Message = $"name map length {names?.Length ?? 0} does not match summary {package.Summary.NameCount}",
                });
            else
            {
                // Sample the ends instead of walking every name: corruption shows up immediately, while a full walk
                // would make the metadata pass noticeably slower on large packages.
                var sampled = names.Take(16).Concat(names.Skip(Math.Max(0, names.Length - 16)));
                if (sampled.Any(entry => string.IsNullOrEmpty(entry.Name)))
                    defects.Add(new AssetError
                    {
                        Package = packagePath,
                        Stage = AssetErrorStage.NameMap,
                        Kind = AssetErrorKind.BadNameMap,
                        Message = "name map contains an empty or unreadable entry",
                    });
            }
        }
        catch (Exception ex)
        {
            defects.Add(Classify(packagePath, null, null, AssetErrorStage.NameMap, ex));
        }
        return defects;
    }

    public static List<AssetError> CheckPackage(IPackage package, string packagePath, long fileSize)
    {
        var defects = CheckSummary(packagePath, package.Summary, fileSize);
        defects.AddRange(CheckNameMap(package, packagePath));
        if (package is Package pak)
        {
            var view = new PackageMapView
            {
                ImportCount = pak.ImportMapLength,
                ExportCount = pak.ExportMapLength,
            };
            foreach (var export in pak.ExportMap)
            {
                view.ExportClassIndices.Add(export.ClassIndex.Index);
                view.ExportOuterIndices.Add(export.OuterIndex.Index);
            }
            foreach (var import in pak.ImportMap)
                view.ImportOuterIndices.Add(import.OuterIndex.Index);
            defects.AddRange(CheckMaps(packagePath, view));
        }
        return defects;
    }

    // Raw-byte probe used after a provider load failure. It distinguishes a truncated header, a bad name map, a bulk
    // offset outside the file and map/class/cycle defects from an unsupported/unknown parser error.
    public static PackageProbeResult Probe(string package, byte[] bytes, VersionContainer versions,
        IFileProvider? provider = null)
    {
        var result = new PackageProbeResult { Package = package, Bytes = bytes?.Length ?? 0 };
        if (bytes == null || bytes.Length == 0)
        {
            result.Defects.Add(new AssetError
            {
                Package = package,
                Stage = AssetErrorStage.PackageHeader,
                Kind = AssetErrorKind.Truncated,
                Message = "no package bytes",
            });
            return result;
        }

        FPackageFileSummary summary;
        try
        {
            var archive = new FByteArchive(package, bytes, versions);
            summary = new FPackageFileSummary(archive);
        }
        catch (Exception ex)
        {
            result.Defects.Add(Classify(package, null, null, AssetErrorStage.PackageHeader, ex));
            return result;
        }

        result.SummaryParsed = true;
        result.NameCount = summary.NameCount;
        result.NameOffset = summary.NameOffset;
        result.ImportCount = summary.ImportCount;
        result.ExportCount = summary.ExportCount;
        result.BulkDataStartOffset = summary.BulkDataStartOffset;
        result.Defects.AddRange(CheckSummary(package, summary, bytes.Length));

        try
        {
            var loaded = new Package(package, bytes, Array.Empty<byte>(), Array.Empty<byte>(),
                Array.Empty<byte>(), provider!, false);
            result.Defects.AddRange(CheckNameMap(loaded, package));
            var view = new PackageMapView
            {
                ImportCount = loaded.ImportMapLength,
                ExportCount = loaded.ExportMapLength,
            };
            foreach (var export in loaded.ExportMap)
            {
                view.ExportClassIndices.Add(export.ClassIndex.Index);
                view.ExportOuterIndices.Add(export.OuterIndex.Index);
            }
            foreach (var import in loaded.ImportMap)
                view.ImportOuterIndices.Add(import.OuterIndex.Index);
            result.Defects.AddRange(CheckMaps(package, view));
        }
        catch (Exception ex) when (result.Defects.Count == 0)
        {
            result.Defects.Add(Classify(package, null, null, AssetErrorStage.ExportMap, ex));
        }
        return result;
    }
}

public sealed class AssetScanBatchResult<T>
{
    public int Scanned;
    public int Succeeded;
    public int Failed;
    public bool Stopped;
    public List<T> Results = new();
    public List<AssetError> Errors = new();
}

// A small sequential runner for callers that must prove "one bad asset does not stop the scan". The catalog scans use
// their own parallel aggregation, but share the same failure records and strict-mode exception.
public static class AssetScanBatch
{
    public static AssetScanBatchResult<T> Run<T>(IEnumerable<string> keys, Func<string, T?> load,
        AssetLoadMode mode)
    {
        var result = new AssetScanBatchResult<T>();
        foreach (var key in keys)
        {
            try
            {
                var value = load(key);
                if (value == null)
                {
                    result.Failed++;
                    result.Errors.Add(new AssetError
                    {
                        Package = key,
                        Stage = AssetErrorStage.PackageHeader,
                        Kind = AssetErrorKind.CorruptHeader,
                        Message = "loader returned no package record",
                    });
                    if (mode == AssetLoadMode.Strict)
                    {
                        result.Stopped = true;
                        break;
                    }
                }
                else
                {
                    result.Succeeded++;
                    result.Results.Add(value);
                }
            }
            catch (AssetLoadException ex)
            {
                result.Failed++;
                result.Errors.Add(ex.Error);
                if (mode == AssetLoadMode.Strict)
                {
                    result.Stopped = true;
                    break;
                }
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.Errors.Add(AssetDiagnostics.Classify(key, null, null,
                    AssetErrorStage.PackageHeader, ex));
                if (mode == AssetLoadMode.Strict)
                {
                    result.Stopped = true;
                    break;
                }
            }
            result.Scanned++;
        }
        return result;
    }
}
