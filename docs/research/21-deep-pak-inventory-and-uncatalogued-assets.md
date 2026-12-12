# Deep pak inventory and uncatalogued asset families (second pass)

This document records the second pak-exploration pass performed after the consolidated research library (files 00–20).
It is documentation-only; no application source code was changed. The purpose is to answer one question with
evidence: **what does the pak contain that the current tabs still do not represent?**

> **Third-pass correction:** `30-complete-catalog-measurements.md` loads every primary asset and resolves the exact
> counts. Use it for the authoritative numbers where this document uses an estimate (notably 178 ability path
> objects / 130 ability roots, 5,220 melee slots, 2,746 levels / 2,997 chromas, 34 model finishers).

The earlier inventory (file 20) established the global totals and the first-pass catalogs. This pass measured the
large asset families that sit behind the tabs but were not counted independently: abilities, weapon attachments,
melee content, finishers, buddies, totems, map sublevels and baked map data.

## Method

The measurements use existing diagnostics and object dumps; no new production code was added:

| Command | What it measures |
|---|---|
| `GoldExport.exe classscan 0 "<path-filter>"` | Package headers only: package count, top-level asset count, export-class histogram, examples, failures, animation assets outside `/anim`. |
| `GoldExport.exe search "<term>" ...` | Every provider file path containing any term. Used to enumerate folders, sublevels and file types. |
| `GoldExport.exe dumpasset "<object path>"` | Loads one object/CDO and prints property names, values, maps, arrays and class names. |
| `GoldExport.exe listexports "<package>"` | Lists the exports inside one package. |
| `GoldExport.exe animrelations <agent> <skin>` | Reads explicit agent/weapon animation-slot maps and checks them against the catalog. |
| `GoldExport.exe census` | Loads all 1,443 skin CDOs and writes levels/chromas per skin. |
| `GoldExport.exe matdump`, `texprobe` | Material parameter counts/switches and texture mip export. |

The package-header scans are independent of the asset registry and of the UI. They therefore measure the source
inventory, not what the application currently chose to load.

## Global baseline

| Metric | Value |
|---|---:|
| `.uasset` + `.umap` packages | **293,283** |
| Top-level assets | **368,434** |
| Distinct export class names | **74,724** |
| Scan failures | **0** |
| Parallel wall time | **34.55 s** |
| Registry entries | 40,787 |
| Registry classes | 49 |
| Registry primary types | 101 |

The 74,724 class figure is dominated by one-off Blueprint-generated data-asset classes. It is useful as proof that
class names are not a UI taxonomy; primary-asset tags, base classes and explicit property references are.

## Newly measured families

| Family | Packages | Top-level assets | Distinct classes | Key contents |
|---|---:|---:|---:|---|
| Ability folders (`/Characters/*/S0/Ability_*`) | **14,684** | **17,982** | **3,323** | 7,343 `AnimSequence`, 1,424 `AnimMontage`, 678 `ParticleSystem`, 174 `DataTable`, **178 `AbilityPrimaryAsset` path objects / 169 classes / 130 roots**, 123 `UIData`, 85 `SkeletalMesh`, 71 `StaticMesh`, 33 `AkAudioEvent` |
| Weapon attachments (`/Equippables/Guns/Attachments/`) | **11,929** | **15,118** | **3,203** | 3,816 `Texture2D`, 2,914 `MaterialInstanceConstant`, 833 `ParticleSystem`, 481 `StaticMesh`, 253 `SkeletalMesh`, 139 `AnimSequence`, 92 `AnimMontage`, 18 `Skeleton`, 17 `AnimBlueprintGeneratedClass` |
| Melee (`/Equippables/Melee/`) | **25,895** | **32,601** | **6,723** | 5,234 `MaterialInstanceConstant`, 3,459 `Texture2D`, 3,194 `ParticleSystem`, 2,464 `StaticMesh`, 1,787 `AnimSequence`, 1,449 `AnimMontage`, 302 `SkeletalMesh`, 81 `AnimBlueprintGeneratedClass`, 70 `Skeleton` |
| Finishers (`/Equippables/Finishers/`) | **7,562** | **7,851** | **314** | 2,490 `MaterialInstanceConstant`, 1,394 `Material`, 1,189 `Texture2D`, 846 `StaticMesh`, 718 `ParticleSystem`, 284 animations, 131 `AkAudioEvent`, 45 `SkeletalMesh` |
| Buddies (`/Equippables/Buddies/`) | **13,147** | **17,909** | **4,771** | 4,996 `Texture2D`, 2,149 `MaterialInstanceConstant`, 630 `StaticMesh`, 180 `SkeletalMesh`, 100 `ParticleSystem`, 40 `AnimSequence`, 5 `AnimBlueprintGeneratedClass` |
| Totems (`/Equippables/Totems/`) | **1,270** | **1,503** | **250** | 302 animations (187 sequences + 115 montages), 235 `Texture2D`, 184 `MaterialInstanceConstant`, 95 `ParticleSystem`, 66 `StaticMesh`, 32 `SkeletalMesh`, 18 `AnimBlueprintGeneratedClass` |

These six filters cover **74,487 packages** and **92,964 top-level assets** — roughly a quarter of the pak by
package count. None of them is a separate top-level UI tab today.

### Why these counts matter

- The first-pass tab audit reported **100 ability model files** and **61 finisher source folders**. The source
  contains **17,982 ability assets** and **7,851 finisher assets**. The tabs are model browsers, not catalog
  browsers.
- The first-pass weapon audit reported **20 families / 561 explicit slots**. It iterated `WeaponFamilies`, which
  only accepts paths containing `Guns` (`AssetCatalog.cs:89-101`). The **180 melee skins** are therefore excluded
  from that audit, even though `WeaponSkins` returns them. The third pass loaded all 1,443 skins and found
  **38,769 explicit slots**; 561 was only a representative gun-family figure.
- Attachments are not a tab at all, yet the attachment folder contains more packages than the entire finisher
  family and 3,816 textures of its own.

## Ability subsystem

### Inventory

| Metric | Value |
|---|---:|
| Ability packages | 14,684 |
| Ability top-level assets | 17,982 |
| Distinct classes | 3,323 |
| `AbilityPrimaryAsset_*` path objects | **178** |
| Unique `AbilityPrimaryAsset_*` classes | **169** |
| `UIData_*` assets | **123** |
| `DataTable` assets | **174** |
| Ability animations (`AnimSequence` + `AnimMontage`) | **8,767** |
| `SkeletalMesh` / `StaticMesh` | 85 / 71 |
| `ParticleSystem` | 678 |
| `Texture2D` | 354 |
| `AimOffsetBlendSpace` | 311 |
| `MaterialInstanceConstant` | 277 |
| `AnimBlueprintGeneratedClass` | 68 |
| `AkAudioEvent` | 33 |
| `PhysicsAsset` | 23 |
| Ability roots | **130** |
| Roots with a UI-eligible skel/static mesh | **61** |
| Roots without one (effect-only or non-mesh) | **69** |
| Roots with `CharacterAnims*` maps | **109** |
| Explicit slots (root de-duplicated) | **2,098** |
| Explicit slots (per primary-asset row) | **2,119** |
| Ability-folder catalog animations | **8,750** |

The 130 roots cover 30 agents plus subroots such as `Console`, `Gun`, `Glide` and map-target variants. The 178 path
objects exceed 130 because some roots contain multiple primary assets. The 2,098 explicit slots are root-deduplicated;
the per-primary-asset sum is 2,119. The registry reports **178 normalized `AbilityDataAsset`**, matching the 178 path
objects; the earlier 169 figure was a unique-class count, not a total. This is now reconciled by the third pass.

### Ability data model (measured)

`dumpasset` on `AbilityPrimaryAsset_Wushu_E_C`:

```text
Equippable -> /Game/Characters/Wushu/S0/Ability_E/Ability_Wushu_E_Dash.Ability_Wushu_E_Dash_C
UIData     -> /Game/Characters/Wushu/S0/Ability_E/UIData_Wushu_E.UIData_Wushu_E_C
Uuid       -> E896009E4F106FD059CF8AA2B407DAC4
```

`dumpasset` on `UIData_Wushu_E_C`:

```text
DisplayName  = Tailwind
Description  = INSTANTLY prepare a dash. REACTIVATE to dash forward or in your movement direction.
DisplayIcon  = TX_Wushu_Dash
```

`dumpasset` on `Ability_Wushu_E_Dash_C` exposes the gameplay/equippable side:

```text
EquippableSlot                 = EAresItemSlot::Ability2
CharacterAnimsUpperBody3P      = { IdleAimUpperBody3P -> TP_null_AimOffset }
AlwaysMovementRatio            = 0.85
OverrideHolstering             = True
WarningFXC                     = FXC_Wushu_E_PrimeEndingWarning_C
ContinuousNoiseLabel           = WushuDash
Mesh1P / Mesh3P                = WeaponMesh1P / WeaponMesh3P
Meshes                         = SkeletalMeshComponent[2]
```

This is direct evidence that abilities have their own explicit animation-slot maps, equipment state and mesh
components. The current ability tab reads none of these relationships; it builds a list from model file paths only
(`MainViewModel.cs:393-425`) and uses a name-prefix filter for animations (`AnimationFilterOption.cs:57-58`).

### Ability animation distribution

Filename prefixes in the 14,684 ability `.uasset` files:

| Prefix | Files | Notes |
|---|---:|---|
| `TP_` | 5,876 | Third-person body/prop clips |
| `FP_` | 2,808 | First-person clips |
| `AB_` | 770 | Ability 1P prefix |
| `ABTP_` | 412 | Ability 3P prefix |
| `ABCS_` | 10 | Character-select ability clips |
| `CS_` | 4 | Character select |
| `GN_` | 4 | Gun-side clips |

The ability animation filter accepts only `AB_`, `ABTP_` and `ABCS_`. The remaining **~8,684 FP/TP files** in the
same folders are invisible when the user selects an ability in the Animations tab. Some of those files are models or
materials, but the class scan's 8,767 animation assets confirm the scale of the mismatch. This is a UI filter bug,
not a source-data absence.

### Effect-only abilities

69 of 130 ability roots have no `Skelmesh`/`Staticmesh` under the root. The current tab hides them completely.
Examples include roots whose visual representation is particles, decals, walls, smoke, fire, or script-spawned
objects. The source still has their `AbilityPrimaryAsset`, `UIData`, DataTables, animations and VFX. They should be
metadata-only entries with an explicit “effects only” status, not absent rows.

## Weapon attachments

### Inventory

| Metric | Value |
|---|---:|
| Attachment packages | 11,929 |
| Attachment assets | 15,118 |
| Distinct classes | 3,203 |
| `Texture2D` | 3,816 |
| `MaterialInstanceConstant` | 2,914 |
| `ParticleSystem` | 833 |
| `StaticMesh` / `SkeletalMesh` | 481 / 253 |
| `AnimSequence` / `AnimMontage` | 139 / 92 |
| `Skeleton` | 18 |
| `AnimBlueprintGeneratedClass` | 17 |
| Registry `EquippableAttachmentDataAsset` | 30 raw / **15 normalized** |

The attachment folders are structured by attachment family and skin line, for example:

```text
/Game/Equippables/Guns/Attachments/Acog/S0/Models/GN_Acog_S0_Skelmesh
/Game/Equippables/Guns/Attachments/Acog/S0/Anims/GN_Acog_S0_Close
/Game/Equippables/Guns/Attachments/RedDot/Oni/Chromas/Black/Materials/RedDot_Oni_Black_MI
/Game/Equippables/Guns/Attachments/RedDot/StarPower/VFX/Starpower_ADS_Goldflake_MAT
```

### How attachments are referenced

The weapon/skin model already consumes some of this data during export:

- `AKPrimaryAsset_C` exposes `MaxAttachmentCost = 1`, `ForcedAttachments`, `DefaultSkin`, `UnseenContentGameplayTag`,
  `Uuid` and `bBaseContent`.
- `AK_Hellfire_PrimaryAsset_C` exposes `AttachmentOverrides`, mapping the default RedDot attachment to the
  Hellfire-specific RedDot.
- Each chroma has its own `AttachmentOverrides`, e.g. Hellfire v3 maps to
  `Attachment_Hellfire_RedDot_v3`.
- `ExportHelpers.cs:242-399` reads these overrides and replaces attachment meshes when exporting a skin.

The exporter handles the relationship, but the UI does not show it. A user cannot browse the 15 attachment data
assets, see which skins use which attachment, inspect the 139 attachment animations, or choose a non-default
attachment.

## Melee

### Inventory and catalog split

| Metric | Value |
|---|---:|
| Melee packages | 25,895 |
| Melee assets | 32,601 |
| Distinct classes | 6,723 |
| Melee skins (`WeaponSkins` path `/Equippables/Melee/`) | **180** |
| Melee levels | **296** |
| Melee chromas | **442** |
| Melee animations | **3,236** (1,787 sequences + 1,449 montages) |
| Melee `ParticleSystem` | 3,194 |
| Melee `MaterialInstanceConstant` | 5,234 |
| Melee `Texture2D` | 3,459 |
| Melee `SkeletalMesh` | 302 |
| Melee `AnimBlueprintGeneratedClass` | 81 |
| Melee `Skeleton` | 70 |

The 180 melee skins are **12.5% of all weapon skins** (180 / 1,443), **10.8% of all resolved levels**
(296 / 2,746) and **14.7% of all resolved chromas** (442 / 2,997). They are part of `WeaponSkins`, but
`WeaponFamilies` skips them because the path has no `Guns` segment. Consequently:

- `tabaudit` reports 20 families and 1,443 skins, but the families only account for 1,263 skins.
- `weaponaudit` measures 561 explicit slots across 20 representative gun families; the all-skin pass measures
  **38,769** across 1,443 skins, and **omits all melee slots** from the family audit.
- `AnimationFilterOption.Parse` for a melee weapon accepts `EQ_` and `GN_` only
  (`AnimationFilterOption.cs:66-70`). The melee animation folders are dominated by `FP_Core_Melee_*` (2,068 files)
  and `TP_Core_Melee_*` (286 files), so the melee animation view under-reports its own clips.

Exhaustive explicit-slot measurement (all 180 melee skins):

```text
180 skins × 29 slots = 5,220 explicit slot references
  1P      2,520
  UB 3P   2,340
  LB 3P     360
Missing   0
```

The 29-slot schema is identical on every melee skin. A representative map is `Melee_Nexus`:

```text
animrelations Wushu Melee_Nexus
  Weapon: 29 slots
    1P      14
    UB 3P   13
    LB 3P    2
  Missing: 0
```

The 29 slots include `IdleBaseAnimSlot1P`, `IdleAdditiveAnimSlot1P`, `JumpAnimSlot1P`, `LookAnimSlot1P`,
`RunAnimSlot1P`, `CrouchAnimSlot1P`, and the corresponding 3P upper/lower-body slots. This is the same map schema as
guns; the audit simply never visited melee.

## Finishers, buddies and totems

### Finishers

| Metric | Value |
|---|---:|
| Source folders | **61** |
| Folders with ≥1 model | **34** |
| Effect-only folders | **27** |
| Model instances | **65** |
| Chromas | **52** |
| Packages / assets | 7,562 / 7,851 |
| `SkeletalMesh` / `StaticMesh` | 45 / 846 |
| `ParticleSystem` | 718 |
| Animations | 284 (171 sequences + 113 montages) |
| `AkAudioEvent` | 131 |
| `MaterialInstanceConstant` / `Material` | 2,490 / 1,394 |
| `Texture2D` | 1,189 |

The finisher tab lists only folders where `FinisherExport.Models` finds at least one visible mesh
(`MainViewModel.cs:1141-1155`). Effect-only finishers are therefore absent. A finisher is not only a mesh: the
folder contains the victim FXC, particle systems, materials, textures, audio and animations. The 61 folders are the
right source catalog; the model count is not.

### Buddies

| Metric | Value |
|---|---:|
| Normalized buddies | **929** |
| Packages / assets | 13,147 / 17,909 |
| Levels per buddy | **1** |
| Level rows with `Charm Animation` | **238** |
| Level rows with `Idle FXC` / `Fire FXC` | **42 / 30** |
| `SkeletalMesh` / `StaticMesh` | 180 / 630 |
| `AnimSequence` | **40** |
| `AnimBlueprintGeneratedClass` | 5 |
| `ParticleSystem` | 100 |
| `MaterialInstanceConstant` / `Texture2D` | 2,149 / 4,996 |

Buddy levels point at `CharmAttachment`, which in turn points at the `Charm` mesh, a `Charm Animation` and idle/fire
FXC. Example:

```text
GunBuddy_Afterglow_Lv1_PrimaryAsset_C
  CharmAttachment -> Gunbuddy_Attachment_Afterglow_C
  CharmLevel      -> 1
Gunbuddy_Attachment_Afterglow_C
  Charm           -> GN_Buddies_Charm_Afterglow_Skelmesh
  Charm Animation -> GN_Core_Buddies_Afterglow_Idle
  Idle FXC        -> FXC_Gunbuddy_Afterglow_Idle_C
  Fire FXC        -> FXC_Gunbuddy_Afterglow_Fire_C
```

The UI exports the charm mesh and shows the level count, but does not surface the idle animation, FXC or socket.
Only 40 buddy animations exist; this is a small, tractable set, not a reason to ignore it.

### Flexes (totems)

| Metric | Value |
|---|---:|
| Normalized flexes | **24** |
| Packages / assets | 1,270 / 1,503 |
| Animations | **302** (187 sequences + 115 montages) |
| Flex roots with `CharacterAnims*` maps | **8** |
| Explicit slots | **39** |
| Flex-folder catalog animations | **282** |
| `SkeletalMesh` / `StaticMesh` | 32 / 66 |
| `ParticleSystem` | 95 |
| `AnimBlueprintGeneratedClass` | 18 |

`Equippable_Airhorn_Totem_C` exposes:

```text
CharacterAnims1P            = { IdleBaseAnimSlot1P, IdleAdditiveAnimSlot1P }         (2)
CharacterAnimsUpperBody3P   = { CrouchUpperBody3P, IdleBaseUpperBody3P,
                                RopeIdleUpperBody3P }                                (3)
FXC Inspect                 = FXC_Totem_Inspect_Airhorn_C
```

The flex tab exports the model only. It does not group the 302 flex animations, the inspect FXC or the model-viewer
FXC. The explicit maps are available and should be shown the same way as weapon slots.

## Maps and baked data

| Metric | Value |
|---|---:|
| `.umap` packages | **927** |
| `MapDataAsset` normalized | **28** |
| Named maps in the UI | 27 |
| `.umap` under the 28 map folders | **915** |
| `_BuiltData` under the 28 map folders | **853** |
| `.ubulk` under the 28 map folders | **585** |
| Ascent sublevels | **43** |
| Ascent `_BuiltData` assets | **40** |
| Ascent `.ubulk` files | 25 |
| Global `LevelSequence` assets | **1** |

Ascent sublevels include `Ascent_Art_*`, `Ascent_Audio`, `Ascent_Lighting`, `Ascent_NavMesh`, `Ascent_Camera`,
`Ascent_Gameplay_Dynamic`, `Ascent_Mode_BombMode`, `Ascent_Mode_FFA`, `Ascent_Mode_QuickSpike` and
`Ascent_Mode_SiteRush`. The map data asset exposes:

```text
MapID            = MapID::NewEnumerator2
MapURL           = /Game/Maps/Ascent/Ascent
UIData           = Ascent_UIData_C
LevelSplashScreen= Loading_Ascent
MapToModeTags    = { BombMode, AROS, FortCollins }
Uuid             = 7EAECC1B4337BBF66AB904B8F06B3319
```

`Ascent_UIData_C` contains the localized display name, tactical description, coordinates, list-view icons, four
background images and the minimap transform (`XScalarToAdd`, `XMultiplier`, `YScalarToAdd`, `YMultiplier`). None of
these fields is read by `LoadMaps` (`MainViewModel.cs:1108-1139`), which uses valorant-api names and a pak fallback
that only derives the world path.

The 40 `_BuiltData` assets are baked lighting data. No C# or Python map exporter references `BuiltData`,
`LightMap`, `PrecomputedLighting` or `MapBuildDataRegistry`. The reconstruction therefore uses dynamic lights and
does not claim baked-lighting fidelity. Also note the global `LevelSequence` count is only **1** (a fish VFX in
HURM Helix); map animation work should prioritize AnimBlueprint/skeletal components, not LevelSequence.

## Other discovered metadata families

The class scan also exposes families that are not level geometry or gameplay meshes but are useful for a complete
browser:

| Family | Count | Notes |
|---|---:|---|
| `StreamedVideoDataAsset` | **2,710** | Normalized registry count; skin/chroma level preview videos under `/Game/Streamed/Movies/`. |
| `PlayerCardDataAsset` | **1,040** | Normalized registry count. |
| `SprayDataAsset` | **943** | Normalized registry count. |
| `PlayerTitleDataAsset` | **461** | Normalized registry count. |
| `ThemeDataAsset` | **465** | Normalized registry count. |
| `ContractDataAssetV2` | **88** | Normalized registry count. |
| `MissionDataAsset` | **983** | Normalized registry count. |
| `GameModeDataAsset` | **20** | Normalized registry count. |
| `DataTable` (all) | **588** | Class-scan asset count; includes ability tuning, premier divisions and other config. |
| `MapBuildDataRegistry` | **865** | Class-scan asset count. |

These are not all exportable to Blender, but they are recoverable metadata and should not be silently absent from an
“asset coverage” claim. Some are large enough to deserve metadata-only views (cards, sprays, titles, videos); none
should be forced into a mesh export tab.

## Source-of-truth discovery rules

The second pass confirms that the pak exposes explicit relationships. These are the fields a non-hardcoded catalog
should use:

| Domain | Source object | Fields / evidence |
|---|---|---|
| Agent identity | `CharacterDataAsset` CDO | `Character`, `UIData`, `Role`, `FullPortrait`, `CharacterBackground`, `CharacterSelectFXC`, `IntendedCharacterPerformance`, `DeveloperName`, `ShippingName`, `bIsPlayableCharacter`, `Uuid` |
| Agent abilities | `CharacterDataAsset.UIData` CDO | `Abilities` map: `Ability1`, `Ability2`, `Grenade`, `Ultimate`, `Passive` → `UIData_*` |
| Agent equipped ability classes | Character PC CDO | `StartingEquippableClasses`: `Equippable_Unarmed`, `Ability_Melee_Base`, then Q/E/C/X/passive ability BPs |
| Agent animation state | Character package | `AnimationState_GEN_VARIABLE` → `AnimsFace3P`, `AnimsLowerBody3P` |
| Weapon/skin identity | `EquippableSkinDataAsset` CDO | `Equippable`, `Levels`, `DefaultChroma`, `Chromas`, `UIData`, `AttachmentOverrides`, `Theme`, `ContentTier`, `Wallpaper`, `Uuid` |
| Skin level | `EquippableSkinLevelDataAsset` CDO | `SkinAttachment`, `UIData`, `ModelViewerFXC`, `StreamedVideo`, `Uuid` |
| Skin level model | `*_Skin_C` CDO | `Weapon 1P`, `Weapon 3P`, `Magazine 1P/3P`, `BulletMeshOverride`, `BulletMaterialOverride`, `EffectContainerOverrides`, `BuddyMount`, `Shell Casing 1P/3P` |
| Chroma | `EquippableSkinChromaDataAsset` CDO | `EquippableSkinChroma`, `UIData`, `AttachmentOverrides`, `ModelViewerFXC`, `StreamedVideo`, `Uuid` |
| Attachment | Attachment data asset | `MaxAttachmentCost`, `ForcedAttachments`, `DefaultSkin`; per-skin/chroma `AttachmentOverrides` |
| Ability | `AbilityPrimaryAsset_*` CDO | `Equippable`, `UIData`, `Uuid` |
| Ability gameplay | Ability BP CDO | `EquippableSlot`, `CharacterAnimsUpperBody3P`, `AlwaysMovementRatio`, `WarningFXC`, `NoiseEvent`, `Mesh1P/3P`, `Meshes` |
| Buddy | `EquippableCharmDataAsset` CDO | `UIData`, `Levels`, `Uuid` |
| Buddy level | `EquippableCharmLevelDataAsset` CDO | `CharmAttachment`, `CharmLevel`, `UIData`, `Uuid` |
| Buddy attachment | `Gunbuddy_Attachment_*` CDO | `Charm`, `Charm Animation`, `Idle FXC`, `Fire FXC` |
| Flex | `TotemDataAsset` CDO | `Totem`, `UIData`, `ModelViewerFXC`, `Uuid` |
| Flex equip | `Equippable_*_Totem_C` CDO | `CharacterAnims1P`, `CharacterAnimsUpperBody3P`, `CachedCharacterAnimationAssetMap`, `FXC Inspect` |
| Map | `MapDataAsset` CDO | `MapID`, `MapURL`, `UIData`, `LevelSplashScreen`, `MapToModeTags`, `Uuid` |
| Map UI | `Map_UIData_C` CDO | `DisplayName`, `TacticalDescription`, `Coordinates`, icons, backgrounds, minimap transform |
| Map levels | world package + `_BuiltData` | 43 Ascent `.umap` packages; 40 baked-lighting assets |

No hardcoded agent list, skin list, ability list or map list is needed to discover these categories. Names and
display strings are also present in `UIData`, so the external valorant-api dependency is a convenience, not a
requirement for a pak-native catalog.

## Coverage matrix (source → UI)

Legend: **Y** = present/measured, **P** = partial, **N** = not exposed, **?** = not measured.

| Family | Source | Discoverable | Parsed/indexed | UI-visible | Exportable | Reconstructed | Validated |
|---|---|---|---|---|---|---|---|
| Agents | 30 | Y | Y | Y | Y | Y | Agent audit 0 failures |
| Agent UIData (description, tags, portraits, gradients) | 30 | Y | P (name/icon only) | P | N/A | N/A | ? |
| Agent ability roster | 130 entries (4–5/agent) | Y | P (UIData read; Starting classes unused) | P (names/icons) | P (models only) | P | 30/30 agents |
| Ability primary assets | 178 path / 169 classes / 130 roots | Y | P (models only) | P | P (models) | P | 61 roots with models |
| Ability UIData (name/description/icon) | 123 | Y | P (name/key only) | P | N/A | N/A | ? |
| Ability animations | 8,750 catalog / 8,767 seq+montage | Y | Y (catalog) | P (flat list) | Y | Y | No ability-specific audit |
| Ability VFX | 678 | Y | N | N | N | N | ? |
| Ability DataTables | 174 | Y | N | N | N | N | ? |
| Skins | 1,443 | Y | Y | Y | Y | Y | 7,186 exports (prior) |
| Skin levels/chromas (resolved) | **2,746 / 2,997** | Y | Y | Y (selectors) | Y | Y | 0 load errors |
| Melee skins | 180 | Y | P (not in families) | P (tiles) | P | P | 180×29 slots audited |
| Melee explicit slots | 180 × 29 = **5,220** | Y | Y | N | P | P | 0 missing |
| Attachments | 15 data assets / 11,929 packages | Y | P | N | Y (applied) | Y | No dedicated audit |
| Attachment animations | 139 / 92 | Y | Y (catalog) | N | P | P | ? |
| Buddies | 929 | Y | Y | Y | Y (mesh) | Y | 929 levels loaded |
| Buddy animations | 40 assets / 238 refs | Y | Y (catalog) | N | N | N | 42 idle / 30 fire FXC |
| Flexes | 24 | Y | Y | Y | Y (mesh) | Y | 24 roots loaded |
| Flex animations | 302 class / 282 catalog | Y | Y (catalog) | N | N | N | 8 roots with maps |
| Finishers | 61 folders | Y | Y | P (34 with models) | P | P | 27 effect-only |
| Finisher VFX/audio | 718 / 131 | Y | N | N | N | N | ? |
| Maps | 28 data assets / 915 sublevels | Y | P | P (flat list) | Y | Y | Ascent 3,965 actors (prior) |
| Map sublevels | 915 total / 43 Ascent | Y | P | N | P | P | ? |
| Map baked lighting | 853 total / 40 Ascent BuiltData | Y | N | N | N | N | ? |
| Map UIData | 28 | Y | N | N | N/A | N/A | ? |
| Animations (global) | 22,927 union | Y | Y | Y | Y | Y | Montage/Blender tests |
| Sounds | 22,154 | Y | Y | Y | Y | Y | Prior tests |
| Player cards/sprays/titles/themes | 1,040 / 943 / 461 / 465 | Y | P | N | N/A | N/A | ? |
| Streamed videos | 2,710 | Y | P | N | N/A | N/A | ? |

## What this pass does not prove

- It does not prove that every ability or finisher VFX can be reconstructed. It only proves the source assets are
  present and discoverable.
- The second pass measured only `Melee_Nexus`; the third pass resolved all 180 melee skins (29 slots each, 5,220
  refs, 0 missing). The full audit is no longer a blocker; see `30-complete-catalog-measurements.md`.
- It does not prove that 69 effect-only ability roots have no mesh anywhere; it proves they have no
  `Skelmesh`/`Staticmesh` directly under the root. A script-spawned mesh elsewhere is possible.
- It does not measure the full attachment permutation count per skin/chroma. The override maps are present; the
  combinatorial audit is future work.
- It does not validate baked lighting reconstruction. The data exists; the exporter ignores it.

## Reproduction

```powershell
$exe = "F:\ValorantPorting\ValorantPorting\bin\Release\net10.0-windows\GoldExport.exe"

& $exe classscan 0 "Ability_"
& $exe classscan 0 "Equippables/Guns/Attachments/"
& $exe classscan 0 "Equippables/Melee/"
& $exe classscan 0 "Finisher"
& $exe classscan 0 "Equippables/Buddies/"
& $exe classscan 0 "Equippables/Totems/"
& $exe search "Ability_"
& $exe search "/Maps/Ascent/"
& $exe census
& $exe animrelations Wushu Melee_Nexus
& $exe dumpasset "/Game/Characters/Wushu/S0/Ability_E/AbilityPrimaryAsset_Wushu_E.AbilityPrimaryAsset_Wushu_E_C"
& $exe dumpasset "/Game/Characters/Wushu/Wushu_UIData.Wushu_UIData_C"
& $exe dumpasset "/Game/Maps/Ascent/Ascent_PrimaryAsset.Ascent_PrimaryAsset_C"
```

The scans write JSON under `%TEMP%\opencode\gold-export\`. They are research artifacts and are not committed.

## Findings added by this pass

The consolidated finding IDs live in `11-findings-catalog.md`. This pass adds F-21 through F-38. The inventory-related
ones are:

- F-21: ability catalog is model-only; 178 primary objects / 130 roots, 69/130 roots and 2,098 slots not represented.
- F-22: ability and melee animation filters exclude most source clips.
- F-23: melee is outside the weapon-family audit; 180 skins / 296 levels / 442 chromas / **5,220 slots**.
- F-24: attachments are a first-class 11,929-package family with no browser.
- F-25: pak-native UIData metadata is not used; the UI depends on an external API cache.
- F-26: per-level/chroma model, bullet, shell, buddy-mount and effect overrides are not inspectable.
- F-27: buddy/flex animation sets and socket/FXC relationships are not grouped or exported.
- F-29: map UIData, 43 sublevels, animated props and 40 `_BuiltData` assets are not exposed.
- F-30: first-run catalog grouping and display names still depend on the external name API when no cache exists.

The reliability/performance findings (F-28, F-31–F-38) are detailed in `27-reliability-security-and-validation.md` and
`28-performance-resource-and-scaling.md`.
