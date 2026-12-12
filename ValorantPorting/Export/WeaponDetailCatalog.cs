using System;
using System.Collections.Generic;
using System.Linq;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;

namespace ValorantPorting.Export;

// Read-only weapon detail model. The skin primary asset owns Levels/Chromas; each level's SkinAttachment owns the
// bullet/shell/buddy/effect overrides, and each chroma's EquippableSkinChroma owns its attachment/video/FX overrides.
// This is metadata discovery only: the exporter continues to use ExportHelpers for the meshes/materials it rebuilds.
public sealed class WeaponDetailCatalog
{
    public sealed class Override
    {
        public string Property = "";
        public string Path = "";
    }

    public sealed class LevelDetail
    {
        public int Index;
        public string Path = "";
        public string Uuid = "";
        public string Video = "";
        public string BulletMesh = "";
        public string BulletMaterial = "";
        public string ShellCasing1P = "";
        public string ShellCasing3P = "";
        public string ShellMaterial1P = "";
        public string ShellMaterial3P = "";
        public string BuddyMount = "";
        public string BuddyMountMaterial = "";
        public string ModelViewerFxc = "";
        public List<Override> EffectOverrides = new();
    }

    public sealed class ChromaDetail
    {
        public int Index;
        public string Path = "";
        public string Uuid = "";
        public string Video = "";
        public string ModelViewerFxc = "";
        public List<Override> AttachmentOverrides = new();
    }

    public sealed class SkinDetail
    {
        public string Path = "";
        public string Name = "";
        public string Theme = "";
        public string Tier = "";
        public string Wallpaper = "";
        public string Uuid = "";
        public string DefaultChroma = "";
        public List<Override> AttachmentOverrides = new();
        public List<LevelDetail> Levels = new();
        public List<ChromaDetail> Chromas = new();
        public int SkinAttachmentOverrides;
        public bool HasLevelAttachmentOverrides;
        public bool HasSkinAttachmentOverrides;
        public bool HasDirectSkinAttachmentOverrides;
    }

    public static SkinDetail? Build(IFileProvider provider, string path)
    {
        var cdo = LoadCdo(provider, path);
        if (cdo == null) return null;
        var detail = new SkinDetail
        {
            Path = path,
            Name = TextOf(cdo, "DisplayName"),
            Theme = RefAny(cdo, "Theme"),
            Tier = RefAny(cdo, "ContentTier"),
            Wallpaper = RefAny(cdo, "Wallpaper"),
            Uuid = UuidOf(cdo),
            DefaultChroma = RefAny(cdo, "DefaultChroma"),
        };
        detail.HasSkinAttachmentOverrides = MapOf(cdo, "AttachmentOverrides").Count > 0;
        detail.HasDirectSkinAttachmentOverrides = MapDirect(cdo, "AttachmentOverrides").Count > 0;
        detail.AttachmentOverrides = MapOf(cdo, "AttachmentOverrides");
        if (string.IsNullOrEmpty(detail.Name)) detail.Name = ShortName(path);

        var levels = ClassArray(provider, cdo, "Levels");
        for (var i = 0; i < levels.Count; i++)
        {
            if (LoadCdo(provider, levels[i]) is not { } level) continue;
            var entry = new LevelDetail { Index = i, Path = levels[i] };
            entry.Uuid = UuidOf(level);
            entry.Video = RefAny(level, "StreamedVideo");
            entry.ModelViewerFxc = RefAny(level, "ModelViewerFXC");
            if (LoadRef(provider, level, "SkinAttachment") is { } attachment)
            {
                entry.BulletMesh = RefDirect(attachment, "BulletMeshOverride");
                entry.BulletMaterial = RefDirect(attachment, "BulletMaterialOverride");
                entry.ShellCasing1P = RefDirect(attachment, "Shell Casing 1P");
                entry.ShellCasing3P = RefDirect(attachment, "Shell Casing 3P");
                entry.ShellMaterial1P = RefDirect(attachment, "Shell Casing Material 1P");
                entry.ShellMaterial3P = RefDirect(attachment, "Shell Casing Material 3P");
                entry.BuddyMount = RefDirect(attachment, "BuddyMount");
                entry.BuddyMountMaterial = RefDirect(attachment, "BuddyMountMaterial");
                if (string.IsNullOrEmpty(entry.ModelViewerFxc))
                    entry.ModelViewerFxc = RefDirect(attachment, "ModelViewerFXC");
                entry.EffectOverrides = MapDirect(attachment, "EffectContainerOverrides");
                if (MapOf(attachment, "AttachmentOverrides").Count > 0)
                {
                    detail.SkinAttachmentOverrides++;
                    detail.HasLevelAttachmentOverrides = true;
                }
            }
            detail.Levels.Add(entry);
        }

        var chromas = ClassArray(provider, cdo, "Chromas");
        for (var i = 0; i < chromas.Count; i++)
        {
            if (LoadCdo(provider, chromas[i]) is not { } chroma) continue;
            var entry = new ChromaDetail { Index = i, Path = chromas[i] };
            entry.Uuid = UuidOf(chroma);
            entry.Video = RefAny(chroma, "StreamedVideo");
            entry.ModelViewerFxc = RefAny(chroma, "ModelViewerFXC");
            entry.AttachmentOverrides = MapOf(chroma, "AttachmentOverrides");
            if (LoadRef(provider, chroma, "EquippableSkinChroma") is { } chromaDetail)
            {
                if (entry.Uuid.Length == 0) entry.Uuid = UuidOf(chromaDetail);
                if (entry.Video.Length == 0) entry.Video = RefAny(chromaDetail, "StreamedVideo");
                if (entry.ModelViewerFxc.Length == 0) entry.ModelViewerFxc = RefAny(chromaDetail, "ModelViewerFXC");
                if (entry.AttachmentOverrides.Count == 0) entry.AttachmentOverrides = MapOf(chromaDetail, "AttachmentOverrides");
            }
            detail.Chromas.Add(entry);
        }
        return detail;
    }

    public static string Describe(LevelDetail? level, ChromaDetail? chroma, SkinDetail? skin = null)
    {
        var lines = new List<string>();
        if (level != null)
        {
            var parts = new List<string> { $"Lv{level.Index + 1}" };
            if (level.Uuid.Length > 0) parts.Add("uuid " + level.Uuid);
            if (level.Video.Length > 0) parts.Add("video " + ShortName(level.Video));
            if (level.BulletMesh.Length > 0) parts.Add("bullet " + ShortName(level.BulletMesh));
            if (level.BulletMaterial.Length > 0) parts.Add("bullet mat " + ShortName(level.BulletMaterial));
            if (level.ShellCasing1P.Length > 0) parts.Add("shell 1P " + ShortName(level.ShellCasing1P));
            if (level.ShellCasing3P.Length > 0) parts.Add("shell 3P " + ShortName(level.ShellCasing3P));
            if (level.BuddyMount.Length > 0) parts.Add("buddy mount " + ShortName(level.BuddyMount));
            if (level.ModelViewerFxc.Length > 0) parts.Add("viewer FX " + ShortName(level.ModelViewerFxc));
            if (level.EffectOverrides.Count > 0) parts.Add($"effects {level.EffectOverrides.Count}");
            lines.Add(string.Join(" · ", parts));
            foreach (var effect in level.EffectOverrides.Take(12))
                lines.Add($"  {effect.Property} -> {ShortName(effect.Path)}");
        }
        if (chroma != null)
        {
            var parts = new List<string> { $"Chroma {chroma.Index + 1}" };
            if (chroma.Uuid.Length > 0) parts.Add("uuid " + chroma.Uuid);
            if (chroma.Video.Length > 0) parts.Add("video " + ShortName(chroma.Video));
            if (chroma.ModelViewerFxc.Length > 0) parts.Add("viewer FX " + ShortName(chroma.ModelViewerFxc));
            if (chroma.AttachmentOverrides.Count > 0) parts.Add($"attachments {chroma.AttachmentOverrides.Count}");
            lines.Add(string.Join(" · ", parts));
            foreach (var attachment in chroma.AttachmentOverrides.Take(12))
                lines.Add($"  {ShortName(attachment.Property)} -> {ShortName(attachment.Path)}");
        }
        if (skin != null && skin.AttachmentOverrides.Count > 0)
        {
            lines.Add($"Skin attachments {skin.AttachmentOverrides.Count}");
            foreach (var attachment in skin.AttachmentOverrides.Take(12))
                lines.Add($"  {ShortName(attachment.Property)} -> {ShortName(attachment.Path)}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static UObject? LoadCdo(IFileProvider provider, string path)
    {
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

    // Levels/Chromas may be hard classes, soft paths or package indices (melee and newer skins use all three).
    private static List<string> ClassArray(IFileProvider provider, UObject source, string name)
    {
        var result = new List<string>();
        try
        {
            var raw = InheritedRaw(source, name);
            if (raw is UBlueprintGeneratedClass[] hard)
                result.AddRange(hard.Where(cls => cls != null).Select(cls => cls.GetPathName()));
            else if (raw is FSoftObjectPath[] softArray)
                result.AddRange(softArray.Where(item => item.AssetPathName.Text.Length > 0)
                    .Select(item => item.AssetPathName.Text));
            else if (raw is UScriptArray array)
            {
                foreach (var item in array.Properties)
                {
                    var value = item?.GenericValue;
                    var path = value switch
                    {
                        UBlueprintGeneratedClass cls => cls.GetPathName(),
                        FSoftObjectPath soft => soft.AssetPathName.Text is { Length: > 0 } text
                            ? text
                            : soft.ToString(),
                        FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name ?? "",
                        _ => value?.ToString() ?? "",
                    };
                    if (path.Length == 0) continue;
                    result.Add(path);
                }
            }
        }
        catch (Exception) { }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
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
        }
        catch (Exception) { }
        return null;
    }

    private static object? InheritedRaw(UObject? obj, string name)
    {
        for (var current = obj; current != null; current = current.Template?.Load())
        {
            var value = current.Properties.FirstOrDefault(prop => prop.Name.Text == name)?.Tag?.GenericValue;
            if (value is not null) return value;
        }
        return null;
    }

    private static string RefAny(UObject? obj, string property)
    {
        try
        {
            return RawPath(InheritedRaw(obj, property));
        }
        catch (Exception) { }
        return "";
    }

    // Direct property only (no class-template walk): an inherited base bullet/shell is not a per-level override.
    private static string RefDirect(UObject? obj, string property)
    {
        try
        {
            var raw = obj?.Properties.FirstOrDefault(prop => prop.Name.Text == property)?.Tag?.GenericValue;
            return RawPath(raw);
        }
        catch (Exception) { }
        return "";
    }

    private static string RawPath(object? raw) => raw switch
    {
        FSoftObjectPath soft => soft.AssetPathName.Text is { Length: > 0 } text ? text : soft.ToString(),
        FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name ?? "",
        UObject value => value.GetPathName(),
        _ => "",
    };

    private static List<Override> MapOf(UObject? obj, string property) => MapEntries(InheritedRaw(obj, property));

    private static List<Override> MapDirect(UObject? obj, string property) =>
        MapEntries(obj?.Properties.FirstOrDefault(prop => prop.Name.Text == property)?.Tag?.GenericValue);

    private static List<Override> MapEntries(object? raw)
    {
        var result = new List<Override>();
        try
        {
            if (raw is not UScriptMap map) return result;
            foreach (var (key, value) in map.Properties)
            {
                var path = value?.GenericValue switch
                {
                    FSoftObjectPath soft => soft.AssetPathName.Text,
                    FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name ?? "",
                    UObject o => o.GetPathName(),
                    _ => "",
                };
                if (path.Length == 0) continue;
                var keyText = key?.GenericValue switch
                {
                    FSoftObjectPath soft => soft.AssetPathName.Text,
                    FPackageIndex index => index.ResolvedObject?.GetPathName() ?? index.Name ?? "",
                    UObject o => o.GetPathName(),
                    _ => key?.GenericValue?.ToString() ?? "",
                };
                result.Add(new Override { Property = keyText, Path = path });
            }
        }
        catch (Exception) { }
        return result;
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

    private static string ShortName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var dot = path.LastIndexOf('.');
        if (dot >= 0) path = path[(dot + 1)..];
        return path.TrimEnd('_');
    }
}
