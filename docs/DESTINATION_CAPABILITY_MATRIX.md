# Destination capability matrix (2026-12-11)

Status vocabulary: **full** = reconstructed and validated; **partial** = reconstructed with documented loss;
**metadata** = source data preserved but not rebuilt; **none** = not implemented.

| Asset / capability | Blender | Unreal 5.8 | Evidence / limitation |
|---|---|---|---|
| Static mesh geometry | full | partial | Blender PSK; Unreal binary glTF via Interchange |
| Skeletal mesh + skeleton | full | partial | UE import created SkeletalMesh, Skeleton, PhysicsAsset |
| Skin weights / bind pose | full | partial | carried by PSK / glTF skin |
| LODs | full (LOD0/1/2 as separate objects) | full (native chain on the LOD0 mesh + separate LOD meshes) | TP Wushu 3 LODs (14,627 / 9,667 / 4,398 vertices); Blender 3/3 objects; UE imports 3 separate meshes and builds the native chain on the LOD0 mesh, which survives a separate reload (`lod_count=3`) |
| Vertex colors | full | partial | glTF writer carries vertex data when present |
| UV channels | full | partial | glTF writer carries UV sets |
| Material slots / instances | full | full (native PBR instances) | UE imports native `MaterialInstanceConstant` assets and reparents them to project-owned `M_VP_Opaque/Masked/Translucent/Additive` (+`_DS`) masters; 9 textures / 32 scalars / 20 vectors preserved per instance, 0 missing in the Wushu test |
| Native material graph | partial | partial (native PBR master) | project-owned material graph wires BaseColor×factor, MRAE R/G/B→Metallic/Roughness/AO, Normal, Emissive×factor×strength, masked/translucent opacity, two-sided `_DS`; original Valorant functions/static switches/permutations not recovered |
| Material parameter metadata | full (round-trip) | full (round-trip) | manifest records source parent/name/blend/scalars/vectors/switches; all Interchange overrides plus source static switches are copied to the new parent and kept after re-import (`missing=0`) |
| Textures (PNG) | full | full | top mip PNG plus every available source mip as `<name>_MIP<n>.png`; direct and scene/glTF exports both keep the chain, destination importers use the top mip |
| Original texture format/mips/colour space | partial (all decoded mips kept; compressed format metadata-only) | partial (all decoded mips kept; compressed format metadata-only) | manifest records size, mip count, first mip, pixel format, sRGB, compression; PNG mips are decoded, not the original BC/DDS bytes |
| PSA animations | full | partial | Blender split FBX at 60 fps; UE 5.8 imported agent + gun reload onto their glTF skeletons, 2.9333 s each, 0 errors / 0 warnings |
| Additive clips | partial (source base resolution) | experimental (self-base composition) | 18 clips are `ABPT_AnimFrame` + `RefPoseSeq=self` + frame 0; `ExportPsa` composes via `ABPT_LocalAnimFrame`. Raw vs composed Cashew Run PSAs differ at frames 0/10/30 (R_Hand local X 0.0 vs 0.2743); composed FBX imported into UE as 0.600 s / 36 frames, 0 errors. Visual/in-game reference validation is pending |
| Imported action persistence | full | n/a | fake users keep Idle/Reload/Fire after save/reopen (3/3 in `test_action_persistence.py`) |
| Model reuse across scenes | full (Blender scene sends) | partial (Shared library) | Blender 5/5 armatures; Unreal `Shared`: reload then fire -> 4 meshes / 4 skeletons / 4 AnimSequences, 0 errors / 0 warnings |
| Animation notifies/curves/root motion | partial (action pose markers) | partial (native montage + notify events + sections/slot names; per-segment layout metadata only) | Blender adds source notifies/sections as pose markers (`VP Aud_C`, `VP Section: Loop`); Unreal creates a native `AnimMontage` from the composed clip, adds native `AnimNotify` events at source times (2/2, times 0 and 4.5166 s), and records sections/segments in the manifest. The source `Aud_AnimNotify_C` class is absent from the test project, so events use `AnimNotify_PlayMontageNotify` with the source name as payload. The `ValorantPortingEditor` plugin applies the 2 source sections (`Default`, `Loop`) and slot `DefaultSlot`; reload reports 2 sections and the slot name. The native track still references the composed clip, so the two source segments remain metadata-only. Curves/root-motion flags are copied for non-montage sources |
| Agent + weapon synchronized scene | full | partial | scene manifest + glTF + animation-only FBX; coordinated reload tested, montage/notify semantics not rebuilt |
| Weapon attachments/sockets | full (bone-following empties) | full (mesh + skeleton sockets) | source skeleton sockets are in the manifest; Blender creates bone-following empties; UE adds each socket to the mesh and skeleton and it persists after reload (`CS_WeaponPoint` on `R_WeaponPoint`, `num_sockets=2`) |
| Maps | partial (USD scene) | partial (USD Stage visual reference; native actor bake for meshes/lights) | USD: Ascent 32 level USD files + 1,737 referenced mesh/material USD files (~198 MB), UE loaded the stage in 56.5 s. Native Art_Def: 693 source actors → 354 static + 1,194 flattened ISM instances = 1,548 `StaticMeshActor`s after reload, 339 mesh assets, 7 LODs, 401 materials (0 failed), 35 override instances, 362 override assignments (`missing=0`), 344 box-collision meshes, 0 errors. Lighting sublevel: 147 lights (102 point/23 spot/20 rect/2 directional) → 147 native light actors retained after reload with source intensity/radius/color. Full Ascent native export/import (32 sublevels): 3,987 source actors → 2,203 `StaticMeshActor`s + 1,612 native ISM actors (6,136 instances; 1,613 source ISM components, one empty) + 2 `SkeletalMeshActor`s + 148 lights = 3,965 actors after reload; 1,189 meshes, 885 textures, 307 override materials, 1,598 materials converted (0 failed), 1,228 overrides (0 missing), 1,188 collision meshes, 13 LODs, 0.94 GB export / 1.01 GB UE content; 200 omitted source LODs reported. Source simple collision preserved for 514 meshes (51 boxes, 2 capsules, 469 convex / 499 hulls, 11,715 source vertices; 552 GLB hulls) and applied through the optional `ValorantPortingEditor` C++ module (`appliedMeshes=514`, `appliedElements=552`, 0 failures); 663 meshes without `AggGeom` have cooked `PhysXPC` data and use the render mesh as complex-as-simple collision, and the other 11 keep one box. Reload: 3,965 actors, 1,612 ISM components / 6,136 instances, 1,188 collision meshes / 563 simple shapes / 663 complex-as-simple meshes / 0 missing. Without the plugin the importer falls back to 8,489 flattened actors and box collision. Native limits: native ISM requires the editor plugin (Python-created ISM components do not persist), cooked PhysX trimesh not decoded (render-mesh complex proxy), landscapes/shapes/gameplay actors/level streaming metadata-only |
| VFX/particles | partial | metadata | Blender effect proxies/sounds; Unreal records every source spawn, socket, delay and emitter module table in the manifest and logs `VP_EFFECT_METADATA`, but has no Niagara/Cascade adapter yet (Grenadier FP: 16 spawns, full module data) |
| Audio | full (WAV/Blender VSE) | partial (native SoundWave + attenuation) | scene WAV cues import as SoundWave assets; source Wwise duration/infinite/attenuation radius are recorded and native `SoundAttenuation` assets are created/assigned. Sound cues and trigger playback not reconstructed |
| Gameplay data | metadata only | metadata only | serialized properties not yet exported |
| Fidelity manifest | full | full | `ExportManifest` for both; scenes share `SceneManifest` (parts, materials, `AnimationSteps`, `AnimationSources`). Blender writes `scene.json` + PSA list; Unreal writes glTF/FBX + clip list. Every export also writes `<name>.fidelity.md` with coverage, missing/unsupported items and known approximations. |

## Confirmed Unreal import result

UE 5.8 Interchange imported the Wushu FP mesh from the generated manifest with **0 errors, 0 warnings**:

```text
/Game/ValorantPorting/Test/FP_Wushu_S0_Skelmesh/SkeletalMeshes/FP_Wushu_S0_Skelmesh
/Game/ValorantPorting/Test/FP_Wushu_S0_Skelmesh/SkeletalMeshes/FP_Wushu_S0_Skelmesh_Skeleton
/Game/ValorantPorting/Test/FP_Wushu_S0_Skelmesh/SkeletalMeshes/FP_Wushu_S0_Skelmesh_PhysicsAsset
/Game/ValorantPorting/Test/FP_Wushu_S0_Skelmesh/Materials/OverlayMaterialInstance_FP_Wushu_S0_MI
/Game/ValorantPorting/Test/FP_Wushu_S0_Skelmesh/Textures/FP_Wushu_S0_DF
/Game/ValorantPorting/Test/FP_Wushu_S0_Skelmesh/Textures/FP_Wushu_S0_MRAE
/Game/ValorantPorting/Test/FP_Wushu_S0_Skelmesh/Textures/FP_Wushu_S0_NM
```

This is a **partial** Unreal reconstruction: geometry/skeleton/material slots/textures are native assets, but the
Valorant material graph is not reconstructed natively. The scene animation path now also imports composed 60 fps
clips onto those skeletons (see `docs/UNREAL_IMPORT_TEST.md`); notifies, curves, root motion and montage structure
remain partial.
