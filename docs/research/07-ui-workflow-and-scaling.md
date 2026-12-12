# UI, workflow, performance and scaling

## Tab-by-tab audit

| Tab | What it shows today | What is still missing | Source evidence |
|---|---|---|---|
| Agents | 30 tiles, model selector, camera option, export, role/codename/shipping, source path, explicit slot summary | description/tags, portraits/background/select FXC, ability roster, performance data, UUID | `Wushu_PrimaryAsset`, `Wushu_UIData`, `Wushu_PC` |
| Weapon Skins | 1,443 skins + Knife, 20 gun families, chroma/level selectors, theme/tier, source path, explicit slot summary | melee family audit, attachment list, per-level bullet/shell/mount/effect overrides, wallpaper/video/UUID, pairing confidence | `AK_Hellfire` skin/level/chroma CDOs |
| Gun Buddies | 929 buddies, model export, level count, source path | level variants, idle animation/FXC, socket | `GunBuddy_Afterglow_Lv1`, `Gunbuddy_Attachment_Afterglow` |
| Flexes | 24 flexes, model export, totem name, source path | 302 flex animations, explicit maps, model-viewer/inspect FXC | `Totem_Airhorn`, `Equippable_Airhorn_Totem` |
| Abilities | 100 model files, name/key/icon/details, export | **178 primary objects / 130 roots**, 69 effect-only roots, 2,098 slots, description/icon from UIData, 8,750 animations, DataTables/VFX/audio | `AbilityPrimaryAsset_Wushu_E`, `UIData_Wushu_E`, ability BP |
| Animations | 22,927 union entries, filters, single export, mixes, explicit scene filter/context | ability/totem/finisher context, category filters, confidence labels, bulk Action library, one-shot pair evidence | 21,886 index entries; 211 agent refs; 561 gun refs + melee |
| Maps | 27 named maps, export, source path | UIData name/coords/minimap, 43 sublevels, actor counts, animated props, baked lighting, unsupported list | 927 `.umap`, 28 `MapDataAsset`, 40 Ascent `_BuiltData` |
| Presets | saved scene configurations | reusable multi-action library, incremental update, conflict detection | scene/preset code |
| Sounds | 22,154 events, categories, playback/save | event-to-animation/ability relationship, timing revalidation, native attenuation metadata | `GameSounds.List` |
| Finishers | model-only subset, chroma versions | effect-only finishers, full VFX/audio/animation dependencies | 61 source folders, 718 particles, 131 audio events |

## Implemented in this pass

- The Agents/Weapons/Buddies/Flexes detail panel now shows the source package path.
- Agents and weapons also show a summary of their explicit source animation slots (face/lower body for agents;
  1P/3P upper/lower for weapons), with the full slot list in the tooltip.
- Agents show role/codename/shipping name; weapon skins show theme and content tier; buddies show level count; flexes
  show their totem/equippable name.
- The Animations tab has an "Explicit slots for scene agent + gun" filter. It uses the game's own
  `CharacterAnims*`/`AnimsFace3P`/`AnimsLowerBody3P` maps for the scene's selected agent and gun, not filename
  matching.
- Selecting an animation shows whether the scene agent/gun explicitly reference it, with the matching slot names
  (or "not referenced by the explicit maps").
- The Animation detail panel now shows the source object path.
- The Ability, Map and Finisher detail panels now show their source object/finisher path.

These are deliberately small: they make provenance visible without changing the tab layout.

## UX observations

- The UI is a **catalog browser**. It does not expose the source graph or explain why an item is missing.
- Tabs do not show `source / loaded / failed` counts, so partial loads look complete.
- The animation list is flat. Explicit slots and compatibility evidence are not visible.
- The scene bar supports one agent, one gun, one ability and one animation per animated asset. It is not a bulk
  collection builder.
- The gun-only preview can look detached until an idle pose is applied.
- Maps have no inspector, so users cannot tell which sublevels or actors were included.
- There is no VFX/effect browser, even as metadata-only, so effect-only assets are invisible.

## Recommended UI additions

### 1. Details/inspector panel

For every selected asset, show:

- source package/object path and class;
- normalized registry path;
- dependencies and missing project/engine packages;
- mesh/LOD/socket/material/texture counts;
- animation slots and referenced clips (explicit/name-only/unknown);
- theme, content tier, wallpaper, role, UUID;
- fidelity classification and known approximations.

### 2. Animation relationship view

Group clips by:

- agent face/lower-body/glide/rope slots;
- weapon 1P/3P upper/lower/alt slots;
- montage sections/segments/notifies;
- compatibility confidence.

Add filters: explicit, shared, name-only, retarget required, unknown.

### 3. Bulk selection and export

- Select actions/categories, not one clip at a time.
- Show missing/incompatible clips before export.
- Build a synchronized set manifest (the `animset` foundation).
- Export one Blender project with Actions, or one scene per perspective.

### 4. Map inspector

- level tree and actor/component counts;
- missing/unsupported components;
- animated props and their animation paths;
- material/lighting coverage;
- optional sublevel selection.

### 5. VFX/audio metadata browser

- list particle systems/emitters/materials/textures and animation/audio links;
- mark reconstruction as metadata-only where appropriate;
- avoid pretending Niagara graphs are rebuilt.

## Performance baseline

| Measurement | Result |
|---|---:|
| Solution build | ~6 s, 0 errors, 590 warnings |
| Inventory | 3.36–3.51 s, 456–592 MB peak |
| Census (1,443 CDOs) | 4.69–4.74 s, 488–492 MB peak |
| Wushu graph cold | 4.93 s, 640.9 MB |
| Wushu graph warm | 3.44–3.51 s, 498–501 MB |
| Full class scan | 34.55 s, 293,283 packages, 368,434 assets, 0 failures |
| Animation index cold | ~35 s |
| Animation index warm + catalog | 4.51 s |
| Full export (prior) | 10,805 files / 0.94 GB |

The class/animation index scans are package-header only. They are acceptable as a one-time background build per
game update, not as a blocking startup step.

## Cache and scaling recommendations

- **One metadata index service** with views for classes, animations, dependencies and map levels. Cache by game
  update, app version, schema and provider file count.
- **Incremental refresh** by package size/hash; do not rescan 293k packages after every patch.
- **Lazy object loading**: keep the index header-only; load mesh/texture/animation payloads only when selected.
- **Shared Blender data**: reuse armature/mesh/material/image data; keep animation objects independent.
- **Bounded export planner**: estimate packages/assets/files/size before export; cap/stream map exports.
- **Background indexing**: show progress and let the UI use the previous index until the new one is ready.
- **Cache statistics**: hits/misses, entry counts, age, game update stamp, corruption recovery.
- **Resource budgets**: memory/disk/queue limits; cancellation and failure isolation.

## Findings

### UI-01 — High — No source-relationship view

Users cannot see why a clip/weapon/agent belongs together, or which explicit slot is missing.

### UI-02 — High — No bulk animation workflow

The app still requires one animation per send, despite having enough metadata for synchronized sets.

### UI-03 — Medium — No tab coverage indicator

Partial loads are invisible.

### UI-04 — Medium — Map/VFX/effect-only assets are not inspectable

The source has them; the UI does not.

### UI-05 — Medium — Cache/index state is not visible

The animation index builds in the background, but the UI does not show whether the current list is path-only or
class-index-complete.
