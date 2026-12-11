# Unreal Engine 5.8 import test (2026-12-11)

## Setup

- Engine: `C:\Users\WH04M1\Epic Games\UE_5.8`
- Test project: `E:\ValorantPortingUE` (UE 5.8, PythonScriptPlugin + Interchange)
- Export: `C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Exports\Unreal\Wushu Matrix Agent\`
  - 2 `.glb` meshes (FP and TP Wushu)
  - 13 PNG textures
  - `Wushu Matrix Agent.manifest.json`
- Command:

```powershell
UnrealEditor-Cmd.exe E:\ValorantPortingUE\ValorantPortingUE.uproject `
  -run=pythonscript -script="F:\ValorantPorting\unreal\import_manifest.py" `
  -Manifest="...\Wushu Matrix Agent.manifest.json" `
  -unattended -nop4 -nosplash -stdout -FullStdOutLogOutput
```

## Result

`EXIT=0`, UE log:

```text
LogPython: VP_IMPORTED ... -> /Game/ValorantPorting/Wushu_Matrix_Agent/...
LogPython: VP_IMPORT_SUMMARY {... "missing": []}
LogPythonScriptCommandlet: Display: Python script executed successfully
LogInit: Display: Success - 0 error(s), 0 warning(s)
```

Created native assets include:

```text
/Game/ValorantPorting/Wushu_Matrix_Agent/FP_Wushu_S0_Skelmesh/FP_Wushu_S0_Skelmesh/SkeletalMeshes/FP_Wushu_S0_Skelmesh
/Game/ValorantPorting/Wushu_Matrix_Agent/FP_Wushu_S0_Skelmesh/FP_Wushu_S0_Skelmesh/SkeletalMeshes/FP_Wushu_S0_Skelmesh_Skeleton
/Game/ValorantPorting/Wushu_Matrix_Agent/FP_Wushu_S0_Skelmesh/FP_Wushu_S0_Skelmesh/SkeletalMeshes/FP_Wushu_S0_Skelmesh_PhysicsAsset
/Game/ValorantPorting/Wushu_Matrix_Agent/FP_Wushu_S0_Skelmesh/FP_Wushu_S0_Skelmesh/Materials/OverlayMaterialInstance_FP_Wushu_S0_MI
/Game/ValorantPorting/Wushu_Matrix_Agent/FP_Wushu_S0_Skelmesh/FP_Wushu_S0_Skelmesh/Textures/FP_Wushu_S0_DF
/Game/ValorantPorting/Wushu_Matrix_Agent/FP_Wushu_S0_Skelmesh/FP_Wushu_S0_Skelmesh/Textures/FP_Wushu_S0_MRAE
/Game/ValorantPorting/Wushu_Matrix_Agent/FP_Wushu_S0_Skelmesh/FP_Wushu_S0_Skelmesh/Textures/FP_Wushu_S0_NM
... plus the TP mesh, skeleton, physics asset, 3 materials and 7 textures
```

Full log: `E:\ValorantPortingUE\import_manifest.log`.

A second run imported the Standard Vandal manifest: gun, magazine (static mesh), RedDot, materials and textures,
again with **0 errors / 0 warnings**. Log: `E:\ValorantPortingUE\import_vandal.log`.

## Animation test

`tests/calibration/export_unreal_fbx.py` produced two FBX files from the Wushu FP + Standard Vandal scene:
`Wushu_Vandal_FP_split_agent.fbx` and `Wushu_Vandal_FP_split_gun.fbx`. Every action was resampled to whole frames
and stashed on its armature's NLA track. UE 5.8 imported both with **0 errors / 0 warnings** and created exactly
**5 AnimSequences**:

```text
3 FP animations on Wushu_Vandal_FP_split_agent_Skeleton:
  FP_Core_AK_S0_IdlePose_baked  0.0417 s
  FP_Core_AK_S0_Reload_baked    2.9583 s
  FP_Core_AK_S0_Fire_baked      0.3333 s
2 gun animations on Wushu_Vandal_FP_split_gun_Skeleton:
  GN_Core_AK_S0_Reload_baked    2.9583 s
  GN_Core_AK_S0_Fire_baked      0.3333 s
```

Logs: `E:\ValorantPortingUE\import_split.log`, `list_anims3.log`.

This validates geometry, skeleton, skinning, material slots, textures and animation transfer. It does **not**
validate the native Valorant shader graph, Unreal notifies/curves/root-motion semantics, or montage structure;
those remain partial/none in the capability matrix.

## App scene export test (60 fps)

The production path was run through `tests/export` (`sceneprobe`), which builds `UnrealSceneExport` exactly as the
scene button does. The scene contained Wushu FP arms, the Standard Vandal and agent + gun reload clips.

Export result:

```text
gltf=5  fbx=2  animations=2  failures=0
FP_Core_AK_S0_Reload_baked  FP_Wushu_S0_Skelmesh
GN_Core_AK_S0_Reload_baked  GN_AK_S0_Skelmesh
```

The app-produced manifest was imported into UE 5.8 with:

```text
VP_ANIMATION .../Wushu_Reload_Test/Animations/FP_Core_AK_S0_Reload_baked length=2.9333
  skeleton=FP_Wushu_S0_Skelmesh_Skeleton
VP_ANIMATION .../Wushu_Reload_Test/Animations/GN_Core_AK_S0_Reload_baked length=2.9333
  skeleton=GN_AK_S0_Skelmesh_Skeleton
Success - 0 error(s), 0 warning(s)
```

The import created FP, TP, gun, magazine and RedDot meshes with their skeletons, materials and textures, then bound
both 60 fps clips to the skeletons the glTF import created. Re-running the importer on the same manifest is
idempotent: two consecutive imports left exactly the two AnimSequences and reported **0 errors / 0 warnings** both
times. Logs: `E:\ValorantPortingUE\import_app_scene.log`, `import_scene_ue2_a.log`, `import_scene_ue2_b.log`,
`list_ue2_anims.log`.

This confirms the coordinated agent + weapon animation path. Native montages/notifies are rebuilt; with the editor
plugin, source montage section names/next links/times and slot names are native. The per-segment slot layout remains
metadata-only.

## Animation metadata extraction

`Export/AnimationMetadata.cs` reads the source animation and writes `AnimationSources` into the Unreal scene
manifest. Measured on two representative animations:

```text
CS_Wushu_S0_CharSelect_Montage  AnimMontage  13.9667 s  notifies=2 sections=2 slots=1
  NOTIFY Aud_C  time=0.0000  track=0
  NOTIFY Aud_C  time=4.5166  track=0
  SECTION Default -> Loop  time=0.0000
  SECTION Loop -> Loop     time=5.1667
  SLOT DefaultSlot
    SEGMENT CS_Wushu_S0_Intro      0.0000-5.1667
    SEGMENT CS_Wushu_S0_Idle_Loop  5.1667-13.9667

FP_Core_AK_S0_Reload  AnimSequence  length=2.9333 s  frames=177  rate=1  loop=False
  rootMotion=False rootLock=RefPose additive=AAT_None notifies=0 curves=0
```

The same metadata was written into a scene manifest (`AnimationSources`: 2 notifies, 2 sections, 1 slot) and the
scene exported 5 glTF + 1 composed FBX. The importer then created a native `AnimMontage` from the composed clip,
added native notify events, and applied the source sections/slot names through the editor plugin:

```text
VP_NOTIFY CS_Wushu_S0_CharSelect_Montage Aud_C time=0.0 class=/Game/Audio/Aud_AnimNotify.Aud_AnimNotify_C
VP_NOTIFY CS_Wushu_S0_CharSelect_Montage Aud_C time=4.5166 class=/Game/Audio/Aud_AnimNotify.Aud_AnimNotify_C
VP_SECTIONS_METADATA CS_Wushu_S0_CharSelect_Montage count=2 names=Default, Loop
VP_MONTAGE_LAYOUT CS_Wushu_S0_CharSelect_Montage sections=2 slots=1
VP_METADATA CS_Wushu_S0_CharSelect_Montage type=AnimMontage ... notifies=2 sections=2
Success - 0 error(s), 1 warning(s)
```

After a separate process reload:

```text
VP_VERIFY_MONTAGE  /Game/ValorantPorting/Shared/Animations/CS_Wushu_S0_CharSelect_Montage
VP_VERIFY_NOTIFIES 2
VP_VERIFY_NOTIFY   time 0.0001  duration 0.0  class AnimNotify_PlayMontageNotify  payload Aud_C
VP_VERIFY_NOTIFY   time 4.5166  duration 0.0  class AnimNotify_PlayMontageNotify  payload Aud_C
VP_SECTION_COUNT   2
VP_SECTION_NAMES   Default, Loop
VP_SLOT_TRACKS     DefaultSlot
Success - 0 error(s), 0 warning(s)
```

The source notify class (`/Game/Audio/Aud_AnimNotify.Aud_AnimNotify_C`) is not in the test project, so the importer
uses `AnimNotify_PlayMontageNotify` and stores the source name as the payload. The plugin's
`apply_montage_sections`/`apply_montage_slots` replaced the factory's default section with the two source sections
and renamed the slot to `DefaultSlot`; the reload above confirms both persisted. The source slot has two segments
(`CS_Wushu_S0_Intro`, `CS_Wushu_S0_Idle_Loop`); the native track still references the composed clip, so the per-segment
layout remains metadata-only. Import summary: `sections_applied=2`, `sections_metadata_only=0`, `slots_applied=1`.
Logs: `import_wushu_montage.log`, `probe_montage_sections2.log`.

## Textures and mips

The texture saver now decodes every source mip, not only the top one. The top mip keeps its original PNG name; the
remaining levels are written as `<name>_MIP<n>.png`:

```text
RedDot_Hellfire_DF.png       195,872 bytes
RedDot_Hellfire_DF_MIP1.png   66,052 bytes
...
RedDot_Hellfire_DF_MIP9.png       86 bytes  (1x1)
```

UE/Blender still import the top mip; the extra files preserve the source chain. Scene/glTF exports back-fill the same
mip files next to their glTF textures (observed `TP_Wushu_S0_DF_MIP1..11` beside the 2048² top mip), while
`Files["textures"]` stays top-only so Unreal imports one texture per source texture. The original compressed BC/DDS
bytes are not produced (CUE4Parse's decoder exposes decoded pixels); `ManifestTexture` keeps the format, mip count,
`FirstMip` and sRGB state. Validation: `GoldExport.exe texprobe` reports `mips=12 first=0 files=12` for
`TP_Wushu_S0_DF`; the scene export wrote `_MIP1..11` next to the glTF top mip while `Files["textures"]` stayed 29
top-only entries; re-importing the scene into UE 5.8 kept 7/7 materials and `Enable Second Highlight=True` with
0 errors.

## Native material instances

The glTF import creates native `MaterialInstanceConstant` assets with the source material names. `native_materials.py`
then builds project-owned PBR masters and reparents every imported instance:

```text
M_VP_Opaque / M_VP_Masked / M_VP_Translucent / M_VP_Additive (+ M_VP_*_DS for two-sided sources)
VP_MATERIAL_MASTER .../M_VP_Opaque blend=Opaque twoSided=False textures=9 scalars=32 vectors=20 compile_errors=0
VP_MATERIAL_PARENT TP_Wushu_S0_Hair_MI MI_Default_Opaque -> M_VP_Opaque
                   textures=9 scalars=32 vectors=20 missing=0 saved=True
```

The graph wires BaseColor×BaseColorFactor; MRAE R/G/B × factors to Metallic/Roughness/AmbientOcclusion; Normal;
Emissive×factor×strength; masked/translucent/additive opacity; and two-sided `_DS`. All 9 textures, 32 scalars and
20 vectors from the Interchange instance are copied, so no source override is dropped.

A separate reload verified:

```text
VP_PROP M_VP_Opaque MP_BASE_COLOR MaterialExpressionMultiply
VP_PROP M_VP_Opaque MP_METALLIC MaterialExpressionMultiply
VP_PROP M_VP_Opaque MP_ROUGHNESS MaterialExpressionMultiply
VP_PROP M_VP_Opaque MP_NORMAL MaterialExpressionTextureSampleParameter2D
VP_PROP M_VP_Opaque MP_AMBIENT_OCCLUSION MaterialExpressionMultiply
VP_PROP M_VP_Opaque MP_EMISSIVE_COLOR MaterialExpressionMultiply
VP_PROP M_VP_Translucent MP_OPACITY MaterialExpressionTextureSampleParameter2D
VP_USAGE M_VP_Opaque MATUSAGE_STATIC_MESH True / MATUSAGE_SKELETAL_MESH True
VP_MASTER M_VP_Opaque_DS twoSided True
VP_MASTER_PARAMS 9 32 20
VP_SW_MASTER ['Enable Second Highlight']
VP_SW_INST   ['Enable Second Highlight']
VP_SW_VALUE  Enable Second Highlight True
```

Re-importing the same scene kept the same `M_VP_*` parents and all 9/32/20 parameters (7/7 instances, 0 failed,
`missing=0`). The reload/DS scene also mapped `TP_Core_Eye_MI` to `M_VP_Translucent` and `Tritium_MI` to
`M_VP_Opaque_DS`. Source static switches are now extracted into `ManifestMaterial.Switches`; the Wushu hair
`Enable Second Highlight=True` is present on the native master and instance. Blender writes the same value as
`material["vp_switch:Enable Second Highlight"]` and `tests/blender/test_material_switches.py` passes 1/1.

This is a **portable PBR reconstruction**, not the original Valorant master graph: material functions, static-switch
branches and shader permutations are not recovered (the values are preserved, but the portable graph does not branch
on them). `AlphaCutoff` is preserved but the masked master uses a fixed 0.333 clip; texture offset/scale/tiling
vectors are preserved but not wired; specular/iridescence/anisotropy values are preserved but unused by the graph.
Logs: `import_native_materials7.log`, `import_native_materials8.log`, `import_native_materials_ds2.log`,
`verify_material_graph.log`, `import_switch_test.log`, `verify_switch.log`.

## Shared agent/weapon library

Two scene manifests were imported into the same UE project:

1. Wushu FP + Standard Vandal with the reload clips
2. the same agent/gun with the fire clips

Both manifests map their glTF files to `/Game/ValorantPorting/Shared/<mesh>` and animations to
`/Game/ValorantPorting/Shared/Animations`. The second import replaced the same mesh/skeleton assets and added only
the fire clips:

```text
VP_SHARED_COUNTS meshes 4 skeletons 4 anims 4
FP_Core_AK_S0_Reload_baked  2.9333 s  FP_Wushu_S0_Skelmesh_Skeleton
FP_Core_AK_S0_Fire_baked    0.3000 s  FP_Wushu_S0_Skelmesh_Skeleton
GN_Core_AK_S0_Reload_baked  2.9333 s  GN_AK_S0_Skelmesh_Skeleton
GN_Core_AK_S0_Fire_baked    0.3167 s  GN_AK_S0_Skelmesh_Skeleton
Success - 0 error(s), 0 warning(s)  (both imports)
```

Logs: `E:\ValorantPortingUE\import_shared_reload.log`, `import_shared_fire.log`, `list_shared.log`.

## Sockets

The source audit found and the manifest records:

```text
TP Wushu skeleton: 1 socket
  CS_WeaponPoint  bone=R_WeaponPoint  rot=(P=90, Y=0, R=-90)
Vandal gun skeleton: 7 sockets
  MuzzlePoint, Ejection_Shell, Magazine, Left_Hand_TargetSocket,
  Stat_TrackSocket, BarrelSocket, Bullet1
```

The Blender side creates bone-following empties and passed `test_sockets.py`
(`SOCKET_CS_WeaponPoint` constrained to `R_WeaponPoint`).

The Unreal importer adds each socket to the mesh and the skeleton:

```text
VP_SOCKET_SCAN TP_Wushu_S0_Skelmesh count=0 existing=
VP_SOCKET TP_Wushu_S0_Skelmesh CS_WeaponPoint bone=R_WeaponPoint
Success - 0 error(s), 6 warning(s)
```

After a separate reload the sockets are still present:

```text
VP_VERIFY_SOCKETS 2
VP_VERIFY_SOCKET 0 CS_WeaponPoint R_WeaponPoint TP_Wushu_S0_Skelmesh
VP_VERIFY_SOCKET 1 CS_WeaponPoint R_WeaponPoint TP_Wushu_S0_Skelmesh_Skeleton
VP_FIND <SkeletalMeshSocket ...:VP_Socket_CS_WeaponPoint_0>
```

The importer uses `add_socket(socket, True)` and saves both the mesh and skeleton; the socket's user-facing name and
bone are preserved. Logs: `import_socket_persist3.log`, `verify_socket_persist4.log`.

## LODs

The exporter writes every non-empty LOD. The TP Wushu manifest contains 3 glTF files:

```text
TP_Wushu_S0_Skelmesh.glb        LOD0  14,627 vertices
TP_Wushu_S0_Skelmesh_LOD1.glb   LOD1   9,667 vertices
TP_Wushu_S0_Skelmesh_LOD2.glb   LOD2   4,398 vertices
```

The importer imports the three as separate SkeletalMeshes and builds the native chain on the LOD0 mesh, reimporting
and saving after each LOD:

```text
VP_LOD TP_Wushu_S0_Skelmesh index=1 result=1 persist=True count=2 saved=True
VP_LOD TP_Wushu_S0_Skelmesh index=2 result=2 persist=True count=3 saved=True
Success - 0 error(s), 7 warning(s)
```

After a separate reload the chain is still present:

```text
VP_VERIFY_LOD_PERSIST2 <SkeletalMesh ...> count 3
Success - 0 error(s), 0 warning(s)
```

Logs: `import_lod_persist2.log`, `verify_lod_persist5.log`. The earlier in-session-only behavior came from doing
`reimport_all_custom_lods` + save once after the loop; the reimport has to happen per LOD in the same step as the
import.

## Audio

A scene with a WAV cue (`Sounds: TestSound at 0.5 s`) wrote it into the manifest:

```text
Sounds:  TestSound  C:/.../test_sound.wav  time=0.5  loop=false  voice=false  target=agent:FP
         maxAttenuationRadius=1250  duration=1.0  infinite=false
Files.audio: [C:/.../test_sound.wav]
AudioDestination: /Game/ValorantPorting/Shared/Audio
```

UE 5.8 imported it as a native asset and rebuilt the source attenuation:

```text
VP_ATTENUATION_ASSET /Game/ValorantPorting/Shared/Audio/Attenuation/VP_Attenuation_1250  radius=1250.0
VP_ATTENUATION test_sound radius=1250.0
VP_AUDIO /Game/ValorantPorting/Shared/Audio/test_sound.test_sound
Success - 0 error(s), 0 warning(s)
```

A separate reload reports `AttenuationSettings=<SoundAttenuation VP_Attenuation_1250>`,
`falloff_distance=1250`, `distance_algorithm=LINEAR`. The source Wwise event only exposes the maximum radius, so the
curve shape is approximated with a linear falloff; events with radius 0 remain unattenuated. Logs:
`import_audio_atten2.log`, `verify_audio_atten2.log`. Native sound cues and animation-triggered playback are not
reconstructed yet.

## VFX metadata

The Grenadier FP idle scene carries 16 particle spawns on its Character step. The scene manifest now keeps each
spawn's system, socket, offset/rotation, delay, flags and full emitter module tables:

```text
Effects: 16
  Face: idle  ps_Idle_faceExpression_02  socket=Head  emitters=1
  ...
```

Unreal logs them and explicitly reports that no native adapter exists:

```text
VP_EFFECT_METADATA Face: idle system=ps_Idle_faceExpression_02 socket=Head emitters=1 firstPerson=True held=False timed=False
VP_EFFECTS_UNSUPPORTED count=16 (source spawn/module data kept in the manifest; no Niagara adapter yet)
Success - 0 error(s), 0 warning(s)
```

Log: `import_effects_metadata.log`. Blender rebuilds these spawns as particle proxies; Unreal reconstruction remains
metadata-only until a Niagara/Cascade adapter is added.

## Maps

The Maps tab's **Export map for Unreal** writes the CUE4Parse USD world plus a manifest:

```text
Name: Ascent
Files.scene: .../Assets/ShooterGame/Content/Maps/Ascent/Ascent.usda
Files.materials: .../Ascent.materials.json
```

`unreal/import_map.py` creates `/Game/ValorantPorting/Maps/Ascent` and a `UsdStageActor` referencing the root layer.
The USDImporter plugin is required. Sub-levels are USD sublayers; static meshes, materials and lights are referenced
USD assets. The export wrote 32 level `.usda` files and 1,737 referenced `.usda` files (~198 MB).

Validated first on a synthetic `cube.usda`: the level was created, the stage reported
`UsdStageState.OPENED_AND_LOADED`, the level saved, and a re-import reused the level with exactly one stage actor.

Ascent loaded as a real stage:

```text
VP_MAP_LEVEL_NEW /Game/ValorantPorting/Maps/Ascent
LogUsd: Stage loaded Ascent in [0 min 56.536 s]
VP_MAP Ascent level=/Game/ValorantPorting/Maps/Ascent ... state=<UsdStageState.OPENED_AND_LOADED: 2> saved=True
Success - 0 error(s), 3 warning(s)
```

A separate reload reported `VP_VERIFY_ACTORS 1 stages 1` with the same root layer and `OPENED_AND_LOADED` state
(`verify_map_ascent.log`).

This is a USD-stage map, not a static-mesh/Nanite bake: UE renders the stage natively, but collision, gameplay
actors and the original material graph are not converted.

### Native map bake

**Export native map for Unreal** writes `Exports/Unreal/Maps/<map>/Native/<map>.manifest.json`. The `Map` block records
the visual sub-levels, actors/components, world transforms, ISM instances, lights, mesh paths, LOD counts and
per-component override materials. `unreal/import_map_native.py` imports the glTFs, rebuilds the PBR material
instances, creates `/Game/ValorantPorting/Maps/<map>_Native`, spawns native actors and saves the level.

Art_Def validation (Ascent's Def/DefPathA/DefPathB visual sub-levels):

```text
source: 693 actors, 354 static components, 336 ISM components, 1,194 instances, 339 unique meshes
materials: 401 converted / 0 failed; 75 override materials recorded; 35 native override instances created
spawn: 354 static + 1,194 flattened ISM instances = 1,548 StaticMeshActors
LODs: 7 higher-LOD glTFs imported; 59 source LODs the glTF writer omitted are listed in Unsupported
collision: 344 unique meshes with box simple collision; placed components use BlockAll
override assignments: 362 applied, 0 missing
Success - 0 error(s)
```

A separate process reloaded the level and reported 1,548 `StaticMeshActor`s with their meshes, materials and
`BlockAll` collision profile; all 1,194 instance placements survived as individual actors. The level is saved at
`/Game/ValorantPorting/Maps/Ascent_Native`; the USD stage level remains a separate asset.

Lighting validation (`Ascent_Lighting` + `Ascent_LightingBlockers`): 147 source lights (102 point, 23 spot, 20 rect,
2 directional) → 147 native light actors, 47 static actors, 4 flattened ISM instances. A separate reload kept all 147
light actors and the source intensities/radii shown above; color, temperature, cone angles and intensity units are
applied where exposed.

Full-map validation (`mapnative` with no level filter): 32 visual sublevels, 3,987 renderable actors, 2,203 static
components, 1,613 ISM components / 6,136 instances, 148 lights, 1,189 unique meshes, 885 textures, 307 override
materials, 0 missing dependencies and 200 source LODs omitted by the glTF writer; 10,805 files / 0.94 GB (552
collision-hull GLBs). The native import with the editor plugin produced 2,203 `StaticMeshActor`s + 1,612 native ISM
actors (6,136 instances) + 2 `SkeletalMeshActor`s + 148 light actors = **3,965 actors**, 1,598 materials converted
(0 failed), 1,228 override assignments (0 missing), source collision on 514 meshes / 552 hulls plus complex-as-simple
collision on 663 meshes (0 failures), 1,188 collision meshes and 13 LODs; 0 errors, saved. A separate reload found
exactly 3,965 actors, 1,612 ISM components / 6,136 instances, 1,188 collision meshes / 563 simple shapes / 663
complex-collision meshes / 0 missing, and the same saved level (~1.01 GB of UE content). Without the plugin the
importer falls back to the previous 8,489-actor flattened path.

Limits: Python-created `InstancedStaticMeshComponent`s are not serialized, so native ISM requires the editor plugin;
the cooked PhysX trimesh is not decoded, so meshes without source `AggGeom` use the render mesh as complex-as-simple
collision and the remaining 11 use a box approximation; landscapes, shapes/brushes, foliage actors, gameplay actors
and native level streaming are metadata-only; source LODs omitted by the glTF writer are reported rather than
fabricated.

### Source collision

The cooked `BodySetup` keeps simple `AggGeom` for 514 of the 1,188 Ascent meshes: 51 boxes, 2 capsules and 469
convex meshes (499 convex elements, 11,715 source vertices). The native exporter writes the mesh-local hulls into
`Parts[].Collision[].HullVertices/HullIndices` and 552 GLB evidence files (`Collision/`); tessellation adds the
primitive corners, for 12,319 hull vertices in total. A box-collision-only import is still produced when the optional
`unreal/ValorantPortingEditor` C++ module is not built (Python has no `add_convex_collision`). With the module loaded,
`unreal.add_convex_collision(mesh, points, indices, clear_existing)` was tested on a duplicated cube: it replaced the
box with one convex element, returned 1, and `save_asset` succeeded (`get_simple_collision_count=1`). The full-map
retrofit is applied with `unreal/apply_map_collision.py -Manifest=<manifest>` to the existing level's mesh assets,
so no actors are respawned. The full Ascent retrofit reported `appliedMeshes=514`, `appliedElements=552`,
`failedMeshes=0`, and complex-as-simple collision to 663 meshes (`complexMeshes=663`, 0 failures); the remaining 11
meshes keep one box each. Note: after a reload,
`EditorStaticMeshLibrary.get_simple_collision_count` returns `-1` even when `AggGeom` exists; the plugin's
`GetSimpleCollisionCount` reads `AggGeom.GetElementCount()` directly and returns the real count (verified on the
saved cube and map meshes), so `verify_map_native.py` uses the plugin count when the module is loaded. Reload
verification of the full Ascent level: 3,965 actors (2,203 static + 1,612 ISM + 2 skeletal + 148 lights), 1,188
collision meshes, **563 simple shapes + 663 complex-as-simple meshes**, `collisionMissing=0`; 514 source meshes
contribute 552 hulls, 663 meshes use complex-as-simple collision and the remaining 11 use one box each.

### Native instancing

The editor plugin also exposes `create_instanced_mesh_actor`. It creates a `UInstancedStaticMeshComponent` with
`AddInstanceComponent` + `RegisterComponent`, which is the part the Python path misses. A 3-instance cube test
reported `get_instance_count=3`, and after `save_current_level` + `load_level` the same actor/component still had
3 instances.

The full Ascent re-import with the plugin reported 2,203 static components, 1,613 source ISM components (1,612 native
ISM actors; one empty component was skipped), 6,136 instances, `flattenedInstances=0`, 2 skeletal actors and 148
lights; 1,598 materials converted (0 failed), 1,228 material overrides applied (0 missing), source collision 514
meshes / 552 hulls (0 failures), `saved=true`. A separate reload found 3,965 actors, 1,612 ISM components, 6,136
instances, 1,188 collision meshes / 563 simple shapes / 663 complex-as-simple meshes / 0 missing.

### Fidelity reports

Each export writes `<name>.fidelity.md` beside the manifest with coverage counts, file counts, missing dependencies,
unsupported/metadata-only items and known approximations. `GoldExport.exe fidelity <manifest.json>` regenerates it
from an existing manifest. The full Ascent report lists 1,189 mesh entries, 1,648 material records, 3,855 texture
slots, 32 levels, 3,987 source actors and 307 override materials, plus the 200 omitted source LODs; the level reload
confirmed 8,489 native actors. The Wushu scene report lists 5 mesh entries, 14 materials, 78 texture slots, 1 clip,
1 step and 1 source, and notes the static-switch graph and per-segment montage-layout approximations.
