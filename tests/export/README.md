# Headless export harness (Gold v3 + matrix)

This is a **test tool**, not part of the app build. It references the already-built app DLL and the local game
installation, loads the same `ExportData.Create` path the UI uses, and writes the Blender scene JSON + assets without
opening the WPF app. CUE4Parse stays read-only: the harness only loads packages through the app's provider.

## Build and run

```powershell
dotnet build ValorantPorting/ValorantPorting.csproj -c Release
dotnet build tests/export/GoldExport.csproj -c Release -o ValorantPorting/bin/Release/net10.0-windows
# SkiaSharp native probing: copy the x64 native DLL beside the harness when it isn't already there
Copy-Item -Force ValorantPorting/bin/Release/net10.0-windows/runtimes/win-x64/native/libSkiaSharp.dll ValorantPorting/bin/Release/net10.0-windows/libSkiaSharp.dll
dotnet ValorantPorting/bin/Release/net10.0-windows/GoldExport.dll gold
dotnet ValorantPorting/bin/Release/net10.0-windows/GoldExport.dll matrix
dotnet ValorantPorting/bin/Release/net10.0-windows/GoldExport.dll families
```

`gold` writes `%TEMP%\opencode\gold-export\gold-gun.json` (Primordium Vandal, Gold v3, level 4) and its Assets.
`matrix` writes the agent/gun idle, reload and 78 locomotion scenes to `%TEMP%\opencode\gold-export\matrix`.

`list` and `listall` print package paths from the local install, used to find agent/weapon/chroma assets.

Diagnostics for the Unreal path: `sceneprobe <scene.json>` runs the production `UnrealSceneExport`, `animmetadata
<object path>` prints the extracted animation `AnimationSources`, `dumpanim <object path>` dumps the CUE4Parse
animation fields (and montage notifies/sections/slots), `dumpmesh <object path>` prints mesh LODs/sockets, and
`meshsockets` / `socketprobe` / `lodprobe` exercise socket and LOD export.

## Inputs

- `VALORANT` Paks: `F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks` (hardcoded in `Program.cs`; change it or
  set the app's install path).
- App build: `ValorantPorting/bin/Release/net10.0-windows` (the csproj HintPaths are relative to this repo).
- Mappings/AES: resolved by the app's `CUE4ParseViewModel.Initialize` (local mappings/cached AES), the same path the
  UI uses.
- Matrix animation PSAs: the shared core clips exported in the Tejo fixture
  (`%TEMP%\opencode\tejo-fixture\Assets\...\0575_TP_Core_Idle_*.psa`,
  `...\0363_FP_Core_Rifle_Idle_Pose.psa`). Replace these paths in `Matrix.cs` to use another animation set.

## Consume the output

- `tests/calibration/build_gold_fixture.py` imports `gold-gun.json` into the Gold 1P/3P blends.
- `tests/calibration/run_matrix.py` imports each `matrix\*.json`, hides the unused agent models, measures finger
  contacts, and renders previews.
- Results: `tests/calibration/matrix-results.json` and `F:\tests\Tejo_Primordium_Vandal\Gold_v3\`.

The harness uses the app's own export code; it does not change CUE4Parse or the app source.
