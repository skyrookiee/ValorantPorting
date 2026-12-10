# Character animation coverage (VALORANT 13.11)

The Animations tab is built from the union of the asset registry and a pak file scan, then montage
classification hides only non-animations (blend spaces, pose assets, montage wrappers). This audit checks
every animation package under `ShooterGame/Content/Characters/`.

## Commands

```powershell
dotnet run --project tests/export/GoldExport.csproj -c Release -- charcount
dotnet run --project tests/export/GoldExport.csproj -c Release -- charload
dotnet run --project tests/export/GoldExport.csproj -c Release -- charvisibility
dotnet run --project tests/export/GoldExport.csproj -c Release -- filtercheck
dotnet run --project tests/export/GoldExport.csproj -c Release -- skinrefs
dotnet run --project tests/export/GoldExport.csproj -c Release -- exportaudit
```

`charcount` writes `%TEMP%\opencode\gold-export\char-anim-files.txt`; `charload` loads every package and writes
`char-anims.tsv`; `charvisibility` calls the app's own `AnimationCatalog.Build` and verifies each sequence survives
the montage/non-animation filter; `filtercheck` verifies the per-agent and per-gun filters; `skinrefs` loads every
registered weapon skin, level and chroma through `AssetCatalog.WeaponSkins` and reports any pak reference that does
not resolve; `exportaudit` runs the app's actual `ExportData.Create` for every skin, non-null level and non-null
chroma and checks that every part has a mesh and materials.

## Result (2026-12-11)

- **10,727** character animation packages under `Characters/**/Anims/`.
- **10,128** actual animation assets: **8,531 `AnimSequence` + 1,597 `AnimMontage`**; all load.
- 571 blend spaces, 23 pose assets, 2 static meshes and 3 anim-notify objects are not animations.
- **8,847** animation assets remain visible after classification: **all 8,531 sequences + 316 montages**.
  **0 sequences missing**. 1,281 montage wrappers are hidden because they replay a visible clip/full-body pair.
- Additive audit: **4,023 / 4,041** character additive sequences are rebuildable. 18 store no base frame
  (`ABPT_LocalAnimFrame`, e.g. `FP_Core_Rifle_Idle_Additive`); the pak cannot reconstruct them, so the app reports
  and refuses those 18 rather than exporting a broken delta. The other 4,023 export with their stored base.
- The 599 non-animation objects are hidden by design (they cannot be exported as PSAs).

Locomotion categories (visible assets):

| Category | Visible | Hidden montages | Non-animation |
|---|---:|---:|---:|
| Idle | 1,126 | 18 | 15 |
| Walk | 803 | 0 | 0 |
| Run | 859 | 1 | 4 |
| CrouchWalk | 92 | 0 | 8 |
| CrouchIdle | 68 | 0 | 1 |
| CrouchIn | 37 | 0 | 0 |
| CrouchOut | 4 | 0 | 0 |
| Jump | 183 | 2 | 2 |
| JumpLand | 104 | 0 | 0 |
| Turn | 446 | 4 | 119 |
| Other (abilities, weapons, death, etc.) | 5,125 | 1,256 | 450 |

## All registered weapon skins/levels/chromas

`skinrefs` walks `AssetCatalog.WeaponSkins` (1,443 unique `EquippableSkinDataAsset` paths; the registry lists each
once plain and once `_C`) and loads every `Levels` and `Chromas` entry:

```text
SKINREFS_SKINS 1443
SKINREFS_TOTAL skins_ok=1443 skin_fail=0 levels_ok=2746 level_fail=0 level_null=8
                chromas_ok=2997 chroma_fail=0 chroma_null=3
```

The 8 null levels and 3 null chromas are holes Riot ships in those arrays (Carbine Lore, PumpShotgun AirSquad, SOL,
Haunted, ...). `ExportHelpers.GetHighestLevel` now skips null/load-failed entries instead of throwing. The four
affected skins export cleanly (`skinprobe`):

```text
SKINPROBE PASS Carbine_Lore      parts=4 meshes=4 materials=4
SKINPROBE PASS PumpShotgun_AirSquad parts=1 meshes=1 materials=4
SKINPROBE PASS BoltSniper_SOL    parts=3 meshes=3 materials=5
SKINPROBE PASS Melee_Haunted     parts=1 meshes=1 materials=2
SKINPROBE PASS AssaultRifle_AK_Standard parts=3 meshes=3 materials=4  (default Vandal)
SKINPROBE PASS BasePistol_Standard     parts=2 meshes=2 materials=3  (default Ghost)
```

## Full export validation

`exportaudit base` runs the app's `ExportData.Create` on the max level + Standard chroma of **every registered skin**:

```text
EXPORTAUDIT_TOTAL skins=1443 skins_ok=1443 failures=0
```

The full level/chroma pass runs every registered skin's every non-null level and chroma. Eight parallel ranges:

```text
EXPORTAUDIT_FULL skins=1443 skins_ok=1443 levels=2746 chromas=2997 exports=7186 failures=0
```

A smaller 28-skin sample (all 20 base families' Standard skins + Hellfire Gold + the previously broken Carbine
Lore, PumpShotgun AirSquad, BoltSniper SOL, Melee Haunted, Luger Edge2 and Doublesniper Spirit2) also passes:

```text
EXPORTAUDIT_TOTAL skins=28 skins_ok=28 levels=41 chromas=42 exports=111 failures=0
```

`agentaudit` runs the same app export path on every unique agent:

```text
AGENTAUDIT_TOTAL agents=30 ok=30 fp_parts=31 tp_parts=31 failures=0
```

These passes required real exporter fixes:
- soft `Levels` / `Chromas` / `SkinAttachment` references are resolved (melee skins previously lost their level
  mesh and materials);
- base weapons whose `WeaponMesh1P` is built in the blueprint graph fall back to the family's
  `S0/1P/Models/GN_<family>_S0_Skelmesh` (all 53 LeverSniper skins);
- silencer/scope attachments without their own material list use the level's `Silencer_*`/`Scope_*` namesake
  (Luger Edge2, Doublesniper Spirit2);
- the audit counts `Materials`, `OverrideMaterials` and `StyleMaterials` (Blender applies all three).

## All-agent visual matrix

`Agent30_*` covers every registered agent with the Standard Vandal: 30 agents × FP/TP idle and reload =
**120 scenes**. All **60/60 idle scenes** pass socket + barrel + one visible role, and **60/60 animated reload
scenes** pass action-slot, texture and motion checks. Agent export itself is **30/30** (31 FP + 31 TP parts).
Agent previews are in `F:\tests\ValorantPorting_AgentMatrix_20261211\`.

## Per-agent filter fix

`MainViewModel.AnimationMatchesFilter` previously required `_Core_` in the **name** to share core clips with an
agent. That dropped older core clips such as `FP_Rifle_Idle`, `FP_Pistol_GunDown_Additive` and
`FP_Grenade_Idle_Additive` (they live in `Characters/_Core/` but are not named `_Core_`). The filter now includes
everything under `Characters/_Core/` for the matching view, while still excluding other agents' folders and
weapon clips that do not contain `_Core_`. `filtercheck` passes 14/14: shared FP/TP core clips included, other
agents excluded, CS isolation kept, and a Vandal filter accepts only its own `GN_`/`GNTP_` clips (not Carbine's,
not the FP arm clip).

The scene builder also enforces this: `MainViewModel.SceneAnimationFits` rejects an agent animation that does not
belong to the scene's agent and a gun animation that does not belong to the scene's gun, both when adding to the
scene and when sending a saved preset. Agent, gun and ability animation slots stay separate.

## Locomotion scenes and previews

The matrix now exports 78 locomotion scenes across the 9 agent/gun pairs (walk/run/jump/jump-land/crouch-in/
crouch-out FP; crouch-walk/crouch-idle/jump/jump-land TP). 3P crouch uses the weapon-holding
`TP_Core_<weapon>_S0_CrouchPose_UB` (or `Crouch_UB` for AK) over the generic `TP_Core_CrouchWalkE_LB` legs; the
generic `TP_Core_CrouchWalkE_UB` is an unarmed pose and is not used. The weapon-specific `CrouchWalk_E_UB` clips
are a different composition (HMG hands land 1.19 m from the gun target) and are not used as a full upper. Families
without a per-gun FP locomotion clip fall back to `FP_Core_Rifle_Run_Additive` / `FP_Core_Rifle_Jump` /
`FP_Core_Rifle_JumpLand`. Measured TP crouch-hold left targets: AK 14.76 mm, Phantom 35.8 mm, Judge 34.98 mm,
Ares 1.96 mm, Spectre 0.04 mm. The Operator's 271 mm left-target value equals its TP idle (278 mm) because its
gun's `Left_Hand_Target` bone is not at the hand; its trigger-to-finger distance is 24 mm, matching idle. Sheriff
is right-hand-only, so its left target is reported, not failed. The strict audit rejects non-sidearm/non-sniper
values over 50 mm (the stale generic-upper Judge scene measured 1.26 m).

Scene folder: `%TEMP%\opencode\gold-export\matrix\*_loco_*.json`.

All **40 family idle scenes** (20 families × FP/TP) pass socket + barrel + one visible role; minimum barrel is
**0.9989** (`Family_Sidearms_AutoPistol_fp`). Snipers show their authored 278 mm left-target value while their
trigger-to-finger distance is 24 mm, the same as their normal idle. Evidence: `family-idle-summary.json`.
