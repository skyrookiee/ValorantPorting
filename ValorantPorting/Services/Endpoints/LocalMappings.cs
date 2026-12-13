using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CUE4Parse.MappingsProvider.Usmap;
using ValorantPorting.AppUtils;
using ValorantPorting.Services;

namespace ValorantPorting.Services.Endpoints;

// Generates mappings from the installed game executable with the embedded UsmapGen. This is the only mapping source:
// online mappings lag the live build (13.11 at this baseline), so the app never downloads or uses one. The executable
// is only read as data; the game is never started.
public static class LocalMappings
{
    public const string ToolName = "usmapgen.exe";
    public const string KeyFileName = "aes.key";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    // ...\live\ShooterGame\Content\Paks -> ...\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe
    public static string? FindGameExecutable(string? paksDirectory)
    {
        if (string.IsNullOrWhiteSpace(paksDirectory)) return null;

        var start = new DirectoryInfo(paksDirectory);
        for (var dir = start; dir is not null; dir = dir.Parent)
        {
            foreach (var relative in new[]
                     {
                         Path.Combine("ShooterGame", "Binaries", "Win64"),
                         Path.Combine("Binaries", "Win64")
                     })
            {
                try
                {
                    var bin = Path.Combine(dir.FullName, relative);
                    var direct = Path.Combine(bin, "VALORANT-Win64-Shipping.exe");
                    if (File.Exists(direct)) return direct;
                    if (!Directory.Exists(bin)) continue;
                    var shipping = Directory.EnumerateFiles(bin, "*Shipping.exe", SearchOption.TopDirectoryOnly)
                        .FirstOrDefault();
                    if (shipping is not null) return shipping;
                }
                catch (Exception)
                {
                    // an unreadable parent folder isn't the game; keep looking
                }
            }
        }

        return null;
    }

    // The mapping is tied to the exact executable (size + timestamp), not to a version string: Valorant's shipping
    // exe has no file version and UsmapGen can't read a build version from it.
    public static string CacheKey(string executable)
    {
        var info = new FileInfo(executable);
        return $"{info.Length}_{info.LastWriteTimeUtc.Ticks}";
    }

    public static string MappingPath(string mappingsDir, string executable) =>
        Path.Combine(mappingsDir, $"VALORANT_local_{CacheKey(executable)}.usmap");

    // A local mapping for this exact game build, if one was generated before.
    public static string? FindCurrent(string mappingsDir, string? paksDirectory)
    {
        var executable = FindGameExecutable(paksDirectory);
        if (executable is null) return null;
        var path = MappingPath(mappingsDir, executable);
        return File.Exists(path) && IsValid(path) ? path : null;
    }

    // Returns a usable local mapping, generating one if needed. Null means no local mapping is available.
    public static async Task<string?> EnsureMappingAsync(string mappingsDir, string? paksDirectory,
        CancellationToken cancellationToken = default)
    {
        var executable = FindGameExecutable(paksDirectory);
        if (executable is null)
        {
            AppLog.Information("Valorant's executable wasn't found next to the Paks folder; local mapping generation is skipped.");
            return null;
        }

        Directory.CreateDirectory(mappingsDir);
        var target = MappingPath(mappingsDir, executable);
        if (File.Exists(target))
        {
            if (IsValid(target))
            {
                AppLog.Information($"Using local mappings from {Path.GetFileName(executable)} ({Path.GetFileName(target)}).");
                return target;
            }

            AppLog.Warning($"Local mapping {Path.GetFileName(target)} can't be read; generating it again.");
            TryDelete(target);
        }

        var tool = BlenderAddonInstaller.EnsureUsmapGen();
        if (tool is null)
        {
            AppLog.Warning("This build has no local mapping generator (usmapgen.exe), and online mappings are not used.");
            return null;
        }

        // UsmapGen chooses the output format from the extension, so the temporary file must end in ".usmap"
        var temp = Path.Combine(mappingsDir, Path.GetFileNameWithoutExtension(target) + ".tmp.usmap");
        TryDelete(temp); // a crash during an earlier run may have left a partial file
        try
        {
            AppLog.Information($"Generating mappings from {Path.GetFileName(executable)} (first run for this game build)...");
            var output = await RunAsync(tool, executable, temp, cancellationToken);
            if (!IsValid(temp))
                throw new InvalidDataException("UsmapGen wrote a mapping CUE4Parse can't read.");

            File.Move(temp, target, overwrite: true);
            var size = new FileInfo(target).Length / 1024;
            AppLog.Information($"Local mappings ready: {Path.GetFileName(target)} ({size:n0} KB).");
            return target;
        }
        catch (Exception ex)
        {
            TryDelete(temp);
            AppLog.Warning($"Could not generate local mappings ({ex.Message}); no online mapping will be used.");
            return null;
        }
    }

    // Optional AES key file: one hex key, 64 characters, "0x" optional. The built-in key is used when it's absent or
    // malformed. The key itself is never logged.
    public static string? ReadLocalAesKey(string mappingsDir)
    {
        var path = Path.Combine(mappingsDir, KeyFileName);
        try
        {
            if (!File.Exists(path)) return null;
            var key = File.ReadAllText(path).Trim();
            if (key.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) key = key[2..];
            if (key.Length != 64 || !key.All(Uri.IsHexDigit))
            {
                AppLog.Warning($"\"{KeyFileName}\" doesn't contain one 64-character hex key; the built-in key is used.");
                return null;
            }

            return "0x" + key.ToUpperInvariant();
        }
        catch (Exception ex)
        {
            AppLog.Warning($"Could not read \"{KeyFileName}\" ({ex.Message}); the built-in key is used.");
            return null;
        }
    }

    public static bool IsValid(string path)
    {
        try
        {
            var mappings = new FileUsmapTypeMappingsProvider(path).MappingsForGame;
            return mappings is not null && mappings.Types.Count > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static async Task<string> RunAsync(string tool, string executable, string output,
        CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(tool)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        };
        start.ArgumentList.Add(executable);
        start.ArgumentList.Add(output);

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {ToolName}.");
        process.StandardInput.Close(); // UsmapGen waits for Enter after some errors; EOF lets it exit
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken).WaitAsync(Timeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception)
            {
                // already gone
            }

            throw new TimeoutException($"{ToolName} didn't finish within {Timeout.TotalSeconds:n0} seconds.");
        }

        var text = ((await stdout) + "\n" + (await stderr)).Trim();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{ToolName} exited with code {process.ExitCode}: {text}");
        if (!File.Exists(output))
            throw new InvalidOperationException($"{ToolName} didn't write {Path.GetFileName(output)}: {text}");
        return text;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception)
        {
            // best effort: the caller falls back either way
        }
    }
}
