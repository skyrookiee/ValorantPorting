# Melee and buddy Blender scene experiments

This document records fresh headless Blender 5.2.2 runs for two non-agent/non-gun categories: a melee skin and a gun
buddy. They extend the reconstruction evidence beyond the agent/rifle multi-action scene.

Documentation-only; no source code was changed.

## 1. Melee scene

Command:

```powershell
GoldExport.exe special
blender.exe -b --factory-startup --python tests/blender/test_animset_scene.py -- \
  --scene "%TEMP%\opencode\gold-export\matrix\Melee_Afterglow2_tp.json" \
  --out  "%TEMP%\opencode\gold-export\melee-afterglow2-tp.blend"
```

Scene: Cashew/Tejo agent (TP) + `EQ_Melee_Afterglow2_Lv2_Skelmesh` + TP AK idle pose.

```text
VP_ANIMSET_STEPS 1
VP_ANIMSET_ARMATURES 5
  EQ_Melee_Afterglow2_Lv2_Skelmesh_LOD0.ao
  FP_Cashew_S0_Skelmesh_LOD0.ao
  TP_Cashew_S0_Skelmesh_LOD0.ao
  TP_Cashew_S0_Skelmesh_LOD1.ao
  TP_Cashew_S0_Skelmesh_LOD2.ao
VP_ANIMSET_ACTIONS_BEFORE 1
VP_ANIMSET_ACTIONS_AFTER 1
VP_ANIMSET_OK 1
```

Observations:

- The melee model imports, with the TP agent LOD0/1/2 as separate armatures.
- The melee is attached to `R_WeaponPoint` on the TP agent (`Kept 3P weapon ... on TP_Cashew_S0_Skelmesh_LOD0.ao`).
- The TP AK idle action persists after save/reopen.
- The scene has one animation (idle), not a melee attack set; no melee Attack/Equip/Inspect animation was tested here.

## 2. Buddy scene

Command:

```powershell
blender.exe -b --factory-startup --python tests/blender/test_animset_scene.py -- \
  --scene "%TEMP%\opencode\gold-export\matrix\Buddy_809_tp.json" \
  --out  "%TEMP%\opencode\gold-export\buddy-809-tp.blend"
```

Scene: Cashew/Tejo agent (TP) + AK Hellfire + magazine + RedDot + `GunBuddy_809` charm + TP idle.

```text
VP_ANIMSET_STEPS 1
VP_ANIMSET_ARMATURES 8
  FP_Cashew_S0_Skelmesh_LOD0.ao
  TP_Cashew_S0_Skelmesh_LOD0.ao / LOD1 / LOD2
  GN_AK_Hellfire_Skelmesh_LOD0.ao
  GN_AK_Magazine_Hellfire_Staticmesh_LOD0.ao
  GN_RedDot_Hellfire_Skelmesh_LOD0.ao
  GN_Buddies_Charm_809_Skelmesh_LOD0.ao
VP_ANIMSET_ACTIONS_BEFORE 1
VP_ANIMSET_ACTIONS_AFTER 1
VP_ANIMSET_OK 1
```

`VP_WEAPON_CONTACT` for the TP gun:

```text
view=TP gun=GN_AK_Hellfire_Skelmesh_LOD0.ao holder=TP_Cashew_S0_Skelmesh_LOD0.ao
barrel_dot=0.9949 right_grip_m=0.0917 right_bone=R_Index1 left_grip_m=0.1406 left_bone=L_Middle1
```

Observations:

- The buddy charm imports as its own armature, alongside gun, magazine, sight and agent LODs.
- The gun is held at the authored TP socket; the measured contact is 0.09/0.14 m (within the earlier 0.03–0.20 m
  range after idle).
- The TP idle action persists; the buddy itself has no animation in this scene.

## 3. What this proves

| Question | Result |
|---|---|
| Can a melee skin be reconstructed with an agent? | Yes; 5 armatures, 1 Action persisted |
| Can a buddy be reconstructed on a gun? | Yes; 8 armatures, gun contact 0.09/0.14 m |
| Are LODs preserved? | Yes; TP LOD0/1/2 are separate armatures |
| Are multiple attachments reconstructed? | Yes; magazine, RedDot and buddy charm are separate armatures |
| Does the scene persist? | Yes; save/reopen preserved the Action |

## 4. What this does not prove

- Melee attack/equip/inspect animation sets were not exported; only an idle was applied.
- Buddy idle/fire FXC and `Charm Animation` were not applied; the buddy is static in this scene.
- The scene has one Action; multi-action melee/buddy sets remain future work.
- LOD armatures are separate objects; whether they should be a single mesh with a LOD modifier is still a Blender
  organization choice, not a source-fidelity requirement.
- No material/texture numerical validation was performed.

## 5. Implications

1. Melee and buddy are exportable today; the UI can expose them with the same scene builder used for agents/guns.
2. The scene builder should add melee/buddy animation steps from their explicit maps (melee 5,220 slots; buddy 238
   animation refs), not only an idle.
3. LOD handling should be documented: separate armatures are valid but increase the object/armature count.
4. Buddy FXC and animation should be added to the scene manifest, even if Blender only gets a proxy.
5. Add melee/buddy scenes to the Blender regression suite (R-06).

## 6. Evidence

| Artifact | Path |
|---|---|
| Melee scene JSON | `%TEMP%\opencode\gold-export\matrix\Melee_Afterglow2_tp.json` |
| Melee Blender log | `%TEMP%\opencode\gold-export\blender-melee-tp.log` |
| Melee `.blend` | `%TEMP%\opencode\gold-export\melee-afterglow2-tp.blend` |
| Buddy scene JSON | `%TEMP%\opencode\gold-export\matrix\Buddy_809_tp.json` |
| Buddy Blender log | `%TEMP%\opencode\gold-export\blender-buddy-tp.log` |
| Buddy `.blend` | `%TEMP%\opencode\gold-export\buddy-809-tp.blend` |
