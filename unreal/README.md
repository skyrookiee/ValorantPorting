# Unreal destination

The app writes a file package under `Exports/Unreal/<asset>/`:

```text
<asset>.manifest.json
Meshes/.../<mesh>.glb
Meshes/.../Textures/*.png
```

The manifest keeps the source package paths, material paths/parents/blend modes and texture/scalar/vector
parameters that glTF cannot carry. The `.glb` files are binary glTF 2.0 with materials and PNG textures.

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
StaticMesh where applicable, Materials and Textures. It logs `VP_IMPORTED` and `VP_IMPORT_SUMMARY`.

## Animation path (experimental)

`tests/calibration/export_unreal_fbx.py` imports a scene, applies the requested agent/gun PSAs to the existing
armatures, resamples each action to whole frames (Unreal rejects sub-frame lengths), puts every action on an NLA
track and writes **two FBX files** (`*_agent.fbx`, `*_gun.fbx`) so UE does not duplicate the actions onto both
skeletons. Import them with:

```powershell
UnrealEditor-Cmd.exe <project>.uproject -run=pythonscript `
  -script="F:\ValorantPorting\unreal\import_fbx.py" `
  -Fbx="F:\tests\ValorantPorting_UnrealFBX_20261211\Wushu_Vandal_FP_split_agent.fbx" `
  -Destination="/Game/ValorantPorting/AnimTest3" `
  -unattended -nop4 -nosplash
```

UE 5.8 imported the split Wushu FP arms + Standard Vandal with **0 errors / 0 warnings**:
3 FP AnimSequences on `Wushu_Vandal_FP_split_agent_Skeleton` and 2 gun AnimSequences on
`Wushu_Vandal_FP_split_gun_Skeleton` (idle 0.0417 s, reload 2.9583 s, fire 0.3333 s). This path is not yet wired
into the app UI and does not preserve Unreal notifies or montage structure.

## Current limits

- glTF carries geometry, skin weights, skeleton and material slots. It does **not** carry the original Unreal
  material graph, static switches, shader permutations or animation tracks.
- The manifest preserves the source material parameters and texture paths for a later native material pass.
- Animations are currently PSA for Blender; Unreal animation reconstruction needs a separate importer and is not
  claimed complete.
- Maps, VFX, audio and gameplay data have no Unreal adapter yet.
