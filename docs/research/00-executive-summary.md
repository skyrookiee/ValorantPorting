# Executive summary

Date: 2026-12-12  
Repository: `F:\ValorantPorting`  
Research baseline: `77e8bac` (the follow-up commit adds the research tooling described below)  
Upstream: `barboncino2901/ValorantPorting` at `40405bc` (`1.17.0`)  
Primary destination: Blender 5.2.2 LTS  
Source: local VALORANT installation, 70 pak/ucas files, 32.28 GB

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
- `weaponaudit`: 20 weapon families expose **561 explicit animation-slot references** through
  `CharacterAnims1P`, `CharacterAnimsUpperBody3P`, `CharacterAnimsAltModeUpperBody3P`,
  `CharacterAnimsLowerBody3P` and their alt-mode variants; only two values are literal `None`.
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

### 2. Explicit animation relationships exist and are currently unused

`dumpweapon` shows that the base weapon CDO exposes named slots such as `IdleBaseAnimSlot1P`,
`LookAnimSlot1P`, `IdleBaseUpperBody3P`, `IdleLowerBody3P`, `RopeIdleUpperBody3P`, etc. The app's animation pairing
code (`AnimationPairs`) is name-based; `rg` finds no reference to `CharacterAnims1P`, `CharacterAnimsUpperBody3P`,
`AnimsFace3P` or `AnimsLowerBody3P` in the C# code.

This is the single largest animation-architecture opportunity: a resolver driven by the source maps would give
compatibility evidence that naming conventions cannot.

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
| Multi-action scene | 4 animation steps -> 5 Actions on 5 armatures; all persisted (`VP_ANIMSET_OK 5`) |
| Material switches | test scene had 0 switches (`VP_SWITCH_COUNT 0`) |

The FP scene has separate FP agent, TP agent, gun, magazine and sight armatures. Reuse works when the scene is
re-imported with `ReuseExistingArmatures`.

The `VP_WEAPON_CONTACT` diagnostic exposed a preview issue: before an animation is applied, the gun sits on the
rest-pose `R_WeaponPoint` socket and the measured hand-to-grip distance is about **1.09–1.13 m**. After the authored
idle/reload pose it drops to **0.03–0.20 m**. The gun is attached correctly, but a gun-only preview can look
detached until an idle pose is applied.

### 5. The UI is a catalog browser, not yet an asset collection builder

The current tabs show items, not the source relationships behind them. A user cannot currently:

- inspect the explicit animation slots for a weapon;
- filter animations by agent/weapon compatibility from source maps;
- select multiple compatible animations and export one reusable set;
- inspect map sublevels and animated props;
- inspect buddy/flex animations and sockets;
- see themes, content tiers, wallpapers or source package paths;
- inspect effect-only abilities/finishers or VFX metadata.

### 6. Dependency and security posture improved but is not finished

DotNetZip was removed and RestSharp upgraded to 114.1.0. `dotnet list package --vulnerable` now reports only
transitive `SixLabors.ImageSharp 3.1.12`; CUE4Parse-Conversion pins that exact version and the patched 3.2.x line is
license-gated. The live manifest endpoint (`fmodel.fortnite-api.com`) failed DNS resolution during this pass; local
install mode remains the validated path.

## Readiness assessment

| Area | Status |
|---|---|
| Local pak discovery | Strong; independent package/class scan works |
| Agent/weapon/buddy/flex catalogs | Good; counts match registry normalization |
| Animation discovery | Improved; class index finds 104 extra assets, but UI integration is partial |
| Animation compatibility | Weak; explicit source maps are unused |
| Blender geometry/materials/animations | Strong for validated scenes; no automated CI |
| Blender reusable project workflow | Partial; Actions persist and scenes reuse armatures, but bulk selection is missing |
| Maps | Strong native/visual path; UI exposes little of the source map structure |
| VFX/effect-only assets | Metadata/discovery only; no reconstruction |
| Tests/CI | Build + selftest exist; Blender tests are manual |
| Security | Improved; ImageSharp advisory remains |

## Highest-value next steps

1. **Build one metadata index service** that consolidates `AssetIndex`, `AnimationIndex` and `classscan` results,
   cached by game update, and expose its coverage in the UI.
2. **Add an explicit animation relationship resolver** using `CharacterAnims*`, `AnimsFace3P`,
   `AnimsLowerBody3P`, montage slots and skeleton identity; fall back to naming only when source maps are absent.
3. **Add a details/inspector panel** to every tab: source path, class, dependencies, sockets, materials, textures,
   animation slots, theme/tier, map level, and known approximations.
4. **Add bulk animation selection and a unified Blender set export** on top of the existing `animset` foundation.
5. **Add map and VFX inspectors** so effect-only and environmental assets are discoverable even when they cannot be
   reconstructed.
6. **Automate the Blender regression suite** (action persistence, LODs, markers, sockets, scene reuse) on a machine
   with Blender.
7. **Apply an idle pose automatically** when a gun is sent without an animation, or document the rest-pose behavior
   and add a one-click "align to idle" action.
