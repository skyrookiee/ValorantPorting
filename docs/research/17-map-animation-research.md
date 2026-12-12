# Map and environmental animation research

## Current map reconstruction evidence

Prior full Ascent run (recorded before the latest UI/index changes):

| Metric | Value |
|---|---:|
| Actors | 3,965 |
| Static mesh actors/components | 2,203 |
| Native ISM components | 1,612 |
| Instances | 6,136 |
| Skeletal mesh components | 2 |
| Lights | 148 |
| Collision meshes / simple shapes | 1,188 / 563 |
| Complex-as-simple meshes | 663 |
| Missing collision | 0 |
| Materials / overrides | 1,598 / 1,228 |
| Output | 10,805 files / 0.94 GB |

Ascent world probe: 68 persistent actors, 43 sublevels; the largest sublevels contain hundreds of actors and
instances. The native path reconstructs static meshes, ISM instances, skeletal meshes, lights and materials.

## Environmental animations found in the pak

The class scan found animation assets outside `/anim`, including environmental props:

- `/Game/Environment/Ascent/Asset/Props/SwitchRoom/0/SwitchRoom_0_SwitchBox_Anim`
- `TP_SpookyGhosts_Idle` (game-mode orb)
- Various finisher/buddy/totem montages (not maps)

The animation index includes these; the current map exporter treats props as static meshes.

## How to discover map animations

Potential evidence sources, in order:

1. **Skeletal/static mesh component animation.** Actor components with `AnimClass`, `SkeletalMesh`, `AnimationData`
   or an animation blueprint. The DTO already exposes component classes.
2. **LevelSequence / cinematic actors.** Class scan found `LevelSequence` assets; map actors may reference them.
3. **Blueprint actor properties.** Door/switch actors may expose `Animation`, `Timeline`, `Montage`, `Sequence`,
   `AnimSequence`, `StartAnimation` or component animation fields.
4. **Class index.** Animation assets whose folder/name is under the map/agent/ability and whose object is referenced
   by a map actor.
5. **Import graph.** IoStore imports from the actor package to the animation package.

Do not rely on filenames alone. Prefer explicit component/actor references, then import graph, then naming.

## Representation in Blender

Recommended:

- Keep the map actor/component object.
- Import the prop animation as a separate Action (or a small NLA strip) with source path and slot.
- Attach the Action to the prop armature/object; do not flatten it into the level.
- Preserve the source actor name, component path, level, animation path, duration and loop flag.
- For a static mesh prop with a transform animation (e.g. moving platform), represent the object transform action or
  a parent empty animation; do not bake the whole map.

Do not implement interactive gameplay (door triggers, switch logic, networking). The goal is a reusable preview.

## Map inspector requirements

- Source world and level paths.
- Persistent/streaming level tree.
- Actor/component/instance/light counts per level.
- Missing/unsupported components with reasons.
- Animated props and their animation paths.
- Material/lighting coverage and approximations.
- Optional sublevel selection for export.
- Estimated package/asset/file/size counts.

## Experiments

### E-MAP-1 — Ascent SwitchRoom

- Locate the actor/component owning `SwitchRoom_0_SwitchBox_Anim`.
- Export the prop + animation to Blender.
- Verify object/action persistence and source path.
- Acceptance: action exists and is independently selectable; no map-wide flattening.

### E-MAP-2 — Level tree

- Parse Ascent’s 43 sublevels and compare actor counts with the native manifest.
- Acceptance: counts match; level names/paths visible.

### E-MAP-3 — Lighting/material coverage

- Compare source light components and material overrides with the reconstructed scene.
- Acceptance: counts and overrides match; unsupported materials listed.

## Known blockers

- Native level streaming is not implemented.
- Cooked PhysX trimesh is not decoded; complex-as-simple uses the render mesh.
- Landscape/shape/gameplay actors are not reconstructed.
- Baked lightmaps/reflection captures/fog/post-processing are not preserved.
- Niagara/particle systems are metadata-only.

## Roadmap

1. Add map inspector (P1).
2. Add animated prop discovery/export (P1).
3. Add sublevel selection and resource estimate (P1/P2).
4. Add native streaming/PhysX/landscape as separate deferred tasks (P2).
