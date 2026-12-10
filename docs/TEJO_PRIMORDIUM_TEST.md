# Tejo + Primordium Vandal animation test

> **Scope:** Tejo + Primordium Vandal is the first **example/reference fixture**, not a special case. The socket,
> orientation, FP/GN composition and chroma lessons apply to every agent and gun in the pak files. The generic
> remediation plan is `plan.md`; the reusable prompts are in `prompts/`.

Date: 2026-12-10  
Game: VALORANT 13.11, local PC install  
Parser: CUE4Parse `6d8799ac` used read-only (no CUE4Parse changes, branches or commits)  
Mappings: local UsmapGen mapping for the installed 13.11 executable

> **2026-12-10 correction (read this first).** Everything below the next heading that claims `0.0000 m` holds or
> camera-space/IK calibration is **superseded and invalid**. It measured the add-on moving the gun to the camera and
> IK-ing hands onto it, not the pak's authored hold. **FP is the player's first-person viewmodel (arms only); TP is
> the full-body world model for bots/enemies; CS is the menu model. Keep the roles separate; never merge FP and TP
> or apply one role's animation to the other.** The real game setup is in the equippable CDO:
> `CharacterAnims1P` -> `FP_Core_AK_S0_IdlePose` + `FP_Core_Burst_S0_IdleAdd` (additive) + Carbine aim offsets;
> `CharacterAnimsUpperBody3P` -> `TP_Core_AK_S0_IdlePose_UB` (+ `TP_Core_Idle_UB` additive);
> `CharacterAnimsLowerBody3P` -> `TP_Core_Idle_LB`; `LeftHandIKEnabled` / `RightHandIKEnabled` are true.
> The viewer's own data attaches **its GLB weapon** to **`R_WeaponMaster`** with default rotation
> `{X:0,Y:90,Z:0}`, parents the camera to the `Camera` bone with offset `(0,1,0)` and FOV `43.383`, and plays
> **separate `GN_Core_AK_S0_*` gun animations** (`Equip`, `Fire`, `Reload`) with the FP arm clips. Its GLB gun root
> has a 180-degree rotation the exported pak mesh does not; applying that bone/rotation to the pak Hellfire mesh rolls
> the left hand on top. The pak mesh keeps `R_WeaponPoint`: measured on the real idle, 1P barrel dot 0.995, right
> 7.0 cm, left 3.3 cm; 3P barrel dot 0.995, right 9.2 cm, left 14.0 cm. A scene also hides the unused FP/TP/CS
> models, so a gun preview shows **one agent**, not two. The fixture's assets are actually **AK Hellfire**, not
> Primordium; that name/asset mismatch is still open. See `docs/PAK_ASSET_AUDIT.md` for the full side-by-side
> GLB-versus-pak audit: our FP bone/idle/gun world transforms match the Kingdom GLBs to millimetres. Phase 1 fixed
> the preview camera and the FP `HiddenOutline` shells; the remaining visible difference is the gun
> skin/material/lighting pass. The FP + GN animation composition is implemented and measured in the Phase 2 section
> below; the earlier statement that it was missing is historical.

## Phase 1 - reference-viewer camera and FP sections (2026-12-11)

The add-on now adds two cameras on the FP arms' `Camera` bone, both following it:

| Camera | FOV | Use |
|---|---:|---|
| `1st person camera` | 103° horizontal | gameplay view |
| `Reference viewer (1P)` | 43.383° vertical (70.53° horizontal at 16:9) | like-for-like Kingdom Archives comparison |

The earlier FP preview's silver “gauntlet” was the five `Cashew_HiddenOutlineMesh_M` stencil shells, not the arm
material. The exporter marks them (`DisabledSections` 5–9), and the add-on now also removes any section whose
material name contains `HiddenOutline` after the materials are assigned, so old scenes with an empty list are fixed.
The FP mesh drops from 37,284 to 21,304 faces; the real black glove/dark sleeve and skin wrist are visible.

Verified by `tests/calibration/audit_scene.py` (`cameras` block, `hidden_outline_faces: 0`) and the
`Reference_viewer_1P.png` / `1st_person_camera.png` pair from `render_reference_viewer.py`. The side-by-side
comparison is `F:\tests\Tejo_Default_Vandal\previews\phase1_comparison.png`.

## Phase 2 - FP arm + GN gun composition (2026-12-11)

The app now derives the gun's own clip from the arm clip by name (`FP_Core_AK_S0_Reload` ->
`GN_Core_AK_S0_Reload`), exports both PSAs, and sends them in one animation step (`GunAnimationPath`). The add-on
applies the GN clip to the attached gun's armature on the same frames; the gun stays on `R_WeaponPoint`, with no
camera-space move and no hand IK. The Animations tab's direct send uses the same pairing.

Verified through `tests/calibration/audit_scene.py --pairs tests/calibration/phase2-actions.json` on the default
Vandal scene, every arm frame. The trigger criterion is measured on the **deformed finger/palm mesh vs the
trigger mesh**, not bone centers:
- **PASS** on the original `<3 cm`: Equip **27.40 mm**, Fire **11.77 mm**, Reload **29.79 mm**.
- The bone-center distances (4.2-4.9 cm to `R_Index_Pad`) are diagnostics only; the trigger bone is a pivot inside
  the trigger guard and the glove wraps around it. The Kingdom `FP_Vandal.glb` reference has the same bone-center
  geometry (trigger to `R_Index_Pad` 8.0 cm, to `R_Index3` 4.4 cm).
- Measurement (`F:\tests\Tejo_Default_Vandal\previews\phase2-pairs.json`):

| Action | arm frames | gun action | left target max | trigger surface max (bone center) | barrel min | gun part motion |
|---|---:|---|---:|---:|---:|---|
| Equip | 0-40 | `GN_Core_AK_S0_Equip` | 2.68 mm | 27.40 mm (4.24 cm) | 0.7995* | charging handle 14.8 cm |
| Fire | 0-8 | `GN_Core_AK_S0_Fire` | 0.06 mm | 11.77 mm (4.23 cm) | 0.9946 | trigger 31.7 deg, charging handle 13.2 cm |
| Reload | 0-71 | `GN_Core_AK_S0_Reload` | 0.55 mm | 29.79 mm (4.90 cm) | 0.8446* | magazine 85.4 cm, charging handle 14.2 cm, bullet 81.9 cm |

`*` Equip/reload intentionally tilt the gun away from the camera; only fire asserts the barrel direction.
The scene-path check (`phase2-scene-reload.json`) also passes: both actions are 0-70 and the left-target error is
0.04 mm at frame 35. No IK or gun move is used.

The FP previews at equip/fire/reload are in `F:\tests\Tejo_Default_Vandal\previews\*.png`. The FP glove/sleeve now
matches the reference (the silver shell was the HiddenOutline section, fixed in Phase 1); the gun's lighter tone
under the test studio is a Phase 3 material/lighting item, not animation composition.

## Phase 3 - selected chroma/level materials (2026-12-11)

The first fixture is the default Vandal (`AK_S0_MI`, `Reddot_S0_MI`, `Tritium_MI`). The old export discarded a
selected chroma whenever the chosen level was not the highest; that guard was removed. Actual Blender GN_* material
slots, checked by `tests/calibration/audit_materials.py` (6/6):

| Case | Expected materials |
|---|---|
| Default Vandal | `AK_S0_MI`, `Reddot_S0_MI`, `Tritium_MI` |
| Hellfire Gold v3 | `AK_Hellfire_v3_MI`, `RedDot_Hellfire_v3_MI` |
| Hellfire v1 Level 2 | `AK_Hellfire_v1_MI`, `RedDot_Hellfire_v1_MI` |
| Phantom Hellfire v3 | `Carbine_Hellfire_v3_MI`, `Silencer_Hellfire_v3_MI` |
| Spectre Acrylic v3 | `MP5_Acrylic_v3_MI`, `Silencer_Acrylic_v3_MI`, `MP5_Acrylic_v3_Magazine_MI` |
| Ares Alien Level 1 | `HMG_Alien_MI`, `RedDot_Alien_MI`, `1P_Alien_Decals_MI` |

No base `AK_Hellfire_MI`/`Carbine_Hellfire_MI`/`MP5_Acrylic_MI` leaks into the selected v3 slots. The Gold and v1
reference renders are in `C:\Users\WH04M1\AppData\Local\Temp\opencode\phase3-render-gold` and
`...phase3-render-v1`.

## First-person gameplay reference (2026-12-10)

- A real Sandwept Vandal 1P screenshot (`%TEMP%\opencode\refs\sandwept_1p.png`) shows the gun in the **lower-right**
  (stock at the bottom-right edge, muzzle toward the centre), the right hand on the grip and the left hand on the
  handguard. Only gloves/forearms are visible, never a jacket torso.
- The Kingdom Archives Tejo FP Vandal viewer (`kingdomarchives.com/modelviewer/tejo-fp?held=vandal`) shows the same:
  dark glove/forearm at the bottom-left and bottom-centre, no blazer/jacket body, gun stock bottom-right.
- Projecting the pak pose through the FP `Camera` bone gives the same composition: gun root NDC `(0.70, -0.01)`,
  muzzle `(0.56, 0.44)`, left hand `(0.58, 0.28)`, right hand `(0.85, -0.32)` in a 16:9 103-degree camera.
- **Still open:** the preview camera at the `Camera` bone sits inside the shoulder/sleeve geometry (the game hides
  those sections or uses its 1P viewmodel pass). That is why 1P previews still show a large sleeve/stock shape even
  though the gun is on the correct socket. Do not "fix" this by moving the gun to the camera again.

## Assets

| Item | Internal asset |
|---|---|
| Tejo | `ShooterGame/Content/Characters/Cashew/Cashew_PrimaryAsset` |
| "Primordium Vandal" (actually **AK Hellfire**) | `ShooterGame/Content/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset` |

## Coverage

| Group | Target | Total | Exported |
|---|---|---:|---:|
| Tejo 3P + shared core | `agent:TP` | 364 | 364 |
| Tejo 1P arms + shared core | `agent:FP` | 34 | 33 |
| Tejo character select | `agent:CS` | 5 | 5 |
| Tejo abilities | agent/ability | 340 | 333 |
| Primordium/base Vandal (visible) | `gun` | 7 | 7 |
| Hellfire FP-arm montages (non-Lv3) | `agent:FP` | 3 | 3 |
| **Total** | | **753** | **745** |

The 8 export failures are additive animations measured against their own first pose: the game files do not
keep the base pose, so the app correctly refuses to write a broken PSA.

## Blender validation (5.2.2)

- **710/710 applicable clips applied successfully**.
- **613/613 intended combinations passed**:
  - 610 Tejo TP clips with the Vandal reload active on the attached gun.
  - 3 Hellfire 1P-arm clips re-tested with the gun attached to the 1P arms (the initial 3 “failures” were
    a test-target error: `FP_` montages are 1P arm animations, not gun-skeleton animations).
- Rig checks:
  - Gun constrained to `R_WeaponPoint` (the old fixture; the final add-on uses the FP `Camera` socket for holds).
  - Tejo FP/TP/CS rigs all imported.
  - Full-body `_UB`/`_LB` pairs merged into one action.
  - Agent + gun timeline union covers the longer action.
- 35 `AB_`/`ABTP_` ability-prop clips were exported but need their ability prop rigs; they were not applied in
  this scene.
- The full validation scene was saved; the PSAs and CSV are the complete animation library.

## Weapon attachment calibration (2026-12-10) - SUPERSEDED

The first hold diagnosis was wrong because it compared **wrists** and measured a stale reload pose. The rig's wrist
is ~10 cm behind the trigger; the fingers are the contact points. Re-measured with the new add-on:

| Metric | 1P | 3P |
|---|---:|---:|
| barrel dot forward | **1.0000** | **1.0000** |
| trigger → nearest right finger | **0.0000 m** (`R_Index1`) | **0.0001 m** (`R_Middle1`) |
| foregrip → nearest left finger | **0.0001 m** (`L_Middle1`) | **0.0001 m** (`L_Middle1`) |
| gun scale | 1.0 | 1.0 |

- **1P hold:** the gun is on the FP `Camera` bone (camera-space socket); the right/left hands are IK'd to the
  trigger/foregrip. The placement is seeded by calibrating the hand socket (`R_WeaponPoint`) first, so the framing is
  continuous with the old hand-parented result.
- **1P transitions:** reload/equip/fire/inspect switch the gun back to `R_WeaponPoint`; the baked FP arm clip moves
  the gun and hands together, and the hold IK is disabled.
- **3P:** Tejo's `TP_Core_Idle` is an unarmed body pose, so the gun floated ~30 cm in front of the hands. The new
  calibration keeps it on the torso-relative `MasterWeapon` socket and solves both arms with chain-3 IK; the middle
  fingers land on the trigger and foregrip, and the IK targets are parented to the gun so they follow its animations.
- Validated blends:
  `F:\tests\Tejo_Primordium_Vandal\Calibration\Tejo_Primordium_1P_Fixed.blend` and
  `..._3P_Fixed.blend`. A small rebuilt demo/1P pair with fresh previews is in
  `F:\tests\Tejo_Primordium_Vandal\Rebuild_20261210\`. The earlier demo/1P/all-animations blends predate this
  calibration and are stale.
- Calibration harness: `tests/calibration/measure_weapon.py`; builders: `tests/calibration/build_fixture.py`,
  `tests/calibration/rebuild_demo.py`, `tests/calibration/build_gold_fixture.py`, `tests/calibration/run_matrix.py`.
- The table is the idle hold. Reload/equip/inspect intentionally move the hands/gun; validate them as transitions.

## Gold v3 and generic matrix (2026-12-10)

The headless exporter (`tests/export/`) uses the app's own `ExportData.Create` with the selected chroma/level, then
Blender imports the result. Gold v3 is now actually in the package:

- `Gold_v3\Tejo_Primordium_Gold_1P.blend`
- `Gold_v3\Tejo_Primordium_Gold_3P.blend`
- gun materials: `AK_Hellfire_v3_MI`, `RedDot_Hellfire_v3_MI`; no Standard material.
- previews: `Gold_v3\previews\02_gold_1p_idle.png`, `01_gold_3p_idle.png`.

Matrix (five agents x seven weapon categories, 18 scenes, both views, shared core idle):

| Pair | View | barrel | right grip | left grip | material |
|---|---|---:|---:|---:|---|
| Jett + Vandal | TP | 0.99999 | 0.00008 | 0.00011 | `AK_Hellfire_v3_MI` |
| Jett + Vandal | FP | 1.00000 | 0.00000 | 0.00012 | `AK_Hellfire_v3_MI` |
| Raze + Phantom | TP | 0.99999 | 0.00009 | 0.00016 | `Carbine_Hellfire_v3_MI` |
| Raze + Phantom | FP | 1.00000 | 0.00000 | 0.00028 | `Carbine_Hellfire_v3_MI` |
| KAY/O + Sheriff | TP | 0.99999 | 0.00011 | n/a* | `Revolver_Antares2_v3_MI` |
| KAY/O + Sheriff | FP | 1.00000 | 0.00000 | n/a* | `Revolver_Antares2_v3_MI` |
| Tejo + Operator | TP | 0.99999 | 0.00004 | 0.00011 | `BoltSniper_Dragon_Red_MI` |
| Tejo + Operator | FP | 1.00000 | 0.00000 | 0.00009 | `BoltSniper_Dragon_Red_MI` |
| Tejo + Judge | TP | 0.99999 | 0.00010 | 0.00007 | `AutoShotgun_Cyberknight_v3_MI` |
| Tejo + Judge | FP | 1.00000 | 0.00000 | 0.00009 | `AutoShotgun_Cyberknight_v3_MI` |

`*` Sidearms are held right-hand-only; the left-hand foregrip check does not apply. Full data:
`tests/calibration/matrix-results.json`; previews in `Gold_v3\matrix\*.png`.

Additional scenes (all pass): Tejo + Spectre Acrylic v3 (SMG), Tejo + Ares Alien Lv2 (LMG; `ExportChoices` level 1 is
0-based), Brimstone + Vandal Gold (fifth agent), and Jett + Vandal v1/level 2. The v1 style provided no
`StyleMaterials` (base material name remained), so that specific style asset still needs investigation; the holds and
scene are valid. Melee Afterglow2 attaches to `R_WeaponPoint`; gun buddy 809 attaches to the gun's `Gun_Buddy` (both
verified by object/constraint: `EQ_Melee_Afterglow2_Lv2_Skelmesh` and `GN_Buddies_Charm_809_Skelmesh`).

The 1P calibration now puts the **trigger** on the nearest right finger (fixing the sniper's longer trigger offset)
and adds a left-hand hold IK when the rifle FP pose cannot reach a long gun's foregrip. Reload/equip/inspect/fire
clips disable the left IK so their baked hand motion plays.

## Regression (2026-12-10)

`Rebuild_20261210\Tejo_Primordium_Vandal_AllAnimations_Fixed.blend`:

- **710 actions / 710 fake users / 710 action slots / 0 empty frame ranges**.
- CS/FP/TP rigs + gun/mag/RedDot imported; the gun is on `TP_Cashew`'s `MasterWeapon` with the calibrated hold.
- `tests/blender/test_scene_animation.py` passes (timeline union, refused animation, missing target, targetless
  animation, missing hand socket).
- The 18-scene matrix and `matrix-results.json` pass (18/18).
- `tests/calibration/regress_actions.py`: **1077 sampled frames, 69 calibrated hold checks, 0 pose failures,
  0 contact failures**. The saved all-animations blend is a static IK snapshot; applying a hold action through the
  add-on re-solves the 3P hold for that pose.

A frame-by-frame visual sampling of every action remains a residual review item; the action count/slot/range and the
calibrated hold checks all pass.

## Local artifacts (this machine)

`%TEMP%\opencode\tejo-fixture`:

- `Assets/ShooterGame/Content/...` — PSK/PSKX/PSA files.
- `scene.json` — Tejo (FP/TP/CS) + Primordium Vandal scene.
- `fixture-animations.json` / `.csv` — all clips, targets, paths and status.
- `extra-animations.json` — three non-Lv3 Hellfire FP-arm montages.
- `tejo-primordium-full.blend` — validation scene.
- `blender-validation.json`, `blender-fp-validation.json`, `blender-validation-final.json`.
- `README.md` — fixture usage notes.

The installed Blender 5.2 add-on was replaced with the fixed local build
(`%APPDATA%\Blender Foundation\Blender\5.2\scripts\addons\ValorantPortingBlender`); the previous copy is backed
up in `%TEMP%\opencode\blender-addon-backup-20261210`.

## Known gaps

These are properties of the current generic pipeline, not Tejo/Primordium-only cases:

- Additive clips cannot be exported standalone by design; use them as layers over a base animation.
- The original `Tejo_Primordium_Vandal_Demo/1P/AllAnimations` blends predate the 1P/3P hold calibration; the rebuilt
  versions are in `Rebuild_20261210/` and `Calibration/`.
- Gold v3 and level 4 are exported and verified. The matrix also exercises Phantom/Sheriff/Spectre/Judge v3, Operator
  Red, Ares Lv2 and a Vandal v1/level-2 scene. The Vandal v1 style asset returned no `StyleMaterials` (base material
  name); that style needs investigation. Other every-asset chroma/level combinations are not exhaustive.
- The matrix covers 5 agents and 7 weapon categories (18 scenes) plus melee and gun buddy. Melee is a one-handed
  `R_WeaponPoint` attachment; the buddy is on `Gun_Buddy`. Exhaustive every-agent/every-skin coverage is not claimed.
- Tejo's scene fixture contains FP/TP/CS models together; the builders hide the unused models for each view.
- Ability-prop rigs (35 clips) are not part of this scene; the PSAs are available for a separate ability test.
- PSK/PSA are Unreal-native. For Unity, import the Blender scene/FBX route; the CSV preserves clip names and
  grouping.
- Game assets are Riot Games property and are not committed to the repository; this was a local test fixture.
