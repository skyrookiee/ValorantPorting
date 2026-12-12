using System;
using System.Collections.Generic;
using System.Linq;

namespace ValorantPorting.Export;

// Metadata-only VFX browser. Valorant has 18k+ particle systems; they cannot be rebuilt in Blender without a Niagara
// adapter, so this catalog lists source assets and classifies their family without pretending to render them.
public static class VfxCatalog
{
    public sealed class Item
    {
        public string Name = "";
        public string Path = "";
        public string Category = "";
        public string Details = "";
    }

    public static List<Item> List(IEnumerable<MetadataIndex.Entry> particles)
    {
        var result = new List<Item>();
        foreach (var entry in particles)
        {
            var path = entry.Package;
            var category = CategoryOf(path);
            result.Add(new Item
            {
                Name = entry.Name,
                Path = entry.ObjectPath,
                Category = category,
                Details = $"{category}  ·  {entry.Class}  ·  metadata-only  ·  {path}",
            });
        }
        return result.OrderBy(item => item.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string CategoryOf(string path)
    {
        if (path.Contains("/Finishers/", StringComparison.OrdinalIgnoreCase)) return "Finisher";
        if (path.Contains("/Ability_", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/Abilities/", StringComparison.OrdinalIgnoreCase)) return "Ability";
        if (path.Contains("/Equippables/Guns/", StringComparison.OrdinalIgnoreCase)) return "Weapon";
        if (path.Contains("/Maps/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/Environment/", StringComparison.OrdinalIgnoreCase)) return "Map";
        return "Other";
    }
}
