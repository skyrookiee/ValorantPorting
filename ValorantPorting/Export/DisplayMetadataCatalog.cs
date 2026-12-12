using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;

namespace ValorantPorting.Export;

// R-23: pak-native display metadata audit. Counts every non-empty icon/portrait/swatch/background reference from UIData
// and checks that its package file exists. Absent properties are recorded separately: they are missing source fields,
// not broken references, and should stay labeled rather than filled with a fake API image.
public sealed class DisplayMetadataCatalog
{
    public sealed class Counts
    {
        public int NonEmpty;
        public int Resolved;
        public int Absent;
        public List<string> Missing = new();
    }

    public sealed class Result
    {
        public Dictionary<string, Counts> Kinds = new(StringComparer.OrdinalIgnoreCase);
        public Counts Total = new();

        public void Add(string kind, string? reference, IFileProvider provider)
        {
            if (!Kinds.TryGetValue(kind, out var counts)) Kinds[kind] = counts = new Counts();
            if (string.IsNullOrEmpty(reference) || reference.Equals("None", StringComparison.OrdinalIgnoreCase))
            {
                counts.Absent++;
                Total.Absent++;
                return;
            }
            counts.NonEmpty++;
            Total.NonEmpty++;
            if (Resolves(provider, reference))
            {
                counts.Resolved++;
                Total.Resolved++;
            }
            else
            {
                counts.Missing.Add(reference);
                Total.Missing.Add(reference);
            }
        }
    }

    public static Result Build(IFileProvider provider, IEnumerable<CUE4Parse.UE4.AssetRegistry.Objects.FAssetData> registry)
    {
        var assets = registry.Where(item => item is not null).ToList();
        var result = new Result();

        foreach (var path in AssetCatalog.Characters(assets))
        {
            var cdo = LoadCdo(provider, path);
            if (cdo == null) continue;
            var ui = LoadRef(provider, cdo, "UIData");
            result.Add("agent.icon", RefAny(ui, "DisplayIcon"), provider);
            result.Add("agent.killfeed", RefAny(ui, "KillfeedPortrait"), provider);
            result.Add("agent.minimap", RefAny(ui, "MinimapPortrait"), provider);
            result.Add("agent.portrait", RefAny(cdo, "FullPortrait"), provider);
            result.Add("agent.background", RefAny(cdo, "CharacterBackground"), provider);
        }

        foreach (var path in provider.Files.Keys
                     .Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                                   key[(key.LastIndexOf('/') + 1)..].StartsWith("AbilityPrimaryAsset_", StringComparison.OrdinalIgnoreCase)))
        {
            var cdo = LoadCdo(provider, AssetIndex.NormalizePackagePath(path));
            if (cdo == null) continue;
            result.Add("ability.icon", RefAny(LoadRef(provider, cdo, "UIData"), "DisplayIcon"), provider);
        }

        foreach (var path in AssetCatalog.WeaponSkins(assets))
        {
            var cdo = LoadCdo(provider, path);
            if (cdo == null) continue;
            result.Add("skin.icon", RefAny(LoadRef(provider, cdo, "UIData"), "DisplayIcon"), provider);
            foreach (var chromaPath in ClassArray(cdo, "Chromas"))
            {
                var chroma = LoadCdo(provider, chromaPath);
                if (chroma == null) continue;
                var ui = LoadRef(provider, chroma, "UIData");
                result.Add("chroma.fullRender", RefAny(ui, "FullRender"), provider);
                result.Add("chroma.swatch", RefAny(ui, "Swatch"), provider);
                result.Add("chroma.icon", RefAny(ui, "DisplayIcon"), provider);
            }
        }

        foreach (var path in AssetCatalog.Buddies(assets))
        {
            var cdo = LoadCdo(provider, path);
            if (cdo == null) continue;
            var levels = ClassArray(cdo, "Levels");
            var level = levels.Count > 0 ? LoadCdo(provider, levels[0]) : null;
            var levelUi = LoadRef(provider, level ?? cdo, "UIData");
            var baseUi = LoadRef(provider, cdo, "UIData");
            var icon = RefAny(levelUi, "DisplayIcon");
            if (icon.Length == 0 && baseUi != null && !ReferenceEquals(baseUi, levelUi))
                icon = RefAny(baseUi, "DisplayIcon");
            if (icon.Length == 0) icon = RefAny(cdo, "DisplayIcon");
            result.Add("buddy.icon", icon, provider);
        }

        foreach (var path in AssetCatalog.Flexes(assets))
        {
            var cdo = LoadCdo(provider, path);
            if (cdo == null) continue;
            result.Add("flex.icon", RefAny(LoadRef(provider, cdo, "UIData"), "DisplayIcon"), provider);
        }

        foreach (var path in AssetCatalog.MapAssets(assets))
        {
            var cdo = LoadCdo(provider, path);
            if (cdo == null) continue;
            var ui = LoadRef(provider, cdo, "UIData");
            result.Add("map.icon", RefAny(ui, "DisplayIcon"), provider);
            result.Add("map.list", RefAny(ui, "ListViewIcon"), provider);
            result.Add("map.listTall", RefAny(ui, "ListViewIconTall"), provider);
            result.Add("map.background", RefAny(ui, "BackgroundImage"), provider);
            result.Add("map.background2", RefAny(ui, "SecondaryBackgroundImage"), provider);
            result.Add("map.stylized", RefAny(ui, "StylizedBackgroundImage"), provider);
            result.Add("map.premier", RefAny(ui, "PremierBackgroundImage"), provider);
        }
        return result;
    }

    public static bool Resolves(IFileProvider provider, string reference)
    {
        var path = reference.Replace('\\', '/').Trim();
        var dot = path.LastIndexOf('.');
        var slash = path.LastIndexOf('/');
        if (dot > slash) path = path[..dot];
        if (path.StartsWith("/Game/", StringComparison.OrdinalIgnoreCase))
            path = "ShooterGame/Content/" + path["/Game/".Length..];
        return provider.Files.ContainsKey(path + ".uasset");
    }

    private static UObject? LoadCdo(IFileProvider provider, string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        try
        {
            var slash = path.LastIndexOf('/');
            var dot = path.LastIndexOf('.');
            var objectPath = dot > slash ? path : path + "." + path[(slash + 1)..];
            if (!objectPath.EndsWith("_C", StringComparison.OrdinalIgnoreCase)) objectPath += "_C";
            if (provider.LoadPackageObject<UBlueprintGeneratedClass>(objectPath) is { } cls)
                return cls.ClassDefaultObject.Load();
            return provider.LoadPackageObject(objectPath);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static UObject? LoadRef(IFileProvider provider, UObject? asset, string property)
    {
        try
        {
            if (asset == null) return null;
            if (asset.TryGetValue(out UBlueprintGeneratedClass hard, property))
                return hard.ClassDefaultObject.Load();
            if (asset.TryGetValue(out FSoftObjectPath soft, property) &&
                soft.TryLoad(provider, out UBlueprintGeneratedClass cls))
                return cls.ClassDefaultObject.Load();
        }
        catch (Exception) { }
        return null;
    }

    private static List<string> ClassArray(UObject source, string name)
    {
        var result = new List<string>();
        try
        {
            var raw = source.Properties.FirstOrDefault(p => p.Name.Text == name)?.Tag?.GenericValue;
            if (raw is UScriptArray array)
            {
                foreach (var item in array.Properties)
                {
                    var path = RefPath(item?.GenericValue);
                    if (path.Length > 0) result.Add(path);
                }
            }
            else if (raw is UBlueprintGeneratedClass[] hard)
                result.AddRange(hard.Where(cls => cls != null).Select(cls => cls.GetPathName()));
        }
        catch (Exception) { }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string RefAny(UObject? obj, string property)
    {
        try
        {
            if (obj == null) return "";
            if (obj.TryGetValue(out FSoftObjectPath soft, property))
                return soft.AssetPathName.Text is { Length: > 0 } text ? text : soft.ToString();
            if (obj.TryGetValue(out FPackageIndex index, property))
                return index.ResolvedObject?.GetPathName() ?? index.Name ?? "";
            if (obj.TryGetValue(out UObject value, property)) return value.GetPathName();
            if (obj.TryGetValue(out FText textValue, property)) return textValue.Text;
        }
        catch (Exception) { }
        return "";
    }

    private static string RefPath(object? raw) => raw switch
    {
        FSoftObjectPath soft => soft.AssetPathName.Text is { Length: > 0 } text ? text : soft.ToString(),
        FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name ?? "",
        UObject value => value.GetPathName(),
        _ => "",
    };
}
