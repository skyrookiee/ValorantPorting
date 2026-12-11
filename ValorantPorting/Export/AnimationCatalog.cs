using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.AssetRegistry.Objects;
using ValorantPorting.Views.Controls;

namespace ValorantPorting.Export;

// Builds the Animations tab's list from the asset registry and the pak file scan. The registry may be empty or
// partial (VALORANT 13.11 reports no AnimSequence entries), so the file scan is always unioned in. Both the app
// and the coverage audits use this exact method; there is no second copy of the rule in test code.
public static class AnimationCatalog
{
    public static readonly Regex FinisherAnimation = new(
        @"/Equippables/Finishers/(.*/)?(?:(?:TP|FP|CS)_[^/]*|[^/]*_Anim(?:_+v\d+)?)\.uasset$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<AnimationItem> Build(IFileProvider provider, IEnumerable<FAssetData> registry,
        IEnumerable<AnimationIndex.Entry>? indexed = null)
    {
        static string CanonicalPackage(string package) =>
            package.StartsWith("/Game/", StringComparison.OrdinalIgnoreCase)
                ? "ShooterGame/Content/" + package["/Game/".Length..]
                : package;

        var items = registry
            .Where(a => a is not null && a.AssetClass.Text == "AnimSequence")
            .Select(a => new AnimationItem(CanonicalPackage(a.PackageName.Text), a.AssetName.Text))
            .ToList();

        items.AddRange(provider.Files.Keys
            .Where(p => p.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                        (p.Contains("/anim", StringComparison.OrdinalIgnoreCase) || FinisherAnimation.IsMatch(p)))
            .Select(p =>
            {
                var package = p[..^".uasset".Length];
                var name = package[(package.LastIndexOf('/') + 1)..];
                return new AnimationItem(package, name);
            }));

        // The class-based index also finds animation assets stored outside /anim (live narrative, finisher VFX,
        // skin-specific montages, buddy/totem clips, environmental props).
        if (indexed != null)
            items.AddRange(indexed.Select(entry => new AnimationItem(CanonicalPackage(entry.Package), entry.Name)));

        return items.GroupBy(a => a.ObjectPath, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
    }

    // Adds the (upper body + lower body) entries the app lists as one animation. The individual halves stay too.
    public static List<AnimationItem> WithFullBodyPairs(IReadOnlyList<AnimationItem> items)
    {
        var all = new List<AnimationItem>(items);
        all.AddRange(AnimationMontages.FullBodyPairs(items));
        return all;
    }
}
