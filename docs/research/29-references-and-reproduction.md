# References, reproduction and evidence index

This is the navigation and provenance document for the second-pass research. It maps the requested report structure
to the actual files, lists the reproducible commands and evidence artifacts, and records the external references
used.

Documentation-only; no source code was changed in this pass.

## 1. Baseline

| Item | Value |
|---|---|
| Repository | `F:\ValorantPorting` |
| HEAD at second pass | `a7f21fb` (research library commit); source baseline `8e32932` |
| Upstream | `barboncino2901/ValorantPorting` at `40405bc` (`1.17.0`) |
| Origin | `skyrvkh/ValorantPorting` |
| Commits ahead / behind upstream | 136 / 0 |
| Files changed vs upstream | 139 (+22,518 / −368) |
| Local app version | 1.17.1 |
| .NET SDK | 10.0.301 |
| CUE4Parse | 1.2.2.202612 |
| Blender | 5.2.2 LTS |
| Game paks | 70 files / 32.28 GB |
| Pak path | `F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks` |

The second pass adds documents 21–29; the third pass adds documents 30–35 (exact per-tab measurements, final synthesis,
hardcoded-assumption map, per-agent/per-map tables, the Ascent sublevel tree and melee/buddy Blender experiments).
Neither changes source code. Any implementation task referenced here is a future task, not a completed change.

## 2. Requested structure → actual documents

The assignment proposed files 00–29. The library is consolidated; this table is the authoritative mapping.

| Requested topic | Actual document(s) |
|---|---|
| 00 Executive summary | `00-executive-summary.md` |
| 01 Environment and baseline | `01-environment-and-architecture.md`, `14-research-log.md` |
| 02 Repository audit | `01-environment-and-architecture.md`, `19-upstream-and-dependency-analysis.md` |
| 03 Upstream and dependency analysis | `19-upstream-and-dependency-analysis.md` |
| 04 Current architecture | `01-environment-and-architecture.md`, `15-future-unreal-readiness.md` |
| 05 Asset container research | `20-asset-container-and-discovery.md`, `21-deep-pak-inventory-and-uncatalogued-assets.md` |
| 06 Asset coverage matrix | `02-asset-inventory-and-tab-coverage.md`, `21-deep-pak-inventory-and-uncatalogued-assets.md` |
| 07 Asset dependency research | `03-dependencies-and-explicit-relationships.md` |
| 08 Animation discovery | `04-animation-discovery-and-compatibility.md`, `21` |
| 09 Animation compatibility | `04`, `22-agent-ability-animation-graph.md` |
| 10 Agent/weapon synchronization | `03`, `22`, `23-weapon-skins-melee-and-attachments.md` |
| 11 Blender integration audit | `05-blender-integration-and-actions.md`, `26-blender-project-and-action-architecture.md` |
| 12 Blender project architecture | `26` |
| 13 Mesh and skeleton fidelity | `25-mesh-skeleton-texture-material-fidelity.md` |
| 14 Texture and color fidelity | `25` |
| 15 Material and shader research | `06-fidelity-textures-materials-maps-effects.md`, `25` |
| 16 Map reconstruction | `06`, `17-map-animation-research.md` |
| 17 Map animation research | `17`, `21` |
| 18 Abilities, effects and audio | `18-abilities-effects-and-audio.md`, `22` |
| 19 Resource and performance | `28-performance-resource-and-scaling.md` |
| 20 Cache and versioning | `16-cache-and-update-strategy.md`, `28` |
| 21 UI and workflow audit | `07-ui-workflow-and-scaling.md`, `12-tab-requirements.md`, `24-tab-field-matrix.md` |
| 22 Security and reliability | `08-experiments-validation-security.md`, `27-reliability-security-and-validation.md` |
| 23 Experiment results | `08`, `14-research-log.md`, `22`, `26` |
| 24 Validation and testing | `08`, `25`, `27` |
| 25 Architectural recommendations | `09-recommendations-and-roadmap.md`, `13-master-roadmap.md` |
| 26 Prioritized roadmap | `13-master-roadmap.md` |
| 27 Future Unreal readiness | `15-future-unreal-readiness.md` |
| 28 Known limitations | `10-limitations-and-references.md`, `21`, `28` |
| 29 Research references | this document |
| Exact per-tab catalog counts | `30-complete-catalog-measurements.md` |
| Final synthesis / 20 core questions | `31-final-audit-report.md` |
| Hardcoded assumptions | `32-hardcoded-assumptions-and-source-replacements.md` |
| Per-agent and per-map coverage | `33-per-agent-and-map-coverage.md` |
| Ascent sublevel tree | `34-ascent-sublevel-tree.md` |
| Melee/buddy Blender experiments | `35-melee-and-buddy-blender-experiments.md` |

## 3. Evidence artifacts

All research artifacts are local under:

```text
C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\
C:\Users\WH04M1\AppData\Local\Temp\opencode\anim-inventory\
```

They are not committed and may be regenerated. Key files:

| Artifact | What it proves |
|---|---|
| `classscan-all.json` | 293,283 packages / 368,434 assets / 74,724 classes / 0 failures |
| `classscan-Ability_.json` | 14,684 ability packages / 17,982 assets / 8,767 animations / 169 classes / 174 DataTables |
| `classscan-Equippables_Guns_Attachments_.json` | 11,929 attachment packages / 15,118 assets / 3,816 textures |
| `classscan-Equippables_Melee_.json` | 25,895 melee packages / 32,601 assets / 3,236 animations |
| `classscan-Finisher.json` | 7,562 finisher packages / 7,851 assets / 718 particles |
| `classscan-Equippables_Buddies_.json` | 13,147 buddy packages / 17,909 assets / 40 animations |
| `classscan-Equippables_Totems_.json` | 1,270 totem packages / 1,503 assets / 302 animations |
| `animindex.json` | 21,886 class-indexed animations; 104 outside `/anim` |
| `animation-index.json` | Full cached animation index |
| `animstateaudit.json` | 30 agents / 211 explicit face/lower-body refs / 0 missing |
| `weaponaudit.json` | 20 families / 561 explicit refs / 2 null / 0 missing |
| `animrelations.json` | Wushu + Hellfire 10 + 26 slots / 0 missing |
| `animrelations-melee.txt` | Representative Melee Nexus 29 slots / 0 missing |
| `skins.tsv` | 1,443 skins / 2,754 array entries / 3,000 array entries / 0 errors; resolved 2,746/2,997 |
| `deepprobe/out/abilities.json` | 178 ability objects / 130 roots / 2,098 slots / 8,750 catalog anims |
| `deepprobe/out/melee.json` | 180 melee skins / 29 slots each / 5,220 refs / 0 missing |
| `deepprobe/out/skins.json` | 2,746 resolved levels / 2,997 resolved chromas / override counts |
| `deepprobe/out/buddies.json` | 929 buddies / 1 level / 238 anim refs / 42 idle FX / 30 fire FX |
| `deepprobe/out/totems.json` | 24 flexes / 8 with maps / 39 slots / 282 anims |
| `deepprobe/out/maps.json` | 28 maps / 915 umaps / 853 BuiltData / 585 ubulk |
| `deepprobe/out/finishers.json` | 61 folders / 34 with models / 27 effect-only / 65 model instances |
| `census.log` | Skin CDO census and family split |
| `search-ability-paths.txt` | 14,999 ability file paths / folder census |
| `search-misc.txt` | Melee/buddy/totem/attachment paths |
| `search-ascent.txt` | 43 Ascent sublevels / 40 BuiltData / 25 ubulk |
| `dump-agent-wushu.txt` | Agent primary asset fields |
| `dump-agent-uidata.txt` | Agent UIData abilities/tags/colors |
| `dump-agent-bp-wushu.txt` | `StartingEquippableClasses` |
| `dump-ability-wushu.txt` | Ability primary asset fields |
| `dump-uidata-wushu.txt` | Ability name/description/icon |
| `dump-abilitybp-wushu.txt` | Ability `CharacterAnims*`, slot, FXC |
| `dump-skin-ak.txt` | Skin levels/chromas/theme/tier/wallpaper/UUID |
| `dump-skin-levels.txt` | Level SkinAttachment/UIData/video/FXC |
| `dump-skin-lv1-skin.txt` | Per-level models/materials/effects/buddy mount |
| `dump-charm-totem.txt` | Buddy/flex primary asset fields |
| `dump-charm-attachment.txt` | Buddy mesh/animation/FXC |
| `dump-map-ascent.txt` | Map ID/URL/UIData/mode tags/UUID |
| `dump-map-uidata.txt` | Map name/description/coordinates/minimap transform |
| `dumpmesh-wushu-cmd.txt` | 3 LODs / 2 UV sets / 294 bones / socket |
| `dumpmesh-wushu.txt` | `bHasVertexColors=True`; no morph property |
| `texprobe-wushu.txt` | 12 mips; top PNG 3,085,066 bytes |
| `matdump-ak-hellfire.txt` | 8 textures / 8 scalars / 1 vector / 0 switches |
| `animinventory.log` | 22,721 names; FP 2,046/3,465; TP 95/297; 3,936 unresolved action pairs |
| `graph-Characters_Wushu.json` | 694 packages / 849 assets / 4,955 edges / 5 cycles |
| `inventory.json` | Registry types and normalized counts |
| `tabaudit.json` | First-pass tab counts |

## 4. Source code references

| Area | File / symbol |
|---|---|
| Catalog rules | `ValorantPorting/Export/AssetCatalog.cs` |
| Animation catalog | `ValorantPorting/Export/AnimationCatalog.cs` |
| Animation index | `ValorantPorting/Export/AnimationIndex.cs` |
| Explicit relationships | `ValorantPorting/Export/AnimationRelationships.cs` |
| Name-based pairing | `ValorantPorting/Export/AnimationPairs.cs` |
| Montage classification | `ValorantPorting/Export/AnimationMontages.cs` |
| Ability resolver | `ValorantPorting/Export/AbilityResolver.cs` |
| Finisher discovery | `ValorantPorting/Export/FinisherExport.cs` |
| Material/texture export | `ValorantPorting/Export/ExportHelpers.cs` |
| Manifest/fidelity | `ValorantPorting/Export/ExportManifest.cs` |
| Map export | `ValorantPorting/Export/MapExport.cs`, `Unreal/UnrealMapExport.cs` |
| Blender send | `ValorantPorting/Services/Export/BlenderService.cs` |
| Socket base | `ValorantPorting/Services/Export/SocketServiceBase.cs` |
| Selection listener | `ValorantPorting/Services/BlenderSelectionListener.cs` |
| Updater | `ValorantPorting/Services/UpdateService.cs` |
| Names/API | `ValorantPorting/Services/Endpoints/ValorantNames.cs` |
| Main UI/view model | `ValorantPorting/Views/MainView.xaml`, `ViewModels/MainViewModel*.cs` |
| Add-on | `ValorantPortingBlender/__init__.py`, `valorant_psk_psa_b5.py`, `valorant_shaders.py` |
| Harness | `tests/export/Program.cs`, `tests/export/Matrix.cs` |
| Blender tests | `tests/blender/test_action_persistence.py`, `test_animset_scene.py`, `test_scene_reuse.py`, `test_lods.py`, `test_sockets.py`, `test_event_markers.py` |

## 5. External references

### Parsing and conversion

- CUE4Parse: <https://github.com/FortniteDataminers/CUE4Parse>
- CUE4Parse-Conversion: same repository (`CUE4Parse-Conversion` project)
- Unreal Engine asset documentation: <https://dev.epicgames.com/documentation/en-us/unreal-engine>
- Unreal Engine animation: <https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-in-unreal-engine>

### Blender

- Actions: <https://docs.blender.org/manual/en/latest/animation/actions.html>
- Action API: <https://docs.blender.org/api/current/bpy.types.Action.html>
- NLA: <https://docs.blender.org/manual/en/latest/editors/nla/index.html>
- Scenes: <https://docs.blender.org/manual/en/latest/scene_layout/scene/index.html>
- Linked libraries: <https://docs.blender.org/manual/en/latest/files/linked_libraries/index.html>
- Asset Browser: <https://docs.blender.org/manual/en/latest/asset_browser.html>
- Python API: <https://docs.blender.org/api/current/>

### Audio, USD and dependencies

- vgmstream: <https://github.com/vgmstream/vgmstream>
- OpenUSD: <https://openusd.org/>
- ImageSharp advisory: <https://github.com/advisories/GHSA-v76p-62qx-wwq2>
- .NET: <https://dotnet.microsoft.com/>
- Newtonsoft.Json: <https://www.newtonsoft.com/json>
- SkiaSharp: <https://github.com/mono/SkiaSharp>

### Blender add-on PSK/PSA

The repository's add-on contains its own PSK/PSA reader (`valorant_psk_psa_b5.py`) with support for `VTXW`,
`EXTRAUVS`, `VERTEXCOLOR`, `MRPHINFO`/`MRPHDATA`, weights and material chunks. This is the primary reference for what
the Blender path can preserve; it should be tested against the CUE4Parse ActorX writer whenever either changes.

## 6. Glossary

| Term | Meaning |
|---|---|
| Pak / IoStore | Unreal container formats (`.pak`, `.utoc`, `.ucas`) |
| Package | Unreal `.uasset`/`.umap` file |
| Export | Top-level object inside a package |
| CDO | Class Default Object; the default instance of a Blueprint class |
| UIData | Game data asset holding display name/icon/description |
| Primary asset | Asset registry entry with a `PrimaryAssetType` |
| PSK/PSA | ActorX mesh/animation interchange formats |
| Action | Blender animation data block |
| Action slot | Blender 4.4+/5.x mechanism identifying the ID type an Action targets |
| NLA | Non-Linear Animation; Blender's strip/track system |
| Montage | Unreal animation container with sections/slots/segments |
| Additive | Animation that applies a delta on top of a base pose |
| ISM | Instanced Static Mesh |
| FXC | Unreal Blueprint effect actor used by Valorant |
| BuildData / `_BuiltData` | Cooked baked-lighting registry assets |
| Explicit slot | A named `TMap` entry in the source asset, e.g. `IdleBaseAnimSlot1P` |
| Name-only pair | A pairing inferred from filenames, not a source reference |
| Fidelity class | Exact / numerically equivalent / structurally equivalent / visual approximation / partial / metadata-only / unsupported |

## 7. Reproduction commands

```powershell
$exe = "F:\ValorantPorting\ValorantPorting\bin\Release\net10.0-windows\GoldExport.exe"
$out = "C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export"

# Global inventory
& $exe classscan 0 | Tee-Object "$out\classscan-all.log"
& $exe inventory
& $exe tabaudit
& $exe census

# Animations
& $exe animindex
& $exe animstateaudit
& $exe weaponaudit
& $exe animrelations Wushu Hellfire
& $exe animrelations Wushu Melee_Nexus
& $exe animinventory

# Family inventories
& $exe classscan 0 "Ability_"
& $exe classscan 0 "Equippables/Guns/Attachments/"
& $exe classscan 0 "Equippables/Melee/"
& $exe classscan 0 "Finisher"
& $exe classscan 0 "Equippables/Buddies/"
& $exe classscan 0 "Equippables/Totems/"

# Object dumps
& $exe dumpasset "/Game/Characters/Wushu/Wushu_PrimaryAsset.Wushu_PrimaryAsset_C"
& $exe dumpasset "/Game/Characters/Wushu/Wushu_UIData.Wushu_UIData_C"
& $exe dumpasset "/Game/Characters/Wushu/Wushu_PC.Wushu_PC_C"
& $exe dumpasset "/Game/Characters/Wushu/S0/Ability_E/AbilityPrimaryAsset_Wushu_E.AbilityPrimaryAsset_Wushu_E_C"
& $exe dumpasset "/Game/Characters/Wushu/S0/Ability_E/Ability_Wushu_E_Dash.Ability_Wushu_E_Dash_C"
& $exe dumpasset "/Game/Equippables/Guns/Rifles/AK/Hellfire/AK_Hellfire_PrimaryAsset.AK_Hellfire_PrimaryAsset_C"
& $exe dumpasset "/Game/Equippables/Guns/Rifles/AK/Hellfire/Levels/AK_Hellfire_Lv1_Skin.AK_Hellfire_Lv1_Skin_C"
& $exe dumpasset "/Game/Equippables/Buddies/Afterglow/GunBuddy_Afterglow_Lv1_PrimaryAsset.GunBuddy_Afterglow_Lv1_PrimaryAsset_C"
& $exe dumpasset "/Game/Equippables/Buddies/Afterglow/Gunbuddy_Attachment_Afterglow.Gunbuddy_Attachment_Afterglow_C"
& $exe dumpasset "/Game/Equippables/Totems/Airhorn/Equippable_Airhorn_Totem.Equippable_Airhorn_Totem_C"
& $exe dumpasset "/Game/Maps/Ascent/Ascent_PrimaryAsset.Ascent_PrimaryAsset_C"
& $exe dumpasset "/Game/Maps/Ascent/Ascent_UIData.Ascent_UIData_C"

# Mesh/texture/material probes
& $exe dumpmesh "/Game/Characters/Wushu/S0/3P/Models/TP_Wushu_S0_Skelmesh.TP_Wushu_S0_Skelmesh"
& $exe texprobe "ShooterGame/Content/Characters/Wushu/S0/3P/Materials/TP_Wushu_S0_DF.TP_Wushu_S0_DF"
& $exe matdump "/Game/Equippables/Guns/Rifles/AK/Hellfire/Materials/AK_Hellfire_MI.AK_Hellfire_MI"

# Path searches
& $exe search "Ability_"
& $exe search "/Maps/Ascent/"
& $exe search "Equippables/Melee" "Equippables/Buddies" "Equippables/Totems"
```

Set `VALORANT_PAKS` to override the pak root and `VALORANT_PORTING_AUDIT_OUT` to override the output folder.

## 8. Known limitations of this pass

- Full 7,186-export and full Ascent native reload were not re-run on the latest HEAD.
- Melee slot coverage is complete: 180 skins × 29 slots = 5,220 refs, 0 missing (third pass).
- Ability `CharacterAnims*` coverage is complete at the root level: 109/130 roots with maps, 2,098 slots (third
  pass); per-ability map validation against the catalog still needs a loader test.
- Attachment permutation counts per skin/chroma were not enumerated.
- Morph target loss is documented as a code path; the number of source meshes with non-empty morph targets is not
  measured.
- Baked lighting is present but no reconstruction experiment was run.
- No numerical geometry/texture/material comparison was performed.
- Blender tests are manual; CI has no Blender runner.
- Live manifest endpoint failed DNS; local install mode remains the validated path.
- ImageSharp 3.1.12 advisory remains blocked by CUE4Parse-Conversion's exact pin and 3.2.x licensing.

## 9. Documentation hygiene

- No source code was edited in the second pass.
- Research artifacts live outside the repository.
- The working tree is committed after the documentation pass; no Blender projects are modified.
- Counts in documents 00–20 are superseded by 21–28 where they differ; the newer documents state the corrected
  number and the method.
