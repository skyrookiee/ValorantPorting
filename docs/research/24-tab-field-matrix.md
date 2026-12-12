# Tab-by-tab field matrix: what “everything needed” means

This document is the UI contract for the next implementation phases. It lists, for each tab, the source fields that
exist, what the current panel shows, what is missing, and what “complete” should mean. It is not a claim that every
field is already implemented.

The matrix is grounded in:

- `MainView.xaml` — the current bindings (`CurrentAsset.DisplayName`, `CurrentAsset.PackagePath`,
  `RelationshipSummary`, `SourceMetadata`, etc.).
- `MainViewModel*.cs` — the loaders and filters.
- `AssetHandlerViewModel.cs` — UIData/icon/metadata resolution.
- The pak dumps and class scans in files 21–23.

## Common details panel (agents, skins, buddies, flexes)

The shared panel currently shows:

| Field | Binding | Source |
|---|---|---|
| Display name | `CurrentAsset.DisplayName` | UIData `DisplayName` / API name |
| Source package path | `CurrentAsset.PackagePath` | Registry/object path |
| Explicit relationship summary | `RelationshipSummary` | `AnimationRelationships` |
| Source metadata | `SourceMetadata` | Role/codename/shipping name, theme/tier, buddy level count, flex totem name |
| Preview image | `StyleImage` / icon | UIData `DisplayIcon` or API icon |
| Model options | `ModelOptions` | Agent/skin model parts |
| Level / chroma selectors | `LevelOptions`, `Styles` | Skin `Levels` / `Chromas` |
| First-person camera | `FirstPersonCamera` | Add-on setting |
| Export / add to scene | commands | `BlenderService` |

Pak-native icon readiness (third pass): **10,636 of 10,636 non-empty icon/portrait references resolve to a package
file**; 1,191 fields are simply absent in UIData (7 ability passives, 47 skins, 1,115 chroma fields, 22 map fields).
Agent 150/150, buddy 929/929, flex 24/24 and chroma `FullRender` 2,997/2,997 all resolve. The UI can show pak-native
icons for most tabs; the external API is only needed for the absent fields.

What the shared panel still lacks for every asset type:

- asset class and primary type;
- UUID;
- dependency summary (resolved/missing project/missing engine) before export;
- fidelity classification and known approximations;
- source version/game update;
- “last imported / imported successfully” status;
- links to related assets (abilities, attachments, animations, VFX, audio, materials/textures);
- a copyable full object path and package path (currently a single path).

## Agents

### Source fields

| Group | Fields |
|---|---|
| Identity | `DeveloperName`, `ShippingName`, `CharacterID`, `Uuid`, `bIsPlayableCharacter`, `bExcludeFromContentCatalog`, `bAvailableForTest`, `bBaseContent` |
| Presentation | `UIData.DisplayName`, `Description`, `DisplayIcon`, `KillfeedPortrait`, `MinimapPortrait`, `CharacterTags`, background gradients, accent colors, `FullPortrait`, `CharacterBackground`, `CharacterSelectFXC` |
| Gameplay metadata | `Role`, `IntendedCharacterPerformance`, `NumPointsNeededForUltimate`, `DesignPlaytestNumPointsNeededForUltimate`, `OptimalRange` |
| Abilities | `UIData.Abilities` (Q/E/C/X/passive → UIData), `StartingEquippableClasses` (unarmed, melee, Q/E/C/X/passive BPs) |
| Animation relationships | `AnimationsFace3P`, `AnimsLowerBody3P`, animation classes from mesh components |
| Models | TP/FP/CS skeletal meshes, skeletons, sockets |

### Current tab

- 30 agents, model selector (TP/FP/CS), FP camera, export, add to scene.
- Source path, role/codename/shipping name.
- Explicit face/lower-body slot summary.

### Missing

- Description and character tags.
- Portrait, killfeed/minimap portrait, background, character-select FXC.
- Performance data and ultimate points.
- Ability roster (the five slots with names/icons/descriptions and links to ability rows).
- UUID and playable flags.
- Per-ability animation links.
- “This agent has no FP/TP/CS model” diagnostics.

### Acceptance

- 30/30 agents; no template duplicates.
- Every agent shows its 4–5 ability slots (130 entries total) and links to the same ability assets as the Abilities tab.
- Every explicit face/lower-body slot is listed and clickable.
- Missing model parts are reported, not silently omitted.

## Weapon skins (including melee)

### Source fields

| Group | Fields |
|---|---|
| Identity | `Uuid`, `DisplayName`, `DisplayNameAllCaps`, `DisplayIcon`, `Theme`, `ContentTier`, `Wallpaper` |
| Variants | `Levels[]`, `DefaultChroma`, `Chromas[]` |
| Attachments | `AttachmentOverrides` (skin and chroma), weapon `ForcedAttachments`, `MaxAttachmentCost`, `DefaultSkin` |
| Level models | `Weapon 1P/3P`, `Magazine 1P/3P`, `BulletMeshOverride`, `Shell Casing 1P/3P`, `BuddyMount`, `BuddyMountMaterial` |
| Effects | `EffectContainerOverrides` (fire/equip/fast equip/inspect/reload) |
| Media | `StreamedVideo`, `ModelViewerFXC` |
| Animation slots | `CharacterAnims1P`, `CharacterAnimsUpperBody3P`, `CharacterAnimsAltModeUpperBody3P`, `CharacterAnimsLowerBody3P`, alt-mode variants |
| One-shot pairs | Arm montage ↔ gun montage, sections/slots |

### Current tab

- 1,443 skins in a family sidebar; melee “Knife” row.
- Level selector, chroma/style selector.
- Display name, source path, theme/tier, explicit slot summary.
- Export, add to scene.

### Missing

- Melee as a measured family with its 180 skins / 296 levels / 442 chromas and **5,220 explicit slots** (29/skin).
- Attachment list and overrides.
- Per-level model/bullet/shell/buddy-mount/effect overrides.
- Wallpaper, streamed video, UUID.
- One-shot pair confidence (explicit/shared/name-only).
- Melee animation scope (FP_/TP_ clips hidden by the EQ_/GN_ filter).
- Skin-specific montage list, including animations outside `/anim`.

### Acceptance

- Every skin shows levels/chromas and every non-null explicit slot.
- Every skin/chroma attachment override is visible and traceable.
- Melee is a first-class category, not a family-sidebar afterthought.
- A skin with a missing attachment/slot reports it explicitly.
- Export records the selected level/chroma/attachment in the manifest.

## Gun buddies

### Source fields

| Group | Fields |
|---|---|
| Identity | `Uuid`, `UIData.DisplayName`, `DisplayIcon` |
| Levels | `Levels[]`, `CharmLevel`, `CharmAttachment` |
| Model | `Charm` mesh, `Charm Animation`, `Idle FXC`, `Fire FXC` |
| Attachments | Buddy attachment mesh/skeleton, gun socket |

### Current tab

- 929 tiles, model export, source path, level count.
- Export/add to scene.

### Missing

- Level variants and chromas.
- Idle animation and FXC.
- Attachment socket/bone.
- Source dependency closure.

### Acceptance

- Every normalized buddy appears once; levels/animations are discoverable.
- Sending a buddy to a gun attaches to the correct socket and can play its idle.

## Flexes

### Source fields

| Group | Fields |
|---|---|
| Identity | `Uuid`, `UIData.DisplayName`, `DisplayIcon` |
| Model | `Totem` equippable, 1P/3P meshes, skeleton |
| Animation | `CharacterAnims1P`, `CharacterAnimsUpperBody3P` (equip/idle/action/crouch/rope) |
| Effects | `ModelViewerFXC`, `FXC Inspect` |
| Viewer | `CameraPosition`, `UseModelViewerOverrides` |

### Current tab

- 24 tiles, model export, source path, totem name.
- Export/add to scene.

### Missing

- Animation set (302 flex animations), explicit maps.
- Model-viewer and inspect FXC.
- Hold socket and camera position.
- Level/variant metadata where present.

### Acceptance

- A flex and its animation set export together.
- The animation list includes flex clips even outside `/anim`.

## Abilities

### Source fields

| Group | Fields |
|---|---|
| Identity | `AbilityPrimaryAsset` → `Equippable`, `UIData`, `Uuid` |
| Presentation | `UIData.DisplayName`, `Description`, `DisplayIcon` |
| Gameplay | `EquippableSlot`, `AlwaysMovementRatio`, `OverrideHolstering`, `NoiseEvent`, `AbilityHUDWidgetClass`, tuning DataTables |
| Models | `Mesh1P`, `Mesh3P`, `Meshes[]`, skeleton, sockets |
| Animation | `CharacterAnimsUpperBody3P` / other `CharacterAnims*` maps, 8,767 ability-folder animations |
| Effects/audio | FXC, particle systems, 33 ability audio events |

### Current tab

- 100 model files from `Ability_*` folders.
- Icon/title/details/source path.
- Export/add to scene.

### Missing

- **178 `AbilityPrimaryAsset` path objects / 169 classes / 130 roots**; 69/130 roots with no model; 2,098 slots.
- Description and pak `DisplayIcon`.
- Ability roster links from agents.
- Explicit `CharacterAnims*` maps.
- Ability-scoped animation list (AB/ABTP/ABCS only today).
- DataTables/tuning/VFX/audio metadata.
- Effect-only badge.

### Acceptance

- No ability model is omitted because of a folder/name assumption.
- Effect-only abilities are visible as metadata-only, not hidden.
- Ability animations are linked and scoped correctly.
- Ability rows use pak UIData names/icons when available.

## Animations

### Source fields

| Group | Fields |
|---|---|
| Identity | `Name`, `ObjectPath`, class, skeleton |
| Timing | `SequenceLength`, `NumFrames`, rate, additive type, root motion |
| Montage | sections, slots, segments, notifies, sync markers |
| Relationships | explicit agent/weapon/ability/totem maps; shared core; skeleton compatibility |
| Media | notifies/curves/sounds/effects |
| Metadata | source package, dependencies, fidelity |

### Current tab

- 22,927 union catalog, search/filter.
- Single apply, upper/lower combine, repeat, sound/voice, scene add.
- Source path, explicit scene-slot filter, selected-clip relationship context.

### Missing

- Ability/totem/finisher explicit context.
- Category filters (locomotion, weapon handling, ability, face, death, finisher, environmental, cinematic).
- Confidence labels.
- Bulk selection and “select all compatible.”
- Length/frame/rate/root-motion/notifies in the details panel.
- One-shot pair evidence.
- “Add to reusable Action library” (not just one scene step).

### Acceptance

- The list shows every class-indexed animation after indexing, with no silent path omissions.
- A selected clip reports its explicit source slots or “not referenced.”
- Bulk export creates independent Actions with fake users and source metadata.

## Maps

### Source fields

| Group | Fields |
|---|---|
| Identity | `MapID`, `MapURL`, `Uuid`, `UIData` |
| Presentation | `DisplayName`, `TacticalDescription`, `Coordinates`, list icon, backgrounds, minimap transform |
| Structure | 927 `.umap`, 28 MapDataAssets, sublevels, `_BuiltData` |
| Gameplay | `MapToModeTags`, spawns, callouts, cameras |
| Content | actors, components, instances, lights, skeletal meshes, materials |

### Current tab

- Map list (27 names), export to Blender/Unreal, source path, details.

### Missing

- Map UIData name/description/coordinates/minimap transform.
- Sublevel tree and counts.
- Unsupported component list.
- Animated props.
- Baked lighting coverage.
- Optional sublevel selection and size estimate.
- Environment audio/VFX references.

### Acceptance

- Ascent inspector shows 43 sublevels and counts matching the manifest (28 map assets / 915 sublevels total).
- Unsupported components and animated props are visible.
- Export selection can include/exclude sublevels without silent data loss.

## Presets

### Current

- Save/load scene bar from Blender, named presets, agent/gun/ability text.

### Missing

- Schema version and source paths.
- Multi-animation set (more than one animation per target).
- Conflict/user-edit detection.
- Incremental update against an existing Blender project.

### Acceptance

- A preset reproduces a multi-action set after a Blender restart.
- User-modified assets are not overwritten silently.

## Sounds

### Source fields

- Wwise event, variants, duration, loop, voice, attenuation, language.
- Animation notifies and timing.

### Current

- 22,154 events, categories, variants, playback, save WAV, send to sequencer, source details.

### Missing

- Animation/ability/weapon relationship view.
- Timing revalidation when rate/length/loops change.
- Native sound cue/attenuation graph metadata.
- Missing/unsupported event diagnostics.

### Acceptance

- A user can trace an animation to its sounds and timing.
- Exported sounds stay aligned under repeat/rate changes.

## Finishers

### Source fields

- 61 folders, victim FXC, models, chromas, 284 animations, 718 particles, 131 audio events.

### Current

- Model-only subset, chroma versions, export, source path.

### Missing

- Effect-only finishers as metadata-only rows.
- Full VFX/audio dependency graph.
- Finisher animations (victim/killer/props).
- Chroma source paths.

### Acceptance

- No finisher source folder is silently absent.
- Effect-only finishers are visible with an “effects only” label.

## Future views (not necessarily top-level tabs)

| View | Source | Why |
|---|---|---|
| Attachments | 15 data assets / 11,929 packages | 3,816 textures, 139+92 animations, per-skin overrides |
| Chroma/levels | 2,746 levels / 2,997 chromas | Variant-specific models, FX, videos |
| Buddy levels | 929 levels | Attachment/animation per level |
| VFX metadata | 18,092 particle systems | Effect-only abilities/finishers, muzzle/impact/ambient |
| Materials/textures | 47,403 MIC / 61,385 textures | Fidelity inspection |
| Map sublevels/environment | 927 `.umap`, 43 Ascent levels | Structure, animated props, baked lighting |
| Source metadata/dependencies | AssetIndex/graph | Preflight and provenance |

Each view must have a defined entry point and must not duplicate ownership of the same asset.

## Cross-tab “completeness” definition

A tab is complete only when:

1. Its source catalog count and loaded count are both visible.
2. Every row has a display name, source package/object path, class and UUID where available.
3. Relationships are explicit or labeled as inferred.
4. Missing dependencies and unsupported properties are visible before export.
5. Fidelity classification is shown.
6. Export/send actions report delivery and import status separately.
7. No source category is hidden without an explicit “not representable” label and a metadata-only row.

## Priority order

| Priority | Fields |
|---|---|
| P0 | Ability roster/rows; ability animation scope; melee family and animation scope; attachment overrides visibility; send/import status |
| P1 | Per-level model/bullet/shell/mount/effect overrides; pak UIData names/icons; buddy/flex animation sets; map UIData/sublevels |
| P2 | Baked lighting, videos, cards/sprays/titles/themes, material/texture inspector, dependency preflight |
