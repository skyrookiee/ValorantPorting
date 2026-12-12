# Upstream baseline and merge policy

This fork keeps the original upstream extraction pipeline intact and adds catalog/UI/Blender/security work. The
baseline is recorded for every release so a future upstream merge is a deliberate operation, not a surprise.

## Current baseline

| Item | Value |
|---|---|
| Upstream repository | `barboncino2901/ValorantPorting` |
| Baseline commit | `40405bc` (upstream 1.17.0, recorded at plan creation) |
| Fork release line | 1.17.x |
| CUE4Parse | `1.2.2.202612` (managed NuGet; conversion vendored) |
| Blender | 5.2.5 LTS (CI downloads the pinned Windows build) |
| Game build | live VALORANT paks under `F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks` |

## Fork-only features

- One header-only `MetadataIndex` with package fingerprints, quarantine and warm-start views.
- Agent / ability / weapon / melee / attachment / buddy / flex / finisher / map / VFX catalogs and inspectors.
- Explicit relationship authority (ability/melee/montage scopes, labeled pairs, Action library).
- Per-perspective gun attachment, shared-data duplicated guns, Action sets, delivery receipts.
- Map level tree, native Unreal map reconstruction and baked-lighting classification.
- Security hardening: required update digests, session token/path allowlist, temp cleanup, manifest file checks,
  structured parser errors and strict/best-effort modes.
- Vendored `third_party/CUE4Parse-Conversion` (Apache-2.0) with ImageSharp removed.

## Merge policy

1. **Upstream first for shared behavior.** Bug fixes that touch the original extractor/Blender importer are
   cherry-picked from upstream where possible; fork-only code stays in the catalog/UI/security modules.
2. **Every merge is gated.** A merge or dependency bump must pass:
   - `dotnet build ValorantPorting/ValorantPorting.csproj -c Release`
   - `GoldExport.exe selftest` (65 checks at this baseline)
   - `GoldExport.exe negcorpus`
   - `dotnet list ... package --vulnerable --include-transitive` (blocking)
   - the Blender 5.2.5 workflow (CI/release)
   - fixture-backed Blender tests locally when the change touches PSK/PSA import or scene animation.
3. **No silent count changes.** A source-count change must update `docs/research/30-complete-catalog-measurements.md`
   and `plan.md`, with the live-vs-baseline delta explained.
4. **Conflict hotspots.** `ValorantPorting/Export/`, `ValorantPorting/ViewModels/`, `tests/export/` and `unreal/` are
   heavily modified; resolve by keeping fork behavior behind the existing public entry points and re-running the
   catalog/Blender gates.
5. **Release notes.** Each release section names the upstream baseline, the fork-only changes in that release, the
   dependency/advisory status and any new known limitation. `CHANGELOG.md` is the source of the GitHub release text.
6. **Dependency updates.** Prefer upstream package updates; if a package must be forked (as with the conversion
   assembly), vendor it under `third_party/` with its license, a README describing the delta and a pinned upstream
   base. Do not add a direct dependency that requires a commercial license key without a recorded decision.

## Release checklist

- [ ] `plan.md` gates and per-tab DoD green.
- [ ] build + `selftest` + `negcorpus` green.
- [ ] Blender workflow green on the release commit.
- [ ] dependency advisory check clean.
- [ ] native/tool downloads pinned by SHA-256 (vgmstream, usmapgen, Blender).
- [ ] `CHANGELOG.md` section contains baseline, features, fixes and limitations.
