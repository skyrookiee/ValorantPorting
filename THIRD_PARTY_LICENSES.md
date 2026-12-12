# Third-party notices

ValorantPorting bundles or links the following third-party components. This file is a starting point: it must be
shipped with the app/release and completed with the full license texts before distribution.

## UsmapGen

- Project: https://github.com/Ka1serM/UsmapGen
- Used as: `usmapgen.exe`, pinned to release v1.0.0 (SHA-256
  `A6F5D8C0D7189CB4639A3D873F6B4218EC5B9935047C6758D8A7D4311F3FF72F`), embedded in the app and run locally to
  generate `.usmap` mappings from the game executable.
- License: MIT

```
MIT License

Copyright (c) 2026 Marcel K.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## CUE4Parse

- Project: https://github.com/FabianFG/CUE4Parse (fork: https://github.com/skyrvkh/CUE4Parse)
- License: Apache-2.0. CUE4Parse's `LICENSE` and `NOTICE` must accompany binary distributions.
- The conversion assembly is vendored under `third_party/CUE4Parse-Conversion` (Apache-2.0; `LICENSE` and `NOTICE`
  included). Fork-only change: the `SixLabors.ImageSharp` dependency was removed and the single landscape-heightmap
  PNG path is written directly (`Formats/Png/Gray16Png.cs`). No ImageSharp binary or package is shipped or restored.

## SixLabors.ImageSharp

- Not linked as of 2026-12-13. The upstream CUE4Parse-Conversion package pinned `SixLabors.ImageSharp 3.1.12`
  (`GHSA-gwg2-r3hj-4w44`, `GHSA-j3p4-wp97-rph4`, `GHSA-j9gm-c75j-xc9q` and related advisories). The vendored
  conversion removes every use (16-bit landscape heightmap PNG, TGA, and the unused Paper2D flipbook encoder), so
  neither the package nor its license key/build requirement is part of the build. Verify with
  `dotnet list ValorantPorting/ValorantPorting.csproj package --vulnerable --include-transitive`.

## PSK/PSA importer

- Project: based on https://github.com/Befzz/blender3d_import_psk_psa by Darknet, flufy3d, camg188 and befzz.
- License: GPL-2.0-or-later. The Blender add-on contains this code; the source is in
  `ValorantPortingBlender/valorant_psk_psa_b5.py`.

## vgmstream

- Project: https://github.com/vgmstream/vgmstream
- Used as: pinned `vgmstream-win64.zip` (release r2117) for sound conversion.
- License: ISC.

## Other NuGet packages

See `ValorantPorting/ValorantPorting.csproj` for the package list and each package's license.
