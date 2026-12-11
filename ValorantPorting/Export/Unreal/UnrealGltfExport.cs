using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CUE4Parse_Conversion;
using CUE4Parse_Conversion.Exporters;
using CUE4Parse_Conversion.Options;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Assets.Exports.Texture;

namespace ValorantPorting.Export.Unreal;

// File-based Unreal destination. Meshes go out as binary glTF 2.0 (Unreal 5's Interchange importer reads them);
// the manifest keeps the source package paths and material/texture parameters that glTF cannot carry.
public static class UnrealGltfExport
{
    private static readonly ExportOptions Options = new(
        meshFormat: EMeshFormat.Gltf2,
        meshQuality: EMeshQuality.Highest,
        texturePlatform: ETexturePlatform.DesktopMobile,
        textureFormat: ETextureFormat.Png,
        exportMaterials: true,
        exportMorphTargets: true);

    public sealed record Result(string Folder, string Manifest, List<string> Meshes, List<string> Textures,
        List<string> Failures);

    public static async Task<Result> Export(ExportData data, string? sourceAsset = null)
    {
        var root = Path.Combine(App.ExportsFolder.FullName, "Unreal", ExportManifest.SafeName(data.Name));
        var meshesFolder = Path.Combine(root, "Meshes");
        Directory.CreateDirectory(meshesFolder);

        var meshes = new List<string>();
        var textures = new List<string>();
        var failures = new List<string>();
        await ExportHelpers.ExportLock.WaitAsync();
        try
        {
            foreach (var part in data.Parts)
            {
                if (string.IsNullOrEmpty(part.MeshPath))
                {
                    failures.Add(part.MeshName + ": no source mesh path");
                    continue;
                }
                if (!AppVM.CUE4ParseVM.Provider.TryLoadPackageObject(part.MeshPath, out UObject meshObject))
                {
                    failures.Add(part.MeshName + ": source mesh did not load");
                    continue;
                }

                ExporterBase? exporter = meshObject switch
                {
                    USkeletalMesh skeletal => new SkinnedAssetExporter(skeletal),
                    UStaticMesh staticMesh => new StaticMeshExporter(staticMesh),
                    _ => null,
                };
                if (exporter is null)
                {
                    failures.Add(part.MeshName + ": unsupported mesh type " + meshObject.ExportType);
                    continue;
                }

                var session = new ExportSession { MaxDegreeOfParallelism = 1 };
                session.Add(exporter);
                var results = await session.RunAsync(meshesFolder, Options);
                var files = results.Where(r => r.Success).SelectMany(r => r.DiskFilePaths ?? []).ToList();
                foreach (var failed in results.Where(r => !r.Success))
                    failures.Add(part.MeshName + ": " + (failed.Error?.Message ?? "export failed"));
                var glb = files.FirstOrDefault(p => p.EndsWith(".glb", StringComparison.OrdinalIgnoreCase));
                if (glb is null) failures.Add(part.MeshName + ": no glTF file written");
                else meshes.Add(glb);
                textures.AddRange(files.Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                                                    p.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)));
            }
        }
        finally
        {
            ExportHelpers.ExportLock.Release();
        }

        var manifest = ExportManifest.From(data, "unreal", sourceAsset);
        manifest.Files["gltf"] = meshes;
        manifest.Files["textures"] = textures;
        manifest.Missing.AddRange(failures.Select(f => "gltf:" + f));
        manifest.Write(root);
        return new Result(root, manifest.Files["manifest"][0], meshes, textures, failures);
    }
}
