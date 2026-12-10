# Animation inventory and pairing (VALORANT 13.11)

Date: 2026-12-11  
Blender: 5.2  
Pak reader: CUE4Parse (read-only)

This records what animations the pak actually contains, how the app finds them, and which arm/body clips the
weapon skeletons pair with. It is the basis for applying the same rules to every agent and gun rather than Tejo
only.

## How the app finds them

`tests/export` mode `animregistry`:

```text
ANIM_REGISTRY total=40787 sequences=0 montages=0 files=22793
```

The shipped asset registry has **no `AnimSequence`/`AnimMontage` entries**, so `MainViewModel.LoadAnimations`
takes its documented fallback: every `.uasset` under a path containing `/anim` (plus finishers). That is the complete
animation package set, not a curated subset. The app now always unions the registry's sequences with this file
scan (not only when the registry is empty), so a future partial registry cannot hide animations.
`AnimationMontages.Classify` then hides only non-animations (UI particles, blend spaces) and montage wrappers that
duplicate a listed clip; sequences and additives stay listed.

`animinventory` scans the same paths and writes
`C:\Users\<user>\AppData\Local\Temp\opencode\anim-inventory\inventory.json`. Distinct package names: **22,721**
(this raw scan also includes UI/particle folders whose path happens to contain "anim"; the app hides non-animation
assets after loading).

| Family | Clips |
|---|---:|
| TP (3P body) | 8,321 |
| FP (1P arms) | 8,176 |
| GN (1P gun) | 2,826 |
| GNTP (3P gun) | 78 |
| EQ (melee) | 953 |
| ABTP / AB / ABCS (abilities) | 382 / 381 / 290 |
| CS (character select) | 153 |

The non-Core FP/TP names include agent-specific folders: Paprika, Iris, Pine, Breach, Deadeye, Smonk, AggroBot,
Mage, Terra, Clay, Wushu, Cashew, Hunter, Cable, Nox, Sprinter, ... They are included by the same fallback.

### Every character animation is listed

A package-level audit (`tests/export` mode `charcount` / `charload` / `charvisibility`) checks every animation under
`ShooterGame/Content/Characters/**/Anims/` against the same list-building and classification code:

- **10,727** packages; **10,128** actual animation assets (**8,531 sequences**, **1,597 montages**), all load.
- **8,847** stay visible after classification: **all 8,531 sequences + 316 montages**; **0 sequences missing**.
- 571 blend spaces, 23 pose assets, 2 static meshes and 3 anim-notify objects are correctly hidden as
  non-exportable.
- Locomotion is present: **Walk 803**, **CrouchWalk 92**, **CrouchIdle 68**, **CrouchIn 37**, **CrouchOut 4**,
  **Jump 183**, **JumpLand 104**, **Run 859**, **Turn 446** visible assets (plus 1,126 idle clips).

The per-agent filter now includes every `Characters/_Core/` clip, not only names containing `_Core_`
(`filtercheck` 8/8). This restores older shared clips such as `FP_Rifle_Idle`,
`FP_Pistol_GunDown_Additive` and `FP_Grenade_Idle_Additive` when an agent is selected. Full evidence:
`docs/CHARACTER_ANIMATION_COVERAGE.md`.

## Pairing rules

`AnimationPairs` in `ValorantPorting/Export/AnimationPairs.cs`:

1. Exact swap:
   - `FP_Core_AK_S0_Reload` -> `GN_Core_AK_S0_Reload`
   - `TP_Core_AK_S0_Reload_UB` / `_LB` -> `GNTP_Core_AK_S0_Reload`
2. Skin/level fallback: if the exact gun clip is absent, use the base action for the same weapon:
   - `FP_Core_AK_Afterglow_Reload_Montage` -> `GN_Core_AK_S0_Reload`
   - `FP_Core_AK_Hellfire_Equip_Montage_Lv3` -> `GN_Core_AK_S0_Equip`
   - `FP_Boltsniper_MP_Reload_Montage` -> `GN_Core_Boltsniper_S0_Reload`
3. No pair if the game has no gun clip for that action (FP inspect/equip-fast for most skins; TP AK equip/fire).
   The gun then follows the hands. It is never moved to the camera or IK-solved.

## Coverage (production rules, from the inventory)

FP weapon actions:

| Action | Paired / total | Notes |
|---|---:|---|
| Reload | 621 / 621 | complete |
| Fire | 120 / 120 | complete |
| Equip | 597 / 817 | remaining are melee or have no GN equip |
| ReloadEmpty | 21 / 21 | complete |
| FireAdd | 12 / 12 | complete |
| FireZoomed | 9 / 9 | complete |
| Inspect | 187 / 932 | most skins have **no GN inspect**; the gun body stays still in game |
| EquipFast | 43 / 281 | no GN `EquipFast` clips; the normal equip is the fallback only where it exists |

TP body actions:

| Action | Paired / total | Notes |
|---|---:|---|
| Reload | 46 / 52 | remaining families have no GNTP reload |
| Equip | 27 / 77 | only families with a GNTP equip |
| Fire | 10 / 17 | only sniper/shotgun/Vector families |
| FireAdd | 4 / 19 | only AutoShotgun/Compact/Luger have GNTP FireAdd |
| ReloadEmpty | 3 / 3 | complete for the families that have it |

The GNTP family is small because Riot only animates the 3P gun when its parts visibly move; the full non-montage
list is:

```text
GNTP_Core_AK_S0_Reload
GNTP_Core_AutoPistol_S0_Reload
GNTP_Core_AutoShotgun_S0_FireAdd / Reload
GNTP_Core_BasePistol_S0_Reload
GNTP_Core_BattleRifle_S0_Equip / Reload
GNTP_Core_Boltsniper_S0_Equip / Fire / Reload
GNTP_Core_Burst_S0_Equip / Reload   (+ Demonstone2 variants)
GNTP_Core_Carbine_S0_Reload         (+ Demonstone2 variant)
GNTP_Core_Compact_S0_Equip / FireAdd / Reload
GNTP_Core_Doublesniper_S0_Equip / Fire / FireZoomed / Reload / ReloadEmpty
GNTP_Core_Leversniper_S0_Equip / Fire / FireZoomed / Reload
GNTP_Core_Luger_S0_Equip / FireAdd / Reload
GNTP_Core_PumpShotgun_S0_Equip / Fire / Reload
GNTP_Core_Vector_S0_Equip / Fire / Reload (+ DemonStone variants)
```

## Verification

- FP Phase 0/2: `phase1-fp.json`, `phase2-pairs-original-acceptance.json`.
- TP Phase 4: `tests/calibration/phase4-actions.json` with `audit_scene.py`, every body frame:

  | Scene/agent | visible | body action | gun action | left target | magazine / charging handle |
  |---|---|---|---|---:|---:|
  | Tejo TP + default Vandal | `TP_Cashew...` only | `TP_Core_AK_S0_Reload` 0–64 | `GNTP_Core_AK_S0_Reload` | 5.25 mm | 0.934 m / 0.147 m |
  | Jett TP + AK Hellfire | `TP_Wushu...` only | `TP_Core_AK_S0_Reload` 0–64 | `GNTP_Core_AK_S0_Reload` | 5.24 mm | 0.934 m / 0.147 m |

- Scene path (`F:\tests\Tejo_Default_Vandal\phase4-scene-tp.json`): both actions 0–63/64, gun action
  `GNTP_Core_AK_S0_Reload`, left-target error 5.23 mm at frame 35.
- Skin fallback: Hellfire equip montage + `GN_Core_AK_S0_Equip` and Afterglow reload montage +
  `GN_Core_AK_S0_Reload` both pass, with the charging handle/magazine motion.
- Extraction samples across categories: FP+GN reload for AK/Vandal, BasePistol, MP5 (SMG), Boltsniper, AutoShotgun
  and LMG all exported successfully; TP AK/Burst/Carbine UB/LB and GNTP clips exported; Hellfire/Afterglow skin
  montages exported. `AnimationExport.ExportPsa` is the same path the app uses for the Animations tab.
- Phase 6 regression (`audit_regressions.py`, 18 animated scenes): one visible role, agent/gun actions with action
  slots and 990–1040/130–190 curves, no missing images. Packed/reopened `Jett_VandalGold_anim_fp` keeps its actions,
  used materials and packed images. `TP_Core_Idle_UB` resolves its additive base to `TP_Core_IdlePose_UB`.
  Sequence/montage regression remains.

## Rerun

```powershell
dotnet run --project tests/export/GoldExport.csproj -c Release -- animregistry
dotnet run --project tests/export/GoldExport.csproj -c Release -- animinventory
python tests/calibration/summarize_animations.py

& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup `
  --python tests/calibration/audit_scene.py -- `
  --scene "F:\tests\Tejo_Default_Vandal\scene.json" `
  --pairs tests/calibration/phase4-actions.json `
  --assets "C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Assets" `
  --out phase4-tp.json
```

## Matrix status (Phase 5, partial)

`MatrixExport` now uses each weapon family's own idle:
`FP_Core_<weapon>_S0_IdlePose` and `TP_Core_<weapon>_S0_IdlePose_UB` (+ shared `TP_Core_Idle_LB`), not the AK idle
for every gun. The generated scenes are 9 agent/gun pairs × TP/FP.

With `audit_scene.py --scene-anim --left-report --right-report`, all **18/18** non-melee, non-buddy idle scenes
pass socket + barrel (≥0.98). The barrel axis is the `Muzzle` bone's local +X (the bore), not `Root→Muzzle`;
the Sheriff is **0.99945 FP / 1.0000 TP**. The Ares HMG has a large `Root → R_Weapon_HandTarget` distance
(≈0.39 m) because its mesh root is behind the grip, while its trigger→finger is 39–52 mm and its left target is
0.01–0.73 mm; the root metric is not universal.

The **animated** matrix (real reload tracks, `*_anim_fp.json` / `*_anim_tp.json`) passes **18/18**: one visible
role, `R_WeaponPoint`, GN/GNTP track where authored, and moving magazine/bolt/charging-handle bones. Operator's
dragon gun (45 bones, 12 of 32 core clip bones) is allowed as a partial gun rig and moves
`Magazine_Main`/`Bolt`/`BoltHead`/`Bullet`; the importer does not relax the agent-arm/body guard. Melee and buddy
remain separate prop cases. Previews and the contact sheet are in
`C:\Users\WH04M1\AppData\Local\Temp\opencode\preview-set\`.

The remaining gap is **not extraction**: every package is listed/exportable. It is the game's own missing gun
counterparts for some FP inspect/equip-fast and TP equip/fire actions; the fallback is to leave the gun following
the authored hands. Phase 5 must repeat the scene tests across the agent/weapon matrix, not change this rule.
