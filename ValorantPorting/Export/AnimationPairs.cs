using System;
using System.Collections.Generic;
using System.Linq;
using ValorantPorting.Views.Controls;

namespace ValorantPorting.Export;

// In game a first-person weapon action is two skeletons playing together: the FP arm clip on the viewmodel and a
// separate GN clip on the gun's own skeleton (magazine, charging handle, trigger, ...). Riot names the pair by
// swapping the first token: FP_Core_AK_S0_Reload -> GN_Core_AK_S0_Reload. Not every FP clip has a GN counterpart
// (idle, inspect, gun down), so the pair is optional.
public static class AnimationPairs
{
    // The gun clip a first-person arm clip pairs with, by name; null when the name isn't a first-person clip.
    public static string? GunClipName(string firstPersonClip)
    {
        if (!firstPersonClip.StartsWith("FP_", StringComparison.OrdinalIgnoreCase)) return null;
        return "GN_" + firstPersonClip[3..];
    }

    // The matching animation list entry, if the game files have it.
    public static AnimationItem? GunClipFor(AnimationItem firstPerson, IEnumerable<AnimationItem> animations)
    {
        if (GunClipName(firstPerson.Name) is not { } name) return null;
        return animations.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }
}
