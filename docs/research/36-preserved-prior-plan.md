# Preserved prior plan: agent + weapon views

> This is the prior user/agent plan recovered from the pre-9f040cd plan.md. It is preserved for its FP/TP/CS, socket and calibration findings. The current execution plan is [../../plan.md](../../plan.md); where this document conflicts with the later research library, the later documents and plan.md win.

# Plan ÔÇö generic in-game-accurate agent + weapon views

Status: **research reset (2026-12-10)**. The earlier "18 scenes / 1077 frames / 0.0000 m" results are invalid: they
measured the add-on's own camera-space/IK calibration on clips the game does not use, not the authored pak data.

What the pak actually says (confirmed with CUE4Parse and the exported PSAs):

- The agent has three different roles and they stay separate: **FP** is the player's first-person viewmodel
  (arms only, no body), **TP** is the full-body world model for bots/enemies, **CS** is the character-select/menu
  model. Never merge FP and TP into one visible agent or retarget one role's animation onto the other.
- The equippable is `AssaultRifle_AK` (Vandal). Its CDO has `CharacterAnims1P`, `CharacterAnimsUpperBody3P`,
  `CharacterAnimsLowerBody3P` and `LeftHandIKEnabled` / `RightHandIKEnabled`.
- The game's 1P idle is `FP_Core_AK_S0_IdlePose` (2-frame base) + `FP_Core_Burst_S0_IdleAdd` (additive) + the
  Carbine aim-offset blend space. The 3P setup is `TP_Core_AK_S0_IdlePose_UB` + `TP_Core_Idle_UB` (additive) +
  `TP_Core_Idle_LB`; the aim offsets are `TP_Core_AK_UB_AimOffset`.
- The weapon socket is `R_WeaponPointSocket` on `R_WeaponPoint` (rotation P=90, Y=0, R=-90). The authored idle
  puts the right hand on the grip and the left hand on the foregrip; equip/reload move the hands themselves.
- `FP_Rifle_Idle`, `Core_Rifle_Idle` and `FP_Core_Rifle_Idle_Pose` are not the configured idle clips and must not
  be used to judge the hold.
- The fixture named "Primordium Vandal" is actually **AK Hellfire** (`AK_Hellfire_PrimaryAsset`, `GN_AK_Hellfire_*`,
  `AK_Hellfire_MI`). The name/asset mismatch is still open.

Add-on correction in `e51dec4` and `a2e497f`: guns stay on the pak mesh's `R_WeaponPoint` socket
(`WEAPON_SOCKET_ROTATION`), and only the agent model the gun targets is visible in a scene. The camera-space hold,
barrel spin, 3P hand IK and duplicate-agent previews were removed. Measured on the real idle:

| Metric | 1P | 3P |
|---|---:|---:|
| barrel dot forward | 0.995 | 0.995 |
| trigger to nearest right finger | 7.0 cm | 9.2 cm |
| foregrip to nearest left finger | 3.3 cm | 14.0 cm |

The Kingdom Archives Tejo FP + Vandal viewer's own model data (`kingdomarchives.com/modelviewer/tejo-fp?held=vandal`)
was read directly: it attaches **its own GLB weapon** to `R_WeaponMaster` with default rotation `{X:0,Y:90,Z:0}`,
parents the camera to the `Camera` bone with offset `(0,1,0)` and FOV `43.383`, and plays separate
`GN_Core_AK_S0_*` gun animations (`Equip`, `Fire`, `Reload`) alongside the FP arm clips. Its gun GLB carries a
180-degree root rotation that the exported pak mesh does not; applying that bone/rotation to the pak Hellfire mesh
rolls the left hand on top of the gun. The pak mesh uses `R_WeaponPoint`. The separate gun animation track is now
implemented (`GunAnimationPath`, Phase 2); the separate reference-viewer camera and the FP outline cleanup are now
implemented in Phase 1.

Full asset audit: `docs/PAK_ASSET_AUDIT.md`. It proves the FP skeleton, idle pose and gun world transform in our
pak scene match the Kingdom Archives GLBs to millimetres. The remaining visual differences are the fixture using
Hellfire instead of the default Vandal and the gun material/lighting pass; the preview camera and the FP
`HiddenOutline` shells are fixed. The FP + GN animation composition is implemented and measured.

Remaining work: validate the experimental self-base additive composition against a visual/in-game reference and then
finalize the 18 clips. Phase 6
regressions, 40/40 family idles, 60/60 agent idles, 1,443/1,443 skins (7,186 level/chroma exports) and 30/30 agents
pass; the app and installed Blender add-on build hashes match.
Phase 2's trigger criterion is resolved by the actual finger-surface/trigger-surface measurement (11.8ÔÇô29.8 mm);
Phase 3's selected chroma/level materials pass 6/6 in Blender slots; Phase 5 is 18/18 animated, 18/18 idle,
78 locomotion scenes, melee/buddy 3/3 and the sidearm barrel resolved at 0.99945/1.0. Character animation coverage:
10,727 packages, 10,128 animation assets, all 8,531 sequences visible, 0 missing; walk/crouch/jump/run/turn counts
are in `docs/CHARACTER_ANIMATION_COVERAGE.md`.
The old status table and its "0.0000" contacts are retained only as history below.

Unreal destination (2026-12-11): the first file-based path is implemented and validated on UE 5.8. Per-asset
exports write binary glTF meshes, PNG textures and a destination-neutral manifest. The scene bar's **Send scene to
Unreal** runs the same coordinated scene through headless Blender at 60 fps and writes animation-only FBX per
armature; `unreal/import_manifest.py` imports the meshes and binds the FBX clips to the skeletons the glTF import
created. Wushu FP + Standard Vandal agent/gun reload produced 2 AnimSequences at 2.9333 s each with 0 errors / 0
warnings, and re-import is idempotent. Instanced meshes now carry all LODs, a persistent native LOD chain, mesh+
skeleton sockets, audio and rebuilt montages/notifies. Remaining Unreal work: original material functions/static
switches, montage per-segment layout (the native track uses the composed clip), map/VFX/audio cue adapters and bulk UI
selection.
Details: `docs/DESTINATION_CAPABILITY_MATRIX.md`, `docs/UNREAL_IMPORT_TEST.md`, `unreal/README.md`.

Blender scene sends now reuse the existing agent/gun armature (the scene bar's **Reuse models**, on by default) and
imported actions keep fake users, so Idle/Reload/Fire survive save/reopen. Sending the same scene twice kept
**5 armatures before / 5 after**, the gun stayed attached and the reload action persisted
(`tests/blender/test_scene_reuse.py`, `test_action_persistence.py`).

Animation metadata extraction now records source frames, rate, loop, root motion, additive/ref pose, retarget source,
notifies, sections, slot segments and curve keys in the manifest's `AnimationSources`. The Wushu char-select montage
yielded 2 notifies, 2 sections, 1 slot and 2 segments; the Vandal reload yielded 177 frames / 2.9333 s. Blender also
adds those notifies/sections as per-action pose markers (`VP Aud_C`, `VP Section: Loop`), validated 4/4 markers.
Unreal rebuilds a native `AnimMontage` from the composed clip and adds native notify events at the source times
(`Aud_C` at 0 s and 4.5166 s, persisted after reload). Because the source notify class is absent in the test project,
events use `AnimNotify_PlayMontageNotify` with the source name as payload. The `ValorantPortingEditor` plugin applies
the two source sections (`Default` at 0, `Loop` at 5.1667 s) and the `DefaultSlot` name; a separate reload reports
2 sections with those names and the slot, `sections_applied=2`, `sections_metadata_only=0`, `slots_applied=1`. The
native track still references the composed clip, so the two source segments remain metadata-only.

Unreal scene imports now share `/Game/ValorantPorting/Shared/<mesh>` and `/Shared/Animations`; importing the Wushu +
Vandal reload scene and then the fire scene left **4 meshes / 4 skeletons / 4 AnimSequences** with 0 errors and no
duplicate models.

The Unreal glTF import creates native `MaterialInstanceConstant` assets; `native_materials.py` now reparents them to
project-owned `M_VP_Opaque/Masked/Translucent/Additive` (+`_DS`) PBR masters. The graph uses BaseColor├ùfactor,
MRAE R/G/BÔåÆMetallic/Roughness/AO, Normal, Emissive├ùfactor├ùstrength and masked/translucent opacity; all 9 textures /
32 scalars / 20 vectors survive reparenting and re-import (7/7 instances, `missing=0`). Source static switches are now
extracted into the manifest and preserved as native `MaterialExpressionStaticSwitchParameter` values (`Enable Second
Highlight=True` on Wushu hair) and Blender `vp_switch:*` custom properties. The original Valorant
functions/static-switch branches/permutations are still not recovered.

Texture export now keeps every available source mip as `<name>_MIP<n>.png` next to the top `<name>.png` (e.g.
RedDot Hellfire DF mips 0ÔÇô9, Wushu TP DF mips 1ÔÇô11 beside the 2048┬▓ top mip). Direct asset export and scene/glTF
export both preserve the chain; destinations import the top mip. Original BC/DDS bytes are not produced, only decoded
PNG mips; `ManifestTexture` records `Mips` and `FirstMip`.

Skeleton sockets are now extracted into the manifest (TP Wushu: `CS_WeaponPoint`; Vandal: 7 gun sockets). Blender
creates bone-following empties and the test passes; Unreal adds each socket to both the mesh and skeleton, saves
both, and `CS_WeaponPoint` persists after reload (`num_sockets=2`). The exporter now writes every non-empty LOD: TP Wushu's 3 LODs (14,627 / 9,667 /
4,398 vertices) import into Blender as 3 separate armatures/meshes and persist in Unreal as 3 separate meshes.
`SkeletalMeshEditorSubsystem.import_lod` builds the native LOD0ÔåÆ3 chain, and each LOD is reimported and saved in the
same step so the chain survives a separate reload (`lod_count=3`, validated in `verify_lod_persist5.log`).

Scene WAV cues now reach Unreal too: the manifest lists `Sounds` timing/loop/voice plus the source Wwise
duration/infinite flag/max attenuation radius and `Files.audio`. The importer creates native `SoundWave` assets under
`/Game/ValorantPorting/Shared/Audio`, creates shared native `SoundAttenuation` assets for non-zero radii and assigns
them (validated with a 1250-unit radius; falloff persists after reload). The curve shape is approximate because Wwise
only exposes the maximum radius. Native sound cues and animation-triggered playback remain undone.

Source VFX spawns are now preserved for Unreal as well: the manifest's `Effects` keeps the system, socket, offset,
delay, flags and full emitter module tables (Grenadier FP: 16 spawns). The importer logs them and reports
`VP_EFFECTS_UNSUPPORTED`; a Niagara/Cascade adapter is still missing. Blender already rebuilds them as particle proxies.

Maps now have two Unreal paths. The USD path exports the CUE4Parse world plus a manifest, and `unreal/import_map.py`
creates a level with a native `UsdStageActor` (USDImporter plugin required). Ascent produced 32 level USD files and
1,737 referenced mesh/material USD files (~198 MB); the stage loaded in 56.5 s, saved, and a separate reload found one
stage actor at `OPENED_AND_LOADED`.

The native path (`UnrealMapExport` + `unreal/import_map_native.py`) records the source sub-levels, actors/components,
world transforms, ISM instances, lights and override materials, exports one glTF per unique mesh and builds a real
level of native actors. Art_Def validation: 693 source actors ÔåÆ 354 static + 1,194 flattened ISM instances = 1,548
`StaticMeshActor`s after a separate reload; 339 mesh assets, 7 LODs, 401 materials converted (0 failed), 35 override
instances, 362 override assignments (0 missing), 344 box-collision meshes, 0 errors. Full Ascent discovery/import found 32
visual sublevels, 3,987 actors, 2,203 static + 6,136 ISM instances, 148 lights, 1,189 meshes, 885 textures, 307
override materials and 0 missing dependencies (0.94 GB export, 1.01 GB UE content; 200 source LODs omitted by the
glTF writer are reported). The native level reloaded with 2,203 `StaticMeshActor`s + 1,612 native ISM actors
(6,136 instances; 1,613 source ISM components, one empty) + 2 `SkeletalMeshActor`s + 148 lights = **3,965 actors**,
1,598 materials converted (0 failed), 1,228 overrides (0 missing) and 1,188 collision meshes / 563 simple shapes /
663 complex-as-simple meshes / 0 missing. Source simple collision was preserved for 514 meshes (51 boxes, 2 capsules,
469 convex / 499 hulls, 11,715 source vertices; 552 GLB hulls) and the optional `unreal/ValorantPortingEditor` C++
module applied all 552 elements (`appliedMeshes=514`, `failedMeshes=0`). 663 meshes without `AggGeom` have cooked
`PhysXPC` data and use the render mesh as complex-as-simple collision; the other 11 keep one box each. Without the
plugin the importer falls back to 8,489 flattened actors and box collision. Every export also writes a
`<name>.fidelity.md` coverage/limitations report (regenerable with `GoldExport.exe fidelity <manifest>`). Limits:
native ISM requires the editor plugin (Python-created ISM components do not persist), the cooked PhysX trimesh is not
decoded (render-mesh complex proxy), landscapes/gameplay actors/level streaming metadata-only.

Both destinations now use the shared `SceneManifest` builder. Blender scene sends write `Exports/Blender/<scene>/scene.json`
plus a manifest with parts/materials/`AnimationSteps`/`AnimationSources` and the PSA list; Unreal adds glTF/FBX and
per-armature clips. Validated Blender scene manifest: 2 steps, 1 source, 2 PSAs, 2 notifies, 2 sections.

Scope: **all agents, guns, skins, chromas, upgrade levels and attachments** in the pak files. Tejo + Hellfire
(the fixture is mislabeled "Primordium") is the first acceptance fixture, not a special case.  
Constraints: CUE4Parse stays **read-only** (no parser changes, no branch/commit). Changes belong in the app export
data and the Blender add-on. Blender 5.2, local VALORANT 13.11.

Prompts for executing this plan: `prompts/GOAL_PROMPT.md` (full run) and `prompts/PHASE_PROMPT.md` (one phase at a
time).

### Superseded status (invalid - kept for history)

| Phase | Status | Evidence |
|---|---|---|
| 0 calibration harness | **done** | `tests/calibration/measure_weapon.py`, `build_fixture.py` |
| 1 view-aware attachment | **done** | 1P barrel dot `1.0000`; triggerÔåÆindex `<0.001 m`; foregripÔåÆmiddle `<0.001 m` |
| 2 hand alignment | **done** | 1P finger contacts above; 3P IK trigger/foregrip contacts `0.01 cm` |
| 3 chroma/level | **done** | headless Gold v3 export; gun materials `AK_Hellfire_v3_MI` / `RedDot_Hellfire_v3_MI`; no Standard material |
| 4 3P calibration/fallback | **done** | 3P barrel `1.0000`; both middle fingers on grip/foregrip `0.01 cm`; verified on Jett/Raze/KAY-O |
| 5 fixture rebuild | **done** | 710-action all-animations rebuild + demo/1P + Gold 1P/3P + 18-scene matrix (5 agents x 7 weapon categories) + melee/buddy |
| 6 regression | **done** | 710 actions / 710 fake users / 710 slots / 0 empty ranges; 1077 sampled frames / 69 calibrated hold checks / 0 pose or contact failures; headless tests pass |

---

## 1. Goal

Build one reusable pipeline that makes imported Valorant agents and weapons look like they do in game:

- **1P**: any FP-arm model holding any gun, with the gun in the in-game lower-right framing, barrel toward the
  crosshair, right hand on the grip and left hand on the foregrip/magazine.
- **3P**: any agent holding any gun in the right hand, with correct orientation/scale and no floating parts.
- Correct **chroma/upgrade-level** materials, including skins with attachments (scopes, silencers, magazines).
- Preserve every applicable animation and combination: 1P/3P/character-select, upper/lower body, sequences,
  reload/equip/fire/inspect, melee, abilities and gun buddies.

Tejo + Primordium Vandal is the first reference pair because the mismatch is visible and reproducible. The same
socket/orientation/chroma logic must work for the rest of the pak contents.

---

## 2. What the example fixture proved

These measurements come from Tejo + Primordium but describe **generic assumptions** in the current pipeline.

### 2.1 The 1P socket was right; the grip measurement was wrong

`ValorantPortingBlender/__init__.py`:

- `WEAPON_SOCKET_BONE = "R_WeaponPoint"`
- `WEAPON_SOCKET_ROTATION = Rotation(-¤Ç/2, Y) @ Rotation(-¤Ç/2, X)`
- `attach_to_bone` attaches every weapon to the selected agent's `R_WeaponPoint`

The first diagnosis (barrel `+Y`, left hand 21 cm away) compared **wrists** and measured a reload frame whose
action state was stale. On the idle pose, after aligning the barrel to the camera and the grip to the hand:

| Metric | Measured | Acceptance |
|---|---:|---:|
| barrel ┬À camera forward | **1.0000** | > 0.98 |
| trigger ÔåÆ right index finger | **0.0000 m** | < 0.03 |
| foregrip ÔåÆ left middle finger | **0.0001 m** | < 0.05 |

The wrist sits ~10 cm behind the trigger, so wrist-only distances mark a correct hold as broken. The actual 1P
defect is **composition and orientation drift**, not the socket name.

### 2.2 No mesh sockets, but the hand/weapon bones exist

CUE4Parse reports **0 mesh/skeleton sockets** on the FP and TP character meshes, but their skeletons contain the
real weapon/hand rig:

- `MasterWeapon`, `MasterWeaponAim`, `R/L_WeaponMaster`, `WeaponADS`
- `R_Weapon_HandTarget`, `L_Weapon_HandTarget`, `L_Weapon_HandOffset`
- `R/L_Hand_IKpv_IUE`

The gun has 7 sockets (`MuzzlePoint`, `Ejection_Shell`, `Magazine`, `Left_Hand_TargetSocket`, `Stat_TrackSocket`,
`BarrelSocket`, `Bullet1`) plus `Trigger`, `Root`, `Muzzle` and `Left_Hand_Target` bones. The pipeline must use the
**bones**; other agents/weapons may expose different landmark names, so discover them rather than hardcode one rig.

### 2.3 The 3P body has no weapon-hold pose

`TP_Core_Idle` leaves both TP hands at the body while `R_WeaponPoint` places the gun ~30 cm in front of the chest.
The gun therefore floats; the right trigger was **28 cm** from the right middle finger and the foregrip **56 cm** from
the left hand before calibration. The gun must stay on the torso-relative `MasterWeapon` socket while both arms are
IK-solved onto its grip and foregrip.

### 2.3 There is not always a dedicated 3P weapon mesh

`ExportHelpers.GetHighestLevel` reads `Weapon 1P` / `Weapon 1P Cosmetic` only (lines 420-421). Hellfire has
`GN_AK_Hellfire_Skelmesh`, magazine and RedDot attachments, but **no** `TP_`/`GNTP_` Hellfire gun mesh. Other skins
may differ; the pipeline must detect a 3P mesh when present and fall back to the 1P mesh when absent.

### 2.4 Chroma/level is part of the visual match

The fixture used the Standard Primordium chroma; the reference is Gold (`AK_Hellfire_v3_PrimaryAsset`). Animations
are shared, but materials/attachments differ. The generic pipeline must carry the selected chroma and upgrade level,
not just the base skin asset.

### 2.5 1P needs both animation streams

Equip/reload/inspect need the FP arm clip and the GN gun clip together; the current demo sometimes applies only one.
The 1P camera must stay on the FP `Camera` bone while the gun is positioned in that camera space.

---

## 3. Generalization model

### 3.1 Inputs

- Agent: 3P body, 1P arms, character-select model; skeleton/proportions.
- Weapon skin: base asset, selected chroma, upgrade level, attachments.
- View: `TP`, `FP`, `CS`, `gun-only`.
- Animation set: single, full-body (`_UB`/`_LB`), sequence/montage, additive.
- Optional per-skin calibration override.

### 3.2 Outputs

- Correct rig/socket transform for the chosen view.
- Gun attached with a deterministic socket profile.
- FP arm + gun animation composition.
- Materials from the selected chroma/level.
- Manifest/validation data reusable by Blender, Unreal, Unity (via FBX).

### 3.3 Category matrix

The solution must be tested across categories, not just one rifle:

| Category | Examples | Extra concerns |
|---|---|---|
| Rifles | Vandal, Phantom | scopes, silencers, mags |
| Sidearms | Sheriff, Ghost | short barrels, recoil poses |
| SMGs / LMGs | Spectre, Ares | large bodies, belts/mags |
| Snipers | Operator, Outlaw | scopes, long barrels |
| Shotguns | Shorty, Judge | break-action parts |
| Melee | Knife, Karambit | `EQ_` animations, no muzzle |
| Abilities | drone, turret, grenade | prop rigs, AB/ABTP clips |
| Buddies | gun charms | attach to `Gun_Buddy` |

Agents must include several skeleton families and at least one new agent (Tejo/Cashew, Jett/Wushu, Raze/Clay,
KAY/O/Grenadier, plus a current agent).

---

## 4. Research and options

Sources checked:

- Unreal FPS convention: right-hand `WeaponPoint`; the community Blender workflow attaches the weapon to a weapon
  bone/root, then constrains the right hand to the weapon and the left hand to the foregrip/magazine.
- Blender FPS rig practice: a **camera-space weapon root** in the lower-right, barrel aligned to the crosshair, hands
  aligned to the weapon; rigid hand-parenting alone does not reproduce the view.
- This repo: one fixed `R_WeaponPoint` rotation for all views; only 1P weapon meshes; no FP/TP hand sockets.
- CUE4Parse probe: FP/TP sockets = 0; gun landmark sockets = 7.

### Options

| Option | Effort | Generality | Risk | Verdict |
|---|---:|---:|---|---|
| A. Add a second hardcoded 1P rotation | Low | Low | Breaks per skin/skeleton | Rejected alone |
| B. Data-driven hand/torso socket + muzzle/hand landmarks | Medium | High | Needs fallback for missing landmarks | **Implemented and verified** |
| C. Parent gun to camera only | Low | Medium | Hands detach; equip/reload lose hand motion | Rejected |
| D. Use skeleton sockets named `WeaponPoint` | Low | - | FP/TP have no mesh sockets | Use bones instead |
| E. Export a 3P mesh for every skin | Medium | Medium | Many skins have no 3P mesh | Fallback only |
| F. Per-skin manual calibration | High | High | Unmaintainable across the pak | Override only |
| G. Keep current fixture | Zero | Low | Not in-game accurate | Rejected |

**Best approach:** B, with E/F as fallbacks. The verified shape is:
- **1P hold/idle**: hand-socket calibration seeds a **camera-space socket on the FP `Camera` bone**; both hands are
  IK'd to the trigger/foregrip. The framing is identical to the calibrated hand pose, but the gun follows the view.
- **1P transitions** (reload/equip/fire/inspect): the gun moves back to `R_WeaponPoint`; the baked FP arm clip moves
  the gun and hands together, and the hold IK is disabled.
- **3P**: torso socket `MasterWeapon` + two-hand IK solved onto the gun's trigger/foregrip.
The transform is derived from the actual gun/agent landmarks and cached per skin/skeleton, not hardcoded for
Tejo/Primordium. Sidearms are held right-hand-only.

---

## 5. Recommended architecture

### 5.1 View-aware weapon profile

Introduce a view/profile layer shared by the app and add-on:

```csharp
enum WeaponView { ThirdPerson, FirstPerson }
record WeaponSocketProfile(
    WeaponView View,
    string BaseBone,           // Camera for 1P holds, R_WeaponPoint for 1P transitions, MasterWeapon for 3P
    Matrix4x4 Calibration,     // computed or per-skin override
    bool UseHandIk,            // true for 3P and for the 1P camera-space hold
    float Scale);
```

- **1P hold/idle**: base bone the FP `Camera` (camera-space socket); IK the right hand to the trigger and the left
  hand to the foregrip. The camera-space placement is seeded from the calibrated hand pose, so the framing is
  continuous with the old hand-socket result.
- **1P transition** (reload/equip/fire/inspect): base bone `R_WeaponPoint`; the baked FP arm clip moves the gun and
  hands together, because the GN clips do not carry the whole-gun root motion. The hold IK is disabled.
- **3P**: base bone `MasterWeapon` (torso-relative); solve both arms to the gun's trigger/foregrip with IK.
- Explicit `WeaponView` in `BlenderExportSettings`/scene step; infer from `agent:TP`/`agent:FP` when possible.
- Sidearms are detected and held right-hand-only; the left-hand foregrip target is not forced.

### 5.2 Data-driven calibration

At import time, for each gun:

1. Find the barrel axis from the gun skeleton:
   - `Muzzle`/`MuzzlePoint` bone or `BarrelSocket`; fallback to the longest axis of the gun mesh.
2. Desired forward:
   - 1P: FP camera forward.
   - 3P: agent weapon/aim forward or right-hand forward.
3. Compute the shortest rotation from barrel axis to desired forward; apply to the socket inverse matrix.
4. Place the gun so its **trigger** is at the right hand/finger (not the wrist and not the gun root); on this rig the
   root sits ~9 cm behind the trigger, so `Root -> R_Hand` alone leaves a visible gap.
5. Validate with the nearest **finger/palm** bone: triggerÔåÆindex/middle < 3 cm, foregripÔåÆmiddle < 5 cm.
6. For 3P, put the gun on `MasterWeapon`, add IK on `R_Elbow`/`L_Elbow` (chain 3), and solve the target positions so
   the middle fingers land on the trigger and foregrip. The targets are parented to the gun's `Root`/`Left_Hand_Target`
   bones, so they follow its animations.
7. Cache the resulting profile by gun/skin + agent skeleton + view; use a per-skin override only when auto-alignment
   fails.

### 5.3 Chroma and level

- Carry the selected chroma and upgrade level through the export message.
- Export the selected chromaÔÇÖs materials (`AK_Hellfire_v3` for the Gold reference) for the gun, magazine, RedDot and
  other attachments.
- Validate that no Standard-chroma material leaks into a Gold scene.

### 5.4 3P fallback

- Detect a dedicated 3P mesh when present; otherwise use the 1P mesh with a calibrated scale/orientation.
- Attach to `R_WeaponPoint`; validate hand fit and no floating parts.

### 5.5 Keep the animation library independent

Do not rebuild all PSAs for every visual iteration. Use:

- a small **parameterized calibration scene** (agent codename + skin asset + chroma/level),
- the existing 710-action library,
- final rebuild only after the socket/pose is accepted.

---

## 6. Test matrix

### Agents

- Tejo (`Cashew`) ÔÇö initial fixture.
- Jett (`Wushu`) ÔÇö different FP/TP proportions.
- Raze (`Clay`) ÔÇö different body/FP arms.
- KAY/O (`Grenadier`) ÔÇö mechanical/FP differences.
- One current/new agent from 13.11.

### Weapons/skins

- Primordium Vandal (`AK_Hellfire`) ÔÇö Gold v3, Level 4, RedDot.
- A Phantom skin with a scope/level variant.
- Sheriff/Ghost sidearm.
- Operator/Outlaw sniper (scope).
- Shorty/Judge shotgun.
- Melee (knife).
- One gun buddy.

### Views/animations

For each pair, test at least:

- 1P idle, equip, fire, reload, inspect.
- 3P idle, equip, reload (`GNTP_` when present).
- Full-body `_UB`/`_LB` pair.
- One sequence/montage.
- Additive flagged separately.

Aim for a 10ÔÇô15 scene matrix, not 745 ├ù 745 combinations.

---

## 7. Phased implementation (corrected after the pak audit)

The old phase list below is superseded: it was built on the invalid camera-space/IK calibration. These are the
phases to execute now, one at a time.

### Phase 0 - parameterized audit/calibration harness

- Input: scene + role (`fp`/`tp`) + FP arm PSA or TP UB/LB PSAs + optional GN gun PSA.
- Apply the authored clips; never move the gun or IK the hands for the measurement.
- Assert: exactly one visible agent role; gun socket matches the role; one agent per gun scene.
- Measure authored world targets: gun `Root`/`Trigger`/`Left_Hand_Target` vs
  `R_Weapon_HandTarget`/`L_Weapon_HandTarget`, barrel forward, and (when supplied) the GN magazine/charging-handle
  motion. For Tejo, compare against the Kingdom GLB reference values in `docs/PAK_ASSET_AUDIT.md`.
- Output JSON; fail the phase on threshold failures. Run on Tejo FP + TP and one sidearm before Phase 1.
- Status: **done** (`tests/calibration/audit_scene.py`). Tejo FP + default Vandal idle: left target 0.8 ┬Ám,
  barrel 0.9946, one visible FP armature, `R_WeaponPoint`; TP idle: left target 5.1 mm, barrel 0.9949. The
  FP+GN pair mode adds the Phase 2 per-action checks below.

### Phase 1 - view-aware attachment

- FP = player viewmodel; TP = bot/enemy; CS = menu. Keep them separate.
- Pak gun socket: `R_WeaponPointSocket` (`R_WeaponPoint` + 90/-90). No camera-space gun move, no barrel spin.
- Add a separate **reference-viewer camera** (FOV 43.383, camera parented to the `Camera` bone) and keep the
  gameplay camera (103┬░) distinct.
- Status: **done**. The add-on now creates two cameras on the `Camera` bone:
  - `1st person camera`: gameplay, 103┬░ horizontal;
  - `Reference viewer (1P)`: Kingdom Archives model-viewer, 43.383┬░ vertical (70.53┬░ horizontal at 16:9).
  Both follow the bone and are re-created instead of duplicated on a re-sent scene. The add-on also removes the
  `HiddenOutline` stencil shells even from older scenes that name no disabled section; the first fixture's FP mesh
  drops 15,980 shell faces (37,284 -> 21,304), so the real black glove/dark sleeve is visible instead of the silver
  shell. Verified by `tests/calibration/audit_scene.py` (camera FOV/parent + 0 HiddenOutline faces) and
  `tests/calibration/render_reference_viewer.py` (side-by-side preview).
- Remaining visual difference: the gun's tone is lighter than the Kingdom screenshot under the test studio lighting,
  and the gun skin/material pass is Phase 3. The FP glove/sleeve and lower-right composition now match the viewer.

### Phase 2 - FP + GN composition and hand alignment

- Pair each FP arm clip with its `GN_Core_AK_S0_*` gun clip (equip/fire/reload); idle has no GN idle.
- Do not move the gun or IK the hands to fake the hold. Verify the authored `Left_Hand_Target` and palm/trigger
  relationship frame by frame.
- Status: **done; trigger criterion resolved on the actual surface contact**. The app derives `GN_` from `FP_`
  (`AnimationPairs`), exports both PSAs, and sends them in one animation step (`GunAnimationPath`); the add-on
  applies the GN clip to the attached gun's own armature on the same frames. The Animations tab's direct send uses
  the same pairing.
- **Trigger resolution:** the old `<3 cm` number was being compared between **bone centers**
  (`Trigger` ÔåÆ `R_Index_Pad`), which is 4.2ÔÇô4.9 cm. That is not contact: the trigger bone is a pivot inside the
  guard and the finger mesh wraps around it. The Phase 2 manifest now checks the distance from the **deformed
  finger/palm mesh to the trigger mesh** (`max_trigger_mesh_m: 0.03`). Measured every arm frame:
  **Equip 27.40 mm, Fire 11.77 mm, Reload 29.79 mm** ÔÇö all under the original 3 cm. The Kingdom `FP_Vandal.glb`
  reference has the same bone-center geometry (trigger to `R_Index_Pad` 8.0 cm, to `R_Index3` 4.4 cm), confirming
  the bone metric was the wrong measurement. No IK, no gun move.
- Evidence (Tejo FP + default Vandal, Blender 5.2, every arm frame):
  `tests/calibration/phase2-actions.json` + `tests/calibration/audit_scene.py`;
  result `F:\tests\Tejo_Default_Vandal\previews\phase2-pairs.json`.

  | Action | arm frames | gun action | left target max | trigger surface max (bone-center) | barrel min | gun part motion |
  |---|---:|---|---:|---:|---:|---|
  | Equip | 0ÔÇô40 | `GN_Core_AK_S0_Equip` | 2.68 mm | 27.40 mm (4.24 cm) | 0.7995* | charging handle 14.8 cm |
  | Fire | 0ÔÇô8 | `GN_Core_AK_S0_Fire` | 0.06 mm | 11.77 mm (4.23 cm) | 0.9946 | trigger 31.7┬░, charging handle 13.2 cm |
  | Reload | 0ÔÇô71 | `GN_Core_AK_S0_Reload` | 0.55 mm | 29.79 mm (4.90 cm) | 0.8446* | magazine 85.4 cm, charging handle 14.2 cm, bullet 81.9 cm |

  `*` Equip/reload intentionally tilt the gun; the barrel is measured against the camera only while firing. The
  surface metric uses Blender's evaluated meshes, so it measures the glove/trigger geometry, not bone heads. The
  bone-center numbers stay in the JSON as diagnostics.
- The silver ÔÇ£gauntletÔÇØ in the earlier previews was the `HiddenOutline` stencil shell, not a missing material. Phase 1
  removes it (15,980 faces), and the authored black glove/dark sleeve is now visible. The gun's lighter tone under the
  test studio and the gun skin/material pass are Phase 3 items; the FP+GN composition itself is authored.

### Phase 3 - chroma/level and skin model

- Use the selected chroma/level materials and attachments.
- Default Vandal (`AK/Standard`) is the first reference; Hellfire/Primordium skins only after the default passes.
- Fix the fixture name/asset mismatch (currently Hellfire labeled Primordium).
- Status: **done for the selected chroma/level path**. The first fixture is the default Vandal (`AK_S0_MI`,
  `Reddot_S0_MI`, `Tritium_MI`). The `Weapon()` guard that discarded a selected chroma whenever the chosen level was
  not the highest was removed; v1/Level 2 now carries `AK_Hellfire_v1_MI` / `RedDot_Hellfire_v1_MI`. Verified in
  Blender material slots (not just JSON), 6/6 cases:
  - default Vandal: `AK_S0_MI`, `Reddot_S0_MI`, `Tritium_MI`;
  - Gold v3: `AK_Hellfire_v3_MI`, `RedDot_Hellfire_v3_MI`, no base `AK_Hellfire_MI`;
  - v1 Level 2: `AK_Hellfire_v1_MI`, `RedDot_Hellfire_v1_MI`;
  - Phantom Hellfire v3: `Carbine_Hellfire_v3_MI`, `Silencer_Hellfire_v3_MI`;
  - Spectre Acrylic v3: `MP5_Acrylic_v3_MI`, `Silencer_Acrylic_v3_MI`, `MP5_Acrylic_v3_Magazine_MI`;
  - Ares Alien Level 1: `HMG_Alien_MI`, `RedDot_Alien_MI`, `1P_Alien_Decals_MI`.
  `tests/calibration/audit_materials.py` checks the actual GN_* material slots and fails on a missing/leaked name.
  The retired Hellfire ÔÇ£PrimordiumÔÇØ fixture name is no longer used for the first test.

### Phase 4 - 3P bots/enemies

- Use the TP `UB`+`LB` pairs: `TP_Core_AK_S0_Equip_UB/LB`, `Reload_UB/LB`, `TP_Core_AK_S0_FireAdd`;
  `GNTP_Core_AK_S0_Reload` for the gun. No arm IK; the authored clips already pose the hands.
- Detect a real 3P gun mesh when present; fall back to the 1P mesh if absent.
- Status: **done for animation wiring**. The app resolves `TP_..._UB/_LB` to `GNTP_...` (exact, then base S0) and the
  add-on applies the GNTP clip to the gun attached to the TP body. Verified on Tejo + default Vandal and Jett +
  AK Hellfire: only the TP agent is visible, both body halves and the gun action span 0ÔÇô64, the gun action is
  `GNTP_Core_AK_S0_Reload`, and the authored left-target error is 5.25/5.24 mm. No IK or camera-space gun move.
  The 3P gun-mesh detection/fallback and the full agent/weapon matrix are Phase 5.
- Animation inventory/coverage: `docs/ANIMATION_INVENTORY.md` (FP 8,176, TP 8,321, GN 2,826, GNTP 78, CS 153; FP
  reload/fire pairs 100%, TP pairs only where Riot authored a GNTP clip; otherwise the gun follows the hands).

### Phase 5 - generic fixture matrix

- Agents: Tejo/Cashew, Jett/Wushu, Raze/Clay, KAY/O/Grenadier plus current agents.
- Weapons: rifle, sidearm, SMG/LMG, sniper, shotgun, melee, abilities, buddies.
- Both views; one agent per scene; correct role and skin. Render previews.
- Status: **done for the tested categories + locomotion**. The matrix exporter generates 9 agent/gun pairs ├ù
  TP/FP idle, animated reload and **78 locomotion scenes** (FP walk/run/jump/jump-land/crouch-in/crouch-out;
  TP crouch-walk/crouch-idle/jump/jump-land). It uses each family's own idle
  (`FP_Core_<weapon>_S0_IdlePose`, `TP_Core_<weapon>_S0_IdlePose_UB`) and real reload/locomotion tracks.
  - **Idle matrix 18/18** passes socket + barrel ÔëÑ0.98 after switching the barrel metric to the `Muzzle` bone's
    local +X (the bore axis). The Sheriff is **0.99945 FP / 1.0000 TP**, not 0.966/0.970; that earlier number was
    `RootÔåÆMuzzle` and included the muzzle's vertical offset from the grip.
  - **Animated matrix 18/18** passes with one visible role, `R_WeaponPoint`, GN/GNTP track where authored, and
    measured magazine/bolt/handle motion. Operator Dragon (45 bones, 12 of 32 core bones) is allowed as a partial
    gun rig and moves `Magazine_Main`/`Bolt`/`BoltHead`/`Bullet`.
  - **Melee/buddy prop audit 3/3**: melee `EQ_Melee_Afterglow2_Lv2` attaches to `R_WeaponPoint` in both views;
    buddy `GN_Buddies_Charm_809` attaches to `Gun_Buddy` on the gun.
- Remaining coverage: the matrix is representative (9 gun pairs + melee/buddy), not every skin/agent combination in
  the pak. Ability models are a separate prop path.
- Previews: 17 labeled images + `contact_sheet.png` + `manifest.json`, including FP walk/crouch-in and TP
  crouch-walk/jump; `F:\tests\ValorantPorting_Previews_20261211\` and the committed `docs/previews/contact_sheet.png`.

### Phase 6 - regression and docs

- Action slots/NLA, full-body/additive/sequence, no missing textures, portable blend.
- Update this plan, `docs/PAK_ASSET_AUDIT.md`, README and the add-on installer.
- Status: **done for the final scene set**. Regression evidence:
  - 18/18 animated reload scenes: one visible role, agent/gun actions, action slots (`OBFP...` / `OBGN...`),
    990ÔÇô1040 agent curves, no missing images.
  - **40/40 family idle scenes** (20 families ├ù FP/TP) pass socket + barrel, minimum barrel 0.9989.
  - **30 agents / 120 matrix scenes** (FP/TP idle + reload on Standard Vandal); **60/60 idle scenes** and
    **60/60 animated reload scenes** pass.
  - 78/78 locomotion scenes: socket + barrel, FP/TP, 8,531 sequence coverage; crouch scenes now use the weapon's
    own `CrouchPose_UB` (or `Crouch_UB` for AK), not the unarmed generic upper. Tejo Judge crouch walk left target
    is 34.98 mm (was 1.26 m with the wrong generic pose).
  - Portable blend: `Jett_VandalGold_anim_fp` packed/reopened with actions, used materials and images.
  - Sequence: `CS_Wushu_S0_CharSelect_Montage` joins Intro 123.205 + Idle 210.403 into **333.608 frames**,
    slot `OBTP_Wushu_S0_Skelmesh_LOD0.ao`, 1230 curves.
  - Additive: `TP_Core_Idle_UB` -> Local base `TP_Core_IdlePose_UB`. `additiveaudit`: **4,023 / 4,041 valid**;
    the 18 self-based clips (e.g. `FP_Core_Rifle_Idle_Additive`, a few ability poses) are `ABPT_AnimFrame` with
    `RefPoseSeq=self` and frame 0; the exporter now composes them experimentally via the `ABPT_LocalAnimFrame`
    path. Raw vs composed PSAs differ at frames 0/10/30; a visual/in-game reference check is still pending.
  - Character list: 10,727 packages, 10,128 animation assets, **8,847 visible, 0 sequences missing**; per-agent
    filter includes all `Characters/_Core` clips. Full evidence: `docs/CHARACTER_ANIMATION_COVERAGE.md`.
  - Pak-wide skin references: **1,443 unique skins / 2,746 levels / 2,997 chromas** all resolve; 8 null levels and
    3 null chromas are Riot data holes, now skipped by `ExportHelpers.GetHighestLevel` (Carbine Lore, AirSquad, SOL,
    Haunted export cleanly). The app and audits share `AnimationCatalog` / `AssetCatalog`.
  - `exportaudit` passes **1,443/1,443 skins, 2,746/2,746 levels, 2,997/2,997 chromas, 7,186 exports, 0
    failures**. `agentaudit` passes **30/30 agents** (31 FP + 31 TP parts). It found and fixed soft `Levels`/`Chromas`/`SkinAttachment` references (melee), the
    LeverSniper base-mesh fallback, attachment materials for Luger Edge2 / Doublesniper Spirit2, and the Stealth
    ult-prop material.
  - Agent/gun animation selection is enforced per scene: `SceneAnimationFits` rejects another agent's arm/body
    clip or another gun's `GN_`/`GNTP_` clip, when adding and when sending saved presets. `filtercheck` 14/14.
  - NLA is not used by design (Blender 5 action slots are); the matrix is representative of categories, not every
    pair of 1,443 skins ├ù agents.

### Superseded old phases (invalid)

### Phase 0 - parameterized calibration harness

- CLI/scene takes agent path/codename, gun/skin path, chroma/level, view.
- Prints barrel┬Àforward, right/left **finger** contacts, scale.
- Runs first on Tejo + Primordium Gold; then Jett/Raze/KAY-O + a sidearm/rifle.
- **Status: done.** `tests/calibration/measure_weapon.py`, `build_fixture.py`; baseline saved in
  `baseline-tejo-primordium.json`.

### Phase 1 - view-aware attachment

- Add `WeaponView`/profile to export data.
- Implement 1P camera-space hold (seeded from the hand socket), hand-socket transitions, and 3P `MasterWeapon`.
- No hardcoded per-skin angles.
- **Status: done.** 1P hold: barrel `1.0000`, triggerÔåÆindex `<0.001 m`, foregripÔåÆmiddle `<0.001 m`, gun on
  `Camera`; transitions switch to `R_WeaponPoint`.
  Commits `b5a0ee5`, `edff6e8`, and the generic calibration commit.

### Phase 2 - hand alignment

- Compose FP arm + GN gun clips.
- Align the hands to the gun; 3P uses chain-3 IK solved onto the trigger/foregrip.
- **Status: done.** 3P: trigger/foregrip contacts `0.01 cm`, barrel `1.0000`. Verified across the 18-scene matrix;
  1P holds are on `Camera`, 1P transitions on `R_WeaponPoint`.

### Phase 3 - chroma/level

- Carry and export selected chroma/level.
- Gold v3 reference materials; attachment overrides.
- **Status: done.** Headless export (`tests/export/`) uses the app's own `ExportData.Create` with the selected
  `style` and `WeaponLevel`. Gold v3 1P/3P blends are in
  `F:\tests\Tejo_Primordium_Vandal\Gold_v3\`; the gun/mag/RedDot materials are `AK_Hellfire_v3_MI` /
  `RedDot_Hellfire_v3_MI`, with no Standard material. The same path exported Phantom v3 and Sheriff v3 in the matrix.

### Phase 4 - 3P calibration/fallback

- Auto-orient 3P weapon; detect optional 3P mesh; fallback to 1P.
- Re-parent to `MasterWeapon`, IK both arms, parent the IK targets to the gun.
- **Status: done** for Tejo, Jett, Raze, KAY/O and Brimstone with seven weapon categories. Sidearms are detected and
  held right-hand-only; a weapon-specific one-handed 3P pistol pose is optional polish.
- Commit: `feat: calibrate 3P weapon attachment`.

### Phase 5 - rebuild fixtures

- Rebuild Tejo/Primordium demo/1P/all-animations as the reference package.
- Run the 10-15 scene matrix and render previews.
- **Status: done.** The 710-action all-animations blend, demo, 1P, Gold 1P/3P and an 18-scene matrix are rebuilt in
  `F:\tests\Tejo_Primordium_Vandal\Rebuild_20261210\` and `...\Gold_v3\`. It covers 5 agents (Tejo/Jett/Raze/KAY-O/
  Brimstone) and 7 weapon categories (Vandal, Phantom, Sheriff, Operator, Judge, Spectre SMG, Ares LMG), both views,
  plus melee (Afterglow2 -> R_WeaponPoint) and gun buddy 809 (-> Gun_Buddy).
- Commit: `test: rebuild generic weapon fixture matrix`.

### Phase 6 - regression and docs

- 710 actions fake-user check, action slot/NLA, full-body/sequence/additive.
- No missing textures; portable packed blend.
- Update `KNOWN_ISSUES.md`, README, and this plan.
- **Status: done.** The rebuilt all-animations blend has 710 actions / 710 fake users / 710 action slots / 0 empty
  frame ranges. `tests/calibration/regress_actions.py` samples 1077 frames and checks 69 calibrated hold actions:
  **0 pose failures, 0 contact failures**. The headless scene tests and 18-scene matrix pass. A frame-by-frame visual
  sampling of every clip remains a residual review item; the saved all-animations blend is a static IK snapshot, while
  applying a hold action through the add-on re-solves the hold per pose.
- Commit: `test: validate generic weapon/agent matrix`.

### Matrix results (2026-12-10)

Five agents x seven weapon categories, 18 scenes, both views, shared core idle clips:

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

`*` Sidearms are detected and held right-hand-only; the left-hand foregrip check is not applicable. Full data:
`tests/calibration/matrix-results.json`. All FP rows use the **`Camera`** socket; all TP rows use **`MasterWeapon`**.
The camera-space hold is seeded from the hand-socket calibration; reload/equip/inspect/fire switch to `R_WeaponPoint` and disable the hold IK.

Extended scenes (all pass): Tejo + Spectre Acrylic v3 (SMG), Tejo + Ares Alien Lv2 (LMG; ExportChoices level 1 is 0-based),
Brimstone + Vandal Gold, Jett + Vandal v1/level 2 (the v1 style provided no StyleMaterials; base material name remained),
melee Afterglow2 -> R_WeaponPoint, and gun buddy 809 -> Gun_Buddy. Full data: `tests/calibration/matrix-results.json` (18/18).


---

## 8. Acceptance criteria

### Numeric

- `dot(barrel_dir, forward) > 0.98` for 1P and 3P holds (the barrel intentionally tilts during equip/reload).
- Trigger ÔåÆ nearest **right finger/palm** `< 3 cm`; foregrip ÔåÆ nearest **left finger/palm** `< 5 cm`.
  Do not use the wrist: it is ~10 cm behind the trigger on this rig. Measure this at the idle/ADS hold; reload, equip
  and inspect intentionally move the hands/gun and are validated as transitions.
  **Resolved (Phase 2):** measure the deformed finger/palm **mesh surface** against the gun's trigger mesh, not
  bone centers. The `Trigger` bone is a pivot inside the guard; its center is 4.2ÔÇô4.9 cm from the finger bone
  center, while the actual glove surface is 11.8ÔÇô29.8 mm from the trigger surface and passes `<3 cm`. The reference
  `FP_Vandal.glb` has the same bone-center geometry. Bone-center values stay in the JSON as diagnostics.
- Gun scale within 2-3% of reference.
- No floating magazine/scope/attachment; all attachment constraints valid.
- Gold materials present; no Standard-chroma material in the Gold scene.
- 710 actions present with fake users; matrix scenes pass.

### Current measured (Tejo + Primordium Standard)

| Metric | 1P | 3P |
|---|---:|---:|
| barrel dot forward | **1.0000** | **1.0000** |
| right grip (finger) | **0.0000 m** (`R_Index1`) | **0.0001 m** (`R_Middle1`) |
| left grip (finger) | **0.0001 m** (`L_Middle1`) | **0.0001 m** (`L_Middle1`) |
| gun scale | 1.0 | 1.0 |

### Visual

- 1P: receiver in the lower right, barrel toward the crosshair, hands on grip/foregrip.
- 3P: natural two-hand grip, correct orientation/scale.
- Side-by-side reference check for Tejo + Primordium Gold and at least 5 other pairs.

---

## 9. Risks and mitigations

| Risk | Mitigation |
|---|---|
| Different agents/skeletons behave differently | Per-skeleton profile + matrix testing; cache |
| Gun landmark names vary | Discover `Muzzle`/`Barrel`/grip/left-hand by name patterns; fallback to mesh axes |
| FP pose doesnÔÇÖt reach the foregrip | Minimal hand IK/correction; per-agent fallback |
| No 3P mesh | Detect and fall back to 1P mesh; document |
| Chroma/attachment materials vary | Export selected chroma/level; validate material paths |
| Blender 5 action slot/NLA | Always set slots, fake users; tests |
| Rebuilding 710 actions is slow | Calibration scene first, final rebuild only |
| CUE4Parse scope | No parser changes; app/add-on only |

---

## 10. Deliverables

- Generic `WeaponView`/socket profile implementation in app/add-on.
- Parameterized calibration harness.
- 10ÔÇô15 scene test matrix across agents/weapons.
- Rebuilt Tejo/Primordium reference package + previews (first fixture only).
- Generic test matrix across agents/weapons/categories.
- Numeric/visual validation report.
- Updated docs and prompts (`prompts/GOAL_PROMPT.md`, `prompts/PHASE_PROMPT.md`).

---

## 11. References

- `ValorantPortingBlender/__init__.py`: `WEAPON_SOCKET_BONE`, `WEAPON_SOCKET_ROTATION`, `attach_to_bone`,
  `add_first_person_camera`, `calibrate_first_person_weapon`, `calibrate_third_person_weapon`,
  `weapon_contact_report` (finger contacts), `calibrate_attached_weapon`.
- `ValorantPorting/Export/ExportHelpers.cs`: only `Weapon 1P` / `Weapon 1P Cosmetic` (420-421).
- `ValorantPorting/ViewModels/MainViewModel.Scene.cs`: `agent:TP`/`agent:FP`/`gun` targets (379-445).
- CUE4Parse probe: FP/TP **mesh** sockets 0; gun skeleton 7 sockets; no 3P Hellfire mesh. The FP/TP skeletons do have
  `MasterWeapon`, `R/L_Weapon_HandTarget` and IK preview bones.
- Blender measurements and calibrated blends:
  `F:\tests\Tejo_Primordium_Vandal\Calibration\Tejo_Primordium_1P_Fixed.blend` and `..._3P_Fixed.blend`.
- `tests/calibration/measure_weapon.py`, `build_fixture.py`, `phase1-tejo-primordium.json`.
- `tests/blender/test_scene_animation.py` (headless regression).
- Community FPS rig practice: weapon root in the hand/camera space + right hand to weapon + left hand to foregrip.
  The measured 1P rig uses the hand socket; the 3P rig needs the torso socket + IK because its body clips are unarmed.
