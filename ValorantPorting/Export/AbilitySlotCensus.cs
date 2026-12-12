using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;

namespace ValorantPorting.Export;

// The doc-30 ability-slot census, kept as one implementation for the UI, the harness and tests. The three numbers
// are different metrics and must not be compared to each other as if they were the same count:
//   - Representative: the first primary-asset row per root (doc 30's 2,098), including placeholders
//   - RepresentativeClean: that same row without None/FP_NullAdd placeholders (2,069)
//   - Union: every explicit Map/Slot entry across all primary rows (2,119); UnionClean without placeholders (2,090)
public static class AbilitySlotCensus
{
    public sealed class RootStat
    {
        public string Root = "";
        public int Representative;
        public int RepresentativeClean;
        public int Union;
        public int UnionClean;
        public int Objects;
    }

    public sealed class Result
    {
        public int Owners;
        public int OwnersWithSlots;
        public int Roots;
        public int Raw;
        public int Representative;
        public int RepresentativeClean;
        public int Union;
        public int UnionClean;
        public int Placeholders;
        public int DistinctTargets;
        public List<RootStat> RootStats = new();

        public int RepresentativePlaceholders => Representative - RepresentativeClean;

        public string Text =>
            $"{Representative:N0} root-representative slots  ·  {UnionClean:N0} non-placeholder union  ·  " +
            $"{Placeholders:N0} placeholders";
    }

    public static bool IsPlaceholder(string path) =>
        string.IsNullOrEmpty(path) ||
        path.Contains("FP_NullAdd", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("None", StringComparison.OrdinalIgnoreCase);

    public static Result Build(IFileProvider provider, IEnumerable<string> primaryPaths)
    {
        var paths = primaryPaths
            .Select(AssetIndex.NormalizePackagePath)
            .Where(path => !string.IsNullOrEmpty(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var result = new Result { Owners = paths.Count };
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rowsByRoot = new Dictionary<string, List<(string Path, List<AnimationRelationships.Entry> Entries)>>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var primary in paths)
        {
            var relationship = AnimationRelationships.ForAbility(provider, primary);
            var entries = relationship?.Entries ?? new List<AnimationRelationships.Entry>();
            result.Raw += entries.Count;
            if (entries.Count > 0) result.OwnersWithSlots++;
            foreach (var entry in entries)
            {
                targets.Add(entry.ObjectPath);
                if (IsPlaceholder(entry.ObjectPath)) result.Placeholders++;
            }

            var folder = primary[..primary.LastIndexOf('/')];
            var root = AbilityCatalog.RootPath(folder);
            if (!rowsByRoot.TryGetValue(root, out var rows))
                rowsByRoot[root] = rows = new();
            rows.Add((primary, entries));
        }

        foreach (var (root, rows) in rowsByRoot)
        {
            var ordered = rows.OrderBy(row => row.Path, StringComparer.OrdinalIgnoreCase).ToList();
            var representative = ordered[0].Entries;
            var stat = new RootStat
            {
                Root = root,
                Objects = ordered.Count,
                Representative = representative.Count,
                RepresentativeClean = representative.Count(entry => !IsPlaceholder(entry.ObjectPath)),
            };
            var keys = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in ordered)
            foreach (var entry in row.Entries)
            {
                var key = entry.Map + "/" + entry.Slot;
                keys[key] = keys.TryGetValue(key, out var wasClean) && wasClean ||
                            !IsPlaceholder(entry.ObjectPath);
            }
            stat.Union = keys.Count;
            stat.UnionClean = keys.Count(pair => pair.Value);
            result.Representative += stat.Representative;
            result.RepresentativeClean += stat.RepresentativeClean;
            result.Union += stat.Union;
            result.UnionClean += stat.UnionClean;
            result.RootStats.Add(stat);
        }

        result.Roots = rowsByRoot.Count;
        result.DistinctTargets = targets.Count;
        return result;
    }
}
