using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CUE4Parse_Conversion.Textures;
using CUE4Parse_Conversion.Textures.BC;

namespace CUE4Parse_Conversion;

// The NuGet build loads its embedded native texture helpers on first use. Keep the same behavior in the vendored
// project so a console harness and the app agree: Detex handles BC/ETC decode, crunch handles Crunch, tegra_swizzle
// handles Switch swizzles. The DLLs go to a per-user temp folder, never the current working directory or the repo.
internal static class NativeInitializer
{
    internal static readonly string NativeDirectory =
        Path.Combine(Path.GetTempPath(), "ValorantPorting", "Natives");

    [ModuleInitializer]
    internal static void Initialize()
    {
        if (!OperatingSystem.IsWindows()) return;
        Directory.CreateDirectory(NativeDirectory);
        try
        {
            NativeLibrary.SetDllImportResolver(typeof(NativeInitializer).Assembly, Resolve);
        }
        catch (InvalidOperationException)
        {
            // A resolver was already installed; keep it.
        }
        try { DetexHelper.LoadDll(Path.Combine(NativeDirectory, DetexHelper.DLL_NAME)); } catch (Exception) { }
        try { TextureNativeLibrary.Prepare("crunch.dll", NativeDirectory); } catch (Exception) { }
        try { TextureNativeLibrary.Prepare("tegra_swizzle_x64.dll", NativeDirectory); } catch (Exception) { }
    }

    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        var path = Path.Combine(NativeDirectory, libraryName + ".dll");
        return File.Exists(path) ? NativeLibrary.Load(path) : IntPtr.Zero;
    }
}
