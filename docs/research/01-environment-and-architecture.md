# Environment, repository and architecture baseline

## Repository state

| Item | Value |
|---|---|
| Working tree at research baseline | `77e8bac` plus the research tooling commit that follows |
| Upstream | `barboncino2901/ValorantPorting` `40405bc` (`1.17.0`) |
| Origin | `skyrvkh/ValorantPorting` |
| Commits ahead of upstream | 127 before the research commit |
| Upstream commits missing locally | 0 |
| Local app version | 1.17.1 |
| Target framework | `net10.0-windows`, WPF |
| CUE4Parse packages | `1.2.2.202612` (CUE4Parse, CUE4Parse-Conversion) |
| .NET SDK | 10.0.301 |
| Python | 3.14.0 |
| Blender | 5.2.2 LTS, build 2026-09-15 |
| UE project | `E:\ValorantPortingUE` (UE 5.8; UE 5.7 also installed) |
| Paks | `F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks` |
| Pak files / size | 70 files / 32.28 GB |

The repository is clean after the audit commits. No user files were overwritten.

## Build baseline

- `dotnet build ValorantPorting.sln -c Release`: **0 errors**, about 6 s.
- App project: **590 unique warning lines**, dominated by `CS8618` (280), `CS8600` (122), `CS8602` (30),
  `CS8604` (24), `CS8625` (20); 16 `NU1903` + 8 `NU1902` advisory lines.
- The solution build prints `CUE4Parse-Natives build failed` because `cmake` is not installed. The NuGet package
  still supplies the native animation decompressor; this is an environment note, not a build error.
- `tests/export` harness builds separately and references the app output. `GoldExport.exe selftest` passes 11/11.
- `.github/workflows/ci.yml` now builds the solution, builds the harness, runs `selftest`, checks Python syntax and
  reports dependency advisories without blocking.

## Architecture map

```text
CUE4Parse provider (paks, IoStore, mappings, AES)
        |
        +--> AssetRegistry.bin -> FAssetData catalog (40,787 entries)
        |
        +--> package header scans -> AssetIndex / AnimationIndex / classscan
        |
        +--> object loading -> ExportData / ExportManifest
                                  |
                                  +--> Blender PSK/PSA + scene JSON + add-on
                                  |
                                  +--> Unreal glTF/FBX + native map scripts (deferred destination)
```

### Core application

- `ValorantPorting/ViewModels/MainViewModel.*`: UI state, export commands, animation list, maps, sounds, finishers,
  scenes/presets.
- `ValorantPorting/ViewModels/AssetHandlerViewModel.cs`: registry-driven Agents, Weapons, Gun Buddies and Flexes.
- `ValorantPorting/Export/AssetCatalog.cs`: normalized registry rules and map-world fallback.
- `ValorantPorting/Export/AnimationCatalog.cs`: registry + path scan + class-index union.
- `ValorantPorting/Export/AnimationMontages.cs`: montage classification, wrappers, sequences, additive detection.
- `ValorantPorting/Export/AnimationPairs.cs`: naming-based FP/TP ↔ gun clip pairing.
- `ValorantPorting/Export/AbilityResolver.cs`: IoStore import graph + ability folder/model resolution.
- `ValorantPorting/Export/ExportData.cs`, `ExportHelpers.cs`: mesh/material/texture/socket extraction.
- `ValorantPorting/Export/ExportManifest.cs`: destination-neutral manifest, fidelity report, dependency summary.
- `ValorantPorting/Export/AssetIndex.cs`: persistent package-header index, graph/plan/closure.
- `ValorantPorting/Export/AnimationIndex.cs`: persistent class-based animation index.
- `ValorantPortingBlender/__init__.py`: importer, attachment, animation, materials, cameras, effects.
- `unreal/`: deferred destination; not part of the Blender-first roadmap.

### Discovery paths

| Catalog | Rule | Count |
|---|---|---:|
| Agents | `CharacterDataAsset`, normalized, `_Core`/AbilityDraft excluded | 30 |
| Weapon skins | `EquippableSkinDataAsset`, normalized | 1,443 |
| Weapon families | `Guns/<category>/<gun>` path grouping | 20 |
| Gun buddies | `EquippableCharmDataAsset`, normalized | 929 |
| Flexes | `TotemDataAsset`, normalized | 24 |
| Abilities | regex on `.../Ability_*/.../(Skelmesh|Staticmesh).uasset` | 100 model files |
| Animations | registry + `/anim` path + finisher regex + class index | 22,927 union |
| Maps | valorant-api map list + `.umap` existence + `MapDataAsset` fallback | 27 API maps, 927 `.umap`, 28 data assets |
| Sounds | `GameSounds.List` | 22,154 |
| Finishers | `FinisherExport.List` source folders | 61 |

### UI tabs

`EAssetType` currently defines Characters, Weapons, Gun Buddies, Abilities, Animations, Maps, Animation Presets,
Sounds, Mesh (hidden placeholder), Flexes and Finishers. `MainView.xaml` has one hidden tab per enum value and a
right-hand detail panel. There is no dedicated Attachments, Chroma/Level, VFX, Material/Texture, Player Card, Spray,
Title or Metadata tab.

## Existing validation assets

- `tests/export`: diagnostic harness with inventory, graph, plan, coverage, classscan, animindex, animstateaudit,
  weaponaudit, tabaudit, agentaudit, charcount/charload, exportaudit, map probes, material/texture probes and
  Blender-scene helpers.
- `tests/blender`: action persistence, event markers, LODs, material switches, scene animation, scene reuse and
  sockets.
- `docs/PLATFORM_AUDIT_2026-12-12.md`: current-state platform audit and fidelity baseline.
- `docs/UNREAL_IMPORT_TEST.md`, `docs/DESTINATION_CAPABILITY_MATRIX.md`: destination evidence, kept for history.

## Architecture observations

- The manifest is a solid destination-neutral contract, but many source relationships are still reconstructed in
  destination-specific code rather than represented in the manifest.
- Discovery is split across registry rules, path regexes and IoStore import graphs. The new `AssetIndex` and
  `AnimationIndex` are the first persistent metadata layers; they are not yet a single shared repository.
- `MainViewModel` remains a large coordinator. A details/inspector model can be added without a full MVVM rewrite.
- Blender communication is JSON over a local socket plus file paths. The add-on performs the actual reconstruction;
  a successful send is not itself proof of a successful import, so validation must inspect Blender state.
- The existing `ReuseExistingArmatures` path is the correct foundation for a unified Blender project.

## Baseline limitations

- No automated Blender tests in CI (Blender is not on the CI runner).
- Live install mode depends on a third-party manifest endpoint that failed DNS during this pass.
- ImageSharp 3.1.12 remains transitive and license-blocked for a local 3.2.x upgrade.
- Full native Unreal export is out of scope for the Blender-first phase.
