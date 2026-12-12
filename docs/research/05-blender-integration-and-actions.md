# Blender integration, Actions and project architecture

## Current pipeline

```text
App ExportData
  -> BlenderService.Send (JSON over local socket)
  -> add-on import_response
  -> PSK/PSA import (native Python importer)
  -> armatures/meshes/materials/textures/cameras/effects
  -> import_animation creates Actions
  -> optional save/reopen
```

The app sends file paths, not asset bytes. A successful socket send is only a request; validation must inspect
Blender's data blocks after import.

## Validated experiments

Environment: Blender 5.2.2 LTS, `--factory-startup`, add-on loaded from the repository.

| Test | Scene | Result |
|---|---|---|
| FP action persistence | `Agent30_Wushu_anim_fp.json` | 3 Actions before/after save/reopen; all persistent (`VP_ACTION_PERSISTENCE_OK 3`) |
| LOD chain | `TP_Wushu_LODs.json` | 3 LOD armatures + 3 LOD meshes (`VP_LODS_OK 3`) |
| Event markers | repository fixture | 2 audio markers + 2 section markers (`VP_EVENT_MARKERS_OK 4`) |
| Sockets | repository fixture | `SOCKET_CS_WeaponPoint` child-of `R_WeaponPoint` (`VP_SOCKET_EMPTY_OK`) |
| FP scene reuse | `Agent30_Wushu_anim_fp.json` | 5 armatures before/after; no duplicates (`VP_SCENE_REUSE_OK 5`) |
| Material switches | Wushu FP scene | 0 switches in that scene (`VP_SWITCH_COUNT 0`) |
| Multi-action scene | `animset-Wushu_AK_Hellfire_AnimSet-scene.json` | fresh 6-step FP+TP scene imported as **8 Actions on 5 armatures**; all persisted after save/reopen (`VP_ANIMSET_OK 8`); TP gun warning (F-39) |

The FP scene's 5 armatures are FP agent, TP agent, gun, magazine and sight. The reuse test confirms the add-on
reuses existing armatures when `ReuseExistingArmatures` is set; it does not create duplicates.

### Perspective-specific test issue

`test_scene_reuse.py` selects an armature whose name starts with `FP_`. Running it with a TP scene fails with
`the gun is not attached to the agent after the first scene` because the gun is attached to the TP agent, not the
FP armature. The test should select the armature matching the scene target (`FP_` or `TP_`). This is a test
assumption bug, not a production attachment failure.

## Weapon contact diagnostic

The add-on logs `VP_WEAPON_CONTACT` with the gun-to-hand distances and barrel alignment.

| Moment | Right grip | Left grip | Barrel dot |
|---|---:|---:|---:|
| Gun attached, before animation (FP) | 1.0979 m | 1.1311 m | 0.9949 |
| After `FP_Core_AK_S0_IdlePose` | 0.0698 m | 0.0329 m | 0.9946 |
| After `FP_Core_AK_S0_Reload` | 0.0739 m | 0.2050 m | 0.9972 |
| TP scene, before animation | 1.0876 m | 1.1359 m | 0.9949 |

The gun is attached to the game's `R_WeaponPoint` socket, but the armature's rest pose does not put the hands on
it. The authored idle/reload clips do. A gun-only preview therefore looks detached until an animation is applied.
The README's "snaps into the right hand" claim needs either an automatic idle pose or a clear note.

## Action ownership and persistence

The fresh multi-action scene experiment imported a 6-step scene (FP and TP agent, gun, magazine, sight, EquipFast/
Equip/Reload) into **8 Actions across 5 armatures**; save/reopen preserved all 8 with fake users. This is the
strongest end-to-end proof that the add-on can hold multiple reusable actions in one project.

The same run exposed a real synchronization gap: the scene has one gun armature, attached to FP, so the TP reload
Action has agent UB/LB motion but no gun/magazine/sight motion. The add-on logged
`Reload agent:TP: no gun is attached to TP_Wushu_S0_Skelmesh_LOD0.ao; its gun animation was not applied.`
Finding F-39; the fix is per-perspective gun armatures sharing mesh/material data (R-29).

Fresh melee and buddy scenes also passed:

- **Melee Afterglow2 TP:** 5 armatures (melee LOD0 + TP LOD0/1/2 + FP), 1 Action persisted; melee attached to
  `R_WeaponPoint`.
- **Buddy 809 TP:** 8 armatures (agent FP/TP LODs, gun, magazine, RedDot, buddy charm), 1 Action persisted; gun
  contact 0.0917 m right / 0.1406 m left. See `35-melee-and-buddy-blender-experiments.md`.

The melee/buddy scenes currently apply only an idle; their attack/idle animation sets and FX are not yet included.

The persistence test shows Actions survive save/reopen with fake users. The add-on uses Blender Actions per
animation. Current limitations:

- One action is active per armature; multiple actions exist as data blocks but are not arranged into a library.
- There is no NLA track per animation set, no Action Slot-based multi-object synchronization, and no manifest that
  maps a synchronized set to multiple armatures/actions.
- Scene reuse preserves the active action, but bulk switching is manual.

## Recommended Blender data model

Use shared heavy data and independent animation state:

```text
Collection: Valorant/<Agent>_<Weapon>
  Scene: FirstPerson
    FP armature object (unique object, shared armature data)
    Gun armature object (unique object, shared armature data)
    Action library (fake users): Idle, Walk, Run, Reload, Fire, Inspect, ...
  Scene: ThirdPerson
    TP body armature object
    Gun armature object
  Scene: CharacterSelect (optional)
  Collection: Shared
    Meshes, materials, images, node groups
```

Key rules:

- Share mesh data, armature data, materials, images and node groups across scenes where Blender allows it.
- Keep armature **objects** and their animation data per scene; linking the same animated object into two scenes
  does not give independent action assignment.
- Keep Actions as top-level data blocks with fake users; do not rely on the active action alone.
- Use one action per source clip; use a synchronized-set manifest to activate the right actions on each armature.
- Optional preview scenes are generated on demand, not for every clip.

## Recommended import workflow

1. Import agent and gun once.
2. Attach the gun to the correct `R_WeaponPoint` and keep the constraint.
3. Apply the idle pose automatically after attachment.
4. Import selected clips as Actions with fake users.
5. Store the source object path and slot name as custom properties on each Action.
6. Save one `.blend`; on reopen, verify Actions and attachments.
7. For incremental updates, detect existing armatures by `vp_*` identity and reuse them.

## Findings

### BL-01 — High — Gun-only preview can look detached

The attach transform is correct for the game socket, but the rest pose is not the authored hold. Apply an idle pose
after attach, or add an explicit "align to idle" action.

### BL-02 — High — Bulk animation library is missing

Actions persist, but the app has no UI to import/select many clips or organize them into a reusable library.

### BL-03 — Medium — Scene reuse test is perspective-specific

The test should choose FP/TP based on the scene target. The production reuse path works for FP; TP reuse was not
validated by this test because of the selector.

### BL-04 — Medium — No automated Blender regression gate

All Blender experiments are manual. CI should run at least the action persistence, LOD, marker, socket and scene
reuse tests on a Blender-equipped runner.
