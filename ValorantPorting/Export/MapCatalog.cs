using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse_Conversion.Dto;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;

namespace ValorantPorting.Export;

// Pak-native map catalog: MapDataAsset -> UIData gives the display name, tactical/narrative description, coordinates,
// icons/backgrounds and mode tags; the map world folder gives .umap/sublevel, _BuiltData and .ubulk counts. The external
// API list is optional and only adds localized names when it is available.
public sealed class MapCatalog
{
    public sealed class MapEntry
    {
        public string Path = "";
        public string MapUrl = "";
        public string Name = "";
        public string Description = "";
        public string Narrative = "";
        public string Coordinates = "";
        public string DisplayIcon = "";
        public string ListViewIcon = "";
        public string Splash = "";
        public string Uuid = "";
        public List<string> ModeTags = new();
        public int Sublevels;
        public int BuiltData;
        public int Ubulk;
        public int Packages;
        public int PersistentLevels;
        public int StreamingLevels;
        public int VisualLevels;
        public List<string> LevelPaths = new();
        public int LightmapTextures;
        public bool BakedLighting => BuiltData > 0;
    }

    public static List<MapEntry> Build(IFileProvider provider, IEnumerable<string> mapAssetPaths)
    {
        var result = new List<MapEntry>();
        foreach (var path in mapAssetPaths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (BuildOne(provider, path) is { } map) result.Add(map);
        }
        return result;
    }

    public static MapEntry? BuildOne(IFileProvider provider, string path)
    {
        var cdo = LoadCdo(provider, path);
        if (cdo == null) return null;
        var entry = new MapEntry
        {
            Path = path,
            MapUrl = TextOf(cdo, "MapURL"),
            Uuid = UuidOf(cdo),
            ModeTags = ArrayText(cdo, "MapToModeTags"),
            Splash = RefAny(cdo, "LevelSplashScreen"),
        };
        if (entry.MapUrl.Length == 0) entry.MapUrl = AssetCatalog.MapWorldFromAssetPath(path) ?? "";
        var ui = LoadRef(provider, cdo, "UIData");
        if (ui != null)
        {
            entry.Name = TextOf(ui, "DisplayName");
            entry.Description = TextOf(ui, "TacticalDescription");
            entry.Narrative = TextOf(ui, "NarrativeDescription");
            entry.Coordinates = TextOf(ui, "Coordinates");
            entry.DisplayIcon = RefAny(ui, "DisplayIcon");
            entry.ListViewIcon = RefAny(ui, "ListViewIcon");
        }
        if (entry.Name.Length == 0) entry.Name = ShortName(entry.MapUrl);
        if (entry.MapUrl.Length > 0)
        {
            var folder = entry.MapUrl[..entry.MapUrl.LastIndexOf('/')];
            var prefix = "ShooterGame/Content/" + folder["/Game/".Length..] + "/";
            var files = provider.Files.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToList();
            entry.Packages = files.Count;
            entry.Sublevels = files.Count(key => key.EndsWith(".umap", StringComparison.OrdinalIgnoreCase));
            entry.BuiltData = files.Count(key => key.Contains("_BuiltData", StringComparison.OrdinalIgnoreCase) &&
                                                 key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase));
            entry.Ubulk = files.Count(key => key.EndsWith(".ubulk", StringComparison.OrdinalIgnoreCase));
            entry.LightmapTextures = files.Count(key =>
                key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) &&
                (key.Contains("Lightmap", StringComparison.OrdinalIgnoreCase) ||
                 key.Contains("LightMap", StringComparison.OrdinalIgnoreCase) ||
                 key.Contains("/Lighting/", StringComparison.OrdinalIgnoreCase)));
            ReadLevels(provider, entry);
        }
        return entry;
    }

    private static void ReadLevels(IFileProvider provider, MapEntry entry)
    {
        try
        {
            var name = entry.MapUrl[(entry.MapUrl.LastIndexOf('/') + 1)..];
            if (provider.LoadPackageObject<UWorld>(entry.MapUrl + "." + name) is not { } world) return;
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Walk(UWorld levelWorld, bool persistent)
            {
                if (!visited.Add(levelWorld.GetPathName())) return;
                var worldPath = levelWorld.GetPathName();
                var normalized = AssetIndex.NormalizePackagePath(worldPath);
                var key = normalized.StartsWith("/Game/", StringComparison.OrdinalIgnoreCase)
                    ? "ShooterGame/Content/" + normalized["/Game/".Length..]
                    : normalized;
                if (provider.Files.ContainsKey(key + ".umap"))
                {
                    entry.LevelPaths.Add(worldPath);
                    if (persistent) entry.PersistentLevels++;
                    else entry.StreamingLevels++;
                    if (MapExport.IsVisualSubLevel(levelWorld.Name)) entry.VisualLevels++;
                }
                using var dto = new WorldDto(levelWorld);
                foreach (var level in dto.StreamingLevels)
                    Walk(level.World, level.IsPersistent);
            }
            Walk(world, true);
        }
        catch (Exception)
        {
            // A map without a readable UWorld keeps its file counts; no fake level tree.
        }
    }

    public static string Describe(MapEntry entry)
    {
        var parts = new List<string>();
        if (entry.Description.Length > 0) parts.Add(entry.Description);
        if (entry.Coordinates.Length > 0) parts.Add(entry.Coordinates);
        if (entry.ModeTags.Count > 0) parts.Add(string.Join(", ", entry.ModeTags));
        parts.Add($"{entry.Sublevels} sublevels · {entry.BuiltData} BuiltData · {entry.Ubulk} ubulk");
        return string.Join("  ·  ", parts);
    }

    private static UObject? LoadCdo(IFileProvider provider, string path)
    {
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

    private static UObject? LoadRef(IFileProvider provider, UObject asset, string property)
    {
        try
        {
            if (asset.TryGetValue(out UBlueprintGeneratedClass hard, property))
                return hard.ClassDefaultObject.Load();
            if (asset.TryGetValue(out FSoftObjectPath soft, property) &&
                soft.TryLoad(provider, out UBlueprintGeneratedClass cls))
                return cls.ClassDefaultObject.Load();
        }
        catch (Exception) { }
        return null;
    }

    private static string TextOf(UObject obj, string property)
    {
        try
        {
            if (obj.TryGetValue(out FText text, property)) return text.Text;
            if (obj.TryGetValue(out FName name, property)) return name.Text;
            if (obj.TryGetValue(out string value, property)) return value;
        }
        catch (Exception) { }
        return "";
    }

    private static string RefAny(UObject obj, string property)
    {
        try
        {
            if (obj.TryGetValue(out FSoftObjectPath soft, property)) return soft.AssetPathName.Text;
            if (obj.TryGetValue(out FPackageIndex index, property))
                return index.ResolvedObject?.GetPathName() ?? index.Name ?? "";
            if (obj.TryGetValue(out UObject value, property)) return value.GetPathName();
        }
        catch (Exception) { }
        return "";
    }

    private static List<string> ArrayText(UObject obj, string property)
    {
        var result = new List<string>();
        try
        {
            if (!obj.TryGetValue(out UScriptArray array, property)) return result;
            foreach (var item in array.Properties)
            {
                var text = item?.GenericValue switch
                {
                    FText value => value.Text,
                    FName value => value.Text,
                    string value => value,
                    _ => item?.GenericValue?.ToString() ?? "",
                };
                if (text.Length > 0) result.Add(text);
            }
        }
        catch (Exception) { }
        return result;
    }

    private static string UuidOf(UObject obj)
    {
        try
        {
            var value = obj.Properties.FirstOrDefault(prop => prop.Name.Text == "Uuid")?.Tag?.GenericValue;
            return (value?.ToString() ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        }
        catch (Exception) { return ""; }
    }

    private static string ShortName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var dot = path.LastIndexOf('.');
        if (dot >= 0) path = path[(dot + 1)..];
        return path.TrimEnd('_');
    }
}
