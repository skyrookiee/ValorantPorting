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

    // The asset registry contains both the generated class ("Foo.Foo_C") and the object it was generated for
    // ("Foo.Foo") for most primary assets. The app and the audits must treat those as one asset; otherwise counts
    // double and the same CDO is loaded twice.
    public static string NormalizeObjectPath(string path)
    {
        var dot = path.LastIndexOf('.');
        if (dot < 0) return path;
        var objectName = path[(dot + 1)..];
        return objectName.EndsWith("_C", StringComparison.OrdinalIgnoreCase)
            ? path[..(dot + 1)] + objectName[..^2]
            : path;
    }

    public static List<string> NormalizedPrimaryAssets(IEnumerable<FAssetData> registry, string primaryType) =>
        PrimaryAssets(registry, primaryType)
            .Select(NormalizeObjectPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    // Real agents only: the shared templates and the game mode's stand-in are not playable entries.
    public static List<string> Characters(IEnumerable<FAssetData> registry) =>
        NormalizedPrimaryAssets(registry, CharacterType)
            .Where(p => !p.Contains("/_Core/", StringComparison.OrdinalIgnoreCase) &&
                        !p.Contains("/AbilityDraftAgent/", StringComparison.OrdinalIgnoreCase))
            .ToList();

    public static List<string> WeaponSkins(IEnumerable<FAssetData> registry) =>
        NormalizedPrimaryAssets(registry, WeaponSkinType);

    public static List<string> Charms(IEnumerable<FAssetData> registry) =>
        NormalizedPrimaryAssets(registry, "EquippableCharmDataAsset");

    public static List<string> Attachments(IEnumerable<FAssetData> registry) =>
        NormalizedPrimaryAssets(registry, "EquippableAttachmentDataAsset");

    public static List<string> Buddies(IEnumerable<FAssetData> registry) =>
        NormalizedPrimaryAssets(registry, "EquippableCharmDataAsset");

    public static List<string> Flexes(IEnumerable<FAssetData> registry) =>
        NormalizedPrimaryAssets(registry, "TotemDataAsset");

    // Registry map assets. The Maps tab additionally requires a matching .umap and a name from valorant-api.com;
    // this is the pak-side inventory, including maps the external name list does not know yet.
    public static List<string> MapAssets(IEnumerable<FAssetData> registry) =>
        NormalizedPrimaryAssets(registry, "MapDataAsset");

    // "<folder>/<Name>_PrimaryAsset" names the world at "<folder>/<Name>". Used as the pak-side fallback when the
    // external map name list is stale or unavailable; callers still check that the .umap exists.
    public static List<string> MapWorlds(IEnumerable<FAssetData> registry)
    {
        var worlds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in MapAssets(registry))
            if (MapWorldFromAssetPath(path) is { } world)
                worlds.Add(world);
        return worlds.ToList();
    }

    public static string? MapWorldFromAssetPath(string path)
    {
        var dot = path.LastIndexOf('.');
        if (dot < 0) return null;
        var package = path[..dot];
        var objectName = path[(dot + 1)..];
        if (!objectName.EndsWith("_PrimaryAsset", StringComparison.OrdinalIgnoreCase)) return null;
        var slash = package.LastIndexOf('/');
        if (slash < 0) return null;
        return package[..slash] + "/" + objectName[..^"_PrimaryAsset".Length];
    }

    public record WeaponFamily(string Category, string Gun, List<string> Skins)
    {
        public string Key => Category + "/" + Gun;
    }

    // Equippables/Guns/<category>/<gun>/... -> one group per base weapon, every skin in it.
    // Melee uses Equippables/Melee/<skin>/... but belongs to one Knife family; the UI/API still exposes it as a
    // first-class weapon, so the audit must not silently drop it.
    public static List<WeaponFamily> WeaponFamilies(IEnumerable<FAssetData> registry)
    {
        var byFamily = new Dictionary<string, (string Category, string Gun, List<string> Skins)>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in WeaponSkins(registry))
        {
            var segments = path.Split('/');
            if (segments.Any(s => s.Equals("Melee", StringComparison.OrdinalIgnoreCase)))
            {
                const string meleeKey = "Melee/Melee";
                if (!byFamily.TryGetValue(meleeKey, out var melee)) byFamily[meleeKey] = melee = ("Melee", "Melee", new List<string>());
                melee.Skins.Add(path);
                continue;
            }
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
