# Dependency review

Reviewed 2026-12-13 against the live NuGet feed. The release workflow and CI run the advisory command below; a new
high/moderate advisory blocks the build.

## Verification

```powershell
dotnet list ValorantPorting/ValorantPorting.csproj package --vulnerable --include-transitive
dotnet list third_party/CUE4Parse-Conversion/CUE4Parse-Conversion.csproj package --vulnerable --include-transitive
```

Current result: **no vulnerable packages** in either project.

## Direct packages

| Package | Version | Purpose |
|---|---:|---|
| AdonisUI / AdonisUI.ClassicTheme | 1.17.1 | WPF theme/controls |
| CommunityToolkit.Mvvm | 8.0.0 | MVVM source generators |
| CUE4Parse | 1.2.2.202612 | Pak/IoStore parsing, object deserialization |
| DiscordRichPresence | 1.0.175 | Discord presence |
| Newtonsoft.Json | 13.0.4 | Manifests/JSON |
| Ookii.Dialogs.Wpf | 5.0.1 | Folder picker |
| RestSharp | 114.1.0 | Live API/manifest requests |
| YamlDotNet.NetCore | 1.0.0 | YAML support |

`CUE4Parse-Conversion` is not a NuGet reference. It is vendored at `third_party/CUE4Parse-Conversion` and built
against the same pinned `CUE4Parse` package.

## Removed / replaced

| Dependency | Status |
|---|---|
| SixLabors.ImageSharp 3.1.12 | **Removed.** The vendored conversion writes the landscape heightmap PNG directly, uses a direct TGA writer and drops the unused Paper2D flipbook encoder. No ImageSharp DLL is in the app output. |
| DotNetZip | Removed earlier; replaced with `System.IO.Compression`. |
| SkiaSharp | 2.88.9 transitive through the vendored conversion; still used for texture PNG/JPEG/WebP encoding. |

## Native / tool downloads (pinned by SHA-256)

| Tool | Pin |
|---|---|
| Blender | 5.2.5 Windows x64, SHA-256 `1fad54a676c3bb08fdcb5a2ae1eaaf02f8c492af02bd5ca292bcdbb28b6bb29a` |
| vgmstream | r2117 win64, SHA-256 `6C4A8A3813864FEFED081BBD337DBC0AD93BF88E0B92F5DB98D7AB258B22DC6C` |
| UsmapGen | v1.0.0, SHA-256 `A6F5D8C0D7189CB4639A3D873F6B4218EC5B9935047C6758D8A7D4311F3FF72F` |

Oodle is downloaded through CUE4Parse's helper; the app does not add a separate unpinned download. The CUE4Parse
NuGet package supplies `CUE4Parse-Natives.dll`.

## Review cadence

- Every push/PR: `ci.yml` runs the blocking advisory check and `selftest`.
- Every release: `ValorantPorting Builder.yml` re-runs the advisory check before publish and attaches this review's
  command output to the release evidence.
- Re-review when `CUE4Parse`, the vendored conversion, SkiaSharp, RestSharp or any native tool changes.
