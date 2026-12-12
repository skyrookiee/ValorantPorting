# Upstream, fork and dependency analysis

This document records the repository relationship and dependency state at the time of the deep audit. It is
documentation-only; no source code was changed in this pass.

> **Update 2026-12-13 (post-audit):** `CUE4Parse-Conversion` is now vendored at
> `third_party/CUE4Parse-Conversion` and the `SixLabors.ImageSharp` dependency is removed, so the advisory noted
> below no longer applies. `dotnet list ... package --vulnerable --include-transitive` reports no vulnerable
> packages for the app or the vendored conversion. The advisory check is blocking in `ci.yml` and the release
> workflow. Blender CI now uses a GitHub-hosted Windows runner with pinned Blender 5.2.5 (no self-hosted runner).
> The current dependency snapshot is `docs/DEPENDENCY_REVIEW.md`; the baseline/merge policy is `docs/UPSTREAM.md`.
> The rest of this document is the original audit snapshot.

## Repository baseline

| Item | Value |
|---|---|
| Local HEAD | `8e32932` |
| Upstream | `barboncino2901/ValorantPorting` at `40405bc` (`1.17.0`) |
| Origin | `skyrvkh/ValorantPorting` |
| Local commits ahead of upstream | **136** |
| Upstream commits missing locally | **0** |
| Files changed vs upstream | **139** |
| Diff vs upstream | **+22,518 / -368** |
| Local app version | `1.17.1` |
| Target framework | `net10.0-windows` |
| CUE4Parse packages | `1.2.2.202612` |
| Blender | 5.2.2 LTS |
| .NET SDK | 10.0.301 |

The fork is a strict superset of upstream at this baseline. Upstream has no commits that are absent locally.
The risk is future merge conflict in the heavily modified areas, not a current missing upstream change.

## Fork-specific work

The fork adds or substantially extends:

- Destination-neutral `ExportManifest` with per-export `<name>.fidelity.md` reports and dependency provenance.
- Unreal destination support (glTF/FBX, native PBR materials, native map reconstruction, optional editor plugin).
- Source simple-collision AggGeom preservation, collision-hull GLBs, complex-as-simple fallback and box fallback.
- Native ISM reconstruction through the C++ plugin; Python fallback flattening.
- Montage sections/slots/notifies and native montage reconstruction.
- Material reconstruction, LOD/socket persistence, audio attenuation, VFX metadata.
- Animation catalog union with a class-based `AnimationIndex`.
- Explicit animation-slot reading (`AnimationRelationships`) and source metadata in the UI.
- Map registry fallback, target build channel metadata, CI selftest workflow and diagnostic harness commands.
- Research tooling: `classscan`, `animindex`, `animstateaudit`, `weaponaudit`, `tabaudit`, `animrelations`,
  `coverage`, `plan`.

## Upstream at 1.17.0

The upstream release line includes the original Blender-oriented extraction, Flexes, Finishers, animation
scenes/presets, sound extraction and the experimental USD map path. The local fork contains those features and
extends them. Upstream improvements after `40405bc` were not present at the audit time; `HEAD..upstream/master` is 0.

## Dependency inventory

| Dependency | Version | Purpose | Notes |
|---|---|---|---|
| CUE4Parse | 1.2.2.202612 | Pak/IoStore parsing, package/object deserialization | NuGet package; submodule also present for source inspection |
| CUE4Parse-Conversion | 1.2.2.202612 | PSK/PSA, glTF, texture/material conversion | Pins `SixLabors.ImageSharp [3.1.12]` |
| SixLabors.ImageSharp | 3.1.12 (transitive) | Texture encoding/decoding | **High advisory remains**; 3.2.x is license-gated |
| RestSharp | 114.1.0 | Live API/manifest requests | Upgraded from 108.0.3-alpha.0.5 |
| Newtonsoft.Json | 13.0.4 | Manifest/JSON/serialization | Used across app and harness |
| SkiaSharp | 2.88.9 (transitive) | Image/bitmap work | Comes through CUE4Parse-Conversion |
| AdonisUI / ClassicTheme | 1.17.1 | WPF UI | — |
| CommunityToolkit.Mvvm | 8.0.0 | MVVM source generators | — |
| DotNetZip | Removed | Was used for custom APK/ZIP reading | Replaced with `System.IO.Compression` |
| vgmstream | r2117 (release workflow, SHA-256 pinned) | Wwise audio to WAV | Built into the app as a ZIP |
| UsmapGen | v1.0.0 (release workflow, SHA-256 pinned) | Local `.usmap` generation | Built into the app |
| Blender add-on | repository Python | PSK/PSA/scene/material import | No third-party runtime dependency |

### Native build note

The solution build prints:

```text
CUE4Parse-Natives build failed. Continuing without it. ERROR: 'cmake' is not recognized...
```

This is an environment limitation, not a compile error. The CUE4Parse NuGet package supplies
`CUE4Parse-Natives.dll` for ACL-compressed animations. Installing CMake would allow a local native build.

## Packaging and release

- Release workflow: manual `workflow_dispatch`, checkout with submodules, .NET 10, restore, pinned vgmstream and
  usmapgen downloads with SHA-256 checks, single-file publish, add-on ZIP, release notes from `CHANGELOG.md`,
  GitHub release.
- CI workflow (added in the audit): restore/build solution, build harness, run `selftest`, Python syntax check,
  advisory report (non-blocking).
- The in-app updater reads `UpdateRepository` from assembly metadata (`skyrvkh/ValorantPorting`) with a fallback to
  the historical upstream repository. It verifies GitHub's SHA-256 digest when present.
- The updater still does not require a digest for older releases; that is a hardening item.

## Licensing and supply chain observations

- ImageSharp 3.1.12 is the only remaining known advisory. CUE4Parse-Conversion pins it exactly, and 3.2.x fails the
  build with `No Six Labors license found` unless a commercial license is available. The fix must come from an
  upstream CUE4Parse-Conversion update to ImageSharp 4.x or a licensed build.
- DotNetZip was removed; the custom APK provider now uses `System.IO.Compression`.
- vgmstream and usmapgen are pinned by hash in the release workflow. Oodle is downloaded through CUE4Parse's helper
  without a project-specific checksum; pinning/verification would strengthen supply-chain integrity.
- Release binaries are not code-signed.

## Divergence risks

- `ValorantPorting/Export/`, `ValorantPorting/ViewModels/`, `tests/export/` and `unreal/` are heavily modified; future
  upstream merges will conflict.
- Upstream is archived/less active; the fork is effectively the maintained line. A merge policy and regression gate
  matter more than upstream parity.
- The fork contains both Blender-first and Unreal destination code. The current scope treats Unreal as deferred, but
  shared manifest changes can affect both. Keep changes destination-neutral where practical.

## Recommendations

1. Record the fork's supported baseline and upstream commit in every release note.
2. Add a CI regression gate for the diagnostic harness and Blender tests.
3. Resolve the ImageSharp advisory through CUE4Parse-Conversion or an explicit documented exception.
4. Add a dependency review step to the release workflow (advisory report and license check).
5. Keep the updater repository configurable and require a digest for every downloaded asset.
