# Pak asset audit: FP/TP agents, Vandal, and animations

Date: 2026-12-10  
Game: VALORANT 13.11 (local install)  
Reference: Kingdom Archives Tejo FP + Vandal viewer  
(`https://kingdomarchives.com/modelviewer/tejo-fp?held=vandal`)  
Pak reader: CUE4Parse (read-only). Blender 5.2.

## TL;DR

The Kingdom Archives GLBs are ground truth. I parsed their skeleton, animation and gun transforms
numerically and compared them with our pak-exported scene. **Our FP skeleton, idle pose and gun world
transform match Kingdom's exactly**:

| Point (idle, frame 0) | Kingdom GLB (Blender axes) | Our pak scene |
|---|---|---|
| Camera | (0.0000, 0.0000, 1.6738) | (0.000, 0.000, 1.674) |
| R_WeaponPoint | (0.2691, -0.1376, 1.4814) | (0.269, -0.138, 1.481) |
| MasterWeapon | (0.2524, -0.1417, 1.4921) | (0.252, -0.142, 1.492) |
| R_Hand | (0.2031, -0.1790, 1.4381) | (0.203, -0.179, 1.438) |
| L_Weapon_HandTarget | (0.7351, -0.1490, 1.5348) | (0.735, -0.149, 1.535) |
| Gun Muzzle (viewer) | (1.1510, -0.1592, 1.5706) | (1.151, -0.159, 1.571) |
| Gun Trigger (viewer) | (0.3577, -0.1398, 1.5252) | (0.358, -0.140, 1.525) |
| Gun Left_Hand_Target (viewer) | (0.7351, -0.1490, 1.5348) | (0.735, -0.149, 1.535) |

The pak's `R_WeaponPoint` attachment with `WEAPON_SOCKET_ROTATION` reproduces the viewer's gun
transform to **millimetres**. The data was not the problem.

The visible differences are:

1. **Camera**: fixed in Phase 1. The add-on now creates the gameplay camera (103° horizontal) and the Kingdom
   model-viewer camera (`Reference viewer (1P)`, 43.383° vertical, parented to `Camera`) separately. Compare with
   the reference viewer camera, not the gameplay one.
2. **Gun model**: the viewer uses the **default Vandal**. Our fixture uses **AK Hellfire**, which has a
   different (larger, bone-shaped) stock and different attachments. It is also misnamed "Primordium".
3. **Gun animation**: the viewer plays `GN_Core_AK_S0_Equip`, `GN_Core_AK_S0_Fire` and
   `GN_Core_AK_S0_Reload` on the gun at the same time as the FP arm clips. This is now implemented: the app
   pairs the two clips by name and sends `GunAnimationPath`; the add-on applies the GN clip to the gun's own
   armature on the same frames. Measured motion is in section 6.1.
4. **FP mesh sections**: fixed in Phase 1. The five `Cashew_HiddenOutlineMesh_M` stencil shells (15,980 faces)
   are removed on import, including from older scenes whose `DisabledSections` list is empty; the real black
   glove/dark sleeve is visible.
5. **Duplicate agent models**: the old scenes imported FP + TP + CS together. Fixed in `1828e50`:
   a gun scene shows only the role it targets.

The earlier `0.0000 m` contact results were invalid because they measured the add-on's own
camera-space/IK calibration against itself. The table above compares actual authored world positions,
which is the valid check.

## 1. Roles

| Role | Asset | Use |
|---|---|---|
| FP | `Characters/Cashew/S0/1P/Models/FP_Cashew_S0_Skelmesh` | player 1P viewmodel; arms/gloves only, no body |
| TP | `Characters/Cashew/S0/3P/Models/TP_Cashew_S0_Skelmesh` | world model for bots/enemies; full body |
| CS | `Characters/Cashew/S0/CharSelect/Models/CS_Cashew_S0_Skelmesh` | character-select/menu model |

FP and TP must never be merged, retargeted onto each other, or shown together in a gun scene.

## 2. Skeleton and animation audit

### 2.1 FP skeleton

- Pak skeleton: `FP_Cashew_S0_Skelmesh_Skeleton`, 117 bones; the shared animation skeleton
  `FP_Core_Skeleton` has 104 bones. The 13 unmatched bones are Cashew's gauntlet pieces.
- PSA `FP_Core_AK_S0_IdlePose` carries 104 bone tracks and 2 frames at 60 fps.
- Kingdom `tejo_fp.glb` + `FP_Vandal.glb` use the same hierarchy and the same world rest/pose
  transforms (table above). No retargeting mismatch.

### 2.2 TP skeleton

- Pak skeleton: `TP_Cashew_S0_Skelmesh_Skeleton`, 139 bones; `Core_Skeleton` has 121. The 17 extra
  PSA bones are core weapon/helper bones; 35 Cashew accessory bones (hair, glasses, jacket, gauntlet)
  stay unanimated by the shared clips.
- `Core_Rifle_Idle` and `TP_Core_Idle` are **not** the configured idle. The equippable animation map
  is the authority (section 3).

### 2.3 TP idle versus FP idle

- FP idle: `FP_Core_AK_S0_IdlePose` (2 frames) + `FP_Core_Burst_S0_IdleAdd` (165-frame shared additive)
  + aim offset.
- TP idle: `TP_Core_AK_S0_IdlePose_UB` (3 frames) + `TP_Core_Idle_UB` (137-frame additive) +
  `TP_Core_Idle_LB` (137 frames). This is the pair that puts both hands on the rifle.
- `Core_Rifle_Idle` (69 frames) is a generic body idle; its weapon/master bones stay at the reference
  pose, so it must not be used to judge the hold.

## 3. Equippable animation map

From `ShooterGame/Content/Equippables/Guns/Rifles/AK/AssaultRifle_AK` CDO:

| Slot | Asset |
|---|---|
| `CharacterAnims1P` `IdleBaseAnimSlot1P` | `FP_Core_AK_S0_IdlePose` |
| `CharacterAnims1P` `IdleAdditiveAnimSlot1P` | `FP_Core_Burst_S0_IdleAdd` |
| `CharacterAnims1P` `LookAnimSlot1P` | `FP_Core_Carbine_S0_AimOffset` (blend space) |
| `CharacterAnims1P` `DisabledAnimSlot1P` | `FP_Core_AK_S0_GunDownPose` |
| `CharacterAnimsUpperBody3P` `IdleBaseUpperBody3P` | `TP_Core_AK_S0_IdlePose_UB` |
| `CharacterAnimsUpperBody3P` `IdleAimUpperBody3P` | `TP_Core_AK_UB_AimOffset` |
| `CharacterAnimsUpperBody3P` `IdleUpperBody3P` | `TP_Core_Idle_UB` |
| `CharacterAnimsLowerBody3P` `IdleLowerBody3P` | `TP_Core_Idle_LB` |

`LeftHandIKEnabled = true`, `RightHandIKEnabled = true`; the hand positions are authored/IK-driven,
not a fixed gun-to-hand offset.

## 4. Best animations from the pak

### 4.1 Player (FP) - use these

| Action | Arms | Gun (separate) |
|---|---|---|
| Idle | `FP_Core_AK_S0_IdlePose` + `FP_Core_Burst_S0_IdleAdd` | none (idle) |
| Aim | `FP_Core_AK_S0_AimOffset` samples (`AimN/E/S/W`) | none |
| Equip | `FP_Core_AK_S0_Equip` (71 f) | `GN_Core_AK_S0_Equip` (100 f) |
| Reload | `FP_Core_AK_S0_Reload` (177 f) | `GN_Core_AK_S0_Reload` (177 f) |
| Fire | `FP_Core_AK_S0_Fire` (16 f) | `GN_Core_AK_S0_Fire` (20 f) |
| Inspect | `FP_Core_AK_S0_Inspect` (251 f) | GN idle (no inspect clip) |
| Gun down | `FP_Core_AK_S0_GunDownPose` | none |

Additives: `FP_Core_AK_S0_IdleAdd`, `RunAdd`, `WalkAdd`, `JumpAdd`, `JumpLandAdd`, `CrouchIn/Out`,
and their `Alt*` variants. Use them on top of the base pose, not as standalone clips.

The `FP_Core_AK_Hellfire_*_Lv3` montages have the same frame counts as the base FP clips; they add the
skin's VFX/events. Use the base `FP_Core_AK_S0_*` clips for a clean pose and the Hellfire montage only
when the skin VFX is wanted.

### 4.2 Gun (1P)

`GN_Core_AK_S0_Equip` (100 f), `GN_Core_AK_S0_Fire` (20 f), `GN_Core_AK_S0_Reload` (177 f), all on
`GN_Core_Skeleton` (34 bones). Moving bones include:

- `Charging_Handle` (equip/fire/reload)
- `Magazine_Main` (reload)
- `Magazine_Extra` (equip/fire/reload)
- `Bullet` (reload)
- `Trigger` (fire)
- `Ejection_Button` (reload)

This is why the Kingdom viewer's reload looks alive. The app now plays these GN clips on the gun's armature
alongside the FP arms (Phase 2), so our reload/equip/fire have the same part motion.

### 4.3 Bots/enemies (TP) - use these

| Action | Upper body | Lower body | Gun |
|---|---|---|---|
| Idle | `TP_Core_AK_S0_IdlePose_UB` + `TP_Core_Idle_UB` (additive) | `TP_Core_Idle_LB` | none |
| Aim | `TP_Core_AK_UB_AimOffset` samples | `TP_Core_Idle_LB` | none |
| Equip | `TP_Core_AK_S0_Equip_UB` | `TP_Core_AK_S0_Equip_LB` | `GN_Core_AK_S0_Equip`? |
| Reload | `TP_Core_AK_S0_Reload_UB` | `TP_Core_AK_S0_Reload_LB` | `GNTP_Core_AK_S0_Reload` |
| Fire | `TP_Core_AK_S0_FireAdd` (additive) | `TP_Core_Idle_LB` | `GNTP_Core_AK_S0_Reload`? |

(3P gun equip/fire may reuse the 1P `GN` clips or the `GNTP` reload; verify per action before
shipping. The 3P body pairs must always be applied as UB+LB pairs.)

## 5. Models: best selection

### 5.1 Player (FP)

- Mesh: `FP_Cashew_S0_Skelmesh` (29,179 verts, 10 material slots).
- Hide the five `Cashew_HiddenOutlineMesh_M` sections (outline/stencil shells, ~16k polys); the game
  does not draw them in the normal pass and Kingdom's GLB has only the five visible materials.
- Keep the visible materials: `FP_Cashew_S0_MI`, `ABTP_Cashew_S0_Semtex_MI`, `FP_Cashew_S0_Glass_MI`,
  `TP_Cashew_S0_Drone_MI`, `AB_Cashew_S0_E_Rocket_MI`.

### 5.2 Gun

- **Best first fixture: default Vandal** (`AK/Standard/AssaultRifle_AK_Standard_PrimaryAsset`,
  mesh `AK/S0/Models/GN_AK_S0_Skelmesh`). This is what Kingdom's viewer uses and what the reference
  screenshot shows.
- Skins (Hellfire, etc.) are valid but change the mesh, root proportions, stock/attachments and VFX.
  A skin can make a correct socket look wrong because the geometry is different. Do not use Hellfire
  as the reference for the default Vandal hold.
- The fixture named "Primordium Vandal" is actually **AK Hellfire** (`AK_Hellfire_PrimaryAsset`,
  `GN_AK_Hellfire_*`, `AK_Hellfire_MI`); the name/asset mismatch is still open.

### 5.3 Attachments

- The viewer attaches `Magazine`, `Reflex`, `Magazine_Extra` and `Bullet` to gun bones with
  `rotation X = 90°` (`ObjectToBone` constraints). Our exported magazine/red-dot must use the same
  relative rotation; verify after the gun root is fixed.

## 6. Why the previews looked wrong

1. **Camera mismatch**: fixed in Phase 1. The gameplay camera is 103°; the `Reference viewer (1P)` camera is
   43.383° vertical on the same `Camera` bone, so the reference images can be compared like-for-like.
2. **Wrong gun skin**: Hellfire's large bone stock fills the 1P frame and hides the hands; default
   Vandal does not.
3. **Gun animation**: fixed in Phase 2. The app now pairs each FP arm clip with its GN clip
   (`FP_Core_AK_S0_Reload` -> `GN_Core_AK_S0_Reload`) and Blender applies both; the gun is no longer static
   during equip/fire/reload. Idle/inspect/gun-down have no GN clip and correctly leave the gun still.
4. **Hidden outline sections**: fixed in Phase 1. The add-on removes `HiddenOutline` shells even when the scene's
   `DisabledSections` is empty (the first fixture's FP mesh goes from 37,284 to 21,304 faces).
5. **Legacy calibration**: the old camera-space/IK code moved the gun and IK'd hands, which the user
   correctly rejected. It is removed.

### 6.1 Phase 2 FP+GN verification (2026-12-11)

Harness: `tests/calibration/audit_scene.py --pairs tests/calibration/phase2-actions.json` on
`F:\tests\Tejo_Default_Vandal\scene.json`, every arm frame. Results: `phase2-pairs.json`.

| Action | left target max | trigger surface max (bone center) | barrel min | required local motion |
|---|---:|---:|---:|---|
| Equip | 2.68 mm | 27.40 mm (4.24 cm) | 0.7995* | charging handle 14.8 cm |
| Fire | 0.06 mm | 11.77 mm (4.23 cm) | 0.9946 | trigger 31.7 deg, charging handle 13.2 cm |
| Reload | 0.55 mm | 29.79 mm (4.90 cm) | 0.8446* | magazine 85.4 cm, charging handle 14.2 cm, bullet 81.9 cm |

`*` equip/reload intentionally tilt the gun away from the camera while the hands work; the barrel is asserted
only for fire. The trigger criterion is now the **deformed finger/palm mesh to trigger mesh** distance, which
passes the original `<3 cm` at 11.77-29.79 mm. Bone-center distances are kept in the JSON as diagnostics; the
trigger bone is a pivot inside the guard, and the Kingdom `FP_Vandal.glb` has the same bone-center geometry.
The same paired step was also imported through the scene path (`phase2-scene-reload.json`): the final scene has
`FP_Core_AK_S0_Reload` (0-70) and `GN_Core_AK_S0_Reload` (0-70), left-target error 0.04 mm at frame 35.

### 6.2 Phase 4 TP body + GNTP verification (2026-12-11)

Tejo + default Vandal and Jett + AK Hellfire, `audit_scene.py --pairs tests/calibration/phase4-actions.json`:

| Agent | visible | body action | gun action | left target | magazine / charging handle |
|---|---|---|---:|---:|---:|
| Tejo TP | `TP_Cashew...` only | `TP_Core_AK_S0_Reload` 0–64 | `GNTP_Core_AK_S0_Reload` | 5.25 mm | 0.934 m / 0.147 m |
| Jett TP | `TP_Wushu...` only | `TP_Core_AK_S0_Reload` 0–64 | `GNTP_Core_AK_S0_Reload` | 5.24 mm | 0.934 m / 0.147 m |

The scene-path check (`phase4-scene-tp.json`) also has both actions 0–63/64, gun `GNTP_Core_AK_S0_Reload`, and a
5.23 mm left-target error at frame 35. The app pairs `TP_..._UB/_LB` to `GNTP_...`; if the game has no GNTP action
(AK equip/fire, most families' equip), the gun follows the authored hands rather than playing a 1P clip.
The full family/action inventory and coverage are in `docs/ANIMATION_INVENTORY.md`.

### 6.3 Phase 3 chroma/level verification (2026-12-11)

`tests/calibration/audit_materials.py` imported each gun scene and checked the actual GN_* material slots (6/6):

| Case | Assigned materials |
|---|---|
| Default Vandal | `AK_S0_MI`, `Reddot_S0_MI`, `Tritium_MI` |
| Hellfire Gold v3 | `AK_Hellfire_v3_MI`, `RedDot_Hellfire_v3_MI` |
| Hellfire v1 Level 2 | `AK_Hellfire_v1_MI`, `RedDot_Hellfire_v1_MI` |
| Phantom Hellfire v3 | `Carbine_Hellfire_v3_MI`, `Silencer_Hellfire_v3_MI` |
| Spectre Acrylic v3 | `MP5_Acrylic_v3_MI`, `Silencer_Acrylic_v3_MI`, `MP5_Acrylic_v3_Magazine_MI` |
| Ares Alien Level 1 | `HMG_Alien_MI`, `RedDot_Alien_MI`, `1P_Alien_Decals_MI` |

The export now keeps the selected chroma even when the level is not the highest; v1/Level 2 previously fell back
to the base `AK_Hellfire_MI`. Base materials do not leak into the selected v3 slots.

## 7. Required changes (priority)

1. **Preview camera**: done (Phase 1). The add-on adds both `1st person camera` (103° horizontal) and
   `Reference viewer (1P)` (43.383° vertical) on the `Camera` bone; a re-sent scene re-creates rather than
   duplicates them.
2. **Default Vandal fixture**: done. The first fixture uses `GN_AK_S0_Skelmesh` (default Vandal) in
   `F:\tests\Tejo_Default_Vandal\scene.json`; the Hellfire/Primordium name mismatch remains a Phase 3 item.
3. **Apply FP + GN together**: done (Phase 2). A reload/fire/equip action plays the FP arm PSA and the matching
   `GN_Core_AK_S0_*` PSA on the gun armature. See section 6.1.
4. **Hide `HiddenOutline` sections**: done (Phase 1). The exporter marks them and the add-on also removes them
   by material name, so old scenes without `DisabledSections` are fixed too.
5. **Use 3P UB+LB pairs for bots/enemies**: done for the animation wiring (Phase 4). `TP_Core_AK_S0_Reload_UB/LB`
   pairs with `GNTP_Core_AK_S0_Reload`; no arm IK. Verified on Tejo and Jett with only the TP body visible and a
   5.2 mm left-target error. Families without a GNTP action (AK equip/fire, most equips) leave the gun following the
   hands. Full inventory: `docs/ANIMATION_INVENTORY.md`.
6. **One agent per gun scene**: already fixed in `1828e50`.

## 8. Verification checklist

- Compare the viewer's bone/world values in this document against our scene: they already match.
- For each preview: one agent only, correct role (FP player versus TP bot), correct gun mesh (default
  Vandal first), and both FP and GN animation tracks. Phase 2 verifies the FP+GN pair every frame (section 6.1);
  the same `GunAnimationPath` step was confirmed through the scene importer.
- Render the reference viewer camera and the gameplay camera separately; label them.
- Only then compare images; do not compare a 103° gameplay frame with a 43° model-viewer frame.
- **Phase 1 visual result:** the HiddenOutline shells are gone; the black glove, dark sleeve and lower-right gun
  composition now match the Kingdom viewer. The remaining visible difference in the test studio is the gun's
  lighter tone; that is the Phase 3 gun material/skin/lighting pass, not the FP section visibility.
