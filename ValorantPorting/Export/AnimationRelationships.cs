using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;

namespace ValorantPorting.Export;

// Reads the game's own animation-slot maps instead of inferring compatibility from names.
//
// Agents expose AnimsFace3P / AnimsLowerBody3P on AnimationState_GEN_VARIABLE. Weapons expose CharacterAnims1P,
// CharacterAnimsUpperBody3P, CharacterAnimsAltModeUpperBody3P, CharacterAnimsLowerBody3P and alt-mode variants on the
// weapon CDO. The maps are explicit source relationships and are used as the first compatibility authority.
public static class AnimationRelationships
{
    public sealed class Entry
    {
        public string Map = "";
        public string Slot = "";
        public string ObjectPath = "";
        public string ClassName = "";
    }

    public sealed class Result
    {
        public string Owner = "";
        public string OwnerType = "";
        public string Source = "";
        public List<Entry> Entries = new();
        public List<string> AnimClasses = new();

        public string Summary
        {
            get
            {
                if (Entries.Count == 0) return "";
                var groups = Entries.GroupBy(entry => entry.Map)
                    .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(group => ShortMap(group.Key) + " " + group.Count());
                return $"{Entries.Count} explicit slot{(Entries.Count == 1 ? "" : "s")}: " + string.Join("  |  ", groups);
            }
        }

        public string Details => Entries.Count == 0
            ? ""
            : string.Join(Environment.NewLine,
                Entries.OrderBy(entry => entry.Map, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(entry => entry.Slot, StringComparer.OrdinalIgnoreCase)
                    .Select(entry => entry.Map + " / " + entry.Slot + " -> " + entry.ObjectPath));
    }

    private static string ShortMap(string map) => map switch
    {
        "CharacterAnims1P" => "1P",
        "CharacterAnimsAltmode1P" => "1P alt",
        "CharacterAnimsUpperBody3P" => "UB 3P",
        "CharacterAnimsAltModeUpperBody3P" => "UB 3P alt",
        "CharacterAnimsLowerBody3P" => "LB 3P",
        "CharacterAnimsAltModeLowerBody3P" => "LB 3P alt",
        "AnimsFace3P" => "face",
        "AnimsLowerBody3P" => "lower body",
        _ => map,
    };

    private static readonly ConcurrentDictionary<string, Result?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Result? ForAgent(IFileProvider provider, string agentPath)
    {
        if (string.IsNullOrWhiteSpace(agentPath)) return null;
        return Cache.GetOrAdd("agent|" + agentPath, _ => LoadAgent(provider, agentPath));
    }

    public static Result? ForWeapon(IFileProvider provider, string skinPath)
    {
        if (string.IsNullOrWhiteSpace(skinPath)) return null;
        return Cache.GetOrAdd("weapon|" + skinPath, _ => LoadWeapon(provider, skinPath));
    }

    // Ability primary asset -> Equippable -> CharacterAnims* maps. The source path is the AbilityPrimaryAsset object,
    // not a model folder; the catalog keeps it so the UI can show explicit slot evidence for an ability row.
    public static Result? ForAbility(IFileProvider provider, string abilityPath)
    {
        if (string.IsNullOrWhiteSpace(abilityPath)) return null;
        return Cache.GetOrAdd("ability|" + abilityPath, _ => LoadAbility(provider, abilityPath));
    }

    // Totem primary asset -> Totem equippable -> CharacterAnims* maps.
    public static Result? ForTotem(IFileProvider provider, string totemPath)
    {
        if (string.IsNullOrWhiteSpace(totemPath)) return null;
        return Cache.GetOrAdd("totem|" + totemPath, _ => LoadTotem(provider, totemPath));
    }

    private static Result? LoadAgent(IFileProvider provider, string agentPath)
    {
        try
        {
            var agentClass = provider.LoadPackageObject<UBlueprintGeneratedClass>(agentPath + "_C");
            var agentCdo = agentClass?.ClassDefaultObject.Load();
            if (agentCdo == null) return null;
            if (!agentCdo.TryGetValue(out FSoftObjectPath characterPath, "Character")) return null;
            if (!characterPath.TryLoad(provider, out UBlueprintGeneratedClass? characterClass) || characterClass == null)
                return null;
            var characterCdo = characterClass.ClassDefaultObject.Load();
            if (characterCdo == null) return null;

            var package = characterClass.GetPathName();
            package = package[..package.LastIndexOf('.')];
            var exports = provider.LoadPackage(package).GetExports().ToList();
            var state = exports.FirstOrDefault(export => export.Name == "AnimationState_GEN_VARIABLE");
            var result = new Result
            {
                Owner = agentPath,
                OwnerType = "agent",
                Source = characterClass.GetPathName(),
            };
            if (state != null) ReadMaps(state, "Anims", result);
            foreach (var name in new[]
                     {
                         "CharacterMesh0", "CosmeticCharacterMesh3P", "PawnMesh1P", "CosmeticCharacterMesh1P",
                     })
            {
                var component = exports.FirstOrDefault(export => export.Name == name);
                if (component?.GetOrDefault<FPackageIndex>("AnimClass") is { IsNull: false } animClass)
                {
                    var path = animClass.ResolvedObject?.GetPathName() ?? animClass.Name;
                    if (!string.IsNullOrEmpty(path)) result.AnimClasses.Add(path);
                }
            }
            result.AnimClasses = result.AnimClasses.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return result.Entries.Count > 0 || result.AnimClasses.Count > 0 ? result : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Result? LoadWeapon(IFileProvider provider, string skinPath)
    {
        try
        {
            var skinClass = provider.LoadPackageObject<UBlueprintGeneratedClass>(skinPath + "_C");
            var skinCdo = skinClass?.ClassDefaultObject.Load();
            if (skinCdo == null) return null;
            if (!skinCdo.TryGetValue(out FSoftObjectPath equippablePath, "Equippable")) return null;
            if (!equippablePath.TryLoad(provider, out UBlueprintGeneratedClass? equippableClass) || equippableClass == null)
                return null;
            var equippableCdo = equippableClass.ClassDefaultObject.Load();
            if (equippableCdo == null) return null;

            // Skin -> primary asset -> weapon class. Some skins point straight at the weapon class.
            if (!equippableCdo.Properties.Any(property =>
                    property.Name.Text.StartsWith("CharacterAnims", StringComparison.OrdinalIgnoreCase)) &&
                equippableCdo.TryGetValue(out FSoftObjectPath weaponPath, "Equippable") &&
                weaponPath.TryLoad(provider, out UBlueprintGeneratedClass? weaponClass) &&
                weaponClass != null)
            {
                equippableClass = weaponClass;
                equippableCdo = weaponClass.ClassDefaultObject.Load();
                if (equippableCdo == null) return null;
            }

            var result = new Result
            {
                Owner = skinPath,
                OwnerType = "weapon",
                Source = equippableClass.GetPathName(),
            };
            ReadMaps(equippableCdo, "CharacterAnims", result);
            return result.Entries.Count > 0 ? result : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Result? LoadAbility(IFileProvider provider, string abilityPath)
    {
        try
        {
            var cdo = LoadCdo(provider, abilityPath);
            if (cdo == null) return null;
            var equippable = SoftClass(provider, cdo, "Equippable");
            var eqCdo = equippable?.ClassDefaultObject.Load();
            if (eqCdo == null) return null;
            var result = new Result
            {
                Owner = abilityPath,
                OwnerType = "ability",
                Source = equippable.GetPathName(),
            };
            ReadMaps(eqCdo, "CharacterAnims", result);
            return result.Entries.Count > 0 ? result : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Result? LoadTotem(IFileProvider provider, string totemPath)
    {
        try
        {
            var cdo = LoadCdo(provider, totemPath);
            if (cdo == null) return null;
            var totem = SoftClass(provider, cdo, "Totem");
            var totemCdo = totem?.ClassDefaultObject.Load();
            if (totemCdo == null) return null;
            var result = new Result
            {
                Owner = totemPath,
                OwnerType = "totem",
                Source = totem.GetPathName(),
            };
            ReadMaps(totemCdo, "CharacterAnims", result);
            return result.Entries.Count > 0 ? result : null;
        }
        catch (Exception)
        {
            return null;
        }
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

    private static void ReadMaps(UObject owner, string prefix, Result result)
    {
        foreach (var property in owner.Properties)
        {
            if (!property.Name.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (property.Tag?.GenericValue is not UScriptMap map) continue;
            foreach (var (mapKey, mapValue) in map.Properties)
            {
                var slot = mapKey.GenericValue switch
                {
                    FName name => name.Text,
                    _ => mapKey.GenericValue?.ToString() ?? "",
                };
                slot = CleanSlot(slot);
                var path = RefPath(mapValue?.GenericValue);
                if (string.IsNullOrEmpty(slot) || string.IsNullOrEmpty(path)) continue;
                result.Entries.Add(new Entry
                {
                    Map = property.Name.Text,
                    Slot = slot,
                    ObjectPath = path,
                });
            }
        }
    }

    // Map keys are serialized as Class'/Script/ShooterGame.IdleBaseAnimSlot1P'; keep the readable slot name.
    private static string CleanSlot(string slot)
    {
        const string marker = "/Script/ShooterGame.";
        var index = slot.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index >= 0) slot = slot[(index + marker.Length)..];
        slot = slot.Trim('\'');
        var dot = slot.LastIndexOf('.');
        if (dot >= 0) slot = slot[(dot + 1)..];
        return slot.Trim('\'');
    }

    private static string? RefPath(object? value) => value switch
    {
        FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name,
        FSoftObjectPath soft => soft.AssetPathName.Text,
        UObject obj => obj.GetPathName(),
        _ => null,
    };
}
