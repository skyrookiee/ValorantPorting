# Future Unreal Engine readiness

Unreal Engine export is deferred for the current Blender-first phase. This document records what must be preserved
now so a future destination does not require re-extracting source data or re-deriving relationships.

## Existing Unreal-related infrastructure

The fork already contains:

- `ValorantPorting/Export/Unreal/UnrealExport.cs`, `UnrealGltfExport.cs`, `UnrealSceneExport.cs`,
  `UnrealMapExport.cs`.
- `unreal/import_manifest.py`, `import_map_native.py`, `native_materials.py`, `verify_map_native.py`.
- Optional `unreal/ValorantPortingEditor` C++ plugin for persistent ISM, convex collision, montage sections/slots.
- Manifest fields for map actors/components/lights/instances, parts/materials/textures, animation clips/steps/
  sources, sounds/effects, collision and dependency provenance.
- Prior validation: full Ascent native map (3,965 actors, 6,136 instances, 148 lights, collision/material reload).

This infrastructure is not part of the current implementation scope, but it is evidence that the manifest can carry
destination-neutral source data.

## Preserve now

| Data | Why | Current state |
|---|---|---|
| Canonical source package/object path | Stable provenance and re-export | Manifest/UI/Actions |
| Asset class and primary type | Correct destination mapping | Manifest/catalogs |
| Dependency closure | Completeness check | Manifest `Dependencies` |
| Explicit animation slots | Correct pairing/synchronization | `AnimationRelationships`, UI |
| Montage sections/slots/segments/notifies | Native montage or NLA reconstruction | Manifest metadata |
| Additive/root-motion/rate/loop flags | Correct playback | Manifest metadata |
| Skeleton identity/reference pose | Retargeting/compatibility | Mesh/skeleton export |
| Mesh sections/material slots/UVs/colors/weights | Geometry fidelity | PSK/glTF |
| Material parent chain/parameters/switches | PBR reconstruction | Manifest/material export |
| Texture paths/mips/sRGB/format | Texture fidelity | Manifest/export |
| Map levels/actors/components/instances/transforms | Native levels | Map manifest |
| Collision source data | Native collision | Manifest/hulls |
| Audio/effect references | Future native cues/Niagara | Manifest metadata |
| Fidelity classification/approximations | Avoid false parity claims | Fidelity reports |

## Blender-specific boundaries

Keep these clearly Blender-specific and out of the source contract:

- Armature/action/collection naming used by the add-on.
- Blender material node groups and shader templates.
- Preview cameras/constraints and attachment implementation.
- Blender action fake-user/NLA policy.
- PSK/PSA intermediate files.

The manifest should describe source data and destination-independent reconstruction choices; Blender-only data can
live in separate scene JSON or custom properties.

## Deferred decisions

Safe to defer:

- Niagara/Cascade graph reconstruction.
- Native level streaming/World Partition.
- Cooked PhysX trimesh decoding.
- Control rig generation.
- Unreal material graph parity.
- Unreal project/plugin packaging.
- Cross-destination Action/animation-set parity.

Do not build a generic multi-destination framework now. Preserve the data and relationships; add destination
adapters when the Unreal milestone is approved.

## Risks

- If animation pairing remains name-based, the Unreal path will inherit the same wrong pairings.
- If map levels/animated props are flattened into a Blender scene without manifest metadata, future native
  reconstruction loses structure.
- If materials are reduced to portable PBR without preserving switches/parameters, future graph reconstruction is
  impossible.
- If source paths/versions are omitted from Actions/manifests, incremental updates and provenance break.
- If the C++ plugin is required for collision/ISM/montage, document that a Python-only build is an approximation.

## Integration points

1. `ExportManifest` remains the shared contract; destination adapters add files/fields.
2. `AnimationRelationships` provides source slot evidence for both Blender and Unreal.
3. Metadata index provides dependency/coverage checks before export.
4. Fidelity reports classify what each destination can reconstruct.
5. Optional plugin handles UE API gaps; keep the Python fallback explicit.

## Acceptance for future readiness

- A future Unreal adapter can read source paths, classes, dependencies, animation slots, map levels/actors and
  material parameters without loading the UI or re-scanning the pak.
- Blender-specific data is clearly separated.
- Fidelity reports distinguish source, converted, reconstructed and approximated data.
- No current Blender feature depends on a decision that makes source data unrecoverable.
