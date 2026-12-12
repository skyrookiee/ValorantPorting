# Executive summary

Date: 2026-12-12  
Repository: `F:\ValorantPorting`  
Research baseline: `8e32932`; 136 commits ahead of upstream, 139 files changed (+22,518/-368)  
Upstream: `barboncino2901/ValorantPorting` at `40405bc` (`1.17.0`)  
Primary destination: Blender 5.2.2 LTS  
Source: local VALORANT installation, 70 pak/ucas files, 32.28 GB

> **Post-execution update 2026-12-13:** all phase gates are closed. `selftest` is 69/69, the parser negative corpus is
> 10/10, the ImageSharp advisory is removed by the vendored conversion, and Blender 5.2.5 runs in CI/release. See
> `docs/research/14-research-log.md` for the final evidence; this summary remains the audit-time snapshot.

## What was measured

The investigation added independent, package-header-level inventory tools rather than relying on the asset
registry or the UI:

- `classscan`: scanned all **293,283** `.uasset`/`.umap` packages, **368,434** top-level assets, **74,724** distinct
  export class names, **0 failures**, in **34.55 s** with parallel package-header reads.
- `animindex`: built a cached class-based animation index of **21,886** animation assets from **292,356** packages,
  **0 failures**; the existing path scan found **22,823** catalog entries, and the union is **22,927**.
- `animindex` found **104 animation assets outside the `/anim` path scan**, including live-narrative clips, finisher
  VFX montages, skin-specific gun montages, buddy/totem clips, environmental props and game-mode animations.
- `animstateaudit`: 30 playable agents expose **211 explicit face/lower-body animation references** through
  `AnimationStateComponent`; the union catalog covers all 211.
- `weaponaudit`: 20 representative gun families expose **561 explicit animation-slot references** through
  `CharacterAnims1P`, `CharacterAnimsUpperBody3P`, `CharacterAnimsAltModeUpperBody3P`,
  `CharacterAnimsLowerBody3P` and their alt-mode variants; only two values are literal `None`. The third pass loaded
  **all 1,443 skins** and found **38,769 explicit slots** (16,271 1P / 14,664 UB 3P / 3,128 alt UB 3P / 2,539 alt
  1P / 2,127 LB 3P / 40 alt LB), with 0 non-placeholder missing.
- `tabaudit`: source catalogs contain 30 agents, 1,443 skins, 20 weapon families, 929 buddies, 24 flexes,
  100 ability model files, 927 `.umap` packages, 28 `MapDataAsset`s, 22,154 sounds and 61 finisher source folders.

## Headline findings

### 1. The app has much more source data than it exposes

The asset registry alone contains 49 classes and 101 primary asset types. The UI gates four primary types directly
(`CharacterDataAsset`, `EquippableSkinDataAsset`, `EquippableCharmDataAsset`, `TotemDataAsset`) and uses specialized
lists for animations, maps, sounds and finishers. This is a sensible first-pass catalog, but it hides:

- explicit weapon animation slots;
- explicit agent face/lower-body/glide/rope animation relationships;
- weapon attachments and forced attachments;
- skin themes, content tiers, wallpapers and UUIDs;
- map sublevels, actors and environmental animations;
- effect-only abilities/finishers and most VFX assets;
- material/texture/source metadata for selected assets.

### 2. Explicit animation relationships exist; agent/weapon maps are read, ability/totem maps are not

`dumpweapon` shows that the base weapon CDO exposes named slots such as `IdleBaseAnimSlot1P`,
`LookAnimSlot1P`, `IdleBaseUpperBody3P`, `IdleLowerBody3P`, `RopeIdleUpperBody3P`, etc. The new
`AnimationRelationships` service reads `AnimsFace3P`, `AnimsLowerBody3P` and `CharacterAnims*`, exposes a summary
and selected-clip context, and the scene filter uses it. The pairing and one-shot action logic is still name-based,
and ability/totem `CharacterAnims*` maps are not read at all. The resolver is therefore **partial**, not the final
compatibility authority.

This remains the single largest animation-architecture opportunity: source maps plus skeleton identity should drive
compatibility, with naming only as a labeled fallback.

### 3. The animation path scan was incomplete

The old `AnimationCatalog.Build` used `/anim` plus a finisher regex. The independent class index found 104
animation assets outside that rule. Examples include:

- `/Game/Characters/Hunter/S0/LiveNarrative/NPE_Hunter_S0_*`
- `/Game/Equippables/Finishers/.../VFX/..._Montage`
- `/Game/Equippables/Guns/Attachments/RedDot/Cyberpunk/..._Montage`
- `/Game/Equippables/Guns/Rifles/AK/Skymage/Anims/...` with a different object name
- `/Game/Environment/Ascent/Asset/Props/SwitchRoom/0/SwitchRoom_0_SwitchBox_Anim`
- `/Game/Equippables/Buddies/.../GN_Buddies_*_Anim`
- `/Game/GameModes/Orbs/SpookyGhosts/TP_SpookyGhosts_Idle`

The new `AnimationIndex` cache fixes discovery on later starts. The app falls back to the path scan while the
index is being built and logs that a restart is needed to include newly discovered entries.

### 4. Blender reconstruction is strong, but the workflow is still one-animation-at-a-time

Validated Blender 5.2.2 experiments:

| Test | Result |
|---|---|
| FP action persistence | 3 Actions before/after save/reopen, all persistent (`VP_ACTION_PERSISTENCE_OK 3`) |
| LOD chain | 3 LOD armatures/meshes found (`VP_LODS_OK 3`) |
| Event markers | 2 audio markers + 2 section markers (`VP_EVENT_MARKERS_OK 4`) |
| Sockets | `SOCKET_CS_WeaponPoint` follows `R_WeaponPoint` (`VP_SOCKET_EMPTY_OK`) |
| FP scene reuse | 5 armatures reused, no duplicates (`VP_SCENE_REUSE_OK 5`) |
| Multi-action scene | fresh 6-step FP+TP scene -> **8 Actions on 5 armatures**; all persisted (`VP_ANIMSET_OK 8`); TP gun attachment warning (F-39) |
| Material switches | test scene had 0 switches (`VP_SWITCH_COUNT 0`) |

The FP scene has separate FP agent, TP agent, gun, magazine and sight armatures. Reuse works when the scene is
re-imported with `ReuseExistingArmatures`.

The `VP_WEAPON_CONTACT` diagnostic exposed a preview issue: before an animation is applied, the gun sits on the
rest-pose `R_WeaponPoint` socket and the measured hand-to-grip distance is about **1.09–1.13 m**. After the authored
idle/reload pose it drops to **0.03–0.20 m**. The gun is attached correctly, but a gun-only preview can look
detached until an idle pose is applied.

### 5. The UI is a catalog browser, not yet an asset collection builder

The current tabs now show source paths, agent role/codename/shipping name, skin theme/tier, buddy level count, flex
totem name and an explicit-slot summary. They still do not let a user:

- inspect the full ability roster and effect-only abilities;
- see ability/totem explicit animation maps;
- filter ability or melee animations by their real source clips;
- inspect attachments, per-level model/FX overrides, wallpapers or streamed videos;
- inspect map sublevels, UIData, animated props or baked-lighting coverage;
- select multiple compatible animations and export one reusable Action library;
- distinguish “sent to Blender” from “imported successfully”.

### 6. Dependency and security posture improved but is not finished

DotNetZip was removed and RestSharp upgraded to 114.1.0. `dotnet list package --vulnerable` now reports only
transitive `SixLabors.ImageSharp 3.1.12`; CUE4Parse-Conversion pins that exact version and the patched 3.2.x line is
license-gated. The live manifest endpoint (`fmodel.fortnite-api.com`) failed DNS resolution during this pass; local
install mode remains the validated path.

## Second-pass deep-pak findings

The second pass measured the families behind the tabs rather than only the catalogs the tabs expose:

- **Abilities:** 14,684 packages, 17,982 assets, **178** `AbilityPrimaryAsset` path objects / 169 classes / **130
  roots**, 123 UIData, 174 tuning DataTables, **8,750** path-catalog animations (8,767 sequence+montage class
  assets). **61 roots have a UI-eligible model; 69 are effect-only/meshless.** 109 roots expose `CharacterAnims*`
  maps with **2,098** root slots (2,119 per primary-asset row) and 1,622 unique targets.
- **Abilities have explicit animation maps.** `Ability_Wushu_E_Dash_C` exposes
  `CharacterAnimsUpperBody3P`, `EquippableSlot = EAresItemSlot::Ability2`, `WarningFXC`, `AlwaysMovementRatio` and
  1P/3P mesh components. The ability filter currently accepts only `AB_`/`ABTP_`/`ABCS_`, while the folders contain
  5,876 `TP_` and 2,808 `FP_` files.
- **Agent ability rosters are explicit and vary:** 20 agents have a 4-entry `UIData.Abilities` map (Q/E/C/X); 10
  have a 5-entry map including passive (130 entries total). `StartingEquippableClasses` has 6 entries for 20 agents,
  7 for 9 and 8 for 1. Neither property is read as the roster today.
- **Attachments are a first-class family:** 11,929 packages, 15,118 assets, 3,816 textures, 2,914 material
  instances, 139 animations and 92 montages. The registry has only 15 normalized attachment data assets, but there
  is no attachment browser.
- **Melee is a full weapon category:** 180 skins, 296 levels, 442 chromas, 25,895 packages, 32,601 assets and 3,236
  animations. **All 180 expose the same 29 slots: 5,220 explicit refs, 0 missing** (2,520 1P / 2,340 UB 3P / 360
  LB 3P). `WeaponFamilies` and `weaponaudit` skip melee because the path has no `Guns` segment; the melee animation
  filter accepts only `EQ_`/`GN_` while the folders contain 2,068 `FP_Core_Melee_*` files.
- **Skin CDOs are richer than the UI:** 1,443 skins load in **5.31 s** with 0 errors, resolving **2,746 levels and
  2,997 chromas** (matching the registry). Overrides: 965 skins with attachment overrides; 1,599 levels with effect
  overrides, 1,471 with model-viewer FXC, 1,883 with videos; 943 chromas with attachment overrides, 983 with
  model-viewer FXC, 895 with videos.
- **Finishers/buddies/flexes:** 61 finisher folders (34 with models, 27 effect-only, 65 model instances, 52
  chromas); 929 buddies (1 level each; 238 animation refs, 42 idle FXC, 30 fire FXC); 24 flexes (8 with explicit
  maps / 39 slots, 282 path-catalog animations, 18 model-viewer FX, 5 inspect FX).
- **Pak-native UI metadata exists:** agent/skin/chroma/ability/map `UIData` contains display names, descriptions,
  icons, backgrounds, map coordinates and minimap transforms. The app currently depends on valorant-api + cache for
  names/groups; `StartingEquippableClasses` and `UIData.Abilities` are a stronger source.
- **Blender delivery is fire-and-forget UDP.** `BlenderService` sends chunks and `MessageFinished` but receives no
  acknowledgement; callers log “Sent” immediately. A successful socket write is not proof of a successful import.
- **Map structure is larger than the flat list:** 28 map assets, 915 sublevels, 853 `_BuiltData` and 585 `.ubulk`
  under their folders. Ascent alone has 43 / 40 / 25. No exporter references baked lighting; UIData map
  names/coordinates are unused.

## Readiness assessment

| Area | Status |
|---|---|
| Local pak discovery | Strong; independent package/class scan works |
| Agent/weapon/buddy/flex catalogs | Good; counts match registry normalization; melee is 180 skins but not in family audit |
| Ability catalog | Weak; model-only, 69/130 roots hidden, 178 primary assets unused |
| Attachments | Export relationships partly handled; no browser and no dedicated audit |
| Melee | 180 skins / 5,220 slots audited; not a family in the UI/audit path |
| Animation discovery | Improved; class index finds 104 extra assets, but UI integration is partial |
| Animation compatibility | Partial; agent/weapon maps read, ability/totem maps unused, one-shot pairing name-based |
| Blender geometry/materials/animations | Strong for validated scenes; no automated CI |
| Blender reusable project workflow | Partial; Actions persist and scenes reuse armatures, but bulk selection and delivery status are missing |
| Maps | Strong native/visual path; UIData, sublevels, animated props and baked lighting are not exposed |
| VFX/effect-only assets | Metadata/discovery only; no reconstruction |
| Tests/CI | Build + selftest exist; Blender tests are manual |
| Security/update | Improved; ImageSharp advisory remains; update digest is optional |

## Highest-value next steps

1. **Add an ability catalog from the pak**, not model files: 178 primary-asset rows under 130 roots, UIData
   name/description/icon, 2,098 slots, 69 effect-only roots, 8,750 animations, 174 tuning DataTables. Link agent
   `UIData.Abilities` (130 entries) and `StartingEquippableClasses` (6–8 per agent) to the same rows.
2. **Fix ability/melee animation scope:** filter by folder + explicit map first, then label by prefix. The current
   `AB_`/`ABTP_`/`ABCS_` and `EQ_`/`GN_` filters hide most source clips.
3. **Make melee a first-class weapon family:** 180 skins / 296 levels / 442 chromas / **5,220 explicit slots**; the
   audit is complete (29/skin, 0 missing), but the UI/audit path still excludes melee.
4. **Add attachment, per-level override and pak-UIData inspectors:** 11,929 attachment packages, bullet/shell/buddy
   mount/effect overrides, wallpaper/video/UUID, map UIData/minimap transform.
5. **Make the explicit resolver authoritative** for state/pose slots, and label one-shot pairs
   explicit/shared/name-only/retargeted.
6. **Add bulk animation selection and a unified Blender Action library** on top of the existing `animset` foundation.
7. **Separate delivery from success** with a request/response protocol and an import receipt.
8. **Automate the Blender regression suite** (action persistence, multi-action, LODs, markers, sockets, scene reuse)
   on a machine with Blender.
9. **Apply an idle pose automatically** when a gun is sent without an animation, or document the rest-pose behavior
   and add a one-click “align to idle” action.
10. **Re-run the full 7,186-export and Ascent native reload** on the latest HEAD before making release-level claims.
