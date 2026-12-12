# CUE4Parse-Conversion (vendored fork)

- Upstream: <https://github.com/FabianFG/CUE4Parse> (Apache-2.0)
- Base: the `CUE4Parse-Conversion` source in the `skyrvkh/CUE4Parse` fork used by this repository
- Consumes: the pinned `CUE4Parse 1.2.2.202612` NuGet package (managed parser + native decompression DLLs)

## Fork-only changes

1. `SixLabors.ImageSharp` is removed. The 16-bit landscape heightmap PNG is written by
   `Formats/Png/Gray16Png.cs`; TGA is written directly in `Textures/TextureEncoder.cs`; the Paper2D flipbook
   encoder (unused by this app) is not included.
2. `NativeInitializer` extracts/loads the embedded `Detex.dll`, `crunch.dll` and `tegra_swizzle_x64.dll` on first
   use. `DetexHelper.LoadDll` is synchronous so it is safe from a module initializer.
3. `TextureDecoder.UseAssetRipperTextureDecoder` defaults to `true`: the fork's hand-written BC decoders do not
   clamp 4x4 blocks at 1x1/2x2 mip edges, while AssetRipper's decoders handle partial blocks.

The app references this project directly; the CUE4Parse source submodule is not required for this build.
