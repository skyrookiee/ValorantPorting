# Unreal destination

The app writes file packages under `Exports/Unreal/<asset>/`:

```text
<asset>.manifest.json
Meshes/.../<mesh>.glb
Meshes/.../Textures/*.png
```

The manifest keeps the source package paths, material paths/parents/blend modes, texture/scalar/vector parameters and
texture format metadata that glTF cannot carry. The `.glb` files are binary glTF 2.0 with materials and PNG textures.

## Import into Unreal Engine 5.8

1. Create or open a project with **Python Editor Script Plugin** and **Interchange** enabled.
2. Run the importer from the command line:

```powershell
& "C:\Users\<you>\Epic Games\UE_5.8\Engine\Binaries\Win64\UnrealEditor-Cmd.exe" `
  "E:\YourProject\YourProject.uproject" `
  -run=pythonscript `
  -script="F:\ValorantPorting\unreal\import_manifest.py" `
  -Manifest="...\Exports\Unreal\<asset>\<asset>.manifest.json" `
  -unattended -nop4 -nosplash -stdout -FullStdOutLogOutput
```

The importer creates `/Game/ValorantPorting/<asset>/<mesh>/` assets: SkeletalMesh (with Skeleton and PhysicsAsset),
StaticMesh where applicable, Materials and Textures. If the manifest has `AnimationClips`, it then imports each
animation FBX onto the skeleton the glTF import created. It logs `VP_IMPORTED`, `VP_ANIMATION` and
`VP_IMPORT_SUMMARY`.

## Scene animation path

The scene bar's **Send scene to Unreal** button builds one destination package from the agent, gun and animations
already assembled in the scene:

```text
Exports/Unreal/<scene>/
  <scene>.manifest.json
  scene.json                         # the same coordinated scene the Blender destination receives
  <scene>_agent.fbx                  # animation-only, agent skeleton
  <scene>_gun.fbx                    # animation-only, gun skeleton
  <scene>_ability.fbx                # when the scene has an ability model with an action
```

The app runs `unreal/export_scene_fbx.py` in headless Blender (the script is embedded in the app). It imports the
scene with the ValorantPorting add-on, applies every animation step in order (including layers, chains and paired
gun clips), resamples the final action of each armature to whole frames at **60 fps**, and exports one FBX per
armature. The glTF meshes go through the normal Unreal exporter; the manifest records each clip's armature, skeleton
hint, source PSA, FBX, frame range, FPS and length. `AnimationSteps` keeps the source steps in order with their
mode, additive flag and PSA paths; `AnimationSources` records the recoverable source properties (frames, rate, loop,
root motion, additive/ref pose, retarget source, notifies, sections, slot segments and curves).

`import_manifest.py` imports the glTF meshes first, then imports each FBX with `FBXIT_ANIMATION` and the manifest's
sample rate onto the matching `*_Skeleton`. This keeps one skeleton per mesh instead of creating a second skeleton
per animation file.

### Verified result

Wushu FP arms + Standard Vandal, agent and gun reload animations:

```text
glTF:    FP_Wushu_S0_Skelmesh, GN_AK_S0_Skelmesh (+ LOD/attachment parts), textures
FBX:     Wushu Reload Test_agent.fbx, Wushu Reload Test_gun.fbx
UE 5.8:  FP_Core_AK_S0_Reload_baked   2.9333 s   FP_Wushu_S0_Skelmesh_Skeleton
         GN_Core_AK_S0_Reload_baked   2.9333 s   GN_AK_S0_Skelmesh_Skeleton
         0 errors, 0 warnings
```

Re-running the importer on the same manifest is idempotent: two consecutive imports left exactly the two
AnimSequences (no duplicates) and both runs reported 0 errors / 0 warnings.

Logs: `E:\ValorantPortingUE\import_scene_manifest2.log`, `import_scene_ue2_a.log`, `import_scene_ue2_b.log`.

## Native montages and notifies

`AnimationSources` records the source montage/sequence type, length, rate, root-motion/additive flags, curves,
notifies, sections and slot segments. The importer rebuilds the native parts it can through Python and the optional
`ValorantPortingEditor` plugin:

```text
VP_NOTIFY CS_Wushu_S0_CharSelect_Montage Aud_C time=0.0 class=/Game/Audio/Aud_AnimNotify.Aud_AnimNotify_C
VP_NOTIFY CS_Wushu_S0_CharSelect_Montage Aud_C time=4.5166 class=/Game/Audio/Aud_AnimNotify.Aud_AnimNotify_C
VP_SECTIONS_METADATA CS_Wushu_S0_CharSelect_Montage count=2 names=Default, Loop
VP_MONTAGE_LAYOUT CS_Wushu_S0_CharSelect_Montage sections=2 slots=1
VP_METADATA CS_Wushu_S0_CharSelect_Montage type=AnimMontage target=CS_Wushu_S0_CharSelect_Montage notifies=2
```

It creates an `AnimMontage` from the composed clip Blender wrote for the same animation step (matched through
`StepName`), adds a notify track, and recreates the source events. When the game's notify class is not present in the
project it uses `AnimNotify_PlayMontageNotify` and stores the source notify name as the payload, so gameplay code can
still listen for it. Source curves are recreated with `AnimationLibrary.add_float_curve_keys`; root-motion flags are
copied for non-montage sequences.

Validated after a separate process reload:

```text
VP_VERIFY_MONTAGE    <AnimMontage /Game/ValorantPorting/Shared/Animations/CS_Wushu_S0_CharSelect_Montage>
VP_VERIFY_NOTIFIES   2
VP_VERIFY_NOTIFY     time 0.0001     payload Aud_C  class AnimNotify_PlayMontageNotify
VP_VERIFY_NOTIFY     time 4.5166     payload Aud_C  class AnimNotify_PlayMontageNotify
VP_SECTION_COUNT     2
VP_SECTION_NAMES     Default, Loop
VP_SLOT_TRACKS       DefaultSlot
Success - 0 error(s), 0 warning(s)
```

With the plugin, the importer replaces the factory's default section with the source sections (`Default` at 0,
`Loop` at 5.1667 s) and renames the slot track to `DefaultSlot`; the separate reload above confirms both persisted.
Without the plugin, sections/slot names stay metadata. Slot segments still reference the composed clip Blender wrote
for the step; the per-segment source layout (two source segments) remains metadata-only. Source notify classes also
require the game's assets to exist in the project.

## Shared agent/weapon library

Scene manifests map every glb to a stable content folder:

```text
/Game/ValorantPorting/Shared/<mesh name>
/Game/ValorantPorting/Shared/Animations
```

Importing a second scene that uses the same agent/gun replaces those mesh/skeleton assets in place and only adds
its new animation clips. Scene-specific manifests and FBX files stay in their own export folder.

Validated with the Wushu FP + Standard Vandal reload scene, then the fire scene:

```text
first import:   Shared meshes/skeletons, FP/GN reload AnimSequences
second import:  same Shared meshes/skeletons, FP/GN fire added
final:          4 meshes, 4 skeletons, 4 AnimSequences   0 errors / 0 warnings
```

## Textures and mips

Every available source mip is written next to the top mip, both in the shared asset folder and in the `Meshes`
folders of scene/glTF exports:

```text
RedDot_Hellfire_DF.png        mip 0
RedDot_Hellfire_DF_MIP1.png   mip 1
...
RedDot_Hellfire_DF_MIP9.png   mip 9 (1x1 tail)
```

The top mip keeps its existing name and is what Blender/glTF/Unreal import. Scene exports back-fill the lower mips
next to the glTF textures, but `Files["textures"]` still lists only the top mips so Unreal imports one texture per
source texture. Extra mips are source-preservation files (the original BC/DDS compressed bytes are not available from
CUE4Parse's decoder; the manifest records `Mips`, `FirstMip`, format and sRGB). Exports skip mip files that already
exist, so a repeat export only fills gaps.

## Native materials

`unreal/native_materials.py` turns the glTF/Interchange material instances into project-owned PBR instances. It builds
native masters under `/Game/ValorantPorting/Materials`:

```text
M_VP_Opaque, M_VP_Masked, M_VP_Translucent, M_VP_Additive
M_VP_*_DS                                      (two-sided variant, used for Interchange *_DS sources)
```

Each master keeps 9 texture parameters, 32 scalar parameters and 20 vector parameters — the full Interchange
parameter set — so reparenting preserves every source override:

```text
VP_MATERIAL_MASTER .../M_VP_Opaque blend=Opaque twoSided=False textures=9 scalars=32 vectors=20 compile_errors=0 saved=True
VP_MATERIAL_PARENT TP_Wushu_S0_Hair_MI MI_Default_Opaque -> M_VP_Opaque blend=Opaque
                   textures=9 scalars=32 vectors=20 missing=0 saved=True
```

The graph wires the source PBR data: BaseColor×BaseColorFactor, MetallicRoughness R/G/B × factors to
Metallic/Roughness/AmbientOcclusion, NormalTexture to Normal, Emissive×EmissiveFactor×EmissiveStrength to Emissive;
Masked uses the base alpha as OpacityMask, Translucent/Additive use it as Opacity. Static/skeletal/particle/spline
material usages are enabled for cooking. Source static switches are preserved as native
`MaterialExpressionStaticSwitchParameter` parameters; the Wushu hair switch `Enable Second Highlight=True` is present
on the master and on the instance:

A separate reload verified `M_VP_Opaque` / `M_VP_Translucent` / `M_VP_Opaque_DS`, the connected property nodes, the
two-sided flag, the 9/32/20 parameter counts, and instances pointing at the new masters. Re-importing the same scene
kept the same parents and all 9 textures / 32 scalars / 20 vectors (no missing overrides). Static switches are also
round-tripped:

```text
VP_SW_MASTER ['Enable Second Highlight']
VP_SW_INST   ['Enable Second Highlight']
VP_SW_VALUE  Enable Second Highlight True
```

Blender writes `material["vp_switch:Enable Second Highlight"] = True` and the dedicated
`tests/blender/test_material_switches.py` passes; map materials already consumed their `Switches` dictionary in
`valorant_shaders.py`.

Limits: this is a **portable PBR reconstruction**, not the original Valorant master graph. Material functions,
static-switch graph branches and shader permutations are not recovered; the switch values are preserved but the
portable graph does not branch on them. `AlphaCutoff` is preserved as a parameter but the masked master uses a fixed
0.333 clip value; texture offset/scale/tiling vectors are preserved but not wired to samplers;
specular/iridescence/anisotropy values are preserved but not used by the graph; two-sided is inferred from
Interchange's `_DS` parent.

## Sockets

The manifest records source skeleton sockets. The importer recreates them on the imported SkeletalMesh and
Skeleton and logs `VP_SOCKET`:

```text
VP_SOCKET_SCAN TP_Wushu_S0_Skelmesh count=0 existing=
VP_SOCKET TP_Wushu_S0_Skelmesh CS_WeaponPoint bone=R_WeaponPoint
```

It creates the socket with the mesh as outer, calls `add_socket(socket, True)` to add it to the skeleton, renames the
user-facing socket, and saves both the mesh and skeleton. After a separate reload:

```text
VP_VERIFY_SOCKETS 2
VP_VERIFY_SOCKET 0 CS_WeaponPoint R_WeaponPoint TP_Wushu_S0_Skelmesh
VP_VERIFY_SOCKET 1 CS_WeaponPoint R_WeaponPoint TP_Wushu_S0_Skelmesh_Skeleton
```

The source audit found 1 socket on the TP Wushu skeleton (`CS_WeaponPoint` on `R_WeaponPoint`, P=90/Y=0/R=-90) and
7 on the Vandal gun skeleton (`MuzzlePoint`, `Ejection_Shell`, `Magazine`, `Left_Hand_TargetSocket`,
`Stat_TrackSocket`, `BarrelSocket`, `Bullet1`). Blender gets bone-following empties for them.

## LODs

The exporter writes every non-empty LOD. TP Wushu's 3 LODs (14,627 / 9,667 / 4,398 vertices) are imported as
three SkeletalMeshes (`TP_Wushu_S0_Skelmesh`, `_LOD1`, `_LOD2`) and `import_lod` also builds the native chain on
the LOD0 mesh:

```text
VP_LOD TP_Wushu_S0_Skelmesh index=1 result=1 persist=True count=2 saved=True
VP_LOD TP_Wushu_S0_Skelmesh index=2 result=2 persist=True count=3 saved=True
```

Each LOD is reimported through `reimport_all_custom_lods` and the mesh is saved inside the same step that adds it.
Doing the reimport/save once after the loop, or in a later session, leaves only LOD0 on a fresh load. With this
order the native chain survives a separate process:

```text
VP_VERIFY_LOD_PERSIST2 <SkeletalMesh ...> count 3
Success - 0 error(s), 0 warning(s)
```

Logs: `import_lod_persist2.log`, `verify_lod_persist5.log`. The separate LOD meshes remain available for engines or
workflows that prefer explicit LOD assets.

## Audio

Scene WAV cues are listed in the manifest's `Sounds` (name, path, time, loop, voice, target, source duration,
infinite flag, attenuation radius) and imported as native `SoundWave` assets under
`/Game/ValorantPorting/Shared/Audio`. The source Wwise event's `MaxAttenuationRadius` becomes a shared native
`SoundAttenuation` asset and is assigned to the SoundWave:

```text
VP_ATTENUATION_ASSET /Game/ValorantPorting/Shared/Audio/Attenuation/VP_Attenuation_1250  radius=1250.0
VP_ATTENUATION test_sound radius=1250.0
VP_AUDIO /Game/ValorantPorting/Shared/Audio/test_sound.test_sound
Success - 0 error(s), 0 warning(s)
```

A separate process reload confirms `AttenuationSettings=VP_Attenuation_1250`, `falloff_distance=1250`,
`distance_algorithm=LINEAR`. The radius is the source value; the falloff curve is an approximation because the Wwise
event only exposes the maximum radius. Events with radius 0 stay unattenuated. Blender places the same WAVs in its
sequencer. Native sound cues (`SoundCue`) and animation-triggered playback are not rebuilt yet.

## VFX metadata

Source ability/agent particle spawns are carried into the manifest's `Effects`: effect control name, Cascade system,
bone/socket, offset/rotation, delay, first-person/held/timed flags and every emitter module table (spawn rate, bursts,
lifetime, size, colour, materials). Blender rebuilds these as particle proxies; Unreal has no Niagara/Cascade adapter
yet, so it logs and preserves them:

```text
VP_EFFECT_METADATA Face: idle system=ps_Idle_faceExpression_02 socket=Head emitters=1 firstPerson=True held=False timed=False
VP_EFFECT_METADATA ... (16 spawns for Grenadier FP)
VP_EFFECTS_UNSUPPORTED count=16 (source spawn/module data kept in the manifest; no Niagara adapter yet)
```

This is metadata-only on the Unreal side, not a particle reconstruction.

## Native map bake

The Maps tab also has **Export native map for Unreal** (`UnrealMapExport`). Instead of a USD stage it writes
`Exports/Unreal/Maps/<map>/Native/<map>.manifest.json` plus one glTF per unique static/skeletal mesh. The manifest's
`Map` block records every visual sub-level and placed actor/component: world transforms, ISM instances, lights, mesh
paths, LOD counts, material overrides and per-mesh glTF destinations.

`unreal/import_map_native.py` imports the glTFs (reusing `import_manifest.import_gltf_meshes`), rebuilds the native
PBR material instances (`native_materials.rebuild`), creates `/Game/ValorantPorting/Maps/<map>_Native` and spawns
`StaticMeshActor`/`SkeletalMeshActor`/light actors. It saves the level; a separate process reload keeps the actors.

```text
VP_MAP_NATIVE_SUMMARY {"actors":693,"static":1548,"instanced":336,"instances":1194,
                       "flattenedInstances":1194,"importedMeshes":339,"lodMeshes":7,
                       "materials":{"converted":401,"failed":0},"overrideInstances":35,
                       "materialOverrides":362,"materialOverridesMissing":0,
                       "collisionMeshes":344,"saved":true}
```

The 1,548 native actors equal the source 354 static components + 1,194 ISM instances. A separate process reload
(`verify_map_native.py`) found 1,548 `StaticMeshActor`s with their meshes/materials and `BlockAll` collision.

The lighting sub-level exported 147 lights (102 point, 23 spot, 20 rect, 2 directional) and the native level retained
all 147 light actors with their source intensities and attenuation radii; light color, temperature, cone angles,
source size and intensity units are copied where the source exposes them.

A full-map Ascent native export (all 32 visual sublevels) found 3,987 renderable actors: 2,203 static components,
1,613 ISM components with 6,136 instances, 148 lights, 1,189 unique meshes, 885 textures and 307 override materials
(0 missing; 200 source LODs omitted by the glTF writer are listed in `Unsupported`). It wrote 10,805 files / 0.94 GB,
including 552 collision-hull GLBs.
Importing it with the optional editor plugin produced 2,203 `StaticMeshActor`s + **1,612 native ISM actors**
(6,136 instances; the source has 1,613 ISM components, one empty) + 2 `SkeletalMeshActor`s + 148 light actors =
**3,965 actors**, down from the 8,489-actor flattened fallback. It converted 1,598 materials (0 failed), assigned
1,228 overrides (0 missing), applied source collision to 514 meshes / 552 hulls plus complex-as-simple collision to
663 meshes (0 failures) and saved the level. A separate reload kept 3,965 actors, 1,612 ISM components / 6,136
instances, 1,188 collision meshes / 563 simple shapes / 663 complex-collision meshes and 0 missing collision. The
remaining 11 meshes use box collision. Without the plugin the importer still falls back to flattened
`StaticMeshActor`s and box collision. UE content is ~1.01 GB.

### Source collision plugin

UE 5.8's Python API cannot add a convex element to a `StaticMesh` `BodySetup`; it only offers a box/sphere/capsule
sized to the whole mesh or convex decomposition of the mesh itself. [`ValorantPortingEditor`](ValorantPortingEditor/README.md)
is a small editor-only C++ module that exposes `add_convex_collision(mesh, vertices, indices, clear_existing)`. The
manifest carries the tessellated source hulls (`Collision[].HullVertices/HullIndices`), and `import_map_native.py`
auto-detects the plugin. If it is not built, the import logs `VP_MAP_COLLISION_PLUGIN_MISSING` and keeps the box
fallback, so the Python-only path still works.

`unreal/apply_map_collision.py -Manifest=<manifest.json>` retrofits an existing imported level without respawning
actors. On the full Ascent level it replaced the box collision on 514 meshes with 552 source hulls (0 failures);
the other 674 meshes keep their box. A separate reload found 1,188 collision meshes / 1,226 shapes / 0 missing,
alongside the same 8,489 actors.

Current native map limits:

- **ISM is native when the editor plugin is built.** UE 5.8's Python API can create an
  `InstancedStaticMeshComponent` on an actor, but the component is not serialized into the saved level. The
  `ValorantPortingEditor` plugin creates it with `AddInstanceComponent` + `RegisterComponent`; a 3-instance test
  survived save/reload, and the full map imports 1,613 source ISM components as 1,612 native actors (one empty)
  with 6,136 instances and `flattenedInstances=0`. Without the plugin the importer falls back to one
  `StaticMeshActor` per instance. Source ISM grouping remains in the manifest.
- **Collision uses source hulls, then a cooked-complex proxy, then a box.** 514 of the 1,188 Ascent meshes carry
  source `AggGeom`: 51 boxes, 2 capsules and 469 convex meshes (499 hulls, 11,715 vertices). 663 meshes without
  `AggGeom` have cooked `PhysXPC` collision data and use the render mesh as complex-as-simple collision; the cooked
  trimesh itself is not decoded. The remaining 11 meshes use one box. The optional
  [`ValorantPortingEditor`](ValorantPortingEditor/README.md) C++ plugin applies the hulls and the complex-as-simple
  flag; without the plugin the importer keeps one box per mesh. All placed components use `BlockAll`.
- **Override material variants.** `Map.OverrideMaterials` keeps every per-component override; the importer creates
  native instances for those not already imported (35 in the Art_Def test) and imported their decoded textures. All
  362 override assignments resolved (`materialOverridesMissing=0`). Materials whose source parameters exceed the
  portable master still fall back to their imported/Interchange parent and are reported.
- Landscapes, shapes/brushes, foliage actors, gameplay actors and native level streaming are metadata-only/not rebuilt;
  visual sub-levels are flattened into actor folders.
- Source LODs that the glTF writer did not emit are listed in `Unsupported` (`source LODs=N exported=M`); exported LODs
  are added with `EditorStaticMeshLibrary.import_lod` + `reimport_all_custom_lods` (7 in the Art_Def test).

## Maps (USD stage)

The Maps tab's **Export map for Unreal** runs the same CUE4Parse USD world export as Blender and writes
`Exports/Unreal/Maps/<map>/<map>.manifest.json` (`Files.scene` = the root `.usda`, `Files.materials` = the source
material summary). `unreal/import_map.py` creates `/Game/ValorantPorting/Maps/<map>` and adds a `UsdStageActor` that
references the root layer:

```text
VP_MAP_LEVEL_NEW /Game/ValorantPorting/Maps/Ascent
VP_MAP Ascent level=/Game/ValorantPorting/Maps/Ascent usd=.../Ascent.usda state=<UsdStageState.OPENED_AND_LOADED: 2> saved=True
```

Requires the **USDImporter** plugin. Sub-levels, transforms, instanced meshes, lights and USD materials stay in the
USD scene; UE loads it through its native USD stage. This is **not** a static-mesh bake: gameplay actors, collision
and converted material graphs are not rebuilt as native UE assets. The Ascent export wrote 32 level `.usda` files and
1,737 referenced mesh/material `.usda` files (~198 MB) under the Assets folder; the USD stage resolves them relative
to the root scene, so that folder must stay in place. The stage loaded in 56.5 s and a separate process reload found
exactly one stage actor at `OPENED_AND_LOADED`.

## Fidelity reports

Every export writes `<name>.fidelity.md` next to the manifest. It records part/material/texture/ animation/sound/effect
counts, file counts by kind, missing dependencies, unsupported or metadata-only items, and the exporter's known
approximations (for example flattened ISM, box fallback where source collision is absent, portable material graphs,
experimental additive clips).
The report is generated from the manifest alone, so it can be regenerated:

```text
GoldExport.exe fidelity "<...>.manifest.json"
```

The generated Ascent report lists 1,189 mesh entries, 1,648 material records, 3,855 texture slots, 32 map levels,
3,987 source actors, 2,203 static / 1,613 instanced components, 6,136 instances, 148 lights and 307 override
materials; a separate reload confirmed 8,489 native actors. It also lists the 200 source LODs the glTF writer did
not emit.

## Current limits

- glTF carries geometry, skin weights, skeleton and material slots. It does **not** carry the original Unreal
  material graph, static switches, shader permutations or animation tracks.
- Animation clips are validated for timing and skeleton binding. Native montages/notifies are rebuilt (with the source
  class when present, otherwise `AnimNotify_PlayMontageNotify` + name payload); with the editor plugin, source montage
  section names/next links/times and slot names are native. The per-segment slot layout and root-motion flags on
  montages remain metadata-only. Additive clips use the Blender-side composition only.
- The FBX contains the scene's final composed action, not one file per source PSA. The manifest keeps each source PSA
  path for traceability.
- Re-importing the same manifest replaces its clips in place. Scene imports share the stable
  `/Game/ValorantPorting/Shared` mesh/skeleton library; the single-asset "Send to Unreal" button still uses its own
  asset folder.
- Maps, VFX, sound cues/playback and gameplay data have no Unreal adapter yet.
