using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;

namespace ValorantPorting.Export;

// Source-derived agent roster. The CharacterDataAsset -> UIData chain is authoritative:
//   UIData.Abilities is a TMap<ECharacterAbilitySlot, UIData*> (4 entries for 20 agents, 5 for the 10 with a passive).
//   Character PC StartingEquippableClasses is the executable slot list (6 for 20, 7 for 9, 8 for 1).
// The Abilities tab is model-driven; this catalog keeps the roster complete even when an ability has no mesh.
public sealed class AgentCatalog
{
    public sealed class AbilityEntry
    {
        public string Slot = "";     // ECharacterAbilitySlot::Ability1 / Ability2 / Grenade / Ultimate / Passive
        public string Key = "";      // Q / E / C / X / P
        public string Name = "";
        public string Description = "";
        public string Icon = "";
        public string UIDataPath = "";
    }

    public sealed class AgentEntry
    {
        public string Path = "";
        public string Codename = "";
        public string Name = "";
        public string Description = "";
        public string Role = "";
        public string RoleName = "";
        public string DisplayIcon = "";
        public string FullPortrait = "";
        public string Background = "";
        public string SelectFxc = "";
        public string Performance = "";
        public string Uuid = "";
        public List<string> Tags = new();
        public bool Playable;
        public bool AvailableForTest;
        public bool BaseContent;
        public List<string> StartingEquippables = new();
        public List<AbilityEntry> Abilities = new();

        // Filled by the caller after joining the model catalog (AbilityCatalog): 130 roots are model/effect-only.
        public int ModelRoots;
        public int EffectOnlyRoots;
        public bool HasNoModelRoots => ModelRoots == 0;
    }

    public static List<AgentEntry> BuildAll(IFileProvider provider, IEnumerable<string> characterPaths)
    {
        var agents = new List<AgentEntry>();
        foreach (var path in characterPaths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (BuildOne(provider, path) is { } agent) agents.Add(agent);
        }
        return agents;
    }

    public static AgentEntry? BuildOne(IFileProvider provider, string path)
    {
        var asset = LoadCdo(provider, path);
        if (asset == null) return null;
        var agent = new AgentEntry
        {
            Path = path,
            Codename = NameOf(asset, "DeveloperName"),
            Name = NameOf(asset, "ShippingName"),
            Role = RefOf(asset, "Role"),
            FullPortrait = RefOf(asset, "FullPortrait"),
            Background = RefOf(asset, "CharacterBackground"),
            SelectFxc = RefOf(asset, "CharacterSelectFXC"),
            Performance = RefOf(asset, "IntendedCharacterPerformance"),
            Uuid = UuidOf(asset),
            Playable = BoolOf(asset, "bIsPlayableCharacter"),
            AvailableForTest = BoolOf(asset, "bAvailableForTest"),
            BaseContent = BoolOf(asset, "bBaseContent"),
        };
        if (string.IsNullOrEmpty(agent.Name)) agent.Name = agent.Codename;
        if (string.IsNullOrEmpty(agent.Codename)) agent.Codename = ShortName(path);
        agent.RoleName = RoleLabel(agent.Role);

        var ui = LoadRef(provider, asset, "UIData");
        if (ui != null)
        {
            agent.Name = TextOf(ui, "DisplayName") is { Length: > 0 } name ? name : agent.Name;
            agent.Description = TextOf(ui, "Description");
            agent.DisplayIcon = RefAny(ui, "DisplayIcon");
            agent.Tags = ArrayText(ui, "CharacterTags");
            agent.Abilities = AbilitiesOf(provider, ui);
        }

        var character = LoadRef(provider, asset, "Character");
        if (character != null)
            agent.StartingEquippables = ClassNames(character, "StartingEquippableClasses");
        return agent;
    }

    // Joins the roster to the model catalog so an agent whose abilities are entirely particle/shader-driven is labeled
    // "effects only" instead of appearing to have missing meshes.
    public static void JoinModels(List<AgentEntry> agents, IReadOnlyList<AbilityCatalog.AbilityRoot> roots)
    {
        foreach (var agent in agents)
        {
            var mine = roots.Where(root =>
                root.Agent.Equals(agent.Codename, StringComparison.OrdinalIgnoreCase)).ToList();
            agent.ModelRoots = mine.Count(root => root.HasModel);
            agent.EffectOnlyRoots = mine.Count(root => !root.HasModel);
            // The primary-asset catalog already resolved display names/descriptions for all 130 roots; use it as the
            // second source when a subobject lookup did not carry the property.
            foreach (var ability in agent.Abilities)
            {
                var root = mine.FirstOrDefault(item =>
                    item.Key.Equals(ability.Key, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrEmpty(item.Name));
                if (root == null) continue;
                if (ability.Name.Length == 0) ability.Name = root.Name;
                if (ability.Description.Length == 0) ability.Description = root.Description;
                if (ability.Icon.Length == 0) ability.Icon = root.Icon;
                if (ability.UIDataPath.Length == 0) ability.UIDataPath = root.Path;
            }
        }
    }

    private static readonly ConditionalWeakTable<IFileProvider, Dictionary<string, string>> UiDataPackageCache = new();

    private static Dictionary<string, string> UiDataPackages(IFileProvider provider) =>
        UiDataPackageCache.GetValue(provider, source =>
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in source.Files.Keys)
            {
                if (!key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)) continue;
                var slash = key.LastIndexOf('/');
                var file = slash >= 0 ? key[(slash + 1)..] : key;
                if (!file.Contains("UIData_", StringComparison.OrdinalIgnoreCase)) continue;
                map.TryAdd(file[..^".uasset".Length], AssetIndex.NormalizePackagePath(key));
            }
            return map;
        });

    private static UObject? TryLoadObject(IFileProvider provider, string objectPath)
    {
        try
        {
            var obj = provider.LoadPackageObject(objectPath);
            return obj is UBlueprintGeneratedClass cls ? cls.ClassDefaultObject.Load() : obj;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string AssetNameFromSubobject(string subobject)
    {
        var name = subobject;
        var colon = name.LastIndexOf(':');
        if (colon >= 0) name = name[(colon + 1)..];
        name = name.Trim();
        var underscore = name.LastIndexOf('_');
        if (underscore > 0 && int.TryParse(name[(underscore + 1)..], out _))
            name = name[..underscore];
        if (name.EndsWith("_C", StringComparison.OrdinalIgnoreCase))
            name = name[..^2];
        return name;
    }

    private static string AssetNameFromClass(string classText)
    {
        var name = classText;
        var dot = name.LastIndexOf('.');
        if (dot >= 0) name = name[(dot + 1)..];
        if (name.EndsWith("_C", StringComparison.OrdinalIgnoreCase))
            name = name[..^2];
        return name.Contains("UIData_", StringComparison.OrdinalIgnoreCase) ? name : "";
    }

    private static List<AbilityEntry> AbilitiesOf(IFileProvider provider, UObject ui)
    {
        var result = new List<AbilityEntry>();
        try
        {
            foreach (var property in ui.Properties)
            {
                if (property.Name.Text != "Abilities") continue;
                if (property.Tag?.GenericValue is not UScriptMap map) continue;
                foreach (var (mapKey, mapValue) in map.Properties)
                {
                    var slot = mapKey?.GenericValue?.ToString() ?? "";
                    var marker = slot.LastIndexOf("::", StringComparison.Ordinal);
                    if (marker >= 0) slot = slot[(marker + 2)..];
                    var entry = new AbilityEntry
                    {
                        Slot = slot,
                        Key = SlotKey(slot),
                    };
                    // Values are subobjects of the agent UIData CDO. Their subobject name can be a stale alias
                    // (Breach's Grenade slot points at UIData_Breach_Q_Flash_C_0 but its class is
                    // UIData_Breach_4_FusionBlast_C), so resolve by the loaded object's class name, not the alias.
                    var raw = mapValue?.GenericValue switch
                    {
                        FPackageIndex index => new { Index = index, Object = TryLoad(index) },
                        _ => null,
                    };
                    var alias = raw?.Index.Name ?? mapValue?.GenericValue?.ToString() ?? "";
                    var classText = raw?.Object?.ExportType ?? "";
                    var assetName = UiDataAssetName(classText, alias);
                    if (assetName.Length > 0 && UiDataPackages(provider).TryGetValue(assetName, out var package))
                    {
                        var uiPath = package + "." + assetName + "_C";
                        var abilityUi = TryLoadObject(provider, uiPath);
                        if (abilityUi != null)
                        {
                            entry.UIDataPath = uiPath;
                            entry.Name = TextOf(abilityUi, "DisplayName");
                            entry.Description = TextOf(abilityUi, "Description");
                            entry.Icon = RefAny(abilityUi, "DisplayIcon");
                        }
                    }
                    if (entry.UIDataPath.Length == 0 && raw?.Object != null)
                    {
                        entry.UIDataPath = raw.Object.GetPathName();
                        entry.Name = TextOf(raw.Object, "DisplayName");
                        entry.Description = TextOf(raw.Object, "Description");
                        entry.Icon = RefAny(raw.Object, "DisplayIcon");
                    }
                    if (entry.UIDataPath.Length == 0)
                    {
                        entry.UIDataPath = raw?.Index.ResolvedObject?.GetPathName() ?? alias;
                    }
                    if (entry.Name.Length == 0) entry.Name = ShortName(entry.UIDataPath);
                    if (entry.Key.Length == 0) entry.Key = KeyFromUidName(entry.UIDataPath);
                    result.Add(entry);
                }
            }
        }
        catch (Exception)
        {
            // A malformed ability map leaves the roster at whatever was read; never fabricate rows.
        }
        return result
            .OrderBy(entry => KeyOrder(entry.Key))
            .ThenBy(entry => entry.Slot, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string SlotKey(string slot) => slot switch
    {
        "Ability1" => "Q",
        "Ability2" => "E",
        "Grenade" => "C",
        "Ultimate" => "X",
        "Passive" => "P",
        _ => "",
    };

    // Resolves a UIData.Abilities map value to its asset name. The loaded class is authoritative because subobject
    // aliases are reused across slots (Breach's Grenade alias is UIData_Breach_Q_Flash_C_0).
    public static string UiDataAssetName(string classText, string alias)
    {
        var name = AssetNameFromClass(classText);
        return name.Length > 0 ? name : AssetNameFromSubobject(alias);
    }

    private static int KeyOrder(string key) => key switch { "Q" => 0, "E" => 1, "C" => 2, "X" => 3, "P" => 4, _ => 9 };

    // Fallback for older rows whose map value is only a name like UIData_Wushu_Q_C_0.
    private static string KeyFromUidName(string path)
    {
        var name = ShortName(path);
        foreach (var key in new[] { "Q", "E", "C", "X" })
            if (name.Contains("_" + key + "_", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith("_" + key, StringComparison.OrdinalIgnoreCase))
                return key;
        if (path.Contains("Passive", StringComparison.OrdinalIgnoreCase)) return "P";
        return "";
    }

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

    private static UObject? LoadRef(IFileProvider provider, UObject asset, string property)
    {
        try
        {
            if (asset.TryGetValue(out UBlueprintGeneratedClass hard, property))
                return hard.ClassDefaultObject.Load();
            if (asset.TryGetValue(out FSoftObjectPath soft, property) &&
                soft.TryLoad(provider, out UBlueprintGeneratedClass cls))
                return cls.ClassDefaultObject.Load();
            if (asset.TryGetValue(out UObject obj, property)) return obj;
        }
        catch (Exception) { }
        return null;
    }

    private static UObject? TryLoad(FPackageIndex index)
    {
        try { return index.Load(); }
        catch (Exception) { return null; }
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

    private static bool BoolOf(UObject obj, string property)
    {
        try { return obj.TryGetValue(out bool value, property) && value; }
        catch (Exception) { return false; }
    }

    private static string UuidOf(UObject obj)
    {
        try
        {
            var value = obj.Properties.FirstOrDefault(prop => prop.Name.Text == "Uuid")?.Tag?.GenericValue;
            var text = value?.ToString() ?? "";
            return text.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        }
        catch (Exception) { return ""; }
    }

    private static string RefOf(UObject obj, string property) => RefText(obj, property, true);

    // DisplayIcon is a hard FPackageIndex on many agent/ability UIData assets; newer items may use a soft path.
    private static string RefAny(UObject obj, string property)
    {
        try
        {
            if (obj.TryGetValue(out FSoftObjectPath soft, property)) return soft.AssetPathName.Text;
            if (obj.TryGetValue(out FPackageIndex index, property))
                return index.ResolvedObject?.GetPathName() ?? index.Name ?? "";
            if (obj.TryGetValue(out UObject objValue, property)) return objValue.GetPathName();
        }
        catch (Exception) { }
        return "";
    }

    private static string RefText(UObject obj, string property, bool allowHard = false)
    {
        try
        {
            if (obj.TryGetValue(out FSoftObjectPath soft, property)) return soft.AssetPathName.Text;
            if (allowHard && obj.TryGetValue(out UObject hard, property)) return hard.GetPathName();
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

    private static List<string> ClassNames(UObject obj, string property)
    {
        var result = new List<string>();
        try
        {
            if (!obj.TryGetValue(out UScriptArray array, property)) return result;
            foreach (var item in array.Properties)
            {
                if (item?.GenericValue is not FPackageIndex index) continue;
                var cls = TryLoad(index);
                var name = cls?.Name ?? index.Name ?? "";
                if (name.EndsWith("_C", StringComparison.OrdinalIgnoreCase)) name = name[..^2];
                if (name.Length > 0) result.Add(name);
            }
        }
        catch (Exception) { }
        return result;
    }

    private static string ShortName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var dot = path.LastIndexOf('.');
        if (dot >= 0) path = path[(dot + 1)..];
        return path.TrimEnd('_');
    }

    private static string RoleLabel(string path)
    {
        var name = ShortName(path);
        foreach (var suffix in new[] { "_C", "_PrimaryDataAsset", "_PrimaryAsset" })
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                name = name[..^suffix.Length];
        return name.Replace('_', ' ');
    }
}
