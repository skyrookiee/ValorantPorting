using System;
using System.Collections.Generic;
using System.Linq;
using ValorantPorting.Views.Controls;

namespace ValorantPorting.Export;

// In game a weapon action is played by two skeletons: the arms (FP viewmodel or TP body) and the gun's own skeleton
// (magazine, charging handle, trigger, ...). Riot names the pair by swapping the first token:
//   FP_Core_AK_S0_Reload       -> GN_Core_AK_S0_Reload
//   TP_Core_AK_S0_Reload_UB/LB -> GNTP_Core_AK_S0_Reload
// A clip can be skin-specific (FP_Core_AK_Afterglow_Reload_Montage) while the gun uses the base action clip
// (GN_Core_AK_S0_Reload), so the exact pair is tried first and the base S0 action second. Not every arm clip has a
// gun counterpart (idle, inspect, gun down, AK 3P equip/fire), so the pair is optional.
public static class AnimationPairs
{
    // The exact gun clip an arm clip pairs with, by name; null when the name isn't an FP/TP clip.
    public static string? GunClipName(string armClip)
    {
        if (armClip.StartsWith("FP_", StringComparison.OrdinalIgnoreCase))
            return "GN_" + armClip[3..];
        if (armClip.StartsWith("TP_", StringComparison.OrdinalIgnoreCase))
        {
            var stem = armClip.EndsWith("_UB", StringComparison.OrdinalIgnoreCase) ||
                       armClip.EndsWith("_LB", StringComparison.OrdinalIgnoreCase)
                ? armClip[..^3]
                : armClip;
            return "GNTP_" + stem[3..];
        }
        return null;
    }

    // The gun clip from the available names: exact pair first, then the base S0 clip for the same weapon/action.
    public static string? ResolveGunClip(string armClip, IReadOnlySet<string> available)
    {
        if (GunClipName(armClip) is { } exact && available.Contains(exact))
            return exact;

        var parts = armClip.Split('_');
        if (parts.Length < 3) return null;
        var prefix = parts[0].ToUpperInvariant() switch
        {
            "FP" => "GN",
            "TP" => "GNTP",
            _ => null
        };
        if (prefix is null) return null;

        // Core clips use FP_Core_<weapon>_...; a few older clips use FP_<weapon>_... (FP_Boltsniper_MP_...).
        string weapon;
        int actionStart;
        if (parts[1].Equals("Core", StringComparison.OrdinalIgnoreCase))
        {
            if (parts.Length < 4) return null;
            weapon = parts[2];
            actionStart = 3;
        }
        else if (WeaponFamilies.Contains(parts[1]))
        {
            weapon = parts[1];
            actionStart = 2;
        }
        else
        {
            return null;
        }

        // The action is the last known action token (skin/level words follow it: _Montage, _Lv3, _Cosmetic, _Loop).
        var action = parts.Skip(actionStart).Reverse().FirstOrDefault(part => GunActions.Contains(part, StringComparer.OrdinalIgnoreCase));
        if (action is null) return null;
        var baseName = $"{prefix}_Core_{weapon}_S0_{action}";
        return available.Contains(baseName) ? baseName : null;
    }

    // The matching animation list entry, if the game files have it.
    public static AnimationItem? GunClipFor(AnimationItem arm, IEnumerable<AnimationItem> animations)
    {
        var items = animations as IList<AnimationItem> ?? animations.ToList();
        var names = items.Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (ResolveGunClip(arm.Name, names) is not { } name) return null;
        return items.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    // Labels every arm/gun pair with the evidence that selected it. The pair is still name-derived (the pak has no
    // arm-to-gun edge), but exact-name and base-S0 fallback are now distinguishable instead of an unlabeled guess.
    public static void LabelPairs(IList<AnimationItem> items)
    {
        var names = items.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (item.PairingEvidence.Length > 0) continue;
            if (ResolveGunClip(item.Name, names) is not { } gun)
            {
                if (IsOneShot(item.Name)) item.SetPairingEvidence("gun pair: none (name)");
                continue;
            }
            var exact = GunClipName(item.Name);
            item.SetPairingEvidence(string.Equals(exact, gun, StringComparison.OrdinalIgnoreCase)
                ? "gun pair: exact name"
                : "gun pair: base S0 name");
        }
    }

    // A one-shot action clip (Fire/Reload/Equip/Inspect): the class that can have an arm + gun pair.
    public static bool IsOneShot(string name) =>
        OneShotActions.Any(action => name.Contains("_" + action, StringComparison.OrdinalIgnoreCase));

    private static readonly string[] OneShotActions = ["Fire", "Reload", "Equip", "Inspect"];

    private static readonly HashSet<string> WeaponFamilies = new(StringComparer.OrdinalIgnoreCase)
    {
        "AK", "AutoPistol", "AutoShotgun", "BasePistol", "BattleRifle", "Boltsniper", "Burst", "Carbine", "Compact",
        "DMR", "Doublesniper", "Leversniper", "LMG", "Luger", "Melee", "MP5", "Pistol", "PumpShotgun", "Shotgun", "SMG",
        "Sniper", "Vector"
    };

    private static readonly string[] GunActions =
    [
        "EquipFast", "Equip", "FireZoomed", "FireAdd", "Fire", "ReloadEmpty", "Reload",
        "InspectLoop", "InspectIn", "Inspect", "IdleCosmetic", "IdleAdd", "IdlePose", "Idle",
        "GunDown", "AimOffset", "Aim"
    ];
}
