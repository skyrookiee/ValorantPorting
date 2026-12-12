# Tab requirements: what “everything needed” means

This document translates the source inventory into concrete per-tab requirements. It is a specification for the
next implementation phases, not a claim that every item already exists.

Status meanings:

- **Strong** — the tab already covers the primary use case.
- **Partial** — primary use case works, but source data/relationships are missing.
- **Missing** — the tab does not exist or does not expose the category.

## Cross-tab requirements

Every asset detail panel should eventually show:

- Display name, source package/object path, asset class.
- Primary asset type and normalized registry path.
- Dependencies: resolved, missing project, missing engine.
- Source metadata: variant/level/chroma, role/theme/tier, UUID where useful.
- Fidelity classification and known approximations.
- Export actions with perspective/model/level options.
- “Add to scene” / “Add to animation set” where applicable.
- A source count and loaded count so partial loads are visible.

## Agents

Source: 30 playable `CharacterDataAsset` entries (64 raw, 32 unique, templates excluded).

Current: model options (TP/FP/CS), first-person camera, export, scene add, explicit slot summary, role/codename,
source path.

Required additions:

- Ability list for the agent (name, key, model/effect, animation).
- Face animation group (`AnimsFace3P`): idle, fire, hit, death, ADS, ADS fire, melee.
- Lower-body/glide/rope group (`AnimsLowerBody3P` where present).
- Animation-class list (TP body, FP arms, CS, cosmetic).
- Portrait/background/character-select FXC and performance data metadata.
- Scene builder integration: select agent + default idle/face set.
- Missing-data diagnostics: no FP/TP/CS part, missing skeleton, missing slot.

Acceptance:

- Agent tab loads exactly the 30 playable agents, with source counts and no template duplicates.
- Each agent shows its explicit slot count and links to the corresponding clips.
- No agent with a source model is silently omitted.

## Weapon skins

Source: 1,443 normalized skins, **2,746 levels, 2,997 chromas** (resolved CDO objects), 20 gun families + **180 melee
skins**, and 15 normalized attachment data assets (11,929 attachment packages).

Current: skin families sidebar, level selector, chroma/style selector, export, scene add, explicit slot summary,
theme/tier, source path.

Required additions:

- Attachment list and forced/default attachments per skin.
- Explicit per-slot animation list: 1P, alt 1P, UB 3P, alt UB 3P, LB 3P, alt LB 3P.
- Missing-slot diagnostics (e.g. a weapon without a 3P reload clip).
- Skin-specific montage list, including non-`/anim` paths (index).
- Theme, content tier, wallpaper and UUID metadata.
- Chroma/level browser entries independent of the parent skin (optional dedicated view).
- Material/texture summary for the selected skin/level/chroma.

Acceptance:

- Every skin shows its levels/chromas and every non-null explicit slot.
- A skin with a missing attachment/slot reports it explicitly, not silently.
- Export actions use the selected level/chroma and record them in the manifest.

## Gun buddies

Source: 929 normalized charms; 1,858 raw levels; **40 buddy animations and 5 animation blueprints** in the class
index.

Current: tile list, model export, source path, level count.

Required additions:

- Level variants and chromas where present.
- Buddy animation clips (`GN_Buddies_*_Anim`) with sockets/attachment point.
- Model viewer effect (`ModelViewerFXC`) metadata.
- Source metadata and dependency closure.
- Ability to add a buddy to a gun/agent scene.

Acceptance:

- Every normalized buddy appears once; its levels and any animation are discoverable.
- Sending a buddy to a gun attaches to the correct socket.

## Flexes

Source: 24 normalized `TotemDataAsset` entries; animations under `Equippables/Totems/.../Anims`.

Current: tile list, model export, source path, totem name.

Required additions:

- Flex animation list (equip, action intro/loop/end, inspect, idle, TP halves).
- Hold socket and model-viewer effect metadata.
- Add-to-scene support with the correct hold.
- Source dependency/fidelity report.

Acceptance:

- A flex and its animation set can be exported together.
- The animation list includes flex clips even when outside `/anim`.

## Abilities

Source: 356 raw `AbilityDataAsset` entries / **178 `AbilityPrimaryAsset` path objects / 169 classes / 130 roots**; 100
model files matching the UI rule; **69/130 roots have no model**; 2,098 explicit slots; 8,750 path-catalog
animations, 174 tuning DataTables and 678 particle systems exist.

Current: filtered model list, icon/title/details, export, scene add, source path.

Required additions:

- Ability data list (name, key, owner agent, ability type) from source data, not only model folders.
- Effect-only ability entries with source paths and VFX references.
- Model parts, skeletons, sockets, attachments and placement.
- Ability animation list (`AB_`, `ABTP_`, `ABCS_`, ability folder).
- Ability configuration metadata: cooldown/cost/tags where recoverable.
- Missing/unsupported diagnostics.

Acceptance:

- No ability model is omitted because of a folder/name assumption.
- Effect-only abilities are visible as metadata-only, not hidden.
- Ability animations are linked to the ability and model.

## Animations

Source: 22,927 union catalog; 21,886 class-indexed; 104 outside `/anim`; 10,727 character animation files; 4,041
additive sequences.

Current: search/filter list, single apply, upper/lower mix, repeat, sound/voice options, scene add, source path,
explicit scene-slot filter, selected-clip explicit context.

Required additions:

- Grouping by explicit agent/weapon slot (face, lower body, 1P, UB/LB, alt).
- Compatibility confidence (explicit/shared/name-only/retarget/unknown).
- Category filters: locomotion, weapon handling, ability, face, death, finisher, environmental, cinematic.
- Bulk selection and “select all compatible” for the scene.
- Hidden/redundant montage inspection; preserve source identity.
- Source metadata: length, frames, rate, additive type, root motion, notifies, sections, slots, segments, curves.
- Animation source dependency/closure and missing skeleton diagnostics.
- One-click reusable Action library export.

Acceptance:

- The list shows every class-indexed animation after indexing, with no silent path-based omissions.
- A selected clip reports its explicit source slots or “not referenced”.
- Bulk export creates independent Actions with fake users and source metadata.

## Maps

Source: 927 `.umap`, 28 `MapDataAsset`s, 27 named maps; Ascent: 43 sublevels, 3,965 actors, 6,136 instances,
148 lights.

Current: map list, export to Blender/Unreal, source path, details.

Required additions:

- Map inspector: source world, level tree, persistent/streaming flags.
- Actor/component/instance/light/skeletal counts.
- Missing/unsupported component list.
- Animated prop list and animation paths.
- Material/lighting coverage and known approximations.
- Optional sublevel selection for export.
- Map size/resource estimate before export.
- Environment audio/effect references where recoverable.

Acceptance:

- Ascent inspector shows 43 sublevels and counts matching the manifest.
- Unsupported components and animated props are visible.
- Export selection can include/exclude sublevels without silently losing data.

## Animation Presets

Current: save/load scene bar from Blender, named presets.

Required additions:

- Preset schema version and source paths.
- Multi-animation set support, not only one animation per target.
- Action library metadata and validation.
- Incremental update against an existing Blender project.
- Conflict/user-edit detection.

Acceptance:

- A preset can reproduce a multi-action set after a Blender restart.
- User-modified assets are not overwritten silently.

## Sounds

Source: 22,154 events; Wwise events with variants; vgmstream conversion.

Current: search/categories, variants, playback, save WAV, send to sequencer; source details.

Required additions:

- Animation/ability/weapon relationships (which clip plays this sound).
- Timing alignment when animation rate/length/loops change.
- Native sound cue/attenuation metadata.
- Missing/unsupported event diagnostics.

Acceptance:

- A user can trace an animation to its sounds and timing.
- Exported sounds remain aligned under repeat/rate changes.

## Finishers

Source: 61 source folders; model-only subset shown; effect-only finishers hidden.

Current: model list, chroma versions, export, source path.

Required additions:

- Full source list, including effect-only finishers as metadata-only.
- Finisher animations (victim/killer/props) and effect/audio references.
- Model/effect dependency and fidelity classification.
- Chroma/version source paths.

Acceptance:

- No finisher source folder is silently absent.
- Effect-only finishers are visible with an explicit “effects only” label.

## Future tabs/views

These are not necessarily separate top-level tabs; they can be inspectors or filters:

- Attachments.
- Chroma/levels.
- Buddy levels.
- VFX/particle systems (metadata-only).
- Materials and textures.
- Map sublevels/environment animations.
- Source metadata/dependency graph.

Each must have a defined entry point and must not duplicate asset ownership.

## Tab completeness matrix

| Tab | Source coverage | Relationship coverage | Export | Inspector | Status |
|---|---|---|---|---|---|
| Agents | Strong (30/30) | Partial (face/lower explicit; ability links missing) | Strong | Partial | Partial |
| Weapons | Strong (1,443 + 180 melee / 5,220 slots) | Partial (slots shown; pairing name-based; melee unaudited in UI) | Strong | Partial | Partial |
| Buddies | Strong (929) | Partial (levels/animation sets missing) | Strong | Partial | Partial |
| Flexes | Strong (24) | Partial (302 animations/maps not grouped) | Strong | Partial | Partial |
| Abilities | Partial (178 objects / 130 roots; 100 models; 69 effect-only hidden) | Partial | Strong for models | Partial | Partial |
| Animations | Strong (22,927 union) | Partial (explicit filter/context added) | Single only | Partial | Partial |
| Maps | Strong (927/27) | Partial (no sublevel/animated prop UI) | Strong | Missing | Partial |
| Presets | N/A | Partial | Strong | Partial | Partial |
| Sounds | Strong (22,154) | Partial (animation links) | Strong | Strong | Partial |
| Finishers | Partial (61 source, model subset) | Partial | Strong for models | Partial | Partial |
