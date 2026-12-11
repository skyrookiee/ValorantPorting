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

This validates geometry, skeleton, skinning, material slots and textures. It does **not** validate the native
Valorant shader graph or animations; those remain partial/none in the capability matrix.
