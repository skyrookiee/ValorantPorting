using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;

namespace ValorantPorting.Export;

// The attachment family is 11,929 packages but only 15 normalized registry data assets. One row per registry asset,
// carrying the socket, gun family, base attachment, models, animation/FX counts and UUID. Skin/chroma overrides are
// read by WeaponDetailCatalog and displayed on the selected weapon; this catalog is the discoverable base list.
public sealed class AttachmentCatalog
{
    public sealed class AttachmentEntry
    {
        public string Path = "";
        public string Name = "";
        public string Socket = "";
        public string Gun = "";
        public string Base = "";
        public string UIData = "";
        public string Uuid = "";
        public string Mesh1P = "";
        public string Mesh3P = "";
        public int Animations;
        public int Particles;
        public int Models;
        public int Packages;
    }

    public static List<AttachmentEntry> Build(IFileProvider provider, IEnumerable<string> attachmentPaths)
    {
        var entries = new List<AttachmentEntry>();
        foreach (var path in attachmentPaths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (BuildOne(provider, path) is { } entry) entries.Add(entry);
        }
        return entries;
    }

    public static AttachmentEntry? BuildOne(IFileProvider provider, string path)
    {
        var cdo = LoadCdo(provider, path);
        if (cdo == null) return null;
        var entry = new AttachmentEntry
        {
            Path = path,
            Name = ShortName(path),
            Socket = SocketName(RefAny(cdo, "Socket")),
            Gun = ShortName(RefAny(cdo, "Equippable")),
            Base = RefAny(cdo, "Attachment"),
            UIData = RefAny(cdo, "UIData"),
            Uuid = UuidOf(cdo),
        };
        if (LoadCdo(provider, entry.Base) is { } attachment)
        {
            entry.Mesh1P = RefAny(attachment, "1pReflexMesh") is { Length: > 0 } reflex
                ? reflex
                : RefAny(attachment, "1p Mesh");
            entry.Mesh3P = RefAny(attachment, "3pReflexMesh") is { Length: > 0 } reflex3p
                ? reflex3p
                : RefAny(attachment, "3p Mesh");
        }
        var family = FamilyFolder(entry.Base.Length > 0 ? entry.Base : path);
        if (family.Length > 0)
        {
            var prefix = "ShooterGame/Content/" + family["/Game/".Length..] + "/";
            var files = provider.Files.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToList();
            entry.Packages = files.Count;
            entry.Animations = files.Count(key => key.Contains("/Anims/", StringComparison.OrdinalIgnoreCase) &&
                                                  key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase));
            entry.Particles = files.Count(key => key.Contains("/VFX/", StringComparison.OrdinalIgnoreCase) &&
                                                 key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase));
            entry.Models = files.Count(key =>
                (key.EndsWith("Skelmesh.uasset", StringComparison.OrdinalIgnoreCase) ||
                 key.EndsWith("Staticmesh.uasset", StringComparison.OrdinalIgnoreCase)) &&
                !key.Contains("/Anims/", StringComparison.OrdinalIgnoreCase));
        }
        return entry;
    }

    public static string Describe(AttachmentEntry entry)
    {
        var parts = new List<string> { entry.Socket.Length > 0 ? entry.Socket : entry.Name };
        if (entry.Gun.Length > 0) parts.Add(entry.Gun);
        if (entry.Mesh1P.Length > 0) parts.Add("1P " + ShortName(entry.Mesh1P));
        if (entry.Mesh3P.Length > 0) parts.Add("3P " + ShortName(entry.Mesh3P));
        if (entry.Animations > 0) parts.Add($"{entry.Animations} anim");
        if (entry.Particles > 0) parts.Add($"{entry.Particles} FX");
        return string.Join(" · ", parts);
    }

    public static string DisplayName(string path) => ShortName(path);
    public static string SocketLabel(string path) => SocketName(path);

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

    private static string RefAny(UObject? obj, string property)
    {
        for (var current = obj; current != null; current = current.Template?.Load())
        {
            var raw = current.Properties.FirstOrDefault(prop => prop.Name.Text == property)?.Tag?.GenericValue;
            var path = raw switch
            {
                FSoftObjectPath soft => soft.AssetPathName.Text is { Length: > 0 } text ? text : soft.ToString(),
                FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name ?? "",
                UObject value => value.GetPathName(),
                _ => "",
            };
            if (path.Length > 0) return path;
        }
        return "";
    }

    private static string TextOf(UObject obj, string property)
    {
        try
        {
            if (obj.TryGetValue(out FText text, property)) return text.Text;
            if (obj.TryGetValue(out FName name, property)) return name.Text;
        }
        catch (Exception) { }
        return "";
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

    private static string SocketName(string path)
    {
        return ShortName(path).Replace("AttachmentSocket_", "", StringComparison.OrdinalIgnoreCase);
    }

    // The folder containing the base attachment asset, e.g. /Game/Equippables/Guns/Attachments/RedDot.
    private static string FamilyFolder(string attachmentPath)
    {
        var slash = attachmentPath.LastIndexOf('/');
        return slash > 0 ? attachmentPath[..slash] : "";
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
