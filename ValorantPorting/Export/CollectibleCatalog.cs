using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;

namespace ValorantPorting.Export;

// Buddy/flex metadata that the old exporter/UI dropped: buddy charm animation + idle/fire FXC, and flex explicit
// CharacterAnims maps + inspect/model-viewer FX. Meshes still come from ExportHelpers; this is the source metadata that
// the scene manifest and the details panel need.
public sealed class CollectibleCatalog
{
    public sealed class BuddyEntry
    {
        public string Path = "";
        public string Name = "";
        public string Level = "";
        public string Charm = "";
        public string Animation = "";
        public string IdleFx = "";
        public string FireFx = "";
        public string Uuid = "";
    }

    public sealed class FlexEntry
    {
        public string Path = "";
        public string Name = "";
        public string Totem = "";
        public Dictionary<string, int> Maps = new();
        public List<string> MapSlots = new();
        public string InspectFx = "";
        public string ViewerFx = "";
        public int FolderAnimations;
        public string Uuid = "";
    }

    public static List<BuddyEntry> BuildBuddies(IFileProvider provider, IEnumerable<string> paths)
    {
        var result = new List<BuddyEntry>();
        foreach (var path in paths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (BuildBuddy(provider, path) is { } buddy) result.Add(buddy);
        }
        return result;
    }

    public static BuddyEntry? BuildBuddy(IFileProvider provider, string path)
    {
        var cdo = LoadCdo(provider, path);
        if (cdo == null) return null;
        var entry = new BuddyEntry { Path = path, Name = ShortName(path), Uuid = UuidOf(cdo) };
        var levels = ClassArray(provider, cdo, "Levels");
        if (levels.Count > 0) entry.Level = levels[0];
        var level = LoadCdo(provider, entry.Level);
        if (level != null && string.IsNullOrEmpty(entry.Uuid)) entry.Uuid = UuidOf(level);
        var attachment = LoadRef(provider, level ?? cdo, "CharmAttachment");
        if (attachment == null) attachment = LoadRef(provider, cdo, "CharmAttachment");
        if (attachment != null)
        {
            entry.Charm = RefAny(attachment, "Charm");
            entry.Animation = RefAny(attachment, "Charm Animation");
            entry.IdleFx = RefAny(attachment, "Idle FXC");
            entry.FireFx = RefAny(attachment, "Fire FXC");
        }
        // Older buddies keep the charm/anim/FX directly on the primary asset.
        if (entry.Charm.Length == 0) entry.Charm = RefAny(cdo, "Charm");
        if (entry.Animation.Length == 0) entry.Animation = RefAny(cdo, "Charm Animation");
        if (entry.IdleFx.Length == 0) entry.IdleFx = RefAny(cdo, "Idle FXC");
        if (entry.FireFx.Length == 0) entry.FireFx = RefAny(cdo, "Fire FXC");
        return entry;
    }

    public static List<FlexEntry> BuildFlexes(IFileProvider provider, IEnumerable<string> paths)
    {
        var result = new List<FlexEntry>();
        foreach (var path in paths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (BuildFlex(provider, path) is { } flex) result.Add(flex);
        }
        return result;
    }

    public static FlexEntry? BuildFlex(IFileProvider provider, string path)
    {
        var cdo = LoadCdo(provider, path);
        if (cdo == null) return null;
        var entry = new FlexEntry { Path = path, Name = ShortName(path), Uuid = UuidOf(cdo) };
        entry.ViewerFx = RefAny(cdo, "ModelViewerFXC");
        var totem = LoadRef(provider, cdo, "Totem");
        entry.Totem = totem?.GetPathName() ?? RefAny(cdo, "Totem");
        if (totem != null)
        {
            entry.Maps = MapCounts(totem, "CharacterAnims");
            entry.MapSlots = MapSlots(totem, "CharacterAnims");
            entry.InspectFx = RefAny(totem, "FXC Inspect");
            if (entry.ViewerFx.Length == 0) entry.ViewerFx = RefAny(totem, "ModelViewerFXC");
            if (entry.Uuid.Length == 0) entry.Uuid = UuidOf(totem);
        }
        var folder = FolderOf(path);
        var prefix = "ShooterGame/Content/" + folder["/Game/".Length..] + "/";
        entry.FolderAnimations = provider.Files.Keys.Count(key =>
            key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            key.Contains("/Anims/", StringComparison.OrdinalIgnoreCase) &&
            key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase));
        return entry;
    }

    public static UObject? LoadAsset(IFileProvider provider, string path) => LoadCdo(provider, path);

    public static string Describe(BuddyEntry entry)
    {
        var parts = new List<string>();
        if (entry.Animation.Length > 0) parts.Add("idle " + ShortName(entry.Animation));
        if (entry.IdleFx.Length > 0) parts.Add("idle FX " + ShortName(entry.IdleFx));
        if (entry.FireFx.Length > 0) parts.Add("fire FX " + ShortName(entry.FireFx));
        return string.Join(" · ", parts);
    }

    public static string Describe(FlexEntry entry)
    {
        var parts = new List<string>();
        if (entry.Maps.Count > 0) parts.Add($"maps {entry.Maps.Count} ({entry.MapSlots.Count} slots)");
        if (entry.FolderAnimations > 0) parts.Add($"{entry.FolderAnimations} anim");
        if (entry.InspectFx.Length > 0) parts.Add("inspect FX " + ShortName(entry.InspectFx));
        if (entry.ViewerFx.Length > 0) parts.Add("viewer FX " + ShortName(entry.ViewerFx));
        return string.Join(" · ", parts);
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

    private static List<string> ClassArray(IFileProvider provider, UObject source, string name)
    {
        var result = new List<string>();
        try
        {
            var raw = RawProperty(source, name);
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

    private static object? RawProperty(UObject? source, string name)
    {
        for (var current = source; current != null; current = current.Template?.Load())
        {
            var value = current.Properties.FirstOrDefault(prop => prop.Name.Text == name)?.Tag?.GenericValue;
            if (value is not null) return value;
        }
        return null;
    }

    private static string RefAny(UObject? obj, string property) => RefPath(RawProperty(obj, property));

    private static string RefPath(object? raw) => raw switch
    {
        FSoftObjectPath soft => soft.AssetPathName.Text is { Length: > 0 } text ? text : soft.ToString(),
        FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name ?? "",
        UObject value => value.GetPathName(),
        _ => "",
    };

    private static Dictionary<string, int> MapCounts(UObject obj, string prefix)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in obj.Properties)
        {
            if (!property.Name.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (property.Tag?.GenericValue is UScriptMap map) result[property.Name.Text] = map.Properties.Count;
        }
        return result;
    }

    private static List<string> MapSlots(UObject obj, string prefix)
    {
        var result = new List<string>();
        foreach (var property in obj.Properties)
        {
            if (!property.Name.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (property.Tag?.GenericValue is not UScriptMap map) continue;
            foreach (var (key, value) in map.Properties)
            {
                var path = RefPath(value?.GenericValue);
                if (path.Length == 0 || path == "None" || path.EndsWith("FP_NullAdd.FP_NullAdd", StringComparison.OrdinalIgnoreCase))
                    continue;
                var slot = key?.GenericValue?.ToString() ?? "";
                var marker = slot.LastIndexOf("::", StringComparison.Ordinal);
                if (marker >= 0) slot = slot[(marker + 2)..];
                result.Add(property.Name.Text + "|" + slot);
            }
        }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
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

    private static string FolderOf(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash > 0 ? path[..slash] : "";
    }

    private static string ShortName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var dot = path.LastIndexOf('.');
        if (dot >= 0) path = path[(dot + 1)..];
        foreach (var suffix in new[] { "_C", "_PrimaryDataAsset", "_PrimaryAsset", "PrimaryAsset" })
            if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                path = path[..^suffix.Length];
        return path.TrimEnd('_');
    }
}
