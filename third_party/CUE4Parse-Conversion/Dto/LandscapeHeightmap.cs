namespace CUE4Parse_Conversion.Dto;

// 16-bit height samples for a landscape export. Kept dependency-free so the conversion assembly does not need an
// image library just to write one grayscale PNG.
public sealed class LandscapeHeightmap
{
    public readonly int Width;
    public readonly int Height;
    public readonly ushort[] Data;

    public LandscapeHeightmap(int width, int height)
    {
        Width = width;
        Height = height;
        Data = new ushort[width * height];
    }
}
