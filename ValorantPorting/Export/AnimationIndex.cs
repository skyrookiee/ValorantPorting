using System;
using System.Collections.Generic;
using System.IO;
using CUE4Parse.FileProvider;
using Newtonsoft.Json;

namespace ValorantPorting.Export;

// Compatibility facade for callers that only need animation entries. The actual header scan lives in MetadataIndex,
// so package/class/animation discovery is one pass. Older animation-index.json caches remain readable; the next build
// writes the metadata-index schema into the same path.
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
        public DateTime BuiltAtUtc;
        public int Packages;
        public List<Entry> Entries = new();
    }

    public sealed class BuildResult
    {
        public Index Index = new();
        public int Packages;
        public int Scanned;
        public int Failed;
        public bool FromCache;
        public bool Stopped;
        public DateTime BuiltAtUtc;
        public List<string> Failures = new();
        public List<AssetError> Errors = new();
    }

    private const string MetadataMarker = "valorantporting.metadata-index/";

    public static Index? TryLoad(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var text = File.ReadAllText(path);
            if (text.Contains(MetadataMarker, StringComparison.Ordinal))
                return FromMetadata(MetadataIndex.TryParse(text, path));
            var legacy = JsonConvert.DeserializeObject<Index>(text);
            if (legacy is { SchemaName: Schema }) return legacy;
        }
        catch (Exception)
        {
            // A malformed cache is quarantined so the next run starts clean instead of reading it again.
            MetadataIndex.TryLoad(path);
        }

        return null;
    }

    public static Index? TryLoadCurrent(string path, IFileProvider provider, DateTime? gameUpdate)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var text = File.ReadAllText(path);
            if (text.Contains(MetadataMarker, StringComparison.Ordinal))
            {
                var metadata = MetadataIndex.TryParse(text, path);
                return metadata != null && metadata.Stamp == MetadataIndex.StampFor(provider, gameUpdate)
                    ? FromMetadata(metadata)
                    : null;
            }
            var legacy = JsonConvert.DeserializeObject<Index>(text);
            if (legacy is { SchemaName: Schema } && legacy.Stamp == LegacyStamp(provider, gameUpdate))
                return legacy;
        }
        catch (Exception)
        {
            // Fall through to a rebuild, quarantining the unreadable file.
            MetadataIndex.TryLoad(path);
        }

        return null;
    }

    public static BuildResult LoadOrBuild(IFileProvider provider, string cachePath, DateTime? gameUpdate,
        Action<int, int>? progress = null, AssetLoadMode mode = AssetLoadMode.BestEffort)
    {
        var metadata = MetadataIndex.LoadOrBuild(provider, cachePath, gameUpdate, progress, mode);
        return new BuildResult
        {
            Index = FromMetadata(metadata.Index) ?? new Index(),
            Packages = metadata.Index.Packages,
            Scanned = metadata.Scanned,
            Failed = metadata.Failed,
            FromCache = metadata.FromCache,
            Stopped = metadata.Stopped,
            BuiltAtUtc = metadata.Index.BuiltAtUtc,
            Failures = metadata.Failures,
            Errors = metadata.Errors,
        };
    }

    private static Index? FromMetadata(MetadataIndex.Index? metadata)
    {
        if (metadata == null) return null;
        var index = new Index
        {
            SchemaName = Schema,
            Stamp = metadata.Stamp,
            BuiltAtUtc = metadata.BuiltAtUtc,
            Packages = metadata.Packages,
            Entries = new List<Entry>(metadata.Animations.Count),
        };
        foreach (var entry in metadata.Animations)
        {
            index.Entries.Add(new Entry
            {
                Package = entry.Package,
                Name = entry.Name,
                Class = entry.Class,
            });
        }
        return index;
    }

    private static string LegacyStamp(IFileProvider provider, DateTime? gameUpdate)
    {
        var game = gameUpdate?.ToUniversalTime().Ticks ?? 0;
        var version = typeof(AnimationIndex).Assembly.GetName().Version;
        return Schema + "|" + version + "|" + game + "|" + provider.Files.Count;
    }
}
