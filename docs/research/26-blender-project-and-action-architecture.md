# Blender project and Action architecture

This document turns the Blender findings into a concrete architecture for a reusable project. It distinguishes what
is already proven by headless tests from what is still a design proposal.

Documentation-only. No source code was changed.

## 1. Current implementation (measured)

The application's “scene” is **not** a Blender native Scene. `BlenderService.SendScene` sends one JSON message with
an ordered list of steps; the add-on imports each step into the current Blender file, reusing or creating armatures
by target (`agent:TP`, `agent:FP`, `agent:CS`, `gun`). Search for `bpy.data.scenes.new` in the add-on returns
nothing. The “Presets” tab stores app-level scene recipes, not Blender scenes.

Validated behavior:

| Test | Result |
|---|---|
| FP Action persistence | 3 Actions before/after save/reopen (`VP_ACTION_PERSISTENCE_OK 3`) |
| LOD chain | 3 LODs found (`VP_LODS_OK 3`) |
| Event markers | 2 audio + 2 section markers (`VP_EVENT_MARKERS_OK 4`) |
| Sockets | `SOCKET_CS_WeaponPoint` follows `R_WeaponPoint` |
| FP scene reuse | 5 armatures reused (`VP_SCENE_REUSE_OK 5`) |
| Multi-action scene | fresh 6-step FP+TP scene → **8 Actions on 5 armatures**, all persisted (`VP_ANIMSET_OK 8`) |
| Gun contact before animation | ~1.09–1.13 m from the hand |
| Gun contact after idle/reload | ~0.03–0.20 m |

The add-on:

- sets `use_fake_user = True` on generated Actions (`__init__.py:2137`, `2191`, `2350`);
- assigns `animation_data.action_slot` when Blender exposes Action slots (`__init__.py:1685`, `1995`, `2101`);
- creates separate Actions for upper/lower/merged clips and for additive clips;
- stores source metadata on Actions (custom properties such as `vp_loops`);
- reuses existing armatures when `ReuseExistingArmatures` is set;
- does not create NLA strips or mark Actions as assets.

This is a solid foundation. The missing layer is a project-level organization and switching model.

### Fresh latest-HEAD run (multi-action scene)

A fresh `animset Wushu AK Hellfire 4` + headless Blender 5.2.2 run produced:

```text
VP_ANIMSET_STEPS 6
VP_ANIMSET_ARMATURES 5
  FP_Wushu_S0_Skelmesh_LOD0.ao
  TP_Wushu_S0_Skelmesh_LOD0.ao
  GN_AK_S0_Skelmesh_LOD0.ao
  GN_AK_Magazine_S0_Staticmesh_LOD0.ao
  GN_RedDot_S0_Skelmesh_LOD0.ao
VP_ANIMSET_ACTIONS_BEFORE 8
VP_ANIMSET_ACTIONS_AFTER 8
VP_ANIMSET_OK 8
```

All 8 Actions persisted after save/reopen (8 fake users). The Actions are:

- `EquipFast agent:TP (upper + lower)`
- `Equip agent:TP (upper + lower)`
- `FP_Core_AK_S0_Equip`
- `FP_Core_AK_S0_EquipFast`
- `FP_Core_AK_S0_Reload`
- `GN_Core_AK_S0_Equip`
- `GN_Core_AK_S0_Reload`
- `Reload agent:TP (upper + lower)`

**Fresh warning:** the add-on logged

```text
Reload agent:TP: no gun is attached to TP_Wushu_S0_Skelmesh_LOD0.ao;
its gun animation was not applied.
```

The scene has one `Weapon` step with no `SceneTarget`; the gun is attached to the FP agent. The TP reload Action
therefore contains the agent's UB/LB motion but not the gun/magazine/sight motion. This is a real scene-assembly gap,
not a test selector issue.

**Implication:** a synchronized FP+TP scene needs **two gun armatures** (FP and TP) sharing mesh/material data, or a
scene policy that attaches the gun to the active perspective. One animated gun object cannot serve both perspectives
simultaneously. This is the strongest argument for the shared-data/per-perspective-object model in section 4.

## 2. Blender data model relevant to the design

Blender's animation system separates data (mesh/armature/material) from animation state (Object/AnimationData/
Action). The relevant facts for this project:

- An **Action** stores F-curves and, in Blender 4.4+/5.x, one or more **slots** that identify which ID type the
  curves target. Actions can be shared by multiple IDs.
- **Fake users** keep an Action alive when it has no current user. The add-on already uses them.
- **NLA tracks/strips** let multiple Actions play/blend on one ID and are a natural way to keep a clip library
  attached to an armature.
- **Native Scenes** are independent timelines/collections. Linking the same Object into two Scenes does not give it
  an independent Action; animation state lives on the Object/AnimationData, not on the Scene.
- **Library linking/overrides** share heavy data across files, but overrides are needed for per-project edits.
- The **Asset Browser** can mark Actions/objects/materials as assets with catalogs; it is a library UI, not a
  runtime animation switcher.

Official references:

- Actions: <https://docs.blender.org/manual/en/latest/animation/actions.html>
- Action slots: <https://docs.blender.org/api/current/bpy.types.Action.html>
- NLA: <https://docs.blender.org/manual/en/latest/editors/nla/index.html>
- Scenes: <https://docs.blender.org/manual/en/latest/scene_layout/scene/index.html>
- Linked libraries: <https://docs.blender.org/manual/en/latest/files/linked_libraries/index.html>
- Asset Browser: <https://docs.blender.org/manual/en/latest/asset_browser.html>

## 3. The three architecture options

### Approach A — One native Scene per animation

Each clip gets a native Scene with its own agent/gun objects.

**Pros:** independent playback, simple mental model, easy to compare clips side by side.
**Cons:** object/animation-data duplication, scene explosion for hundreds of clips, shared material/texture state is
still global, and switching assets between scenes is manual. The current add-on does not create native Scenes, so
this would be new work with little reuse.

### Approach B — Shared perspective Scenes + Action library

One FP Scene and one TP Scene, each with a reusable agent/gun/attachment armature set. Every clip is an Action in a
library; the user switches the active Action (or NLA strip) on the relevant armature.

**Pros:** minimal duplication, matches Blender's data model, scales to hundreds of clips, easy to keep a consistent
camera/lighting setup.
**Cons:** switching a synchronized set requires an add-on/manifest helper; independent per-clip preview requires
either NLA or a temporary Action assignment; native Scene isolation is not automatic.

### Approach C — Hybrid (recommended)

- One shared **FP Scene** and one shared **TP Scene** with reusable meshes/armatures/materials.
- One **Action library** containing every clip, with fake users and source metadata.
- A **synchronized set** manifest that maps a logical action (Reload, Fire, Equip) to the agent Action, gun Action,
  attachment Action, camera Action, sounds and effects.
- Optional **preview Scenes** generated only when the user asks for per-clip isolation.
- A small add-on panel to select a set/clip and assign the right Actions to the right IDs.

This keeps the common case cheap (one agent + one gun + many Actions), while still allowing isolated previews.

## 4. Data ownership model

| Data | Share? | Why |
|---|---|---|
| Mesh data (`bpy.data.meshes`) | **Share** | Heavy; identical for the same LOD/model |
| Armature data (`bpy.data.armatures`) | **Share** | Bone hierarchy/reference pose |
| Materials (`bpy.data.materials`) | **Share** | Same source material |
| Images/textures (`bpy.data.images`) | **Share** | Large; packed or external |
| Node groups | **Share** | Material templates |
| Collections | **Share for organization** | Grouping only |
| Objects | **Per perspective/target** | Object transform/animation state |
| AnimationData | **Per object** | Holds the active Action/slot |
| Actions | **Share by reference; duplicate only for edits** | A source clip is reusable |
| NLA tracks/strips | **Per object** | Playback arrangement |
| Constraints/IK | **Per object** | Rig state |
| Camera | **Per perspective** | FP/TP framing |
| Material parameter animation | **Per material/user** unless deliberately shared | Animated inputs change the material globally |

The key rule: **sharing a mesh/armature/material is safe; sharing the same animated Object across Scenes is not an
animation-isolation strategy.** An Object has one AnimationData, hence one active Action/slot per time. To get
independent playback, use separate Objects (sharing data) or separate NLA/Action assignments.

## 5. Action library design

### Naming

```text
<SourceName>                         e.g. FP_Core_AK_S0_Reload
<SetName>__<Target>__<Clip>          e.g. Wushu_AK_Hellfire__agent_fp__Reload
```

The source name must remain in a custom property, not only in the Blender name.

### Required custom properties on every Action

| Property | Example |
|---|---|
| `vp_source_path` | `/Game/.../FP_Core_AK_S0_Reload` |
| `vp_source_class` | `AnimSequence` / `AnimMontage` |
| `vp_agent` | `Wushu` / `Jett` |
| `vp_weapon` | `AK/Hellfire` |
| `vp_slot` | `CharacterAnims1P/IdleBaseAnimSlot1P` or `one-shot` |
| `vp_confidence` | `explicit` / `shared` / `name-only` / `retargeted` |
| `vp_frames` / `vp_rate` / `vp_loop` | Source timing |
| `vp_additive` | `none` / `local` / `mesh` |
| `vp_montage_sections` | Source sections, JSON |
| `vp_game_update` | Build/manifest id |

### Persistence

- `use_fake_user = True` for every source Action.
- Optionally add an NLA strip in a muted track so the Action is visible in the NLA editor and has a user.
- Mark Actions as assets only if the user wants an Asset Browser library; do not force asset metadata for every
  export.
- Do not pack every Action into a single NLA track; that makes editing/switching worse.

### Switching a synchronized set

A “set” is a manifest, not a single Action:

```json
{
  "name": "Wushu_AK_Hellfire_Reload",
  "targets": {
    "agent_fp": "Wushu_AK_Hellfire__agent_fp__Reload",
    "gun": "Wushu_AK_Hellfire__gun__Reload",
    "magazine": "Wushu_AK_Hellfire__magazine__Reload",
    "attachment": "Wushu_AK_Hellfire__attachment__Reload"
  },
  "sounds": [...],
  "effects": [...],
  "frameRange": [1, 60]
}
```

The add-on panel selects a set and assigns each Action to the matching Object's AnimationData (and slot). This is
the only way to keep agent/gun/magazine/camera synchronized without making the user do it by hand.

## 6. Native Scenes: when to use them

Use a native Scene only when:

- the user wants an isolated per-clip preview with its own camera/lighting;
- the user wants to render multiple clips without changing the main workspace;
- the clip needs a different frame range/world.

Do not create a native Scene per clip by default. It multiplies objects and animation data, and it does not solve
material/image sharing. The hybrid model creates preview Scenes on request.

## 7. Incremental export and user-edit safety

The application must never overwrite an existing `.blend` file. The current design imports into the open file, which
is the right starting point. For incremental updates:

1. Compute a stable asset key: canonical package path + class + game update + conversion schema.
2. On import, search existing objects/data by a `vp_asset_key` custom property.
3. If found and unmodified, reuse it.
4. If found and modified, create a `.001` copy or ask the user; never silently replace.
5. If not found, import.
6. Add new Actions to the library; do not delete Actions not present in the new selection.
7. Record a manifest of what was added/reused/skipped.

Conflict detection needs at least:

- object/data-block custom property match;
- mesh vertex/triangle count match;
- material name/source path match;
- Action source path match;
- a user-edit flag or hash of the data-block.

## 8. Asset Browser / library options

| Organization | Best for | Trade-off |
|---|---|---|
| One `.blend` per selected agent+weapon collection | Normal user workflow | Simple, portable, can grow large |
| One `.blend` per agent | Agent-centric library | Weapon combinations duplicated |
| One `.blend` per weapon family | Weapon-centric library | Agent combinations duplicated |
| Shared material/texture library + linked overrides | Storage efficiency | Link/override complexity |
| Shared Action library | Reuse across projects | Action slots/ID types must match |
| Asset Browser catalog | Discovery | Extra metadata, not a runtime switcher |

Recommendation: default to **one self-contained `.blend` per selected collection** (agent + weapon + chosen clips),
with an optional “shared library” mode for users who export many combinations. Pack textures by default; offer
“external textures” for large libraries. Estimate output size before export (mesh + textures + actions).

## 9. Experiments

**Synthetic Scene/data isolation result (Blender 5.2.2, factory startup):**

```text
two Scenes: VP_Scene_A, VP_Scene_B
two Objects share one mesh datablock (shared_mesh = true)
Actions: VP_Action_A, VP_Action_B
reopen: A = VP_Action_A, B = VP_Action_B
change A's action to VP_Action_B: B stays VP_Action_B
```

This proves the core ownership model: **share mesh/armature material data, keep Object/AnimationData per
perspective.** It does not yet prove the same with two full Valorant agent/gun rigs (armature/Object sharing plus
constraints), which remains E-BL-1/E-BL-2.

| ID | Experiment | Acceptance |
|---|---|---|
| E-BL-1 | Two native Scenes share mesh/armature/material data, different Actions | Data-block counts show sharing; changing Scene A's Action does not change Scene B |
| E-BL-2 | Same Object linked into two Scenes with different Actions | Prove it is not independent; document the failure |
| E-BL-3 | NLA strip per clip on one armature | All clips visible/switchable; save/reopen persists |
| E-BL-4 | 50 Actions on one armature | Memory/file size measured; no Action loss |
| E-BL-5 | Incremental import of a new clip into an existing project | Existing Actions/meshes untouched; new Action added |
| E-BL-6 | User-modified mesh + re-import | No silent overwrite; conflict reported |
| E-BL-7 | 10 synchronized sets (agent+gun+magazine) | One-click switching; no manual Action assignment |
| E-BL-8 | Packed vs external textures | File size/portability measured |

The current tests cover Action persistence, LODs, markers, sockets, scene reuse and a 5-Action multi-armature scene.
They do not cover full Valorant-rig Scene isolation (a synthetic shared-mesh/Action isolation test passed), NLA,
50+ Actions, incremental import or conflict handling.

## 10. Acceptance criteria

- A single `.blend` can contain FP and TP perspectives, one agent, one gun skin, attachments and at least 10 clips.
- Every clip is an independent Action with a fake user and source metadata.
- A synchronized set switches agent/gun/attachment/camera Actions together.
- Saving/reopening preserves every Action and set.
- Native preview Scenes, when created, share heavy data but have independent animation state.
- Adding a clip to an existing project does not duplicate meshes/materials/textures.
- A user-modified asset is never silently overwritten.
- The UI reports “sent”, “received by add-on”, “imported”, “saved” and “reopened” as separate states.

## 11. Evidence index

| Evidence | Artifact |
|---|---|
| Action persistence | `tests/blender/test_action_persistence.py` |
| Multi-action scene | `tests/blender/test_animset_scene.py`, fresh `VP_ANIMSET_OK 8` |
| Scene reuse | `tests/blender/test_scene_reuse.py`, `VP_SCENE_REUSE_OK 5` |
| LODs/sockets/markers | `tests/blender/test_lods.py`, `test_sockets.py`, `test_event_markers.py` |
| Add-on Action code | `ValorantPortingBlender/__init__.py:1685-2355` |
| Send path | `ValorantPorting/Services/Export/BlenderService.cs` |
| Blender docs | Links in section 2 |
