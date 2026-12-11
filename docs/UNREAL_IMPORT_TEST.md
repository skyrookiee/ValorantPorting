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
