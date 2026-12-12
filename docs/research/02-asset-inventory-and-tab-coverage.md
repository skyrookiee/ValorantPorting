# Asset inventory and tab coverage

## Independent class inventory

`GoldExport.exe classscan 0` scans package headers only, never object payloads. It read **293,283** packages in
**34.55 s**, found **368,434** top-level assets, **74,724** distinct export class names (including Blueprint custom
classes), and **0 failures**.

Top classes by asset count:

| Class | Count | Example |
|---|---:|---|
| `BlueprintGeneratedClass` | 71,343 | `.../Luger_UnderTheSea_Standard_PrimaryAsset_C` |
| `Texture2D` | 61,385 | `Engine/Content/ArtTools/RenderToTexture/Textures/127grey` |
| `MaterialInstanceConstant` | 47,403 | `.../Luger_UnderTheSea_3p_MI` |
| `StaticMesh` | 26,403 | `Engine/Content/ArtTools/RenderToTexture/Meshes/S_1_Unit_Plane` |
| `AkAudioEvent` | 22,825 | `.../Play_Unreal_Input` |
| `ParticleSystem` | 18,092 | `.../MFlash_1P_VFX_Inaccuracy_Unstoppable_v1` |
| `AnimSequence` | 14,287 | `.../FP_Core_Luger_Yokai_Equip_Lv3` |
| `Material` | 10,202 | `Engine/Content/BasicShapes/BasicShapeMaterial` |
| `AnimMontage` | 6,847 | `.../FP_Core_Luger_Yokai_Equip_Lv1_Montage` |
| `WidgetBlueprintGeneratedClass` | 2,979 | `.../Widget_Aggrobot_OrbTimer_C` |
| `SkeletalMesh` | 2,173 | `.../GN_LMG_Snowglobe_Lv1_Skelmesh` |
| `MaterialFunction` | 1,083 | `.../CheckerPattern` |
| `StringTable` | 956 | `.../PlayerTitle_Strings` |
| `World` | 927 | `Engine/Content/Maps/Entry` |
| `MapBuildDataRegistry` | 865 | `Engine/Content/Maps/Entry_BuiltData` |
| `CurveFloat` | 707 | `.../SkinColor_To_Empty` |
| `DataTable` | 588 | `.../PremierDivisions_CN` |
| `PaperSprite` | 530 | `Engine/.../DummySprite` |
| `AimOffsetBlendSpace` | 455 | `.../FP_Core_Melee_Egypt_Dual_AimOffset` |
| `AnimBlueprintGeneratedClass` | 418 | `.../EQ_Core_Melee_F1_AnimBlueprint_CF_C` |
| `Skeleton` | 416 | `Engine/Content/EngineMeshes/SkeletalCube_Skeleton` |
| `PhysicsAsset` | 160 | `.../Drone_Mesh_Physics` |
| `BlendSpace` | 140 | `.../TP_Aggrobot_4_Nav_UB_Blendspace` |
| `BlendSpace1D` | 129 | `.../TP_Aggrobot_S0_4_TurnE_1DBlend` |
| `MaterialParameterCollection` | 115 | `.../Ego2_VFX_ModelViewer_MPC` |
| `TextureCube` | 110 | `Engine/Content/EngineResources/DefaultTextureCube` |

The counts are source assets, not exported assets. The class list is dominated by custom Blueprint classes, so
class-name counts alone are not a useful UI taxonomy; primary asset types are.

## Registry primary types

The registry contains **49 classes** and **101 primary types**. Raw vs normalized counts:

| Primary type | Raw | Normalized |
|---|---:|---:|
| `EquippableSkinChromaDataAsset` | 5,994 | 2,997 |
| `EquippableSkinLevelDataAsset` | 5,492 | 2,746 |
| `EquippableSkinDataAsset` | 2,886 | 1,443 |
| `EquippableCharmLevelDataAsset` | 1,858 | 929 |
| `EquippableCharmDataAsset` | 1,858 | 929 |
| `CharacterDataAsset` | 64 | 32 (30 playable after filters) |
| `TotemDataAsset` | 48 | 24 |
| `MapDataAsset` | 56 | 28 |
| `AbilityDataAsset` | 356 | 178 |
| `EquippableAttachmentDataAsset` | 30 | 15 |
| `PlayerCardDataAsset` | 2,080 | 1,040 |
| `SprayDataAsset` / `SprayLevelDataAsset` | 1,886 each | 943 each |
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

The raw 2x pattern is the registry containing both `Foo.Foo` and `Foo.Foo_C`. The app's `AssetCatalog` now
normalizes this consistently.

## Tab audit

`GoldExport.exe tabaudit`:

| Tab | Source catalog count | Rule |
|---|---:|---|
| Agents | 30 | `CharacterDataAsset`, normalized, templates excluded |
| Weapon Skins | 1,443 | `EquippableSkinDataAsset`, normalized |
| Weapon Families | 20 | `Guns/<category>/<gun>` |
| Gun Buddies | 929 | `EquippableCharmDataAsset`, normalized |
| Flexes | 24 | `TotemDataAsset`, normalized |
| Abilities (model files) | 100 | `.../Ability_*/.../(Skelmesh|Staticmesh).uasset` |
| Animations (union catalog) | 22,927 | registry + path scan + class index |
| Animations (class index) | 21,886 | package-header animation classes |
| Maps (`.umap`) | 927 | provider files |
| Map DataAssets | 28 | `MapDataAsset`, normalized |
| Sounds | 22,154 | `GameSounds.List` |
| Finishers (source folders) | 61 | `FinisherExport.List` |

These are source catalogs. The UI applies additional filters:

- Agents: 30 (agent audit: 30/30 exportable, 37 FP parts, 93 TP parts, 0 failures).
- Skins: 1,443; the full export audit previously covered 2,746 levels, 2,997 chromas and 7,186 exports with 0
  failures. The resolved CDO census matches exactly: **2,746 levels / 2,997 chromas** (0 errors); array lengths are
  2,754/3,000 because of null holes.
- **Melee:** 180 skins / 296 levels / 442 chromas / **5,220 explicit slots** (29 per skin, 0 missing).
  `WeaponFamilies` only groups `Guns/<category>/<gun>`, so the 20 families account for 1,263 skins and all melee is
  outside `weaponaudit`.
- Abilities: 100 model files; the source has **178 `AbilityPrimaryAsset` path objects / 169 classes / 130 roots**,
  123 `UIData`, 174 DataTables, 8,750 animations and **69/130 roots without a model**. Effect-only abilities are
  hidden, not absent.
- Finishers: 61 source folders; **34 have models, 27 are effect-only**. The tab lists only the 34.
- Maps: 27 names from valorant-api.com; 28 map assets, **915 sublevels, 853 `_BuiltData`, 585 `.ubulk`** across
  their folders. Ascent alone has 43 / 40 / 25.
- Sounds: 22,154 events; the tab exposes them with categories and variants.
- Buddies: 929; every buddy has **1 level**, with **238 animation refs**, 42 idle FX and 30 fire FX. They are not
  grouped in the buddy tab.
- Flexes: 24; **8 have explicit maps (39 slots)**, 282 path-catalog animations, 18 model-viewer FX, 5 inspect FX.

## Coverage matrix

| Asset family | Source | Indexed/parsed | UI | Export | Reconstruction | Validation |
|---|---|---|---|---|---|---|
| Agents | 30 playable | 30/30 | 30 | Yes | Blender PSK/PSA | Agent audit 0 failures |
| Agent FP/TP/CS models | 37 FP + 93 TP parts | Yes | Model selector | Yes | PSK | Agent audit |
| Agent face animations | 30 × 6–7 refs | 211 refs | In animation list, not grouped | PSA | Yes | animstateaudit 0 missing |
| Agent lower-body/glide | Wushu 3 refs | 3 refs | In animation list | PSA | Yes | animstateaudit |
| Weapon skins | 1,443 | 1,443 | 1,443 | Yes | glTF/PSK | 7,186 exports, 0 failures (prior) |
| Skin levels/chromas | 2,746 / 2,997 | Yes | Level/chroma selectors | Yes | Yes | Prior audit |
| Weapon animation slots | 38,769 refs / 1,443 skins | 38,769 | Shown as summary only | Pairing is partial | Partial | 0 non-placeholder missing |
| Attachments | 30 primary assets | 30 | Not a tab | Applied automatically | Yes | No dedicated audit |
| Gun buddies | 929 | 929 | 929 | Yes | PSK | No dedicated audit |
| Buddy animations | 2 known + index | Indexed | Animation list | PSA | Yes | Not UI-grouped |
| Flexes | 24 | 24 | 24 | Yes | PSK | No dedicated audit |
| Abilities | 356 primary / 100 model files | 100 | Filtered list | Yes | PSK/static | No full audit |
| Effect-only abilities | Unknown | Partially discoverable | No | No | Metadata only | Not validated |
| Maps | 927 `.umap` / 28 data assets | World DTO | 27 named maps | Native/USD | Strong | Ascent 3,965 actors, 6,136 instances |
| Map sublevels | 43 on Ascent | DTO | Not shown | Combined | Partial | No UI |
| Map animated props | Class index finds examples | Indexed | No | No | No | Not validated |
| VFX | 18,092 ParticleSystem | Class inventory | Only ability/finisher effects | Metadata | No Niagara | Not validated |
| Sounds | 22,154 | 22,154 | 22,154 | WAV | N/A | No full audit |
| Finishers | 61 source folders | 61 | Model-only subset | Yes | PSK | No full audit |
| Materials | 10,202 + 47,403 MIC | On demand | Selected asset details | PBR approximation | Partial | Fidelity reports |
| Textures | 61,385 | On demand | Selected asset details | PNG/mips | Partial | texprobe samples |

## Findings

### A-01 — High — UI exposes only a fraction of source metadata

The registry has 101 primary types; the UI directly gates four and has specialized lists for animations, maps,
sounds and finishers. Attachments, chroma/level browser entries, buddy levels, themes, content tiers, wallpapers,
player cards, sprays, titles and map sublevels are not browsable. The source data is present; the gap is
presentation and relationship modeling.

### A-02 — High — Explicit animation slots are invisible

The weapon CDO exposes **38,769 named animation slots across 1,443 skins** (the 561 figure covered 20 representative
gun families only); the UI shows a summary and pairs one-shot clips by name. Users cannot see which slot a clip
fills, which clips belong to a specific skin, or which clips are missing.

### A-03 — Medium — Effect-only assets are not discoverable

The class scan finds 18,092 ParticleSystem assets, 61 finisher source folders and effect-only abilities. The UI
shows only the subset that has a model. A metadata-only VFX/effect browser would make these assets discoverable
without pretending they can be reconstructed.

### A-04 — Medium — Map tab is a list, not an inspector

Ascent alone has 43 sublevels and 3,965 reconstructed actors. The map tab exposes a name and an export button, not
the level tree, actor/component counts, missing components, animated props or source package paths.

### A-05 — Low — Tab counts are not visible to users

The UI does not show source count vs loaded count vs failed count, so a partial load looks the same as a complete
one. A small coverage indicator per tab would make failures visible.
