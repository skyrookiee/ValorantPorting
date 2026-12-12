using System.Reflection;
using System.Resources;
using System.Security.Cryptography;

namespace CUE4Parse_Conversion.Textures;

internal static class TextureNativeLibrary
{
    public static void Prepare(string dllName, string? directory = null)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"CUE4Parse_Conversion.Resources.{dllName}");
        if (stream == null)
            throw new MissingManifestResourceException($"Couldn't find {dllName} in Embedded Resources");

        var embeddedData = new byte[(int) stream.Length];
        stream.ReadExactly(embeddedData);

        var dllPath = Path.Combine(directory ?? AppContext.BaseDirectory, dllName);
        var fileOk = false;
        var embeddedHash = SHA1.HashData(embeddedData);
        if (File.Exists(dllPath))
            fileOk = embeddedHash.AsSpan().SequenceEqual(SHA1.HashData(File.ReadAllBytes(dllPath)));

        if (!fileOk)
            File.WriteAllBytes(dllPath, embeddedData);
    }
}
