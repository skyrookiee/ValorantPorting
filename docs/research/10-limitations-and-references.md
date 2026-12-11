# Known limitations, unverified areas and references

## Verified in this pass

- Repository/build/environment baseline.
- Independent class scan of all 293,283 packages.
- Animation class index of 21,886 assets; 104 animations outside `/anim`.
- 30 agents with 211 explicit face/lower-body references, 0 missing from the catalog.
- 20 weapon families with 561 explicit animation-slot references, 2 literal nulls.
- Tab source counts (agents, skins, families, buddies, flexes, abilities, animations, maps, sounds, finishers).
- Blender 5.2.2 action persistence, LODs, markers, sockets and FP scene reuse.
- Gun contact diagnostic before/after animation.
- Manifest/file coverage over 20 sample manifests.
- Dependency advisory state and updater metadata.

## Not revalidated in this pass

- The full 7,186-export weapon audit (prior run recorded 0 failures).
- Full Ascent native map export/import/reload (prior run recorded the 3,965-actor result).
- Full Wushu montage native reload (prior run recorded sections/slots).
- Every material/texture pixel comparison.
- Every agent/weapon/buddy/flex/ability/finisher export.
- Live install mode (endpoint DNS failed).
- Unreal Engine destination (deferred by scope).

## Unverified hypotheses

- Explicit weapon slots cover all skin-specific montages; the audit used base weapon CDOs.
- Face/lower-body maps cover all runtime facial animation; AnimBlueprint state machines were not parsed.
- PSK preserves every UV channel, vertex color channel and morph target; this needs a numeric Blender comparison.
- Portable PBR materials reproduce source visual behavior for complex/animated skins.
- Map materials/lighting match the game under controlled rendering.
- The class index cache is safe across all future game patches; only current-build invalidation was tested.

## Blockers

| Blocker | Impact | Workaround |
|---|---|---|
| `cmake` missing | CUE4Parse-Natives submodule build prints a warning | NuGet native decompressor works; install CMake for a local native build |
| ImageSharp 3.2.x license | Cannot locally patch the transitive advisory | Wait for CUE4Parse-Conversion update or use a licensed build |
| Live manifest DNS | Live install mode not revalidated | Use local install mode; add fallback |
| No Blender in CI | Blender regressions are manual | Self-hosted/scheduled Blender runner |
| No full UE run in this pass | Native map/Unreal changes not revalidated | Prior evidence retained; rerun before claiming |

## Research references

### Local repository

- `ValorantPorting/Export/AssetCatalog.cs` — registry normalization and map worlds.
- `ValorantPorting/Export/AnimationCatalog.cs` — registry/path/index union.
- `ValorantPorting/Export/AnimationIndex.cs` — class-based animation cache.
- `ValorantPorting/Export/AnimationMontages.cs` — wrapper/sequence/additive classification.
- `ValorantPorting/Export/AnimationPairs.cs` — naming-based pairing (to be replaced/supplemented).
- `ValorantPorting/Export/AbilityResolver.cs` — IoStore import graph and ability resolution.
- `ValorantPorting/Export/ExportManifest.cs` — manifest, fidelity report, dependency summary.
- `ValorantPorting/Export/AssetIndex.cs` — package header cache, graph/plan/closure.
- `ValorantPorting/ViewModels/AssetHandlerViewModel.cs` — four primary-type tabs.
- `ValorantPorting/ViewModels/MainViewModel.cs` — animations, maps, sounds, exports.
- `ValorantPortingBlender/__init__.py` — importer, attachment, actions, materials.
- `tests/export/Program.cs` — research/diagnostic commands.
- `tests/blender/*.py` — headless Blender regressions.
- `docs/PLATFORM_AUDIT_2026-12-12.md` — platform audit baseline.
- `docs/DESTINATION_CAPABILITY_MATRIX.md` — destination limits.
- `docs/UNREAL_IMPORT_TEST.md` — prior Unreal validation.

### External documentation

- Blender 5.2 Python API: https://docs.blender.org/api/5.2/
- Blender Actions: https://docs.blender.org/manual/en/latest/animation/actions.html
- Blender NLA: https://docs.blender.org/manual/en/latest/editor/nla.html
- Blender Asset Browser: https://docs.blender.org/manual/en/latest/files/asset_libraries/
- CUE4Parse: https://github.com/FabianFG/CUE4Parse
- FModel: https://github.com/4sval/FModel
- Unreal Engine asset registry/serialization documentation (Epic Games).
- PSK/PSA importer lineage: https://github.com/Befzz/blender3d_import_psk_psa
- vgmstream: https://github.com/vgmstream/vgmstream
- valorant-api: https://valorant-api.com
- uedb mappings: https://uedb.dev

### Evidence artifacts

Generated under `C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\`:

- `classscan-all.json` — 293,283 packages / 368,434 assets / 74,724 classes.
- `animation-index.json` — 21,886 animation entries.
- `animindex.json` — path/index/union comparison and 104 missing entries.
- `animstateaudit.json` — 30 agents / 211 refs / 0 missing.
- `weaponaudit.json` — 20 families / 561 refs / 2 nulls.
- `tabaudit.json` — tab source counts.
- `coverage.json` — 20 manifests / 3,111 files / 0 unresolved.
- `asset-census.json` — registry classes/primary types.
- `animset-*.json` — synchronized animation bundles.
- Blender logs under `C:\Users\WH04M1\AppData\Local\Temp\opencode\audit-blender\`.

These artifacts are local research data; they are not committed to the repository.

## Confidence summary

| Area | Confidence |
|---|---|
| Package/class inventory | High |
| Animation inventory | High |
| Explicit weapon/agent relationships | High |
| Blender Actions/LODs/markers/sockets | High |
| Blender scene reuse | High for FP; medium for TP |
| Material/texture fidelity | Medium; sampled |
| Map fidelity | High for prior Ascent counts; medium for visuals |
| VFX reconstruction | Low; metadata only |
| Live install mode | Low; endpoint unavailable |
| Full Unreal parity | Not assessed; deferred |
