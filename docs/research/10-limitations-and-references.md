# Known limitations, unverified areas and references

## Verified in this pass

- Repository/build/environment baseline.
- Independent class scan of all 293,283 packages.
- Animation class index of 21,886 assets; 104 animations outside `/anim`.
- 30 agents with 211 explicit face/lower-body references, 0 missing from the catalog.
- 20 representative weapon families with 561 explicit animation-slot refs, 2 literal nulls; the third pass loaded
  all 1,443 skins and found **38,769 slots** (0 non-placeholder missing).
- Tab source counts (agents, skins, families, buddies, flexes, abilities, animations, maps, sounds, finishers).
- Blender 5.2.2 action persistence, LODs, markers, sockets and FP scene reuse.
- Gun contact diagnostic before/after animation.
- Manifest/file coverage over 20 sample manifests.
- Dependency advisory state and updater metadata.

Second pass:

- 14,684 ability packages / 17,982 assets / **178 primary objects / 169 classes / 130 roots** / 123 UIData / 174
  DataTables / 8,750 catalog animations; **69/130 roots without a model**.
- 11,929 attachment packages / 15,118 assets / 3,816 textures.
- 180 melee skins / 296 levels / 442 chromas; 29 explicit slots on `Melee_Nexus`, 0 missing.
- 1,443 skin CDOs / **2,746 resolved levels / 2,997 resolved chromas** in 5.31 s, 0 errors (array lengths
  2,754/3,000 include null holes).
- 40 buddy animations / 5 buddy animation blueprints; 302 flex animations.
- Ascent 43 sublevels / 40 `_BuiltData` / 25 `.ubulk`; 1 global LevelSequence.
- Wushu 12-mip texture export; Hellfire material 8 textures / 8 scalars / 1 vector / 0 switches.
- Agent UIData abilities/tags/colors and `StartingEquippableClasses` evidence.
- Weapon one-shot pairing: FP 2,046/3,465, TP 95/297, 3,936 unresolved core actions (not all defects).

## Not revalidated in this pass

- The full 7,186-export weapon audit (prior run recorded 0 failures).
- Full Ascent native map export/import/reload (prior run recorded the 3,965-actor result).
- Full Wushu montage native reload (prior run recorded sections/slots).
- Every material/texture pixel comparison.
- Every agent/weapon/buddy/flex/ability/finisher export.
- Live install mode (endpoint DNS failed).
- Unreal Engine destination (deferred by scope).

## Unverified hypotheses

- Explicit weapon slots cover all skin-specific montages; the audit used base weapon CDOs. One-shot actions are still
  name-paired, and melee slots are measured for only one representative skin.
- Face/lower-body maps cover all runtime facial animation; AnimBlueprint state machines were not parsed.
- Ability/totem explicit maps cover all ability/flex animation relationships; only Wushu and Airhorn were sampled.
- PSK preserves extra UV sets and vertex colors (the writer/importer support them), but morph targets are disabled in
  the Blender path (`ExportHelpers.cs:43`) and no non-empty source morph target was measured.
- Portable PBR materials reproduce source visual behavior for complex/animated skins.
- Map materials/lighting match the game under controlled rendering; baked lightmaps are not used at all.
- The class index cache is safe across all future game patches; only current-build invalidation was tested.
- The 169 `AbilityPrimaryAsset` objects are the complete ability catalog; some abilities may be defined only inside
  character/ability Blueprints without a primary asset.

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
