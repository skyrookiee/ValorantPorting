# Asset containers, independent inventory and discovery

## Source containers present

The local installation at `F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks` contains:

| Metric | Value |
|---|---:|
| Pak/ucas/utoc files | 70 |
| Total size | 32.28 GB |
| Largest file | `pakchunk10-WindowsClient.ucas` 19.3 GB |
| Other large files | `pakchunk1` 5.43 GB, `pakchunk0` 3.68 GB, `pakchunk0.pak` 2.16 GB |
| Audio pak | `en_US_Audio-WindowsClient.pak` 349.6 MB |

The installation is IoStore-heavy: most content is in `.ucas`/`.utoc` containers, with a conventional `.pak` for
some content. CUE4Parse handles both through the provider. The app does not implement its own container parser.

## Independent package inventory

`GoldExport.exe classscan 0` reads package headers only and never object payloads:

| Metric | Value |
|---|---:|
| Packages scanned | **293,283** |
| `.uasset` + `.umap` | 292,356 + 927 |
| Top-level assets | **368,434** |
| Distinct export class names | **74,724** |
| Failures | **0** |
| Parallel wall time | **34.55 s** |

Top classes:

| Class | Count |
|---|---:|
| `BlueprintGeneratedClass` | 71,343 |
| `Texture2D` | 61,385 |
| `MaterialInstanceConstant` | 47,403 |
| `StaticMesh` | 26,403 |
| `AkAudioEvent` | 22,825 |
| `ParticleSystem` | 18,092 |
| `AnimSequence` | 14,287 |
| `Material` | 10,202 |
| `AnimMontage` | 6,847 |
| `WidgetBlueprintGeneratedClass` | 2,979 |
| `SkeletalMesh` | 2,173 |
| `MaterialFunction` | 1,083 |
| `StringTable` | 956 |
| `World` | 927 |
| `AimOffsetBlendSpace` | 455 |
| `AnimBlueprintGeneratedClass` | 418 |
| `Skeleton` | 416 |
| `PhysicsAsset` | 160 |
| `BlendSpace` | 140 |
| `BlendSpace1D` | 129 |
| `TextureCube` | 110 |

The count of 74,724 classes is dominated by Blueprint-generated custom classes, so it is not a useful UI taxonomy.
Primary asset types are a better catalog key.

## Registry inventory

`AssetRegistry.bin` yields **40,787** entries, **49** classes and **101 primary asset types**. The registry contains
both `Foo.Foo` and `Foo.Foo_C` for most primary assets, so raw counts are roughly 2x normalized counts:

| Type | Raw | Normalized |
|---|---:|---:|
| `EquippableSkinChromaDataAsset` | 5,994 | 2,997 |
| `EquippableSkinLevelDataAsset` | 5,492 | 2,746 |
| `EquippableSkinDataAsset` | 2,886 | 1,443 |
| `EquippableCharmLevelDataAsset` | 1,858 | 929 |
| `EquippableCharmDataAsset` | 1,858 | 929 |
| `CharacterDataAsset` | 64 | 32 (30 playable) |
| `TotemDataAsset` | 48 | 24 |
| `MapDataAsset` | 56 | 28 |
| `AbilityDataAsset` | 356 | 178 |
| `EquippableAttachmentDataAsset` | 30 | 15 |
| `PlayerCardDataAsset` | 2,080 | 1,040 |
| `SprayDataAsset` | 1,886 | 943 |
| `PlayerTitleDataAsset` | 922 | 461 |
| `ThemeDataAsset` | 930 | 465 |
| `StorefrontItemDataAsset` | 682 | 341 |
| `ContractDataAssetV2` | 176 | 88 |
| `MissionDataAsset` | 1,966 | 983 |
| `StreamedVideoDataAsset` | 5,420 | 2,710 |
| `GameModeDataAsset` | 40 | 20 |
| `CharacterRoleDataAsset` | 8 | 4 |
| `ArmorDataAsset` | 6 | 3 |
| `SocketDataAsset` | 4 | 2 |
| `VAT_DataAsset_C` | 2 | 1 |

`AssetCatalog.NormalizeObjectPath` is the authoritative normalization rule. Any catalog or audit that bypasses it
will double-count assets.

## Discovery paths in the current app

| Catalog | Rule | Source count | UI-visible |
|---|---|---:|---:|
| Agents | `CharacterDataAsset`, normalized, templates excluded | 30 | 30 |
| Weapon skins | `EquippableSkinDataAsset`, normalized | 1,443 | 1,443 |
| Weapon families | `Guns/<category>/<gun>` grouping | 20 | sidebar |
| Gun buddies | `EquippableCharmDataAsset`, normalized | 929 | 929 |
| Flexes | `TotemDataAsset`, normalized | 24 | 24 |
| Abilities | regex on `.../Ability_*/.../(Skelmesh|Staticmesh).uasset` | 100 model files | filtered list |
| Animations | registry + `/anim` path + finisher regex + class index | 22,927 union | 22,927 entries |
| Maps | valorant-api list + `.umap` existence + `MapDataAsset` fallback | 27 named, 927 `.umap`, 28 data assets | 27 |
| Sounds | `GameSounds.List` | 22,154 | 22,154 |
| Finishers | `FinisherExport.List` source folders | 61 | model-only subset |

## Discovery gaps

1. **Animation path dependence.** The path scan missed **104** animation assets outside `/anim`; the class index
   fixes the inventory, but the app only uses the index after a background build and logs that a restart is needed.
2. **Effects are filtered by model.** Effect-only abilities and finishers are intentionally hidden, but there is no
   metadata-only browser for them. The second pass found **60 of 121 ability folders** without a UI-eligible model.
3. **Maps are a flat list.** The source has 927 `.umap` packages, 28 map data assets and 43 sublevels on Ascent alone;
   the UI exposes a name/export button, not a level tree.
4. **Attachments and chroma/levels are not browsable.** They are selectable inside a skin/buddy detail panel, not
   first-class catalog entries. Attachments alone are **11,929 packages / 3,816 textures**.
5. **Melee is not a family.** 180 melee skins / 299 levels / 442 chromas are reachable as “Knife” tiles but excluded
   from `WeaponFamilies` and the 561-slot weapon audit.
6. **VFX and material/texture metadata are not browsable.** 18,092 particle systems and 61,385 textures exist; the
   UI only exposes the subset used by a selected export.
7. **External name dependency.** Map display names come from valorant-api.com; the pak fallback lists technical
   names, not the game’s localized names.

## Recommendations

- Consolidate `AssetIndex`, `AnimationIndex` and `classscan` into one versioned `MetadataIndex` with views for
  packages/classes, animation assets, dependencies and map levels.
- Make class-index construction a background task with visible progress and a “rebuild index” action.
- Keep registry normalization in `AssetCatalog` and use it everywhere.
- Add a metadata-only “Effect/VFX” browser and a map inspector rather than hiding unrepresentable assets.
- Add a source provenance panel to every tab (package path, class, dependencies, known approximations).

## Reproduction

```powershell
GoldExport.exe classscan 0
GoldExport.exe inventory
GoldExport.exe tabaudit
GoldExport.exe animindex
GoldExport.exe graph 0 "Characters/Wushu"
GoldExport.exe plan "/Game/Characters/Wushu/S0/3P/Models/TP_Wushu_S0_Skelmesh" 4
GoldExport.exe coverage "<export-root>"
```

Evidence artifacts are written under the audit output folder; they are local research data and are not committed.
