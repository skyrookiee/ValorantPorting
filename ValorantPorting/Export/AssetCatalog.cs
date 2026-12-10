using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.UE4.AssetRegistry.Objects;

namespace ValorantPorting.Export;

// The asset registry rules behind the Agents/Weapons tabs and the headless matrices. Kept here (not duplicated in
// tests) so "which pak items exist" has one answer for the app and the audits.
public static class AssetCatalog
{
    public const string CharacterType = "CharacterDataAsset";
    public const string WeaponSkinType = "EquippableSkinDataAsset";

    public static List<string> PrimaryAssets(IEnumerable<FAssetData> registry, string primaryType) =>
        registry
            .Where(a => a?.TagsAndValues != null &&
                        a.TagsAndValues.Any(t => t.Key.PlainText == "PrimaryAssetType" && t.Value == primaryType))
            .Select(a => a.ObjectPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    // Real agents only: the shared templates and the game mode's stand-in are not playable entries.
    public static List<string> Characters(IEnumerable<FAssetData> registry) =>
        PrimaryAssets(registry, CharacterType)
            .Where(p => !p.Contains("/_Core/", StringComparison.OrdinalIgnoreCase) &&
                        !p.Contains("/AbilityDraftAgent/", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.EndsWith("_C", StringComparison.OrdinalIgnoreCase) ? p[..^2] : p)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static List<string> WeaponSkins(IEnumerable<FAssetData> registry) =>
        PrimaryAssets(registry, WeaponSkinType)
            .Select(p => p.EndsWith("_C", StringComparison.OrdinalIgnoreCase) ? p[..^2] : p)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public record WeaponFamily(string Category, string Gun, List<string> Skins)
    {
        public string Key => Category + "/" + Gun;
    }

    // Equippables/Guns/<category>/<gun>/... -> one group per base weapon, every skin in it.
    public static List<WeaponFamily> WeaponFamilies(IEnumerable<FAssetData> registry)
    {
        var byFamily = new Dictionary<string, (string Category, string Gun, List<string> Skins)>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in WeaponSkins(registry))
        {
            var segments = path.Split('/');
            var gunIndex = Array.FindIndex(segments, s => s.Equals("Guns", StringComparison.OrdinalIgnoreCase));
            if (gunIndex < 0 || segments.Length <= gunIndex + 2) continue;
            var category = segments[gunIndex + 1];
            var gun = segments[gunIndex + 2];
            var key = category + "/" + gun;
            if (!byFamily.TryGetValue(key, out var family)) byFamily[key] = family = (category, gun, new List<string>());
            family.Skins.Add(path);
        }
        return byFamily.Values
            .Select(f => new WeaponFamily(f.Category, f.Gun, f.Skins.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList()))
            .OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
