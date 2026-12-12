using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Material;
using CUE4Parse.UE4.Objects.Engine;
using ValorantPorting.Export;

namespace ValorantPorting.Export;

// UI-06: source material/texture inspector for a selected skin. It reads the skin level's 1P materials and the selected
// chroma's material overrides, then walks the parent chain for parameters, switches, textures and mip/sRGB metadata.
// This is source evidence; the portable PBR graph is still an approximation.
public static class MaterialInspector
{
    public sealed class MaterialInfo
    {
        public string Name = "";
        public string Parent = "";
        public List<string> ParentChain = new();
        public List<string> Textures = new();
        public List<string> Scalars = new();
        public List<string> Vectors = new();
        public List<string> Switches = new();
        public bool FromChroma;
    }

    public static List<MaterialInfo> Build(UObject skin, UObject? chroma, int? level)
    {
        var result = new List<MaterialInfo>();
        var previous = ExportHelpers.MainAssetOverride;
        try
        {
            ExportHelpers.MainAssetOverride = skin;
            var tuple = ExportHelpers.GetHighestLevel(level);
            Add(tuple.Item2, false, result);
            Add(tuple.Item3, false, result);
            if (chroma is UBlueprintGeneratedClass chromaClass)
            {
                if (chromaClass.ClassDefaultObject.Load() is { } chromaCdo)
                {
                    foreach (var property in new[] { "MaterialOverrides", "1p MaterialOverrides", "1p Material Overrides",
                                                     "3p Material Overrides", "3pMaterialOverrides" })
                    {
                        if (chromaCdo.TryGetValue(out UMaterialInstanceConstant[] materials, property))
                            Add(materials, true, result);
                    }
                }
            }
        }
        catch (Exception)
        {
            // A malformed material chain leaves the rest of the inspector empty; never invent parameters.
        }
        finally
        {
            ExportHelpers.MainAssetOverride = previous;
        }
        return result;
    }

    private static void Add(IEnumerable<UMaterialInstanceConstant>? materials, bool fromChroma, List<MaterialInfo> result)
    {
        if (materials == null) return;
        foreach (var material in materials.Where(item => item != null))
        {
            if (result.Any(item => item.Name.Equals(material.Name, StringComparison.OrdinalIgnoreCase))) continue;
            var info = new MaterialInfo
            {
                Name = material.Name,
                Parent = material.Parent?.Name ?? "",
                FromChroma = fromChroma,
            };
            for (var parent = material.Parent; parent is { IsNull: false };)
            {
                try
                {
                    if (!parent.TryLoad(out var parentObject) || parentObject is not UMaterialInterface materialParent) break;
                    info.ParentChain.Add(materialParent.Name);
                    parent = materialParent is UMaterialInstanceConstant parentInstance ? parentInstance.Parent : null;
                }
                catch (Exception) { break; }
            }

            var textures = new List<TextureParameter>();
            var scalars = new List<ScalarParameter>();
            var vectors = new List<VectorParameter>();
            var switches = new List<SwitchParameter>();
            ExportHelpers.ParentMaterialInstanceParameters(material, textures, scalars, vectors, switches);

            foreach (var texture in textures)
            {
                var details = ExportManifest.TextureInfo(texture);
                info.Textures.Add($"{texture.Name}  {details.Width}×{details.Height}  {details.Mips} mip(s)  " +
                                  $"sRGB={details.Srgb}  {details.Format}  {details.SourcePath}");
            }
            info.Scalars.AddRange(scalars.Select(item => $"{item.Name}={item.Value:0.####}"));
            info.Vectors.AddRange(vectors.Select(item => $"{item.Name}={item.Value}"));
            info.Switches.AddRange(switches.Select(item => $"{item.Name}={item.Value}"));
            result.Add(info);
        }
    }

    public static string Describe(IReadOnlyList<MaterialInfo> materials)
    {
        if (materials.Count == 0) return "";
        var lines = new List<string>();
        foreach (var material in materials)
        {
            var source = material.FromChroma ? "chroma" : "level";
            lines.Add($"{material.Name}  ·  {source}  ·  parent chain: " +
                      (material.ParentChain.Count > 0 ? string.Join(" → ", material.ParentChain) : "(none)"));
            if (material.Textures.Count > 0) lines.Add("  textures: " + string.Join("  |  ", material.Textures));
            if (material.Scalars.Count > 0) lines.Add("  scalars: " + string.Join(", ", material.Scalars));
            if (material.Vectors.Count > 0) lines.Add("  vectors: " + string.Join(", ", material.Vectors));
            if (material.Switches.Count > 0) lines.Add("  switches: " + string.Join(", ", material.Switches));
        }
        return string.Join(Environment.NewLine, lines);
    }
}
