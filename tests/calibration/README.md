# Weapon/agent calibration harness

Phase 0/1/2 of `plan.md`: measure whether a gun and its animations are actually placed like the game before
changing code.

## Real-pak audit (2026-12-11)

`audit_scene.py` imports a scene, applies the authored clips without moving the gun or IK-ing the hands, and
measures the FP/TP landmarks. `phase2-actions.json` adds the FP+GN pairing check.

```powershell
# 1P idle (Phase 0)
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_scene.py" -- `
  --scene "F:\tests\Tejo_Default_Vandal\scene.json" --view fp `
  --anim "...\FP_Core_AK_S0_IdlePose.psa" --out phase0-fp.json

# 3P idle (Phase 0)
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_scene.py" -- `
  --scene "F:\tests\Tejo_Default_Vandal\scene.json" --view tp `
  --upper "...\TP_Core_AK_S0_IdlePose_UB.psa" --lower "...\TP_Core_Idle_LB.psa" --out phase0-tp.json

# FP arm + GN gun pairs (Phase 2), every arm frame
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_scene.py" -- `
  --scene "F:\tests\Tejo_Default_Vandal\scene.json" `
  --pairs "F:\ValorantPorting\tests\calibration\phase2-actions.json" `
  --assets "C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Assets" `
  --out phase2-pairs.json
```

Measured on Tejo + default Vandal (Blender 5.2): 1P idle left target 0.8 µm, barrel 0.9946; 3P idle left target
5.1 mm, barrel 0.9949. Phase 2 pairs:

| Action | left target max | trigger surface max (bone center) | barrel min | local gun motion |
|---|---:|---:|---:|---|
| Equip | 2.68 mm | 27.40 mm (4.24 cm) | 0.7995* | charging handle 14.8 cm |
| Fire | 0.06 mm | 11.77 mm (4.23 cm) | 0.9946 | trigger 31.7°, charging handle 13.2 cm |
| Reload | 0.55 mm | 29.79 mm (4.90 cm) | 0.8446* | magazine 85.4 cm, charging handle 14.2 cm, bullet 81.9 cm |

`*` equip/reload intentionally tilt the gun; only fire is asserted against the camera. The manifest checks
`max_trigger_mesh_m: 0.03`: the **deformed finger/palm mesh to trigger mesh** distance, which passes the original
`<3 cm` at 11.77-29.79 mm. The bone-center distances (4.2-4.9 cm) are diagnostics only; the trigger bone is a pivot
inside the guard. The Kingdom `FP_Vandal.glb` has the same bone-center geometry. No IK or gun move is used.

### Phase 1 cameras and FP sections

`audit_scene.py` also reports both cameras and the number of HiddenOutline faces. A valid FP scene has:

```json
"cameras": {
  "gameplay":  { "name": "1st person camera", "sensor_fit": "HORIZONTAL", "angle_deg": 103.0, "parent": "Camera" },
  "reference": { "name": "Reference viewer (1P)", "sensor_fit": "VERTICAL", "angle_deg": 43.383, "parent": "Camera" }
},
"hidden_outline_faces": 0
```

Render the like-for-like pair with:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\render_reference_viewer.py" -- `
  --scene "F:\tests\Tejo_Default_Vandal\scene.json" `
  --anim "...\FP_Core_AK_S0_IdlePose.psa" `
  --out "F:\tests\Tejo_Default_Vandal\previews\phase1"
```

It writes `Reference_viewer_1P.png` and `1st_person_camera.png`, and fails if any HiddenOutline face remains.
The fixture's five outline shells are 15,980 faces (37,284 -> 21,304); the real black glove/dark sleeve is visible.

### Phase 4 third-person body + GNTP

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_scene.py" -- `
  --scene "F:\tests\Tejo_Default_Vandal\scene.json" `
  --pairs "F:\ValorantPorting\tests\calibration\phase4-actions.json" `
  --assets "C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Assets" `
  --out phase4-tp.json
```

Measured 3P (Tejo + default Vandal, same result on Jett + AK Hellfire): only the TP armature visible, body
`TP_Core_AK_S0_Reload` 0–64, gun `GNTP_Core_AK_S0_Reload` 0–64, authored left-target 5.25/5.24 mm,
`Magazine_Main` 0.934 m and `Charging_Handle` 0.147 m. The app pairs `TP_..._UB/_LB` to `GNTP_...`; when no
GNTP action exists (AK equip/fire, most families' equip) the gun follows the hands. Full family/action coverage:
`docs/ANIMATION_INVENTORY.md`.

### Phase 5 animated matrix

The matrix exporter now uses each family's own idle, not AK's for every gun. To audit the generated scenes at their
own idle:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_scene.py" -- `
  --scene "...\gold-export\matrix\Jett_VandalGold_tp.json" --view tp --scene-anim `
  --left-report --right-report --min-barrel 0.98 --out matrix.json
```

`--scene-anim` measures the animation already in the scene (so per-family idles are used). `--left-report` and
`--right-report` keep the authored left/root distances as reports, not universal pass/fail (sidearms, HMG roots,
snipers). 18/18 non-melee, non-buddy idle scenes pass socket+barrel at 0.98; the barrel is the Muzzle bone's local +X
(the bore), so the Sheriff is 0.99945/1.0000. The **animated** reload matrix (`*_anim_fp.json`, `*_anim_tp.json`) passes
**18/18** with gun motion, including the partial-rig Operator dragon gun. Melee/buddy are separate prop cases.
Previews: `%TEMP%\opencode\preview-set\contact_sheet.png`.

### Character animation coverage and locomotion

```powershell
dotnet run --project tests/export/GoldExport.csproj -c Release -- charcount
dotnet run --project tests/export/GoldExport.csproj -c Release -- charload
dotnet run --project tests/export/GoldExport.csproj -c Release -- charvisibility
dotnet run --project tests/export/GoldExport.csproj -c Release -- filtercheck

& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_scene.py" -- `
  --scene "...\matrix\Jett_VandalGold_loco_walk_fp.json" --view fp --scene-anim `
  --left-report --right-report --barrel-report --out loco-walk.json

& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_regressions.py" -- `
  --folder "...\matrix" --pattern "*_loco_*.json" --motion --out phase6-loco.json
```

Result: 10,727 character animation packages, 10,128 animation assets, all 8,531 sequences visible, **0 missing**.
Walk 803 / CrouchWalk 92 / CrouchIdle 68 / CrouchIn 37 / Jump 183 / Run 859 visible. The matrix has 78 locomotion
scenes (FP walk/run/jump/land/crouch-in/crouch-out, TP crouch-walk/crouch-idle/jump/land). The per-agent filter now
keeps `Characters/_Core/` clips whose names lack `_Core_` (`filtercheck` 14/14). Evidence:
`docs/CHARACTER_ANIMATION_COVERAGE.md`.

### Phase 3 material slots

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_materials.py" -- `
  --scene "...\matrix\Jett_VandalV1L2_tp.json" `
  --expect "AK_Hellfire_v1_MI,RedDot_Hellfire_v1_MI" `
  --forbid "AK_Hellfire_v3_MI,AK_Hellfire_MI" --out phase3-v1.json
```

It checks the material slots of the imported GN_* meshes, not just the JSON lists. The six verified cases are in
`docs/PAK_ASSET_AUDIT.md` section 6.3 and `docs/TEJO_PRIMORDIUM_TEST.md` Phase 3.

### Phase 6 regression

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_regressions.py" -- `
  --folder "...\gold-export\matrix" --pattern "*_anim_*.json" `
  --pack-scene "...\matrix\Jett_VandalGold_anim_fp.json" --out phase6.json

& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\audit_prop_scene.py" -- `
  --scene "...\matrix\Melee_Afterglow2_fp.json" --kind melee
```

Result: 18/18 animated scenes pass action-slot/curve/texture checks; the packed blend reopens with actions, used
materials and packed images. Melee and buddy prop attachment pass 3/3. Additive check (`additivecheck`) resolves
`TP_Core_Idle_UB` to `TP_Core_IdlePose_UB`. Family idles: `audit_family_idles.py` passes **40/40** (minimum
barrel 0.9989). Export validation: **1,443/1,443 skins**, **2,746/2,746 levels**, **2,997/2,997 chromas**,
**7,186 exports / 0 failures**, **30/30 agents**. Agent matrix: 30 agents / 120 scenes; **60/60 idle** and
**60/60 animated reload** scenes pass. Run the locomotion set with
`--pattern "*_loco_*.json" --motion` (78 scenes; the action must move a body/hand bone).

## Run

`measure_weapon.py` measures an existing `.blend` (it does not re-parent anything):

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background `
  "F:\tests\Tejo_Primordium_Vandal\Calibration\Tejo_Primordium_1P_Fixed.blend" `
  --python "F:\ValorantPorting\tests\calibration\measure_weapon.py" -- `
  --agent-prefix FP_Cashew --gun-prefix GN_AK_Hellfire --view fp
```

`build_fixture.py` makes the calibrated reference blends from a scene export:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\build_fixture.py" -- fp
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup `
  --python "F:\ValorantPorting\tests\calibration\build_fixture.py" -- tp
```

## Metrics

- `barrel_dot_forward`: should be > `0.98` for the barrel to point at the crosshair.
- `right_grip_m`: trigger to the nearest **right finger/palm** bone; should be < `0.03` m.
- `left_grip_m`: foregrip (`Left_Hand_Target`) to the nearest **left finger/palm** bone; should be < `0.05` m.
- `gun_scale`: catches 1P/3P scale drift.

Do **not** measure the wrist: on this rig the wrist is ~10 cm behind the trigger, so wrist-only numbers report a
correct hold as a failure. The script discovers the fingers (`*_Middle1`, `*_Index1`, ...), then the palm/wrist.

The script discovers `Muzzle`/`Barrel`, `Root`/`Skeleton`, `Trigger`, `Left_Hand_Target`, and the hand bones. It is
parameterized by agent/gun prefixes, so the same harness works for any pair; Tejo/Primordium is the first fixture.

## Baseline (before the fix)

`baseline-tejo-primordium.json`, measured on the old 1P blend with the Hellfire reload arm clip:

| Metric | Result | Acceptance |
|---|---:|---:|
| `barrel_dot_forward` | 0.9434 | > 0.98 |
| `right_hand_to_grip_m` (wrist) | 0.0891 | < 0.03 |
| `left_hand_to_target_m` (wrist) | 0.2599 | < 0.05 |

The old wrist metrics were the wrong contact points; they made a hand-parented socket look broken when the gun was
actually in the palm.

## Verified result (2026-12-10) - superseded

> **Do not use this table for the current pipeline.** It measured the add-on's removed `Camera`-space hold and
> IK-solved hands, not the authored pak animation. The gun now stays on `R_WeaponPoint` and the real PSA data is
> measured by `audit_scene.py` above. Kept only as history.

`phase1-tejo-primordium.json` and the two `Calibration/*_Fixed.blend` files:

| View | socket | `barrel_dot_forward` | `right_grip_m` | bone | `left_grip_m` | bone |
|---|---|---:|---:|---|---:|---|
| 1P (FP arms) | **`Camera`** | 1.0000 | 0.0000 | `R_Index1` | 0.0001 | `L_Middle1` |
| 3P (TP body) | **`MasterWeapon`** | 1.0000 | 0.0001 | `R_Middle1` | 0.0001 | `L_Middle1` |

Both pass the finger-contact acceptance. The 1P hold is on the **camera-space** FP `Camera` socket, seeded from the
calibrated `R_WeaponPoint` hand pose; both hands are IK'd to the gun. Reload/equip/fire/inspect switch back to
`R_WeaponPoint` so the baked FP arm clip moves the gun and hands together. The 3P result is the torso-relative
`MasterWeapon` socket with procedural two-hand IK.

These are **hold** measurements (idle/ADS). Reload, equip and inspect intentionally move the hands and tilt the gun;
validate those as animation transitions (barrel direction and hand travel over time), not against the idle grip
tolerance. On the Tejo reload clip the right index stays ~1–1.4 cm from the trigger, while the left hand leaves the
foregrip to perform the reload.

## Generic matrix (2026-12-10) - historical, IK-calibrated

> The matrix below was produced with the removed camera-space/IK calibration. It is history, not the current
> socket/hold verification. The current code keeps the pak `R_WeaponPoint` socket and never IK-solves the authored
> FP clips; rerun the matrix with `audit_scene.py` before using those numbers again.

The headless exporter (`tests/export/`) generated scenes for five agents and seven weapon categories (18 scenes). The
scenes use the shared `TP_Core_Idle` / `FP_Core_Rifle_Idle_Pose` clips, so the result tests the socket/hand calibration
against different agent proportions and gun geometry, not a per-pair pose.

| Pair | View | barrel | right grip | left grip | materials | pass |
|---|---|---:|---:|---:|---|---|
| Jett + Vandal v3 | TP | 0.99999 | 0.00008 | 0.00011 | `AK_Hellfire_v3_MI` | yes |
| Jett + Vandal v3 | FP | 1.00000 | 0.00000 | 0.00012 | `AK_Hellfire_v3_MI` | yes |
| Raze + Phantom v3 | TP | 0.99999 | 0.00009 | 0.00016 | `Carbine_Hellfire_v3_MI` | yes |
| Raze + Phantom v3 | FP | 1.00000 | 0.00000 | 0.00028 | `Carbine_Hellfire_v3_MI` | yes |
| KAY/O + Sheriff v3 | TP | 0.99999 | 0.00011 | 0.15530* | `Revolver_Antares2_v3_MI` | yes |
| KAY/O + Sheriff v3 | FP | 1.00000 | 0.00000 | 0.48430* | `Revolver_Antares2_v3_MI` | yes |
| Tejo + Operator (Dragon Red) | TP | 0.99999 | 0.00004 | 0.00011 | `BoltSniper_Dragon_Red_MI` | yes |
| Tejo + Operator (Dragon Red) | FP | 1.00000 | 0.00000 | 0.00009 | `BoltSniper_Dragon_Red_MI` | yes |
| Tejo + Judge (Cyberknight v3) | TP | 0.99999 | 0.00010 | 0.00007 | `AutoShotgun_Cyberknight_v3_MI` | yes |
| Tejo + Judge (Cyberknight v3) | FP | 1.00000 | 0.00000 | 0.00009 | `AutoShotgun_Cyberknight_v3_MI` | yes |

`*` Sidearms are detected and held right-hand-only: the 1P left hand is not forced onto the pistol and the 3P left arm
stays free. The right-hand/barrel checks apply; the left-hand foregrip criterion does not.

All FP rows use the **`Camera`** socket for the hold; all TP rows use **`MasterWeapon`**. The 1P calibration puts the
**trigger** on the nearest right finger (not the gun root on the wrist), which fixed the sniper's longer trigger
offset. When the rifle FP pose does not reach a long gun's foregrip, the 1P left-hand IK solves it for holds;
reload/equip/inspect/fire clips switch to `R_WeaponPoint` and disable the hold IK so the baked transition plays.

Additional scenes all pass: Tejo + Spectre Acrylic v3 (SMG), Tejo + Ares Alien Lv2 (LMG; level index 1 is 0-based),
Brimstone + Vandal Gold, and Jett + Vandal v1/level 2. The v1 style returned no `StyleMaterials` (base material name),
so that specific chroma asset needs investigation; the hold is valid. Melee Afterglow2 attaches to `R_WeaponPoint`;
gun buddy 809 attaches to `Gun_Buddy` (`EQ_Melee_Afterglow2_Lv2_Skelmesh`, `GN_Buddies_Charm_809_Skelmesh`).

Full results: `matrix-results.json` (18/18). Previews and blends:
`F:\tests\Tejo_Primordium_Vandal\Gold_v3\` (Gold 1P/3P + `matrix\*.png`).

## Per-action regression

`regress_actions.py` opens the rebuilt 710-action blend, assigns every action slot, samples start/middle/end, checks
finite pose matrices, re-solves the 3P hold for each hold action, and checks the trigger/foregrip at the calibrated
start frame:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup `
  --python tests/calibration/regress_actions.py
```

Result: **710 actions / 1077 frames / 69 calibrated hold checks / 0 pose failures / 0 contact failures**
(`action-regression.json`). Relative aim/death/add clips are skipped from contact checks; the saved action-library
blend is a static IK snapshot, while applying a hold action through the add-on re-solves the hold for that pose.

## Rebuild the matrix

```powershell
# 1. headless app export (see tests/export/README.md)
dotnet ValorantPorting\bin\Release\net10.0-windows\GoldExport.dll matrix
# 2. Blender import + measurements/renders
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup `
  --python tests\calibration\run_matrix.py -- <scene.json> tp <result.json> <preview.png>
```
