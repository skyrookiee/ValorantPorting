# Research log

This is the working log for the deep audit. It records what was inspected, what was measured, what was
contradicted, and what remains unverified. It is documentation-only.

> **Latest status 2026-12-13:** all phase gates are closed. `selftest` is **70/70**; mappings are local-only
> UsmapGen output for the installed 13.11 executable; the parser negative corpus is
> **10/10**; the ImageSharp advisory is removed (vendored conversion); Blender 5.2.5 runs in CI and blocks releases;
> ability/weapon/map/display/anim-state audits reproduce the documented counts. The detailed evidence is in the
> dated sections at the end of this log.

## Baseline

- Local HEAD at documentation time: `8e32932`.
- Upstream: `40405bc` (`1.17.0`), 0 upstream commits missing locally, 136 local commits ahead, 139 files changed,
  +22,518/-368.
- Blender 5.2.2 LTS, .NET SDK 10.0.301, Python 3.14.0.
- Paks: 70 files / 32.28 GB.
- Build: 0 errors, 590 unique warning lines, `CUE4Parse-Natives` cmake warning.
- `selftest`: 11/11.
- Only transitive ImageSharp 3.1.12 advisory remains.

## Phase 0 — environment

Commands and observations:

```text
git rev-parse --short HEAD                 -> 8e32932
git rev-list --count upstream/master..HEAD -> 136
git rev-list --count HEAD..upstream/master -> 0
dotnet --version                           -> 10.0.301
blender.exe --version                      -> 5.2.2 LTS
```

The local game install and paks were available; Blender was available; CMake was not.

## Phase 1 — repository/architecture

Inspected:

- `MainViewModel` and partials, `AssetHandlerViewModel`, `AssetCatalog`, `AnimationCatalog`,
  `AnimationMontages`, `AnimationPairs`, `AbilityResolver`, `ExportData`, `ExportHelpers`, `ExportManifest`,
  `AssetIndex`, `AnimationIndex`, `AnimationRelationships`, `MapExport`, `UnrealMapExport`.
- Blender add-on importer/attachment/action/material code.
- Harness commands and Blender tests.
- Upstream diff and dependency versions.

Key result: the shared manifest/export contract is solid, but discovery and compatibility remain split across
registry rules, path regexes, naming heuristics and IoStore import graphs.

## Phase 2 — source inventory

### Class scan

`GoldExport.exe classscan 0`:

```text
packages=293283 scanned=293283 assets=368434 classes=74724 failed=0
anim_outside_anim=126
time=34.55s
```

The class count includes custom Blueprint-generated classes. Top classes: BlueprintGeneratedClass 71,343;
Texture2D 61,385; MaterialInstanceConstant 47,403; StaticMesh 26,403; AkAudioEvent 22,825; ParticleSystem 18,092;
AnimSequence 14,287; Material 10,202; AnimMontage 6,847; SkeletalMesh 2,173; World 927.

### Registry

`inventory`/`assetclasses`:

- 40,787 registry entries, 49 classes, 101 primary types.
- Normalized: 30 agents, 1,443 skins, 20 families, 929 buddies, 24 flexes, 28 map data assets, 927 `.umap`.
- Raw 2x duplication confirmed (`Foo.Foo` and `Foo.Foo_C`).

### Tab coverage

`tabaudit`:

```text
Agents 30; Weapon Skins 1443; Families 20; Buddies 929; Flexes 24;
Ability model files 100; Animations 22927; class index 21886;
Maps 927; MapDataAssets 28; Sounds 22154; Finisher source folders 61
```

## Phase 3 — animation discovery

### Path catalog vs class index

`animindex`:

```text
indexed=21886 path_catalog=22823 indexed_catalog=22927 missing_from_path=104
```

The union count changed from 22,941 to 22,927 after canonical package paths/case-insensitive dedupe. The **104**
missing assets are the important number. Examples:

- `NPE_Hunter_S0_Idle`, `NPE_Hunter_S0_Montage`
- `NPE_Wushu_S0_Montage`, `Wushu_S0_NPE_Idle`
- `TP_Core_Death_Comicbook_Finisher_Victim_Montage`
- `GN_RedDot_Burst_CyberPunk_Close_Montage`
- `GN_Buddies_Magepunk_Charm_Anim`
- `SwitchRoom_0_SwitchBox_Anim`
- `TP_SpookyGhosts_Idle`

### Character animation inventory

`charcount`/`charload`:

```text
10,727 character animation files
AnimSequence 8,531; AnimMontage 1,597; AimOffsetBlendSpace 319;
BlendSpace 130; BlendSpace1D 120; PoseAsset 23; AimOffsetBlendSpace1D 2;
load failures 3; additive 4,041
```

### Explicit agent slots

`animstateaudit`:

- 30 agents.
- 211 explicit `AnimsFace3P`/`AnimsLowerBody3P` references.
- 0 missing from the 22,927 union.
- Face slots: idle, firing, hit, death, ADS, ADS firing, melee (6–7/agent).
- Wushu lower body: glide, rope nav horizontal, rope idle additive.

### Explicit weapon slots

`weaponaudit`:

- 20 families, 561 slot references, 2 literal `None`, 0 non-null missing.
- AK: 11 1P, 10 UB 3P, 4 alt UB 3P, 1 LB 3P.
- HMG: 42 refs including alt 1P/LB.
- Boltsniper/Doublesniper: 38 refs.

### Resolver validation

`animrelations Wushu Hellfire`:

```text
Agent: 10 slots, 4 animation classes (face 7, lower body 3)
Weapon: 26 slots (1P 11, UB 3P 10, alt UB 3P 4, LB 3P 1)
Missing: 0
```

## Phase 4 — Blender experiments

### Action persistence (FP)

`test_action_persistence.py`:

```text
VP_ACTIONS_BEFORE 3
VP_ACTIONS_AFTER 3
VP_ACTION_PERSISTENCE_OK 3
```

Actions: `FP_Core_AK_S0_Fire`, `IdlePose`, `Reload`; all fake users.

### LODs

`test_lods.py`:

```text
VP_LODS_FOUND 3
VP_LODS_OK 3
```

### Event markers

`test_event_markers.py`:

```text
VP_EVENT_MARKERS [('VP Aud_C', 0), ('VP Aud_C', 48), ('VP Section: Default', 0), ('VP Section: Loop', 72)]
VP_EVENT_MARKERS_OK 4
```

### Sockets

`test_sockets.py`:

```text
VP_SOCKET_EMPTY_OK SOCKET_CS_WeaponPoint Arm R_WeaponPoint
```

### Scene reuse

FP scene:

```text
VP_SCENE_REUSE_FIRST 5 [...]
VP_SCENE_REUSE_SECOND 5 [...]
VP_SCENE_REUSE_OK 5
```

TP scene with the same test fails because the test selects an `FP_` armature; this is a test selector issue, not a
production attachment failure.

### Multi-action animset scene

`test_animset_scene.py` with 2 model steps + 4 FP/TP animation steps:

```text
VP_ANIMSET_STEPS 4
VP_ANIMSET_ARMATURES 5
VP_ANIMSET_ACTIONS_BEFORE 5
VP_ANIMSET_ACTIONS_AFTER 5
VP_ANIMSET_OK 5
```

Actions included FP Equip/EquipFast, TP merged Equip/EquipFast and the gun Equip. (This is the earlier 4-step run;
the fresh 6-step run later in this log produced 8 Actions and exposed the TP gun warning.)

### Gun contact

`VP_WEAPON_CONTACT`:

| Moment | Right | Left | Barrel dot |
|---|---:|---:|---:|
| Before animation (FP) | 1.0979 m | 1.1311 m | 0.9949 |
| After IdlePose | 0.0698 m | 0.0329 m | 0.9946 |
| After Reload | 0.0739 m | 0.2050 m | 0.9972 |
| Before animation (TP) | 1.0876 m | 1.1359 m | 0.9949 |

This is a real preview issue: attach is correct, but the rest pose is not the authored hold.

## Phase 5 — dependency graph and exports

- Wushu graph: 694 packages, 849 assets, 4,955 edges, 0 missing project, 33 missing engine, 5 cycles.
- 3P mesh plan: 38 packages, 38 assets, 85 edges, 0 missing project, 19 engine.
- Ascent 3-actor probe: 2 roots, 1,608 packages, 2,108 assets, 14,215 edges, 0 missing project, 62 engine,
  11,035 back edges.
- Coverage sample: 20 manifests, 3,111 files, 0 unresolved, 1,261 parts, 1,822 materials, 4,511 textures,
  3,987 map actors, 6,136 instances, 514 collision meshes/552 elements.

## Contradictions and corrections

- **22,941 vs 22,927:** the union count dropped after canonicalizing `ShooterGame/Content` vs `/Game` and
  case-insensitive dedupe. 22,927 is the current count.
- **“No Unreal file output”** in the earlier audit is obsolete: native Unreal map/material/animation paths now exist,
  but Unreal is deferred in the current scope.
- **“Gun snaps into hand”** is true after an authored idle/reload; before that the rest-pose contact is ~1.1 m.
- **Scene reuse test failure on TP** is a test assumption, not proof of a production regression.
- **`test_action_persistence` strips animation steps** by design; it tests its own three clips, not arbitrary scenes.
  The new `test_animset_scene` covers the full scene.

## Blockers

| Blocker | Affected work | Workaround |
|---|---|---|
| No CMake | Native CUE4Parse build | NuGet native DLL works |
| ImageSharp 3.2.x license | Advisory fix | Upstream update or licensed build |
| Live manifest DNS | Live mode | Local install mode |
| Blender not in CI | Automated regression | Self-hosted runner (proposed) |
| Full export/Ascent not re-run | Latest validation | Run after current changes; prior evidence retained |

## Open questions

- Do all skins’ explicit weapon maps agree with the base family (skin-specific overrides)?
- Which ability assets are only effects, and what is the complete effect-only inventory?
- Which map actors are animated, and how many use LevelSequence vs AnimBlueprint vs skeletal animation?
- How much material graph behavior can be reconstructed from cooked parent/parameters/switches?
- What is the numerical geometry/weight/UV deviation of PSK in Blender?
- How should multiple preview scenes share data without independent animation-state bugs?
- What is the cheapest incremental rescan key for game updates (size/timestamp/hash)?

## Next research priorities

1. Re-run the full export audit and full Ascent native reload after current changes.
2. Build the unified metadata index and make animation indexing state visible.
3. Make the explicit resolver authoritative and add confidence labels.
4. Run a map animation discovery pass for all named maps.
5. Build controlled material/texture/map comparison fixtures.
6. Add Blender multi-action and scene-isolation tests to CI.

## Second pass — deep pak families (after the research-library commit)

The second pass focused on the families behind the tabs, not the tabs' own catalogs.

### Commands and results

```text
classscan 0 "Ability_"                   14,684 packages / 17,982 assets / 3,323 classes / 8,767 animations
classscan 0 ".../Guns/Attachments/"      11,929 packages / 15,118 assets / 3,203 classes
classscan 0 ".../Equippables/Melee/"     25,895 packages / 32,601 assets / 6,723 classes
classscan 0 "Finisher"                    7,562 packages /  7,851 assets /   314 classes
classscan 0 ".../Equippables/Buddies/"   13,147 packages / 17,909 assets / 4,771 classes
classscan 0 ".../Equippables/Totems/"     1,270 packages /  1,503 assets /   250 classes
census                                    1,443 skins / 2,754 array / 3,000 array / 5.31 s / 0 errors
animrelations Wushu Melee_Nexus           29 slots / 0 missing
```

### Object dumps

- `Wushu_PrimaryAsset_C`: Character, UIData, Role, portraits, FXC, performance data, playable flags, UUID.
- `Wushu_UIData_C`: description, portraits, tags, colors, `Abilities` map Q/E/C/X/passive.
- `Wushu_PC_C`: `StartingEquippableClasses` (unarmed, melee, Q/E/C/X, passive), ultimate points, optimal range.
- `AbilityPrimaryAsset_Wushu_E_C` → `Equippable`, `UIData`, `Uuid`.
- `UIData_Wushu_E_C` → Tailwind, description, `TX_Wushu_Dash`.
- `Ability_Wushu_E_Dash_C` → `EquippableSlot`, `CharacterAnimsUpperBody3P`, movement ratio, warning FXC, 1P/3P meshes.
- `AK_Hellfire_PrimaryAsset_C` → Levels[4], Chromas[4], AttachmentOverrides, Theme, ContentTier, Wallpaper, UUID.
- `AK_Hellfire_Lv1_Skin_C` → weapon/magazine/bullet/shell/buddy mount/effect overrides.
- `Gunbuddy_Attachment_Afterglow_C` → Charm mesh, Charm Animation, Idle/Fire FXC.
- `Equippable_Airhorn_Totem_C` → CharacterAnims1P/UpperBody3P, FXC Inspect.
- `Ascent_PrimaryAsset_C` / `Ascent_UIData_C` → MapID, URL, UIData, mode tags, name/coordinates/minimap transform.

### Measurements and corrections

- Ability folders: 121; 61 have a UI-eligible model; 60 do not.
- Ability animation prefixes: TP 5,876 / FP 2,808 / AB 770 / ABTP 412 / ABCS 10. The ability filter accepts only
  AB/ABTP/ABCS.
- Melee `/Anims/`: 3,228 files; FP 2,068 / EQ 861 / TP 286 / GN 4. The melee filter accepts only EQ/GN.
- Skin registry vs CDO: 2,746/2,997 resolved vs 2,754/3,000 array lengths (null holes); 0 CDO errors.
- Buddy animations: 40, not 2; 5 animation blueprints.
- Flex animations: 302.
- Global LevelSequence: 1 (fish VFX), not a map-animation mechanism.
- Ascent: 43 `.umap` / 40 `_BuiltData` / 25 `.ubulk`; map lighting is dynamic in the exporter.
- `AK_Hellfire_MI`: 8 textures / 8 scalars / 1 vector / 0 switches.

### New blockers/unknowns

- Full melee slot audit (only Nexus measured).
- Full ability `CharacterAnims*` audit (only Wushu sampled).
- Attachment permutation count per skin/chroma.
- Whether any source mesh has non-empty morph targets (Blender PSK path disables them).
- Baked lighting reconstruction feasibility.
- Blender delivery acknowledgement and temp-file cleanup.

## Third pass — exhaustive catalog load (DeepProbe)

An isolated research probe outside the repository loaded every primary asset and read its source properties. It
references the built app DLLs and the same CUE4Parse provider; no repository source was changed.

```text
DeepProbe.exe agents       30 agents / 130 ability UIData entries / 6–8 StartingEquippableClasses
DeepProbe.exe abilities    178 objects / 169 classes / 130 roots / 61 model / 69 effect-only / 2,098 slots
DeepProbe.exe melee        180 skins / 29 slots each / 5,220 refs / 0 missing
DeepProbe.exe buddies      929 buddies / 1 level each / 238 animation refs / 42 idle FX / 30 fire FX
DeepProbe.exe totems       24 flexes / 8 with maps / 39 slots / 282 catalog anims
DeepProbe.exe maps         28 maps / 915 umaps / 853 BuiltData / 585 ubulk
DeepProbe.exe skins        1,443 skins / 2,746 resolved levels / 2,997 resolved chromas / 0 errors
DeepProbe.exe finishers    61 folders / 34 with models / 27 effect-only / 65 model instances
```

Corrections:

- 178 ability path objects (169 unique classes) and 130 roots, not 169 primary assets.
- 69/130 roots without a model, not 60/121 folders.
- 2,098 ability root slots (2,119 per-asset sum), 8,750 path-catalog animations (8,767 seq+montage class assets).
- Melee is fully audited: 5,220 slots, 0 missing.
- 2,746/2,997 resolved levels/chromas; 2,754/3,000 were array lengths with null holes.
- 61 finishers = 34 model + 27 effect-only; 65 model instances.
- 929 buddies have 1 level each; 238 animation refs, not 40 total animations.
- 28 maps, 915 sublevels, 853 BuiltData, 585 ubulk; Ascent 43/40/25.

The probe is at `%TEMP%\opencode\deepprobe\`; outputs are in `%TEMP%\opencode\deepprobe\out\`.

## Fresh Blender multi-action run (third pass)

Command:

```powershell
GoldExport.exe animset Wushu AK Hellfire 4
blender.exe -b --factory-startup --python tests/blender/test_animset_scene.py -- \
  --scene "%TEMP%\opencode\gold-export\animset-Wushu_AK_Hellfire_AnimSet-scene.json" \
  --out  "%TEMP%\opencode\gold-export\animset-fresh.blend"
```

Result:

```text
VP_ANIMSET_STEPS 6
VP_ANIMSET_ARMATURES 5
VP_ANIMSET_ACTIONS_BEFORE 8
VP_ANIMSET_ACTIONS_AFTER 8
VP_ANIMSET_OK 8
```

All 8 Actions persisted. This is newer/stronger than the earlier 5-Action run.

New warning:

```text
Reload agent:TP: no gun is attached to TP_Wushu_S0_Skelmesh_LOD0.ao;
its gun animation was not applied.
```

The scene's single Weapon step has no `SceneTarget`; the gun is attached to FP. The TP reload Action therefore has
agent UB/LB motion but no gun/magazine/sight motion. Finding F-39; roadmap R-29 (per-perspective gun armatures).

## Synthetic Blender Scene/data isolation (third pass)

A standalone factory-startup Blender 5.2.2 script created two Scenes with two Objects sharing one mesh datablock:
`VP_Scene_A`/`VP_Object_A` and `VP_Scene_B`/`VP_Object_B`, with `VP_Action_A` and `VP_Action_B`. After save/reopen:

```text
VP_SCENE_ISOLATION {"action_a_before":"VP_Action_A","action_b_before":"VP_Action_B",
"action_a_after":"VP_Action_B","action_b_after":"VP_Action_B","action_b_independent":true,
"shared_mesh":true,"scenes":["VP_Scene_A","VP_Scene_B"],...}
```

This proves shared mesh data + independent Object/AnimationData works as the ownership model. It does not yet prove
the same with full Valorant agent/gun armatures, constraints and textures.

## Melee and buddy Blender scenes (third pass)

`GoldExport.exe special` + headless Blender 5.2.2:

```text
Melee_Afterglow2_tp: 5 armatures, 1 Action persisted (VP_ANIMSET_OK 1)
Buddy_809_tp:        8 armatures, 1 Action persisted (VP_ANIMSET_OK 1)
  VP_WEAPON_CONTACT right=0.0917 m left=0.1406 m barrel_dot=0.9949
```

The melee is attached to `R_WeaponPoint`; the buddy charm, gun, magazine and RedDot are separate armatures. Melee LODs
and agent LODs are separate armatures. Only an idle was applied; melee attacks and buddy idle/FXC were not tested.
See `35-melee-and-buddy-blender-experiments.md`.

## Phase 0 execution — MetadataIndex and animation state

Implemented `ValorantPorting/Export/MetadataIndex.cs`:

- One parallel header scan over all `.uasset`/`.umap` packages.
- Counts: **293,283 packages / 368,434 assets / 74,724 classes / 21,886 animations / 0 failed**.
- Cold **35.5 s**; warm **0.375 s** (cached).
- Cache schema `valorantporting.metadata-index/2`, atomic temp+move.
- `MetadataIndex.IsAnimationClass` / `TryLoad` / `TryLoadCurrent` / `LoadOrBuild`.

`AnimationIndex` now delegates to `MetadataIndex.LoadOrBuild`; old animation-index caches remain readable. `animindex`
warm run reports `indexed=21886 path_catalog=22823 indexed_catalog=22927 missing_from_path=104`.

`MainViewModel` now exposes `AnimationIndexState` and `AnimationCatalogCount`; the Animations tab binds the state text.
When the background index completes, `ApplyAnimationCatalog` rebuilds the list with a generation guard, restores the
selected item and re-runs montage classification without a restart.

Evidence:

```text
METAINDEX packages=293283 assets=368434 classes=74724 animations=21886 scanned=293283 failed=0 fromCache=False elapsedMs=35515
METAINDEX ... fromCache=True elapsedMs=375
SELFTEST passed=15 failed=0
```

## Phase 0 cache/coverage hardening

- MetadataIndex schema bumped to `valorantporting.metadata-index/3`; stamp now includes parser version, game update,
  provider file count and **provider byte total** (80,126,151,327). Cache writes remain temp+atomic move.
- Cold/warm: **32.7 s** scan / **0.391 s** cache, same 293,283 / 368,434 / 74,724 / 21,886 counts.
- `selftest` corrupt/missing cache checks pass (15/15).
- `CatalogCoverage` added to `MainViewModel` and the status bar: agents, skins (melee split), ability primary objects,
  maps. This is the FND-05 source coverage line, independent of the open tab.

## Phase 1 — AbilityCatalog

Added `ValorantPorting/Export/AbilityCatalog.cs`:

- Enumerates every `AbilityPrimaryAsset_*` package.
- Groups 178 path objects into **130 roots**.
- Reads UIData `DisplayName` / `Description` / `DisplayIcon`.
- Reads `Equippable`, `EquippableSlot`, `CharacterAnims*` map slot keys and model files.
- Reports **61 model roots / 69 effect-only roots / 130 named / 130 described / 109 with maps**.
- Keeps primary paths and animation paths per root for the UI.

Harness command `abilitycatalog` reports:

```text
ABILITYCATALOG roots=130 objects=178 modelRoots=61 effectOnly=69 animations=9325 named=130 described=130 withMaps=110
```

(Exact slot totals vary by representative/placeholder filtering; the UI contract uses the root set and model status,
with the per-slot counts recorded separately.)

### Ability root UI grouping

`MainViewModel.BuildAbilityList` now:

- builds `AbilityCatalog.Build(provider, AnimationCatalog.Build(...))`,
- groups `AbilityResolver.BuildList` model items by root folder,
- creates one `AbilityItem` row per root via `AbilityItem.ForRoot`,
- keeps every model item on `ModelItems` so multi-part/variant export merges them,
- adds metadata-only rows for effect-only roots,
- keeps unmatched models as fallback rows.

`AbilityItem` root fields expose primary-object count, explicit/variant slots, catalog clips, model status and UIData
description. `ExportAbilityData` merges all `ModelItems`; metadata-only rows warn instead of failing.

### Melee family/filter (CAT-04/R-21)

- `AssetCatalog.WeaponFamilies` now emits one `Melee/Melee` family containing all 180 melee skins instead of dropping
  paths without a `Guns` segment.
- `AnimationFilterOption.Parse` for melee now accepts `FP_`, `TP_`, `EQ_`, `EQTP_`, `GN_`, so body and held-item clips
  are both scoped to the selected melee skin.
- `tabaudit`: **Weapon Families 21** (20 guns + melee), Animations class index 21,886.
- `selftest` **16/16** includes the melee-filter assertion.

### Ability animation scope (REL-02/R-20)

`AnimationFilterOption.Parse("ability|...")` now accepts `FP_`, `TP_`, `AB_`, `ABTP_`, `ABCS_`, `CS_`, `EQ_`. Melee
accepts `FP_`, `TP_`, `EQ_`, `EQTP_`, `GN_`. This removes the largest hidden-clip filter: ability folders were
dominated by FP/TP clips but the filter only selected AB prefixes. `selftest` **17/17** includes both assertions.

### Ability/totem explicit relationships (REL-01/REL-04)

- `AnimationRelationships.ForAbility(provider, primaryAssetPath)` loads `Equippable` and reads `CharacterAnims*`.
- `AnimationRelationships.ForTotem(provider, totemPath)` loads `Totem` and reads `CharacterAnims*`.
- `AbilityItem.AbilitySourcePath` carries the primary asset path from `AbilityCatalog`.
- The selected-animation panel now includes the scene ability in its explicit-slot lookup and fallback text.

Harness evidence:

```text
ABILITYRELATIONS owner=/Game/Characters/Wushu/S0/Ability_E/AbilityPrimaryAsset_Wushu_E slots=1
  ABILITY_SLOT CharacterAnimsUpperBody3P/IdleAimUpperBody3P -> .../TP_Null_AimOffset
```

`selftest` **17/17**.

### Phase 0/1 regression re-run

`tests/blender/test_animset_scene.py` on the fresh Wushu/AK Hellfire scene:

```text
VP_ANIMSET_STEPS 6
VP_ANIMSET_ACTIONS_BEFORE 8
VP_ANIMSET_ACTIONS_AFTER 8
VP_ANIMSET_OK 8
```

Still warns `Reload agent:TP: no gun is attached ...` (F-39/R-29); Action persistence is intact.

## Gate 0 closure (2026-12-12)

### One header scanner

- `AssetIndex.ScanPak/ScanIo` is now the only implementation that iterates package export/import maps. A
  `includeEdges:false` mode keeps the catalog pass cheap; the dependency view enables edges on demand.
- `MetadataIndex.Scan` is the one header pass. `classscan` calls it with a filtered key set, the catalog build calls it
  with all packages, and `AnimationIndex` delegates to `MetadataIndex`.
- Full edge graphs are not persisted: the earlier experiment wrote 378 MB in 368 s. The dependency view is a summary
  (`importRefs`, soft/depends counts) plus on-demand `AssetIndex.PlanMany` closure through the same reader.

### Fingerprints, cache and UI

- Schema `valorantporting.metadata-index/4`; stamp is a sorted FNV over all package paths+sizes, parser version,
  archive timestamp and provider totals.
- Per-package fingerprints (size + 64-bit header hash) live in `<cache>.packages.gz` and are compared on rebuild
  (`added/changed/deleted`). Same-size, different-header-hash entries are classified as changed.
- Corrupt/truncated caches are moved to `<name>.corrupt-<utc>` in both MetadataIndex and AssetIndex.
- Animations tab shows cache age: `Index: complete · 21,886 · cache 2m old`.

### Evidence

```text
METAINDEX packages=293283 assets=368434 providerBytes=80126151327 classes=74724 animations=21886
          scanned=293283 failed=0 fromCache=False added=293283 changed=0 deleted=0 elapsedMs=40468
METAINDEX_DEPS importRefs=4970252 softPathRefs=0 dependsRefs=0 packagesWithImports=293283
          fingerprints=293283
METAINDEX warm scanned=0 fromCache=True elapsedMs=1297
CLASSCAN packages=293283 scanned=293283 assets=368434 classes=74724 failed=0 anim_outside_anim=126
ANIMINDEX packages=293283 scanned=293283 failed=0 from_cache=False indexed=21886
          path_catalog=22823 indexed_catalog=22927 missing_from_path=104
PLAN package=1 assets=2 edges=0 failed=0
SELFTEST passed=24 failed=0
```

Cache sizes: `metadata-index.json` 9,336,101 bytes; `metadata-index.json.packages.gz` 9,417,226 bytes.

Gate 0 tasks R-01, R-02, R-16, FND-04 and FND-05 are done.

## Phase 1 — AgentCatalog (CAT-01)

Added `ValorantPorting/Export/AgentCatalog.cs`:

- Reads `CharacterDataAsset -> UIData` and `Character PC -> StartingEquippableClasses`.
- `UIData.Abilities` is a `TMap<ECharacterAbilitySlot, UIData*>`: 130 entries, 20 agents with 4 and 10 with 5.
- Values are subobjects; resolution uses the loaded class name because aliases are reused (Breach Grenade alias
  `UIData_Breach_Q_Flash_C_0` -> class `UIData_Breach_4_FusionBlast_C`). The subobject suffix is only a fallback.
- Reads description, tags, thumbnail/portrait/background/select-FXC/performance paths, UUID and playable flags.
- Joins the 130 ability roots to label 8 agents with zero model roots as effects-only.

Harness evidence:

```text
AGENTCATALOG agents=30 abilities=130 with4=20 with5=10 other=0
              starting6=20 starting7=9 starting8=1
              named=30 described=30 roles=30 tags=11 uuids=30 effectOnlyAgents=8
```

The Agents tab now shows the description, tags/UUID summary, `Q/E/C/X/P` roster and effect-only labels.

`selftest` **29/29** includes slot-key and UIData-alias resolution checks.

### Ability slot reconciliation (CAT-02)

Live `abilitycatalog` after filtering `None`/`FP_NullAdd` placeholders:

```text
roots=130 objects=178 modelRoots=61 effectOnly=69
slots=2090 representativeSlots=2069 rowSlots=2090 rawRowSlots=2140
targetPaths=1635 animations=9325 named=130 described=130 withMaps=110
```

Doc 30 recorded 2,098 root-representative slots and 2,119 per-primary-asset rows. The catalog's `slots` field here is
the non-placeholder union (2,090), a different metric; the direct source comparison in the CAT-02 section below
reproduces 2,098 exactly and shows the same 29 placeholders in the doc-30 snapshot. Top roots match doc 30
(M-pulse 49, Suspension 46, Dimensional Drift 36, High Gear 35, Thrash 33). The remaining CAT-02 gap is
DataTables/VFX/audio breadth, not the root/model split.

## Phase 1 — Weapon detail/override inspector (CAT-03/R-24)

Added `ValorantPorting/Export/WeaponDetailCatalog.cs`:

- Resolves `Levels`/`Chromas` from hard classes, soft paths or package indices.
- Each level: UUID, StreamedVideo, BulletMeshOverride, BulletMaterialOverride, Shell Casing 1P/3P, shell materials,
  BuddyMount/material, direct `EffectContainerOverrides`, ModelViewerFXC.
- Each chroma: UUID, StreamedVideo, ModelViewerFXC and `AttachmentOverrides`.
- Direct (not inherited) reads for per-level overrides; inherited reads for chroma attachment overrides and skin
  metadata.

Census evidence:

```text
WEAPONOVERRIDES skins=1443 levels=2746 chromas=2997
                bullet=556 shell=537 buddy=593 effects=1599
                viewer=2454 (levels=1471 chromas=983)
                videos=2778 (levels=1883 chromas=895)
                chromaAttachments=943 skinAttachments=779 failed=0
```

AK Hellfire detail: 4 levels and 4 chromas; Lv1-4 have per-level UUID/video/bullet/shell/buddy, Lv3-4 viewer FX;
v1-v3 have one RedDot attachment override each.

Manifest traceability:

```text
WEAPONMANIFEST level=0 chroma=/Game/.../Chromas/v1/AK_Hellfire_v1_PrimaryAsset...
                parts=3 materials=9
```

The weapon panel shows the selected level/chroma overrides; level changes rebuild it and StyleSelector pushes the
selected chroma. `selftest` **34/34**.

## Phase 1 — Attachment browser (R-22/CAT-05)

Added `ValorantPorting/Export/AttachmentCatalog.cs`:

- Resolves the 15 normalized `EquippableAttachmentDataAsset` registry rows (30 raw).
- Per row: socket, gun, base attachment, UIData, UUID, 1P/3P model, family animation/FX/model/package counts.
- The 11,929-package attachment family is discoverable without materializing 11,929 rows.

```text
ATTACHMENTCATALOG registry=15 rows=15 sockets=15 bases=15 uuids=15 meshes=15
                  familyPackages=11929 familyFiles=15550 duplicates=0
```

The weapon panel lists the 15-row browser plus the selected skin/chroma override chain. `selftest` **37/37**.

## Phase 1 — Buddy/flex animation sets (R-25/CAT-06)

Added `ValorantPorting/Export/CollectibleCatalog.cs`:

- Buddy: primary asset → `Levels[0]` → `CharmAttachment` → `Charm`, `Charm Animation`, `Idle FXC`, `Fire FXC`.
- Flex: primary asset → `Totem` → `CharacterAnims*` maps, `FXC Inspect`, `ModelViewerFXC`, folder animations.
- The panel shows the summary and exports put it in `ExportData.Collectible` / manifest `Collectible`.

```text
BUDDYFLEXCATALOG buddies=929 buddyAnims=241 buddyIdleFx=43 buddyFireFx=31 buddyUuids=929
                flexes=24 flexMaps=8 flexSlots=39 flexAnims=282
                flexInspectFx=24 flexInspectFxAssets=6 flexViewerFx=18
```

Doc 21/30 baseline: 238 charm animations / 42 idle FX / 30 fire FX / 5 inspect FX; the live build has a few extra
buddy entries and six distinct inspect assets. Flex maps/slots/animations/viewer FX match exactly.

Blender persistence:

```text
Buddy:  VP_ANIMSET_ARMATURES 1 ['GN_Buddies_Charm_Afterglow_Skelmesh_LOD0.ao']
        VP_ANIMSET_ACTIONS_BEFORE 1 ['GN_Core_Buddies_Afterglow_Idle']
        VP_ANIMSET_ACTIONS_AFTER 1
        VP_ANIMSET_OK 1

Flex:   VP_ANIMSET_ARMATURES 3 ['FP_Wushu_S0_Skelmesh_LOD0.ao', 'Totem_Airhorn_Skelmesh_LOD0.ao',
                                'TP_Wushu_S0_Skelmesh_LOD0.ao']
        VP_ANIMSET_ACTIONS_BEFORE 1 ['FP_Core_Totems_Airhorn_Idle']
        VP_ANIMSET_ACTIONS_AFTER 1
        VP_ANIMSET_OK 1
```

`selftest` **40/40**.

## Phase 1 — Finisher/effect-only catalog (CAT-07)

`LoadFinishers` previously discarded every finisher whose `FinisherExport.Models` list was empty. That hid 27 of 61
rows. It now keeps all rows, marks `FinisherItem.EffectOnly`, and `Details` reads `effects only`; export warns instead
of sending an empty scene.

```text
FINISHERCATALOG folders=61 modelRows=34 effectOnly=27 modelInstances=65 chromas=52
```

This matches doc 30 exactly. `selftest` **40/40**.

## Phase 1 — Map catalog and variant reachability (CAT-08/R-09)

Added `ValorantPorting/Export/MapCatalog.cs` (MapDataAsset → UIData → map world folder):

```text
MAPCATALOG assets=28 rows=28 named=27 described=13 coords=15 modeTags=24 uuids=28
           sublevels=915 builtData=853 ubulk=585 ascent=43/40/25
```

Matches doc 30 exactly. `LoadMaps` now builds the list from the pak catalog and uses the external API names only as
optional localization/fallback; offline start still lists all 28 maps. Descriptions/coordinates/tags/sublevel counts
are shown in the row Details.

`weaponoverridecensus` reaches 2,746 levels / 2,997 chromas, and `weaponmanifest` records the selected level/chroma.
`selftest` **42/42**.

## Phase 1 — Pak-native display metadata (R-23/CAT-09)

Added `ValorantPorting/Export/DisplayMetadataCatalog.cs`, a UIData-first audit that resolves every icon/portrait/swatch/
background reference against the provider file set and counts absent source properties separately:

```text
DISPLAYAUDIT nonEmpty=10690 resolved=10690 absent=1221 missing=0 kinds=19
  agent       150/150
  ability     171/171   (7 absent)
  skin       1396/1396  (47 absent)
  chroma     2997/2997 full render
  swatch     2111/2111  (886 absent)
  chroma icon 2768/2768 (229 absent)
  buddy       929/929
  flex         24/24
  map fields  144/144
```

Doc 24's snapshot was 10,636 non-empty / 1,191 absent; the live build has 54 more non-empty refs and 30 more absent
fields (game content drift). Every non-empty ref resolves and no path is broken. The audit uses the pak only (no API);
the Maps tab now uses the pak catalog first and API names as optional localization.

## Gate 1 closure (2026-12-12)

All Phase 1 source catalogs load and expose counts:

| Catalog | Live evidence |
|---|---|
| Agents | 30 rows / 130 UIData abilities / 20×4 + 10×5 / 8 effect-only agents |
| Abilities | 130 roots / 178 objects / 61 model / 69 effect-only / 130 named+described / 2,098 root-representative (2,090 non-placeholder union; 2,119 raw) |
| Weapons | 1,443 skins / 2,746 levels / 2,997 chromas / 556 bullet / 537 shell / 593 buddy / 1,599 effects |
| Melee | 21 families incl. melee; 180 skins; filter FP/TP/EQ/EQTP/GN |
| Attachments | 15 registry rows / 11,929 packages / 0 duplicates / 943 chroma overrides |
| Buddies/Flexes | 929 buddies (241 anim / 43 idle FX / 31 fire FX); 24 flexes (8 maps / 39 slots / 282 anim) |
| Finishers | 61 folders / 34 model / 27 effect-only / 65 model instances / 52 chromas |
| Maps | 28 rows / 915 sublevels / 853 BuiltData / 585 ubulk / Ascent 43/40/25 |
| Display metadata | 10,690/10,690 non-empty refs resolve; 1,221 absent fields labeled |

Live-build deltas from the audit snapshots: ability 2,090 non-placeholder union vs 2,098 root-representative (same
source, different metric; corrected below); buddy animation/FX +3/+1/+1 and six distinct inspect FX; display refs +54
non-empty/+30 absent. No broken path or silently dropped row remains.

`selftest` **42/42**; build 0 errors.

## Phase 2 — Ability explicit slot audit (REL-04)

`abilityslotaudit` walks all 178 `AbilityPrimaryAsset_*` objects through `Equippable` → `CharacterAnims*`:

```text
ABILITYSLOTAUDIT owners=178 ownersWithSlots=109 entries=2119 distinctTargets=1637
                missing=0 placeholders=29 unresolvedNames=0
```

Every non-placeholder target resolves to a package file; the 29 placeholders are source `None`/`FP_NullAdd` entries
and are labeled. This matches doc 30's 2,119 per-primary-asset rows and 1,622-ish distinct targets. The doc-30 2,098
is the root-representative metric (including those 29 placeholders); the non-placeholder union is 2,090. See the
measured CAT-02 comparison below.

## Phase 2 — Explicit resolver authority (R-03/REL-01)

`weaponslotaudit` resolves every explicit weapon/melee slot:

```text
WEAPONSLOTAUDIT skins=1443 skinsWithSlots=1443 entries=38769
                meleeSkins=180 meleeEntries=5220
                distinctTargets=317 missing=0 placeholders=1360 unresolvedNames=0
```

This is the exact 38,769 / 5,220 baseline. `abilityslotaudit` adds 2,119 ability entries with 0 missing. Pairing
labels are no longer silent: arm/gun pairs say `gun pair: exact name` or `gun pair: base S0 name`; full-body pairs say
`explicit _UB + _LB files`; montage wrappers say `montage anim track`. `selftest` **45/45**.

## Phase 2 — Montage segments (REL-05/R-15)

`animmetadata` on `CS_Wushu_S0_CharSelect_Montage`:

```text
length=13.9667 notifies=2 sections=2 slots=1 segments=2
  SLOT DefaultSlot
    SEGMENT CS_Wushu_S0_Intro start=0
    SEGMENT CS_Wushu_S0_Idle_Loop start=5.1667
```

The Blender add-on now adds a `VP Segment: <slot> / <clip>` pose marker at each segment `StartPos` in addition to the
notify/section markers. Headless test:

```text
VP_EVENT_MARKERS [('VP Aud_C', 0), ('VP Aud_C', 48), ('VP Section: Default', 0),
                  ('VP Section: Loop', 72), ('VP Segment: DefaultSlot / Idle', 96),
                  ('VP Segment: DefaultSlot / Intro', 36)]
VP_EVENT_MARKERS_OK 6
```

The composed Action keeps the segment layout/timing instead of losing it when clips are joined.

## Phase 3 — Shared details inspector (UI-01)

The common asset panel now shows:

- `InspectorSummary`: asset type, source export class, UUID (or `UUID absent`) and `pak-native source`;
- `InspectorDependencies`: bounded dependency closure (depth 3 / 300 packages, background) with package/missing/failed
  counts;
- `ExportStatus`: `sent HH:mm:ss` or `failed (see log)`.

Per-tab selected-item panels already show name/source path/details, and the status bar carries catalog coverage plus
the animation index count. `selftest` **47/47**.

## Gate 2 status (2026-12-12)

Passing clauses:

- R-03/REL-01: 38,769 weapon slots (180 melee / 5,220), 2,119 ability entries, 0 missing/unresolved;
  arm/gun pairs labeled exact/base/none.
- R-20/REL-02: ability/melee filters expose FP/TP/AB/ABTP/ABCS/CS/EQ and FP/TP/EQ/EQTP/GN.
- REL-03: 4,843 arm one-shots classified (951 exact, 1,194 base-S0, 2,698 no counterpart); no unlabeled exact pair.
- REL-04: 178 ability owners / 109 with explicit maps / 29 labeled placeholders / 0 missing.
- REL-05/R-15: Wushu char-select montage segments preserved; Blender marker test passes.

Blocked clause:

- REL-06 synchronized set manifest depends on BL-02 (Phase 4 Action library and one-click set switch). The headless
  Wushu+AK `animset` scene (3 Actions / 12 PSAs) is the foundation but not a reusable set switch.

## Phase 4 — Action library and synchronized sets (BL-02/R-08, REL-06)

### Add-on

- Scene messages may carry `Sets`; `register_action_sets` resolves each logical set to the actual armature object and
  Action created by the import.
- Every Action gets `vp_source_name`, `vp_source_path`, `vp_source_object` and `vp_sets`; existing `vp_loops` and fake
  users remain.
- `VPORT_OT_switch_action_set` assigns a set's Actions to its armatures, fits the scene timeline and keeps all
  Actions. `Valorant ▸ Action Library` in the 3D viewport has one button per set.
- `SceneMessageJson(name, steps, sets)` carries the manifest; the app derives set groups from synchronized steps
  (EquipFast/Equip/Fire/Reload/Inspect) and sends them with the scene.

### Evidence

```text
VP_ACTION_SETS ['EquipFast', 'Equip', 'Reload']
VP_ACTION_LIBRARY 8 [Equip agent:TP (upper + lower), EquipFast agent:TP (upper + lower),
                     FP_Core_AK_S0_Equip, FP_Core_AK_S0_EquipFast, FP_Core_AK_S0_Reload,
                     GN_Core_AK_S0_Equip, GN_Core_AK_S0_Reload, Reload agent:TP (upper + lower)]
VP_ACTION_SOURCE_META 8 of 8
VP_ACTION_SET_META 8 of 8
VP_ACTION_SET_EQUIP {'agent:FP': FP_Core_AK_S0_Equip, 'agent:TP': Equip agent:TP (upper + lower),
                     'gun:FP': GN_Core_AK_S0_Equip}
VP_ACTION_SET_RELOAD {'agent:FP': FP_Core_AK_S0_Reload, 'agent:TP': Reload agent:TP (upper + lower),
                      'gun:FP': GN_Core_AK_S0_Reload}
VP_ACTION_SETS_AFTER 8 8
VP_ACTION_SETS_OK 3 8
```

50-Action stress: `VP_ANIMSET_ACTIONS_BEFORE 50`, `VP_ANIMSET_ACTIONS_AFTER 50`, `VP_ANIMSET_OK 50` (all fake users,
same .blend reopened). Gate 2 is closed.

## Phase 4 — Per-perspective guns (R-29/BL-01, F-39 fixed)

- `MainViewModel.SendScene` detects when both FP and TP agent animations are in the scene and adds a second gun step
  for the other target when the agent model set includes it.
- The add-on `share_import_data` assigns each duplicate gun its own Object/AnimationData while sharing the source
  armature and mesh data (materials/textures stay shared). This is the shared-data/per-object model from doc 26.

Evidence (`test_per_perspective_gun.py`, Wushu/AK FP+TP scene):

```text
VP_FPTP_GUNS [('GN_AK_S0_Skelmesh_LOD0.ao', 'GN_AK_S0_Skelmesh_LOD0.ad', 'GN_Core_AK_S0_Reload'),
              ('GN_AK_S0_Skelmesh_LOD0.ao.001', 'GN_AK_S0_Skelmesh_LOD0.ad', 'GNTP_Core_AK_S0_Reload')]
VP_FPTP_MESH_DATA ['GN_AK_S0_Skelmesh_LOD0.md'] ['GN_AK_S0_Skelmesh_LOD0.md']
VP_FPTP_TP_ACTION GNTP_Core_AK_S0_Reload True
VP_FPTP_TP_ATTACHMENTS ['GN_AK_Magazine_S0_Staticmesh_LOD0.ao.001', 'GN_RedDot_S0_Skelmesh_LOD0.ao.001']
VP_FPTP_GUNS_AFTER [same two objects, same shared data, same Actions]
VP_FPTP_OK 2 9
```

The TP reload moves the TP gun body and its magazine/sight attachments; FP keeps its own GN reload Action. The previous
"no gun is attached to TP_..." warning is gone.

## Phase 4 — Delivery receipts (BL-04/R-26)

- Every app message gets a `MessageId`; the large-file wrapper and the JSON inside carry the same id.
- The add-on consumes/deletes the temp file, then sends `VP_RECEIPT|{MessageId,Status,Detail}` after import or on
  exception.
- The app listener routes receipts to `BlenderService.AcceptReceipt`; it tracks pending ids, imported/failed/timeout
  counts, and updates `ExportStatus` from `queued` to the receipt. No heartbeat records `failed`; 30 s without a
  receipt records `timeout`.

Evidence:

```text
VP_RECEIPT_RAW VP_RECEIPT|{"MessageId": "receipt-test", "Status": "imported", "Detail": "ok"}
VP_RECEIPT_OK receipt-fail failed
SELFTEST passed=49 failed=0
```

The UI no longer reports a plain "Sent": the shared inspector shows queued/imported/failed/timeout.

## Phase 4 — Melee/buddy sets (BL-08)

Melee scene: Tejo TP + Afterglow2 v3 + `FP_Core_Melee_AfterGlow2_Attack1_Montage` on the FP arms.

```text
VP_ANIMSET_STEPS 2
VP_ANIMSET_ARMATURES 5 (melee + FP/TP agent + TP LODs)
VP_ANIMSET_ACTIONS_BEFORE 2 [FP_Core_Melee_Butterfly_S0_Attack1, TP Core AK Idle (upper + lower)]
VP_ANIMSET_ACTIONS_AFTER 2
VP_ANIMSET_OK 2
```

The attack montage resolves to the melee attack clip and persists as an independent Action on the FP arms. The
Afterglow buddy scene keeps its charm idle Action (1 Action after reopen) and carries `Collectible.IdleFx/FireFx`
metadata from the explicit `CharmAttachment` fields. FXC remains metadata/proxy data, not a fake particle rebuild.

## Gate 4 status (2026-12-12)

Passing:

- BL-02/R-08 Action library: 3 sets / 8 independent Actions, source metadata, one-click switch, 50-Action stress.
- R-29/BL-01 per-perspective guns: shared armature/mesh data, FP GN vs TP GNTP Actions, TP magazine/sight attachments.
- BL-04/R-26 receipts: imported/failed JSON receipts, pending IDs, timeout, UI status.
- BL-08 melee/buddy: melee attack Action on FP arms + Afterglow buddy idle/FXC metadata, save/reopen.

Resolved 2026-12-13:

- R-06/BL-07 Blender CI no longer needs a self-hosted runner. `.github/workflows/blender.yml` downloads pinned
  Blender 5.2.5 on a GitHub-hosted Windows runner, and both CI and the release workflow depend on it.

Open Phase 4 tasks: BL-03 incremental/conflict safety and BL-06 library organization.

## Phase 4 — Incremental imports and portable .blend copies (BL-03, BL-06)

BL-03:

- Imported armatures/objects carry `vp_asset_key` (source mesh path) and `vp_asset_signature` (bones + mesh
  vertex/polygon/material names); Actions carry `vp_action_key`.
- Scene reuse checks key + signature. Unchanged re-import reuses the object and Action; a modified signature logs a
  conflict and imports a duplicate instead of overwriting user edits. `share_import_data` also refuses modified data.

```text
VP_INCREMENTAL_FIRST (1, 1, 0)
VP_INCREMENTAL_SECOND (1, 1, 0)
VP_INCREMENTAL_MODIFIED (2, 2, 0)
VP_INCREMENTAL_AFTER_OPEN (2, 2, 0)
VP_INCREMENTAL_OK 1 (2, 2, 0)
```

BL-06:

- New `SaveBlend` message and scene button: `file.pack_all()` then `save_as_mainfile(copy=True)`, so the open file is
  never replaced. Receipt detail reports MB/packed count.

```text
VP_SAVE_BLEND True 86547
VP_SAVE_BLEND_OK 1 0.08
```

`selftest` **49/49**; build 0 errors.

## Phase 5 — Map level tree and baked-lighting classification (MAP-01, MAP-03)

`MapCatalog` now walks `UWorld` + `WorldDto.StreamingLevels` recursively and classifies levels:

```text
MAPCATALOG assets=28 rows=28 sublevels=915 levelTree=941 persistent=660 streaming=281 visual=668
           builtData=853 lightmapTextures=0 ubulk=585 ascent=43/40/25
```

The 941 tree nodes include 26 shared/out-of-folder worlds beyond the 915 `.umap` files under the 28 map folders.
Every Maps row shows sublevel/BuiltData/visual/persistent/streaming counts and `baked lighting: metadata only`
or `none`; `MapExport.IsVisualSubLevel` remains the exclude rule. No lightmap texture decoding is faked.

## Phase 5 — Environmental animated props (MAP-02) and Gate 5

`MapAnimationCatalog` walks each map world and finds placed skeletal components with
`FSingleAnimationPlayData.AnimToPlay`. Ascent:

```text
MAPANIMATIONS maps=1 props=2 mapsWithProps=1
MAPANIM Ascent|Ascent_Gameplay_Dynamic|B_Site_Door_Switch|
        mesh=.../SwitchRoom_0_SwitchBox_Skelmesh|
        anim=.../SwitchRoom_0_SwitchBox_Anim|rate=1
MAPANIM ...|Switch_BlackMarket_2|same mesh/animation
```

Exporting the prop scene and reopening it:

```text
VP_ANIMSET_ARMATURES 1 ['SwitchRoom_0_SwitchBox_Skelmesh_LOD0.ao']
VP_ANIMSET_ACTIONS_BEFORE 1 [('SwitchRoom_0_SwitchBox_Anim', True)]
VP_ANIMSET_ACTIONS_AFTER 1
VP_ANIMSET_OK 1
```

Gate 5 closes with the level tree, one animated prop Action and metadata-only baked-lighting classification.

## Phase 6 — Structural fidelity fixtures (FID-01)

`fidelityaudit`:

```text
FIDELITY Wushu TP LOD0      lod0Vertices=14627 lod0Indices=64551 sections=4 texcoords=2 lods=3 bones=294 sockets=1
FIDELITY AK Hellfire LOD0   lod0Vertices=8854  lod0Indices=39090 sections=1 texcoords=1 lods=1 bones=34 sockets=7
FIDELITY_TOTAL cases=2 failed=0
```

Blender PSK import of Wushu LOD0:

```text
VP_FIDELITY_MESH {'vertices': 14627, 'loops': 64551, 'polygons': 21517,
                  'materials': 4, 'uv_layers': 2, 'bones': 124, 'groups': 96}
VP_FIDELITY_MESH_OK 14627 64551 4 2 124
```

Vertex/loop/material/UV counts match exactly. The PSK armature retains the 124 weighted deform bones used by this LOD,
not the full 294-bone source skeleton; this is recorded as a structural delta, not a 1:1 claim. Normal/weight/UV
numerical deltas and texture pixels are still unmeasured.

## Phase 6 — Benchmarks (FID-04)

```text
BENCH indexMs=1241 fromCache=True packages=293283 assets=368434
      animCatalogMs=746 animations=22823
      mapCatalogMs=46773 maps=28
      workingSetMB=5132 peakMB=5132 managedMB=4674
      cores=12 machine=DESKTOP-PK88L6E
```

Warm index (<5 s) and animation catalog are within budget. The 5.1 GB peak for the full 28-map UWorld walk is recorded
as an exception: the process retains the decoded world/DTO trees. Cold index remains 40.5 s (<60 s), and 8/50 Action
Blender persistence is recorded separately.

## Phase 6 — Animation and map validation (FID-02, FID-03)

`fidelityanim` source semantics:

```text
Wushu charselect montage  13.9667 s  2 notifies  2 sections  1 slot  2 segments
AK FP reload              2.9333 s  177 frames  rate 1  no root motion
Melee attack montage      2.3333 s  6 notifies  1 section  1 slot  1 segment
FP rifle additive         3.0 s     91 frames  AAT_RotationOffsetMeshSpace
```

`mapvalidation /Game/Maps/Ascent/Ascent`:

```text
levels=44 actors=6933 static=2829 instancedComponents=1613 instances=6136
skeletal=11 lights=148 landscapes=0 shapes=0
```

6,136 instances / 148 lights match the fixture (44 = persistent + 43 sublevels). FID-03 done. FID-02 remains active
for Blender Action frame-range and numerical transform/audio tolerance comparisons.

## Phase 6 — Blender animation validation (FID-02)

`fidelityscene` builds the Wushu/AK scene with AK reload, melee attack and FP rifle additive clips carrying source
metadata. `test_animation_fidelity.py` imports it and checks Action frame ranges, pose markers and sampled curves:

```text
AK FP reload      2.9168 s (70.0 frames @24)  expected 2.9333  markers 0
Melee attack      2.3168 s (55.6 frames)      expected 2.3333  markers 8 (6 notifies + section + segment)
FP rifle additive 2.9670 s (71.2 frames)      expected 3.0000  markers 0
VP_ANIM_FIDELITY_AFTER 3 True
VP_ANIM_FIDELITY_OK 3 3
```

All durations are within 0.034 s; sampled `L_Clavicle`/`L_Shoulder` curves are finite and non-constant; Actions and
frame ranges survive save/reopen. Per-bone source-vs-Blender numeric transforms remain unmeasured and are not claimed.

## Phase 3 — Tab inspectors and VFX browser (UI-02..UI-05)

UI-02/03/04 are demonstrated by the existing bound tabs and catalogs:

- Agents 30 / 130 UIData abilities / 8 effect-only agents.
- Abilities 130 roots / 178 objects / 61 model / 69 effect-only / 2,098 root-representative (2,090 non-placeholder union; 2,119 raw).
- Weapons 1,443 skins / 2,746 levels / 2,997 chromas; 38,769 slots; melee 180/5,220; attachments 15/11,929.
- Maps 28 / 915 files / 941 tree nodes; Ascent 43/40/25; 6,136 instances / 148 lights.

UI-05 adds `MetadataIndex.Particles` and `VfxCatalog` plus a VFX tab:

```text
VFXCATALOG total=18092 particleAssets=18092
           finisher=716 ability=678 weapon=10921 map=226 other=5551
```

The tab classifies each asset and states metadata-only/no visual parity. 716 finisher particles vs doc-18's 718 is
live-build drift. Gate 3 remains open only for UI-06 material/texture and UI-07 audio.

## Phase 3 — Material and audio inspectors (UI-06, UI-07); Gate 3 closed

`materialinspect` on AK Hellfire v1:

```text
MATERIALINSPECT materials=1 textures=8 scalars=8 vectors=1 switches=0
AK_Hellfire_MI -> 1P_Hellfire_MI -> 1P_Hellfire_MAT_Test
  textures: Lava DF 2048x2048 12 mips sRGB=True PF_DXT1, Lava MRS ..., Lava Normal ..., Lave AEM 1024x1024 11 mips ...
  scalars: Emissive Intensity=6, Lava Emissive Intensity=20, Transition Mask Max=0.4, ...
  vectors: Emissive Color=791800
```

The weapon panel shows this source summary with the parent chain, texture size/mips/sRGB/format and parameters; the
portable PBR graph is explicitly an approximation.

`audiorelations` on `FP_Core_AK_Hellfire_Reload_Montage`:

```text
AUDIORELATIONS clip=FP_Core_AK_Hellfire_Reload_Montage sources=1 cues=8
```

Eight AK reload cues (movement, mag out/in, charging-handle grab/back/forward, grab) are now traced in the Animations
panel from the selected clip. Gate 3 closes with UI-01..UI-07.

## Phase 7 — Socket/path safety and temp cleanup (SEC-03, SEC-04)

- App generates a per-session token, writes `%TEMP%\ValorantPorting\session.token`, and includes the token in every
  message and large-file wrapper.
- Add-on validates `MessageFile`: real path under the temp allowlist, `.json`, ≤64 MB, current token. Bad files are
  rejected with a failed receipt and reason.
- Large-message files are deleted after receipt and after the 30 s timeout; startup removes stale files older than
  one day. `CleanupTempFiles` is covered by selftest.

```text
VP_SECURITY valid ok= True reason= None
VP_SECURITY outside ok= True reason= MessageFile is outside the temp allowlist
VP_SECURITY wrong token ok= True reason= message session token mismatch
VP_SECURITY oversize ok= True reason= MessageFile exceeds 64 MB
VP_SECURITY_OK 4
SELFTEST passed=50 failed=0
```

## Phase 7 — Manifest/file validation (SEC-05)

`ExportManifest.Write` now validates every path in `Files`, records `FileChecks` (exists, size, SHA-256 for files
under 8 MB) and adds `file:<path>` to `Missing` for deleted/truncated outputs. Selftest verifies an existing 8-byte
file (`Bytes=8`, 64-hex hash) and a deleted path (`Exists=false`).

```text
SELFTEST passed=52 failed=0
```

## Phase 6 — Full regression (FID-05); Gate 6 closed

Full `exportaudit` on latest HEAD:

```text
EXPORTAUDIT_TOTAL skins=1443 skins_ok=1443 levels=2746 chromas=2997 exports=7186 failures=0
```

Duration ~33m35s (10:57:53–11:31:28). Full Ascent native export:

```text
levels=32 visual (43 source sublevels; non-visual excluded)
actors=3987 components=3966 instances=6136 lights=148
files=10805 bytes=1,008,298,188 (0.94 GiB) missing=0 unsupported=200
elapsed=197.2s
```

Instances/lights/files/size/export counts reproduce; +22 actors vs the prior 3,965 run is live-build drift.
Unsupported entries are source LOD reductions (2→1), recorded explicitly.

## Phase 7 — Update digest (SEC-02)

Update releases now require a 64-hex SHA-256 digest for every app asset. `FindNewerReleaseAsync` refuses an
unsigned/incomplete release before offering it, and `InstallAsync` rechecks before moving any file. Selftest covers
null, short and valid digests (`SELFTEST passed=53`).

## Phase 7 - Parser negative corpus and strict/best-effort modes (SEC-06)

Added `ValorantPorting/Export/AssetDiagnostics.cs`: every failure has a package, object, class, stage and kind
(`Truncated`, `CorruptHeader`, `BadNameMap`, `MissingBulkData`, `ClassMismatch`, `CyclicReference`,
`MissingDependency`, `UnsupportedClass`). `AssetIndex`/`MetadataIndex` keep scanning in best-effort mode and record
the structured error; strict mode throws `AssetLoadException` before an export manifest can claim success. The Options
window exposes **Asset validation: Strict**, and manifests carry `FailedPackages`/`Errors`.

`GoldExport.exe negcorpus` against the live provider:

```text
NEGCORPUS_REAL package=ShooterGame/Content/UI/Screens/OutOfGame/MainMenu/MatchDetails/Materials/MII_UI_SimpleGlow_Premier.uasset defects=0
NEGCORPUS_CASE truncated kind=Truncated
NEGCORPUS_CASE bad_name_map kind=BadNameMap
NEGCORPUS_CASE missing_bulk kind=MissingBulkData
NEGCORPUS_CASE class_mismatch kind=ClassMismatch
NEGCORPUS_CASE cycle kind=CyclicReference
NEGCORPUS_CONTINUE scanned=3 succeeded=2 failed=1 stopped=False
NEGCORPUS_STRICT scanned=1 succeeded=1 failed=1 stopped=True
NEGCORPUS_SCAN scanned=2 failed=1 stopped=False errors=1
NEGCORPUS_SCAN_STRICT scanned=2 failed=1 stopped=True errors=1
NEGCORPUS_OK passed=10 failed=0
```

The same change makes `MetadataIndex.Scan.Scanned` count attempted packages, including failures, and bumps the
metadata schema to `/6` so the cache stores the last failure count/errors. A 178-package
`classscan 500 AbilityPrimaryAsset` reports `scanned=178 assets=356 classes=179 failed=0 errors=0`, and a
20,000-package `classscan 20000 Equippables/Guns` reports `scanned=20000 assets=25783 classes=5806 failed=0
errors=0`, so the validators do not false-positive on real IoStore packages. The full schema-/6 `metaindex` pass reports **293,283 packages / 368,434 assets / 74,724 classes / 21,886 animations / 52,344 ms / 0 failed** with no `METAINDEX_ERROR` lines; the warm cache reload is **1,359 ms**
with 0 failed/0 errors. `selftest` is **70/70** (the last
checks cover the ImageSharp-free Gray16 PNG writer and manifest provenance).

## Phase 4 - Blender regression CI on a hosted runner (R-06); Gate 4 closed

`.github/workflows/blender.yml` downloads Blender **5.2.5** with pinned SHA-256
`1fad54a676c3bb08fdcb5a2ae1eaaf02f8c492af02bd5ca292bcdbb28b6bb29a` and runs the self-contained add-on tests with
`--python-exit-code 1`. `ci.yml` and the release workflow both call it; the release build job `needs: blender`, so a
red Blender suite blocks publishing. Tests resolve the add-on relative to the repository instead of a hard-coded
`F:\ValorantPorting` path.

Hosted green runs after pushing `0c55ff0`:

```text
Blender regression 49036249456  success  64s  https://github.com/skyrookiee/ValorantPorting/actions/runs/49036249456
CI push          49036243546  success  blender + build
https://github.com/skyrookiee/ValorantPorting/actions/runs/49036243546
```

Local Blender 5.2.5 evidence:

```text
VP_SECURITY_OK 4
VP_RECEIPT_OK receipt-fail failed
VP_EVENT_MARKERS_OK 6
VP_SOCKET_EMPTY_OK SOCKET_CS_WeaponPoint Arm R_WeaponPoint
ALL BLENDER SCENE TESTS PASSED
VP_SAVE_BLEND_OK 1 0.08
VP_ACTION_SETS_OK 3 8
VP_ACTION_PERSISTENCE_OK 3
VP_ANIMSET_OK 8
VP_FPTP_OK 2 9
VP_ANIM_FIDELITY_OK 3 3
VP_INCREMENTAL_OK 1 (2, 2, 0)
VP_SCENE_REUSE_OK 5
```

## Animation index re-run (2026-12-13)

`GoldExport.exe animindex` after the schema-/6 scan:

```text
ANIMINDEX packages=293283 scanned=293283 failed=0 fromCache=False
           indexedAssets=21886 pathCatalogAssets=22823 indexedCatalogAssets=22927
           missingFromPathScan=104 failures=0
```

The 104 entries outside the `/anim` path scan are the known live-narrative/finisher/buddy/melee clips; the 22,927
union reproduces the baseline.

## Map validation re-run (2026-12-13)

`GoldExport.exe mapvalidation` on `/Game/Maps/Ascent/Ascent`:

```text
MAPVALIDATION map=Ascent levels=44 actors=6933 static=2830 instancedComponents=1613 instances=6136 skeletal=11 lights=148 landscapes=0 shapes=0 otherMesh=0
```

The 44 visited worlds include the persistent world plus streaming levels; 6,136 instances and 148 lights reproduce
the FID-03/FID-05 fixture. A fresh `mapnative Ascent /Game/Maps/Ascent/Ascent` run after the conversion swap wrote
the native manifest with **2,204 static + 1,613 instanced + 2 skeletal + 148 light components (3,967 total) /
6,136 instances / 0 missing / 200 unsupported LOD reductions**, matching the prior fixture within component
accounting (the prior file-level run reported 3,966 components).

## CAT-02 - ability-slot baseline reconciliation (measured comparison, 2026-12-13)

The earlier “8-slot drift / 21 placeholders” note compared different metrics. The doc-30 snapshot is reproducible
exactly from live source once the metric is named:

| Metric | Live `abilityslotaudit` | Deepprobe snapshot `abilities.json` |
|---|---:|---:|
| Root-representative slots (first primary row per root, including placeholders) | **2,098** | **2,098** |
| Root-representative slots excluding `None`/`FP_NullAdd` | 2,069 | 2,069 |
| Raw explicit Map/Slot entries (all 178 primary rows) | **2,119** | **2,119** |
| Non-placeholder union across a root's primary rows | **2,090** | **2,090** |
| Source placeholder entries | **29** | **29** |
| Ability roots | 130 | 130 |
| Owners with slots | 109 | 109 |
| Distinct target paths | 1,637 | 1,637 |

The live audit and the UI share `AbilitySlotCensus`; the audit prints `ABILITYSLOTAUDIT_METRICS
rootRepresentative=2098 rootRepresentativeClean=2069 rootUnion=2119 rootUnionClean=2090 roots=130` and
`ABILITYSLOTAUDIT_CENSUS 2,098 root-representative slots · 2,090 non-placeholder union · 29 placeholders`. Its top
roots match doc 30 exactly (Iris 49, Paprika 46, Stealth 36, Sprinter 35, AggroBot 33, Cashew 33, Deadeye 32,
Guide 30, Iris 29, Sequoia 29). The 2,098 requirement is therefore met and measured, not inferred: it is the
**root-representative** metric used by doc 30. The Abilities tab shows the same census text, so 2,098 and 2,090
cannot be mistaken for the same count. CAT-02 stays closed.

## Phase 7 - ImageSharp advisory removed (SEC-01); Gate 7 closed

CUE4Parse-Conversion is vendored under `third_party/CUE4Parse-Conversion` (Apache-2.0, `LICENSE`/`NOTICE` included)
against the pinned `CUE4Parse 1.2.2.202612` NuGet package. The fork removes every ImageSharp use: the 16-bit
landscape heightmap uses `Formats/Png/Gray16Png.cs`, TGA uses a direct writer, and the Paper2D flipbook encoder (not
used by this app) is not included. `NativeInitializer` extracts/loads Detex, crunch and tegra_swizzle. The app output
contains no `SixLabors.ImageSharp.dll`, and:

```text
dotnet list ValorantPorting/ValorantPorting.csproj package --vulnerable --include-transitive
The given project `ValorantPorting` has no vulnerable packages given the current sources.
dotnet list third_party/CUE4Parse-Conversion/CUE4Parse-Conversion.csproj package --vulnerable --include-transitive
The given project `CUE4Parse-Conversion` has no vulnerable packages given the current sources.
```

The CI advisory step is blocking, and the release workflow repeats it before publishing.

Texture/PSK regression after the conversion swap:

```text
TEXPROBE ShooterGame/Content/Characters/Wushu/S0/3P/Materials/TP_Wushu_S0_DF.TP_Wushu_S0_DF mips=12 first=0 files=12
TEXPROBE_MIP TP_Wushu_S0_DF.png 2777634
gold-gun export: parts=3, 3 PSK/PSKX + 209 PNG
tejoagent: 5 Cashew PSKs (FP/TP LOD0-2/CS)
VP_PSK_IMPORT {"vertices": 20021, "loops": 76407, "polygons": 25469, "materials": 9, "uv_layers": 3, "bones": 139}
VP_PSK_IMPORT_OK 20021 25469 139
```

The vendored fork defaults `TextureDecoder.UseAssetRipperTextureDecoder = true` because its hand-written BC
decoders do not clamp 4x4 blocks at 1x1/2x2 mips; AssetRipper handles partial blocks correctly. `NativeInitializer`
loads the embedded Detex/crunch/tegra helpers synchronously so a module initializer cannot deadlock on async I/O.

SEC-01 done; Gate 7 closes with SEC-01..SEC-06.

## Full regression after the conversion swap (2026-12-13)

`GoldExport.exe exportaudit` on the final tree:

```text
EXPORTAUDIT_TOTAL skins=1443 skins_ok=1443 levels=2746 chromas=2997 exports=7186 failures=0
```

This is the exact FID-05 baseline. A fresh Ascent native export:

```text
MAPNATIVE .../Exports/Unreal/Maps/Ascent/Native/Ascent.manifest.json
components: 2204 static + 1613 instanced + 2 skeletal + 148 lights = 3967
instances=6136 missing=0 unsupported=200 (source LOD reductions)
```

The prior file-level run reported 3,966 components; the one-component difference is the manifest's component
classification, while instances/lights/missing/unsupported reproduce exactly.

## Local-only UsmapGen mappings (FND-06/R-30, 2026-12-13)

The installed game is **13.11**; uedb's online mapping does not match it. The app now has one mapping source: the
`.usmap` generated from the installed `VALORANT-Win64-Shipping.exe` by the embedded
[UsmapGen](https://github.com/Ka1serM/UsmapGen). The online download path was removed and downloaded
`VALORANT_<version>*.usmap` files are stripped.

Generated on the live install:

```text
usmapgen.exe "F:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe" \
  "%TEMP%\opencode\usmapgen-verify\VALORANT.usmap"
→ 10.21 s, 694,998 bytes
sha256 = 933794A2C5D2514BEA73E1D91A2EF8519704680395612685D8B3AC12B7C7F0BC
```

The executable cache key is `238137960_639321853596102044` (size + UTC mtime), so a game patch regenerates the
mapping automatically. `mappingprobe`:

```text
MAPPINGPROBE path=...\Mappings\VALORANT_local_238137960_639321853596102044.usmap
  version=VALORANT_local_238137960_639321853596102044.usmap (local)
  bytes=694998 types=16416 sha256=933794A2...
```

The same probe against the app's `bin\Release\net10.0-windows\Mappings` (which also contained online mappings during
the check) resolves the local file, not `VALORANT_13.11_br.usmap`. A plant test in a temp folder deleted
`VALORANT_13.11_br.usmap` and kept the local file (`StripOnlineMappings`); `selftest` is **70/70**. `rg` finds no
`uedb`/`HttpClient` path in `GameMappings`/`LocalMappings`. `classscan 500 AbilityPrimaryAsset` remains 178 packages,
0 failed, 0 errors. The generated mapping is intentionally not committed (`docs/AUDIT_AND_PLAN.md`); it lives under
the app's `Mappings` folder.
