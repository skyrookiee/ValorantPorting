using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;
using ValorantPorting.Views.Controls;

namespace ValorantPorting.Export;

// Source-derived ability catalog. One row per ability root (130), not one row per model file (100). The root is the
// folder up to and including "Ability_*" (or Glide/Passive); a root can contain more than one primary asset (console,
// gun, multi-part variants). Every row carries UIData name/description/icon, the equippable slot, explicit map slots
// and model status, so effect-only abilities are visible instead of silently absent.
public sealed class AbilityCatalog
{
    public sealed class AbilityRoot
    {
        public string Root = "";
        public string Path = "";
        public string Agent = "";
        public string Key = "";
        public string Name = "";
        public string Description = "";
        public string Icon = "";
        public string Equippable = "";
        public string Slot = "";
        public string Uuid = "";
        public int PrimaryObjects;
        public int ModelFiles;
        public bool HasModel;
        public int MapSlots;
        public int VariantMapSlots;
        public int RowSlots;
        public int RawRowSlots;
        public int TargetSlots;
        public int VariantTargetSlots;
        public int AnimationCount;
        public Dictionary<string, int> MapCounts = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> MapSlotKeys = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> MapSlotTargets = new(StringComparer.OrdinalIgnoreCase);
        public List<string> PrimaryPaths = new();
        public List<string> AnimationPaths = new();
    }

    public static List<AbilityRoot> Build(IFileProvider provider, IReadOnlyList<AnimationItem>? animations = null)
    {
        var records = new List<AbilityRoot>();
        var keys = provider.Files.Keys
            .Where(key => key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
            .Where(key => key[(key.LastIndexOf('/') + 1)..]
                .StartsWith("AbilityPrimaryAsset_", StringComparison.OrdinalIgnoreCase))
            .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var key in keys)
        {
            try
            {
                var objectPath = ObjectPath(key);
                var folder = objectPath[..objectPath.LastIndexOf('/')];
                var rootPath = RootPath(folder);
                var cdo = LoadCdo(provider, objectPath);
                if (cdo == null) continue;

                var ui = UiData(provider, cdo);
                var equippable = SoftClass(provider, cdo, "Equippable");
                var eqCdo = equippable?.ClassDefaultObject.Load();
                var maps = eqCdo == null ? new Dictionary<string, int>() : MapCounts(eqCdo, "CharacterAnims");
                var mapKeys = eqCdo == null ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : MapSlotKeysOf(eqCdo, "CharacterAnims");
                var mapTargets = eqCdo == null ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : MapSlotTargetsOf(eqCdo, "CharacterAnims");
                var modelFiles = provider.Files.Keys.Count(path =>
                    path.StartsWith("ShooterGame/Content/" + rootPath["/Game/".Length..] + "/", StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith("Skelmesh.uasset", StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith("Staticmesh.uasset", StringComparison.OrdinalIgnoreCase)));
                var slot = eqCdo == null ? "" : NameOf(eqCdo, "EquippableSlot");
                var agent = AgentOf(rootPath);
                var anims = animations?
                    .Where(item => item.Folder.Equals(rootPath["/Game/".Length..], StringComparison.OrdinalIgnoreCase) ||
                                   item.Folder.StartsWith(rootPath["/Game/".Length..] + "/", StringComparison.OrdinalIgnoreCase))
                    .Select(item => item.ObjectPath)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList() ?? new List<string>();

                records.Add(new AbilityRoot
                {
                    Root = rootPath,
                    Path = objectPath,
                    Agent = agent,
                    Key = KeyOf(rootPath, slot),
                    Name = ui == null ? "" : TextOf(ui, "DisplayName"),
                    Description = ui == null ? "" : TextOf(ui, "Description"),
                    Icon = ui == null ? "" : RefOf(ui, "DisplayIcon"),
                    Equippable = equippable?.GetPathName() ?? "",
                    Slot = slot,
                    Uuid = RawOf(cdo, "Uuid"),
                    PrimaryObjects = 1,
                    ModelFiles = modelFiles,
                    HasModel = modelFiles > 0,
                    MapSlots = mapKeys.Count,
                    MapCounts = maps,
                    MapSlotKeys = mapKeys,
                    MapSlotTargets = mapTargets,
                    PrimaryPaths = new List<string> { objectPath },
                    AnimationCount = anims.Count,
                    AnimationPaths = anims,
                });
            }
            catch (Exception)
            {
                // A malformed primary asset must not hide the rest of the catalog.
            }
        }

        // Group by root. Prefer a representative with a UIData name/model and keep all primary paths/variants.
        return records
            .GroupBy(record => record.Root, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var ordered = group
                    .OrderByDescending(record => !string.IsNullOrEmpty(record.Name))
                    .ThenByDescending(record => record.HasModel)
                    .ThenBy(record => record.Path, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var best = ordered[0];
                best.PrimaryObjects = ordered.Count;
                best.PrimaryPaths = ordered.Select(record => record.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                best.ModelFiles = ordered.Max(record => record.ModelFiles);
                best.HasModel = best.ModelFiles > 0;
                var unionTargets = ordered.SelectMany(record => record.MapSlotTargets)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var unionSlots = ordered.SelectMany(record => record.MapSlotKeys)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                // Match the audit's root-deduplicated count: the first source row represents the root; variants are
                // reported separately so console/gun extras are visible without inflating the main row.
                var representative = ordered.OrderBy(record => record.Path, StringComparer.OrdinalIgnoreCase).First();
                best.MapSlots = representative.MapSlotKeys.Count;
                best.MapCounts = representative.MapCounts;
                best.VariantMapSlots = unionSlots.Count;
                best.RowSlots = ordered.Sum(record => record.MapSlotKeys.Count);
                best.RawRowSlots = ordered.Sum(record => record.MapCounts.Values.Sum());
                best.TargetSlots = representative.MapSlotTargets.Count;
                best.VariantTargetSlots = unionTargets.Count;
                best.MapSlotTargets = unionTargets;
                best.AnimationCount = ordered.Max(record => record.AnimationCount);
                best.AnimationPaths = ordered.SelectMany(record => record.AnimationPaths)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                best.MapCounts = ordered.OrderByDescending(record => record.MapSlots).First().MapCounts;
                if (string.IsNullOrEmpty(best.Name)) best.Name = best.Root[(best.Root.LastIndexOf('/') + 1)..];
                return best;
            })
            .OrderBy(record => record.Agent, StringComparer.OrdinalIgnoreCase)
            .ThenBy(record => KeyOrder(record.Key))
            .ThenBy(record => record.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string ObjectPath(string file) =>
        "/Game/" + file["ShooterGame/Content/".Length..^".uasset".Length];

    private static string RootPath(string folder)
    {
        var parts = folder.Split('/');
        for (var i = 0; i < parts.Length; i++)
            if (parts[i].StartsWith("Ability_", StringComparison.OrdinalIgnoreCase))
                return string.Join('/', parts.Take(i + 1));
        return folder;
    }

    private static string AgentOf(string root)
    {
        var parts = root.Split('/');
        var i = Array.IndexOf(parts, "Characters");
        return i >= 0 && parts.Length > i + 1 ? parts[i + 1] : "";
    }

    private static string KeyOf(string root, string slot)
    {
        var name = root[(root.LastIndexOf('/') + 1)..];
        if (name.StartsWith("Ability_", StringComparison.OrdinalIgnoreCase)) name = name["Ability_".Length..];
        return name switch
        {
            "Q" => "Q", "E" => "E", "4" => "C", "X" => "X",
            "Q_Secondary" => "Q", "Passive" => "P",
            _ => slot switch
            {
                "EAresItemSlot::Ability1" => "Q",
                "EAresItemSlot::Ability2" => "E",
                "EAresItemSlot::Grenade" or "EAresItemSlot::GrenadeAbility" => "C",
                "EAresItemSlot::Ultimate" => "X",
                "EAresItemSlot::Passive" => "P",
                _ => "",
            },
        };
    }

    private static int KeyOrder(string key) => key switch { "Q" => 0, "E" => 1, "C" => 2, "X" => 3, "P" => 4, _ => 9 };

    private static UObject? LoadCdo(IFileProvider provider, string path)
    {
        try
        {
            var slash = path.LastIndexOf('/');
            var dot = path.LastIndexOf('.');
            var objectPath = dot > slash ? path : path + "." + path[(slash + 1)..];
            if (provider.LoadPackageObject<UBlueprintGeneratedClass>(objectPath + "_C") is { } cls)
                return cls.ClassDefaultObject.Load();
            return provider.LoadPackageObject(objectPath);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static UObject? UiData(IFileProvider provider, UObject asset)
    {
        try
        {
            if (asset.TryGetValue(out UBlueprintGeneratedClass hard, "UIData")) return hard.ClassDefaultObject.Load();
            if (asset.TryGetValue(out FSoftObjectPath soft, "UIData") &&
                soft.TryLoad(provider, out UBlueprintGeneratedClass cls)) return cls.ClassDefaultObject.Load();
        }
        catch (Exception) { }
        return null;
    }

    private static UBlueprintGeneratedClass? SoftClass(IFileProvider provider, UObject asset, string property)
    {
        try
        {
            if (asset.TryGetValue(out UBlueprintGeneratedClass hard, property)) return hard;
            if (asset.TryGetValue(out FSoftObjectPath soft, property) &&
                soft.TryLoad(provider, out UBlueprintGeneratedClass cls)) return cls;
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

    private static string NameOf(UObject obj, string property)
    {
        try
        {
            if (obj.TryGetValue(out FName name, property)) return name.Text;
            if (obj.TryGetValue(out string value, property)) return value;
        }
        catch (Exception) { }
        return "";
    }

    private static string RefOf(UObject obj, string property)
    {
        try
        {
            if (obj.TryGetValue(out FSoftObjectPath soft, property)) return soft.AssetPathName.Text;
            if (obj.TryGetValue(out FPackageIndex index, property)) return index.ResolvedObject?.GetPathName() ?? index.Name;
            if (obj.TryGetValue(out UObject value, property)) return value.GetPathName();
        }
        catch (Exception) { }
        return "";
    }

    private static string RawOf(UObject obj, string property)
    {
        try
        {
            var value = obj.Properties.FirstOrDefault(prop => prop.Name.Text == property)?.Tag?.GenericValue;
            return value?.ToString() ?? "";
        }
        catch (Exception) { return ""; }
    }

    private static string RefPath(object? value) => value switch
    {
        FSoftObjectPath soft => soft.AssetPathName.Text,
        FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name,
        UObject obj => obj.GetPathName(),
        _ => "",
    };

    private static HashSet<string> MapSlotKeysOf(UObject obj, string prefix)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var property in obj.Properties)
            {
                if (!property.Name.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (property.Tag?.GenericValue is not UScriptMap map) continue;
                foreach (var (key, mapValue) in map.Properties)
                {
                    var path = RefPath(mapValue?.GenericValue);
                    if (string.IsNullOrEmpty(path) || path == "None" ||
                        path.EndsWith("FP_NullAdd.FP_NullAdd", StringComparison.OrdinalIgnoreCase)) continue;
                    var slot = key?.GenericValue?.ToString() ?? "";
                    const string marker = "/Script/ShooterGame.";
                    var index = slot.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
                    if (index >= 0) slot = slot[(index + marker.Length)..];
                    slot = slot.Trim('\'');
                    var dot = slot.LastIndexOf('.');
                    if (dot >= 0) slot = slot[(dot + 1)..];
                    slot = slot.Trim('\'');
                    if (slot.Length > 0) result.Add(property.Name.Text + "|" + slot);
                }
            }
        }
        catch (Exception) { }
        return result;
    }

    private static HashSet<string> MapSlotTargetsOf(UObject obj, string prefix)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var property in obj.Properties)
            {
                if (!property.Name.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (property.Tag?.GenericValue is not UScriptMap map) continue;
                foreach (var (_, mapValue) in map.Properties)
                {
                    var path = RefPath(mapValue?.GenericValue);
                    if (string.IsNullOrEmpty(path) || path == "None" ||
                        path.EndsWith("FP_NullAdd.FP_NullAdd", StringComparison.OrdinalIgnoreCase)) continue;
                    result.Add(path);
                }
            }
        }
        catch (Exception) { }
        return result;
    }

    private static Dictionary<string, int> MapCounts(UObject obj, string prefix)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var property in obj.Properties)
            {
                if (!property.Name.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (property.Tag?.GenericValue is not UScriptMap map) continue;
                result[property.Name.Text] = map.Properties.Count;
            }
        }
        catch (Exception) { }
        return result;
    }
}

