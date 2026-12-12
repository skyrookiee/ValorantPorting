using System.IO;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ValorantPorting.AppUtils;
using ValorantPorting.Export;
using ValorantPorting.Export.Blender;
using ValorantPorting.Services.Export;

namespace ValorantPorting.Services;

public class BlenderService : SocketServiceBase
{
    public static string SessionToken { get; } = Guid.NewGuid().ToString("N");
    public static string SessionTokenFile { get; } =
        Path.Combine(Path.GetTempPath(), "ValorantPorting", "session.token");
    private const long MaxMessageFile = 64L * 1024 * 1024;
    public sealed record Receipt(string MessageId, string Status, string Detail, DateTime At);
    public static event Action<Receipt>? ReceiptReceived;
    public static Receipt? LastReceipt { get; private set; }
    public static int ImportedCount { get; private set; }
    public static int FailedCount { get; private set; }
    public static int TimeoutCount { get; private set; }
    public static string? LastMessageId { get; private set; }

    private sealed record Pending(string Kind, DateTime Sent, string? FilePath = null);
    private static readonly ConcurrentDictionary<string, Pending> PendingReceipts = new();

    private static readonly UdpClient Client = new();

    static BlenderService()
    {
        Client.Connect("localhost", Globals.BLENDER_PORT);
        try
        {
            var folder = Path.GetDirectoryName(SessionTokenFile)!;
            Directory.CreateDirectory(folder);
            File.WriteAllText(SessionTokenFile, SessionToken, new UTF8Encoding(false));
            CleanupTempFiles(TimeSpan.FromDays(1));
        }
        catch (Exception)
        {
            // A read-only temp directory must not block sending.
        }
    }

    // SEC-04: delete stale large-message files and temp files after ack/timeout. Returns the removed count.
    public static int CleanupTempFiles(TimeSpan maxAge)
    {
        var removed = 0;
        try
        {
            var folder = Path.GetDirectoryName(SessionTokenFile)!;
            if (!Directory.Exists(folder)) return 0;
            foreach (var file in Directory.EnumerateFiles(folder, "message-*"))
            {
                try
                {
                    if (DateTime.UtcNow - File.GetLastWriteTimeUtc(file) > maxAge)
                    {
                        File.Delete(file);
                        removed++;
                    }
                }
                catch (Exception) { }
            }
        }
        catch (Exception) { }
        return removed;
    }

    public static void Send(ExportData data, BlenderExportSettings settings) => SendMessage(JsonConvert.SerializeObject(ExportMessage(data, settings)));

    public static BlenderExport ExportMessage(ExportData data, BlenderExportSettings settings) => new()
    {
        Data = data,
        Settings = settings,
        AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/")
    };

    // Asks the add-on what's on the armature selected in Blender (models and the animations applied, see SaveFromBlender);
    // it answers on the selection channel
    public static void RequestPreset() => SendMessage(JsonConvert.SerializeObject(new { Data = new { Type = "PresetRequest" } }));

    // A scene: several imports/animations in one message, done in order by the add-on (agent, gun in its hand, the
    // animations on each). One message, so none of them can be lost while Blender is busy with the first.
    public static string SceneMessageJson(string name, IReadOnlyList<object> steps,
        IReadOnlyList<object>? sets = null) =>
        JsonConvert.SerializeObject(new
        {
            AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/"),
            Data = new { Name = name, Type = "Scene", Steps = steps, Sets = sets }
        });

    public static void SendScene(string name, IReadOnlyList<object> steps, IReadOnlyList<object>? sets = null) =>
        SendMessage(SceneMessageJson(name, steps, sets));

    // Save the current Blender file as a copy, optionally packing every texture first. Never overwrites the open file.
    public static void SendSaveBlend(string path, bool packTextures) =>
        SendMessage(JsonConvert.SerializeObject(new
        {
            Data = new { Name = "Save .blend", Type = "SaveBlend", Path = path.Replace("\\", "/"), PackTextures = packTextures }
        }));

    // Asks the Blender add-on to apply a .psa to the currently selected armature.
    // upperPsaPath: the upper-body half of an upper/lower body pair; Blender merges it with psaPath (the lower body)
    // repeat: how many times looping animations (runs, idles) play in a row; lowerLoops/upperLoops: which ones loop
    // sequencePaths: all clips of a montage that plays several in a row (psaPath is the first), joined in Blender
    // sounds: the game's sounds for it, each placed at its moment (the add-on adds them to the Video Sequencer)
    // mode: on an armature that's already animated, "Replace" its animation, "Layer" this one on top (only the bones it
    // moves change) or "Chain" it after the current one
    public static void SendAnimation(string name, string psaPath, string? upperPsaPath = null, int repeat = 1,
        bool lowerLoops = false, bool upperLoops = false, IReadOnlyList<string>? sequencePaths = null,
        IReadOnlyList<AnimationSounds.Placed>? sounds = null, string? mode = null, AnimationExport.AdditiveInfo? additive = null,
        SavedScenes.Animation? preset = null, IReadOnlyList<AgentEffects.Spawn>? effects = null, string? gunAnimationPath = null,
        IReadOnlyList<ExportManifest.ManifestAnimationSource>? metadata = null) =>
        SendMessage(JsonConvert.SerializeObject(AnimationMessage(name, psaPath, upperPsaPath, repeat, lowerLoops, upperLoops, sequencePaths,
            sounds: sounds, mode: mode, additive: additive, preset: preset, effects: effects, gunAnimationPath: gunAnimationPath,
            metadata: metadata)));

    // sceneTarget: in a scene, which armature it goes on ("agent:TP", "agent:FP", "agent:CS" or "gun")
    // gunAnimationPath: the GN clip the gun's own skeleton plays alongside a 1st person arm clip
    public static object AnimationMessage(string name, string psaPath, string? upperPsaPath = null, int repeat = 1,
        bool lowerLoops = false, bool upperLoops = false, IReadOnlyList<string>? sequencePaths = null, string? sceneTarget = null,
        IReadOnlyList<AnimationSounds.Placed>? sounds = null, string? mode = null, AnimationExport.AdditiveInfo? additive = null,
        SavedScenes.Animation? preset = null, double? chainBlend = null, double? chainCutFrame = null,
        IReadOnlyList<AgentEffects.Spawn>? effects = null, string? gunAnimationPath = null,
        IReadOnlyList<ExportManifest.ManifestAnimationSource>? metadata = null) => new
    {
        AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/"),
        SceneTarget = sceneTarget,
        Data = new
        {
            Name = name, Type = "Animation", AnimationPath = psaPath.Replace("\\", "/"),
            UpperAnimationPath = upperPsaPath?.Replace("\\", "/"),
            GunAnimationPath = gunAnimationPath?.Replace("\\", "/"),
            Repeat = repeat, LowerLoops = lowerLoops, UpperLoops = upperLoops,
            Mode = mode ?? "Replace",
            // "Chain": the blend into it (seconds) and whether it starts at Blender's current frame, cutting the rest
            // (a preset played again gives its own blend and the frame it was cut at)
            ChainBlend = chainBlend ?? AppSettings.Current.ChainBlendSeconds,
            ChainFrom = chainCutFrame != null ? "Frame" : AppSettings.Current.ChainFromCurrentFrame ? "CurrentFrame" : "End",
            ChainCutFrame = chainCutFrame,
            // which list entry it is, kept on the armature for "Save as preset" from Blender
            Preset = preset,
            // an additive animation "Add on top": only its change from its base pose goes onto the current animation
            Additive = additive is null ? null : new
            {
                additive.Type, BasePath = additive.BasePath?.Replace("\\", "/"), additive.BaseFraction, additive.BaseScaled
            },
            SequencePaths = sequencePaths?.Select(p => p.Replace("\\", "/")).ToList(),
            Sounds = sounds?.Select(s => new { Path = s.Path.Replace("\\", "/"), s.Time, s.Name, s.Loop, s.Voice,
                s.MaxAttenuationRadius, s.Duration, s.Infinite }).ToList(),
            // the particle effects it plays (character select intros, casts), each at its moment on its bone
            Effects = effects,
            // recoverable source animation properties (notifies, sections, curves, root motion) for the manifest
            Metadata = metadata
        }
    };

    // Asks the Blender add-on to import a map exported as USD.
    public static void SendMap(string name, string usdPath, string? materialsPath)
    {
        SendMessage(JsonConvert.SerializeObject(new
        {
            AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/"),
            Data = new { Name = name, Type = "Map", MapPath = usdPath.Replace("\\", "/"), MaterialsPath = materialsPath?.Replace("\\", "/") }
        }));
    }

    // a sound from the Sounds tab, added at Blender's current frame
    public static void SendSound(string name, IReadOnlyList<string> wavPaths)
    {
        SendMessage(JsonConvert.SerializeObject(new
        {
            AssetsRoot = App.AssetsFolder.FullName.Replace("\\", "/"),
            Data = new { Name = name, Type = "Sound", Paths = wavPaths.Select(p => p.Replace("\\", "/")).ToList() }
        }));
    }

    private const int LargeMessage = 48 * 1024;

    private static void SendMessage(string message)
    {
        var messageId = Guid.NewGuid().ToString("N");
        LastMessageId = messageId;
        var kind = "Message";
        try
        {
            var envelope = JObject.Parse(message);
            envelope["MessageId"] = messageId;
            envelope["SessionToken"] = SessionToken;
            kind = envelope["Data"]?["Type"]?.ToString() ?? kind;
            message = envelope.ToString(Formatting.None);
        }
        catch (Exception)
        {
            // A malformed local message still goes out; the add-on reports the parse failure.
        }
        string? messageFile = null;
        if (DateTime.Now - BlenderSelectionListener.LastHeard > TimeSpan.FromSeconds(10))
        {
            AppLog.Warning("No sign of the Blender add-on: is Blender open with the Valorant Porting add-on enabled? " +
                           "If you just updated the app, install the add-on from the \"Blender Add-ons\" folder again and restart Blender.");
            RecordReceipt(new Receipt(messageId, "failed", "no add-on heartbeat", DateTime.Now));
        }

        // Big messages (agents with particle effects: several hundred KB) lose pieces over UDP whenever Blender is
        // busy for a moment (the system keeps ~64 KB for it), and then nothing arrives. Those go through a file:
        // Blender gets its path and reads it.
        if (message.Length > LargeMessage)
        {
            try
            {
                var folder = Path.Combine(Path.GetTempPath(), "ValorantPorting");
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, $"message-{Guid.NewGuid():N}.json");
                File.WriteAllText(file, message, new UTF8Encoding(false));
                if (new FileInfo(file).Length > MaxMessageFile)
                {
                    File.Delete(file);
                    RecordReceipt(new Receipt(messageId, "failed", "message file exceeds 64 MB", DateTime.Now));
                    return;
                }
                messageFile = file;
                message = JsonConvert.SerializeObject(new
                {
                    MessageFile = file.Replace("\\", "/"),
                    MessageId = messageId,
                    SessionToken = SessionToken,
                    Kind = kind,
                });
            }
            catch (Exception e)
            {
                AppLog.Warning($"Could not write the export for Blender to a file ({e.Message}); sending it directly.");
            }
        }
        PendingReceipts[messageId] = new Pending(kind, DateTime.Now, messageFile);

        var messageBytes = Encoding.ASCII.GetBytes(message);
        SendSpliced(Client, messageBytes, Globals.BUFFER_SIZE);
        Client.Send(Encoding.ASCII.GetBytes("MessageFinished"));

        _ = Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ =>
        {
            if (!PendingReceipts.TryRemove(messageId, out var pending)) return;
            DeleteMessageFile(pending.FilePath);
            RecordReceipt(new Receipt(messageId, "timeout",
                $"{pending.Kind}: no receipt from Blender after 30 s", DateTime.Now));
        });
    }

    // Called by BlenderSelectionListener for "VP_RECEIPT|<json>".
    public static void AcceptReceipt(string json)
    {
        try
        {
            var receipt = JsonConvert.DeserializeObject<Receipt>(json);
            if (receipt == null || string.IsNullOrEmpty(receipt.MessageId)) return;
            if (PendingReceipts.TryRemove(receipt.MessageId, out var pending)) DeleteMessageFile(pending.FilePath);
            RecordReceipt(receipt with { At = DateTime.Now });
        }
        catch (Exception)
        {
            // Malformed receipt packets are ignored like other listener noise.
        }
    }

    private static void DeleteMessageFile(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
        }
        catch (Exception) { }
    }

    private static void RecordReceipt(Receipt receipt)
    {
        LastReceipt = receipt;
        if (receipt.Status.Equals("imported", StringComparison.OrdinalIgnoreCase)) ImportedCount++;
        else if (receipt.Status.Equals("timeout", StringComparison.OrdinalIgnoreCase)) TimeoutCount++;
        else FailedCount++;
        ReceiptReceived?.Invoke(receipt);
    }
}