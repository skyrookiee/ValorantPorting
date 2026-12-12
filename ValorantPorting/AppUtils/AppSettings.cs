using System;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;
using ValorantPorting.Services.Endpoints.Models;

namespace ValorantPorting.AppUtils;

public partial class AppSettings : ObservableObject
{
    public static AppSettings Current;

    public static readonly DirectoryInfo DirectoryPath =
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ValorantPorting"));

    public static readonly DirectoryInfo FilePath = new(Path.Combine(DirectoryPath.FullName, "AppSettings.json"));

    [ObservableProperty] private AesResponse aesResponse;

    [ObservableProperty] private string archivePath;

    [ObservableProperty] private ERichPresenceAccess discordRPC;

    [ObservableProperty] private EInstallType installType;

    [ObservableProperty] private ELanguage language;

    [ObservableProperty] private bool firstPersonCamera; // add a camera on the 1st person arms' "Camera" bone

    [ObservableProperty] private bool skipAnimationSounds; // don't send the game's sounds with animations (on by default)

    [ObservableProperty] private bool skipAnimationVoiceLines; // nor the voice lines said with them (on by default)

    // Catalog/export validation: best-effort records a malformed package and keeps going; strict refuses the export
    // when a requested package cannot be read or fails header/map validation.
    [ObservableProperty] private bool strictAssetValidation;

    // on a model that's already animated, a new animation: "Replace"s it, goes on top ("Layer": only the bones it
    // moves) or plays after it ("Chain")
    [ObservableProperty] private string animationMode = "Replace";

    [ObservableProperty] private double chainBlendSeconds = 0.2; // "Play after": how long the last pose eases into the next animation

    [ObservableProperty] private bool chainFromCurrentFrame; // "Play after" starts at Blender's current frame (cuts the rest) instead of the end

    // a scene sent to Blender: when the agent or gun is already in the file, apply the animations to it instead of
    // importing another copy (null in settings files written before this option: treated as on)
    [ObservableProperty] private bool? reuseSceneModels;

    public static void Load()
    {
        if (File.Exists(FilePath.FullName))
            Current = JsonConvert.DeserializeObject<AppSettings>(File.ReadAllText(FilePath.FullName));

        Current ??= new AppSettings();
    }

    public static void Save()
    {
        File.WriteAllText(FilePath.FullName, JsonConvert.SerializeObject(Current, Formatting.Indented));
    }
}