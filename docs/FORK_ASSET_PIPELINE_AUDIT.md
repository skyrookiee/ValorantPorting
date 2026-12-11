# Fork asset-pipeline audit (Phase 1)

> **Historical document.** The current-state audit is
> [PLATFORM_AUDIT_2026-12-12.md](PLATFORM_AUDIT_2026-12-12.md). This page is kept for history; the Unreal section
> describes the state before native export, materials, maps and the editor plugin.

Date: 2026-12-11  
Scope: the actual `F:\ValorantPorting` tree, its fork history, Blender path, Unreal path, discovery, extraction, tests and known limits.

## 1. What the fork actually contains

| Area | Current implementation | Evidence |
|---|---|---|
| Pak parsing | CUE4Parse NuGet `1.2.2.202612` + `CUE4Parse-Conversion`; CUE4Parse submodule untouched by this fork | `ValorantPorting.csproj`, `CUE4Parse/` |
| Blender | First-class PSK/PSA + JSON scene importer; cameras, materials, actions, NLA/action-slot handling | `ValorantPortingBlender/`, 58/78/60-scene regressions |
| Unreal | **Sender only**: JSON over UDP to `localhost:24284`; no `.uplugin` or `.uproject` in the repository | `Services/Export/UnrealService.cs`, `Export/Unreal/UnrealExport.cs` |
| Unreal file output | None before this change; `UnrealExport.Settings` is never assigned | `UnrealService.Send` |
| Shared representation | `ExportData` with `ExportPart` / `ExportMaterial` / textures / attachments / glow / effects | `Export/ExportModels.cs`, `ExportData.cs` |
| Discovery | Asset-registry `PrimaryAssetType` + path scans; no general recursive dependency graph | `AssetCatalog.cs`, `AnimationCatalog.cs`, `AssetHandlerViewModel.cs` |
| Maps | USD world export + Blender USD import; native Unreal actor bake (`UnrealMapExport`) | `MapExport.cs`, `UnrealMapExport.cs`, `BlenderService.SendMap`, `unreal/import_map.py`, `unreal/import_map_native.py` |
| Textures | CUE4Parse PNG export of every available mip (`_MIP<n>` sidecars); material parameter extraction; manifest records size/mips/first mip/format/sRGB/compression. Original BC/DDS bytes and channel-packing semantics are not reproduced | `ExportHelpers.DescribeMaterial`, `ExportHelpers.SaveTextureMips`, `MaterialTextures.cs` |
| Animations | PSA export; montage classification; additive base resolution; no notify/curve/root-motion manifest | `AnimationExport.cs`, `AnimationMontages.cs` |
| Tests | Blender headless + export audits; no Unreal test | `tests/blender/`, `tests/calibration/` |

## 2. Confirmed gaps

1. **Unreal is not a first-class destination.** The repository has no Unreal plugin, module, Python script or `.uproject`. The button sends a JSON message that no repository component receives. `UnrealExport.Settings` is null.
2. **No file-based Unreal package.** The app never writes Unreal-importable meshes, materials, textures or animations.
3. **No shared fidelity manifest.** Before this change, neither destination wrote source package paths, material parameters or missing-dependency reports next to the export.
4. **Material fidelity is partial.** `ExportMaterial` carries blend mode, parent, scalar/vector/texture parameters, but not static switches, material functions, shader permutations or compiled shader data. Blender rebuilds nodes; Unreal's glTF import creates native `MaterialInstanceConstant` assets with BaseColor/MetallicRoughness/Normal/Occlusion/Specular/Emissive/Iridescence/Anisotropy parameters, parented to Interchange `MI_Default_*`, but the source graph is not reconstructed.
5. **Texture fidelity is now recorded in the manifest and the mip chain is kept.** Textures are decoded to PNG with every available mip as a `<name>_MIP<n>.png` sidecar; the manifest records source path, width/height, mip count, first mip, pixel format, sRGB and compression settings. Channel packing semantics are still not reconstructed.
6. **Animation structure is still reduced.** PSA preserves sampled bone transforms; `AnimationSources` now records frames, rate, loop, root motion, additive/ref pose, retarget source, notifies, sections, slot segments and curves. Blender adds source notifies/sections as per-action pose markers; Unreal keeps them as metadata and does not yet build native UE notifies/montages. The app's scene path rebuilds the composed action at 60 fps and UE 5.8 imports it onto the glTF skeleton with 0 errors / 0 warnings.
7. **Discovery is still heuristic.** Registry tags and `/anim`/name patterns are used; unsupported classes are skipped rather than reported. There is no general reverse-dependency traversal for arbitrary assets.
8. **Map parity has two Unreal paths.** USD Stage (visual reference) and a native actor bake (StaticMeshActors, lights, flattened ISM instances, box collision); landscapes/gameplay actors/level streaming remain metadata-only.
9. **No destination capability matrix or fidelity report in the UI.** The app logs counts but does not produce a per-export report.

### 2.1 Asset-class census

`assetclasses` reports **49 distinct `AssetClass` values and 101 `PrimaryAssetType` values**. The large counts are
UI/settings/Bloomline data assets, not extractable art. Examples of classes with no art export path:
`SettingBoolData` (221), `SettingActionTraitData` (161), `SettingFloatData` (157), `SettingIntData` (128),
`PlayerCardImageSet_C` (19), `FontStyleDataAsset` (16), `Faction_VisualDataAsset_C` (8), `InboxEntryDataAsset` (8).
They are now reported instead of being invisible. The art-bearing types the app handles are
`CharacterDataAsset`, `EquippableSkinDataAsset`, `EquippableSkinChromaDataAsset`, `EquippableSkinLevelDataAsset`,
`EquippableCharmDataAsset`, `EquippableCharmLevelDataAsset`, `AbilityDataAsset`, `TotemDataAsset`, `Map`, and
animation/audio packages.

## 3. Implemented first increment

- `Export/ExportManifest.cs`: destination-neutral schema (`valorantporting.export/1`) recording source mesh paths, material paths/parents/blend modes, texture/scalar/vector parameters, attachments, missing dependencies and destination files. `AnimationClips` records armature, skeleton hint, source PSA, FBX, frame range, FPS and length.
- `Export/Unreal/UnrealGltfExport.cs`: binary glTF 2.0 mesh export with materials and PNG textures, plus the manifest, written under `Exports/Unreal/<asset>/`.
- `Export/Unreal/UnrealSceneExport.cs`: agent + gun + animation scene export. It writes the same scene JSON the Blender destination receives, exports the meshes as glTF, runs `unreal/export_scene_fbx.py` in headless Blender and records one animation FBX per armature.
- `unreal/import_manifest.py`: imports the glTF meshes, then imports each animation FBX with `FBXIT_ANIMATION` onto the skeleton the glTF import created.
- `Export/AnimationMetadata.cs`: reads the source `UAnimSequence`/`UAnimMontage` and records recoverable properties in the manifest's `AnimationSources`: frames, length, rate, loop, root motion, additive/ref pose, retarget source, notifies, sections, slot segments and curve keys.
- `Export/SceneManifest.cs`: shared builder for both destinations. Blender scenes now write `Exports/Blender/<scene>/scene.json` plus `<scene>.manifest.json` with parts, materials, `AnimationSteps`, `AnimationSources` and the PSA list; Unreal adds glTF/FBX and per-armature clips.
- Validated end-to-end: the app scene export produced 5 glTF, 2 animation FBX and 2 AnimSequences (agent + gun reload, 2.9333 s each); UE 5.8 imported with **0 errors / 0 warnings**, and a second import replaced the clips without duplicates.
- The scene bar has **Send scene to Unreal**; Blender asset exports write the same manifest under `Exports/Blender/<asset>/`.
- The Unreal button writes the file package **and** still sends the legacy UDP message.

## 4. First Unreal validation

- UE 5.8 is installed at `C:\Users\WH04M1\Epic Games\UE_5.8`.
- Test project: `E:\ValorantPortingUE` (UE 5.8, Python/Interchange enabled).
- Export probe: Wushu FP+TP meshes → 2 `.glb`, 13 textures, 0 failures, manifest written.
- UE 5.8 Interchange import succeeded with **0 errors, 0 warnings**:
  - `/Game/ValorantPorting/Test/FP_Wushu_S0_Skelmesh/SkeletalMeshes/FP_Wushu_S0_Skelmesh`
  - `.../SkeletalMeshes/FP_Wushu_S0_Skelmesh_Skeleton`
  - `.../SkeletalMeshes/FP_Wushu_S0_Skelmesh_PhysicsAsset`
  - `.../Materials/OverlayMaterialInstance_FP_Wushu_S0_MI`
  - `.../Textures/FP_Wushu_S0_DF`, `_MRAE`, `_NM`
- Repo importer: `unreal/import_manifest.py`; usage: `unreal/README.md`.
- The repo importer was run on the manifest: `EXIT=0`, **0 errors, 0 warnings**, 15 native assets created
  (FP/TP SkeletalMesh, Skeleton, PhysicsAsset, materials and textures). Full evidence: `docs/UNREAL_IMPORT_TEST.md`.

## 5. Next work

1. Native montages/notifies now rebuild in Unreal (source times and payload names persist; sections/segments are metadata-only because UE 5.8 Python does not expose `CompositeSections`). Remaining: a C++/editor utility for montage sections and slot/segment layout, plus source notify classes when the project lacks them.
2. Native PBR material masters now replace the Interchange `MI_Default_*` parent and preserve all source overrides (9 textures / 32 scalars / 20 vectors) plus static switch values (native UE parameters and Blender `vp_switch:*` properties). Remaining: recover the original Valorant material functions/static-switch branches/permutations and improve alpha-cutoff/texture-transform wiring; the portable master is not the original graph.
3. Keep the persistent UE LOD chain (per-LOD `reimport_all_custom_lods` + save) and mesh+skeleton sockets, then parent material instances.
4. Reusable-model library: Blender scene sends reuse armatures (5/5, actions persist); Unreal scenes write shared meshes/skeletons under `/Game/ValorantPorting/Shared` and add new AnimSequences (reload then fire: 4 meshes / 4 skeletons / 4 clips). Remaining: material reuse in Shared.
5. Maps now have a USD Stage path and a native actor path. The native bake preserves source sub-levels/actors/components, world transforms, 1,194 Art_Def ISM placements (flattened to StaticMeshActors), 401 materials, 35 override instances, 7 LODs and box collision; landscapes/gameplay actors/level streaming remain. VFX spawn/module data is preserved in the manifest but has no Niagara adapter. Audio imports native `SoundWave` + source-radius `SoundAttenuation`; sound cues/playback still pending.
6. Validate the experimental self-base additive composition (18 clips, `ABPT_AnimFrame` self/frame 0) against a visual/in-game reference; keep it only if the composed PSA matches, otherwise record them as `Unsupported`.
