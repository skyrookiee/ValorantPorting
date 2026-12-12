# Weapon skins, levels, chromas, melee and attachments

This document is the deep-dive on the weapon side of the catalog. It records what the pak exposes for a skin, level,
chroma and attachment; what the current weapon tab shows; and which source relationships are still unused.

Documentation-only. No source code was changed.

## 1. Catalog size (measured from CDOs, not just the registry)

`census` initially counted array lengths; the third-pass resolver loaded every level/chroma object and filtered null
holes:

| Metric | Value |
|---|---:|
| Normalized skins | **1,443** |
| Skin CDO load errors | **0** |
| Levels (resolved objects) | **2,746** |
| Chromas (resolved objects) | **2,997** |
| Levels (array length, including null holes) | 2,754 |
| Chromas (array length, including null holes) | 3,000 |
| Registry levels / chromas (normalized) | 2,746 / 2,997 |
| Load time for all 1,443 CDOs | **5.31 s** |

The resolved counts match the registry exactly. The 8 level / 3 chroma difference from the array lengths is null
holes (the exporter already handles them at `ExportHelpers.cs:490-493`). **Use 2,746/2,997 as the authoritative
variant counts**; do not use array lengths as exportable variants.

### Level/chroma overrides (third pass)

| Metric | Value |
|---|---:|
| Skins with skin-level `AttachmentOverrides` | **965** |
| Levels with `BulletMeshOverride` | **556** |
| Levels with `Shell Casing 1P` | **537** |
| Levels with `BuddyMount` | **593** |
| Levels with `EffectContainerOverrides` | **1,599** |
| Levels with `ModelViewerFXC` | **1,471** |
| Levels with `StreamedVideo` | **1,883** |
| Chromas with `AttachmentOverrides` | **943** |
| Chromas with `ModelViewerFXC` | **983** |
| Chromas with `StreamedVideo` | **895** |

These are counts of non-null references, not guesses. They are the concrete scope for the per-level/per-chroma
inspector (R-24).

### Level/chroma distribution

| Levels | Skins |
|---:|---:|
| 1 | 875 |
| 2 | 124 |
| 3 | 171 |
| 4 | 255 |
| 5 | 18 |

| Chromas | Skins |
|---:|---:|
| 1 | 894 |
| 2 | 29 |
| 3 | 37 |
| 4 | 481 |
| 5 | 2 |

The 4-level/4-chroma pattern is the standard premium skin shape. Any UI that assumes “one model per skin” is wrong
for 568 skins (1,443 − 875) and any UI that assumes one chroma is wrong for 549 skins.

### Family split

`WeaponFamilies` groups only paths under `Equippables/Guns/<category>/<gun>/`:

| Family | Skins | Levels | Chromas |
|---|---:|---:|---:|
| Sidearms/BasePistol | 200 | 514 | 263 |
| **Melee (not a family)** | **180** | **296** | **442** |
| Rifles/AK | 108 | 241 | 261 |
| Rifles/Carbine | 108 | 227 | 242 |
| SubMachineGuns/MP5 | 78 | 146 | 186 |
| Sidearms/Revolver | 70 | 143 | 160 |
| Sidearms/Luger | 69 | 120 | 150 |
| SniperRifles/DMR | 68 | 123 | 150 |
| SniperRifles/Boltsniper | 67 | 138 | 151 |
| Rifles/Burst | 64 | 103 | 132 |
| Shotguns/AutoShotgun | 58 | 87 | 114 |
| Sidearms/AutoPistol | 56 | 89 | 103 |
| SniperRifles/Leversniper | 53 | 80 | 97 |
| HvyMachineGuns/LMG | 48 | 76 | 96 |
| SubMachineGuns/Vector | 48 | 71 | 97 |
| Shotguns/PumpShotgun | 45 | 75 | 86 |
| Sidearms/Slim | 41 | 65 | 79 |
| HvyMachineGuns/HMG | 40 | 76 | 91 |
| SniperRifles/Doublesniper | 25 | 47 | 65 |
| Sidearms/Compact | 12 | 21 | 24 |
| Rifles/BattleRifle | 5 | 8 | 8 |

These are **resolved** level/chroma objects (null holes removed); the totals are 2,746 levels / 2,997 chromas. The
array lengths were 2,754/3,000.

The 20 gun families account for 1,263 skins. The 180 melee skins are reachable through `WeaponSkins` and the UI's
“Knife” row, but they are not represented in `WeaponFamilies`, `weaponaudit`, the family audit table, or the
`Guns/<category>/<gun>` assumptions in `AnimationPairs`.

## 2. What a skin actually points at

`AK_Hellfire_PrimaryAsset_C` (shipping name “Primordium Vandal”) is a useful complete example:

```text
Equippable          -> /Game/Equippables/Guns/Rifles/AK/AKPrimaryAsset.AKPrimaryAsset_C
Levels              -> [Lv1, Lv2, Lv3, Lv4] PrimaryAssets
DefaultChroma       -> Chromas/Standard/AK_Hellfire_Standard_PrimaryAsset_C
Chromas             -> [Standard, v1, v2, v3]
UIData              -> AK_Hellfire_UIData_C
AttachmentOverrides -> Attachment_Base_Reflex_RedDot_C -> Attachment_Hellfire_RedDot_C
Theme               -> /Game/Themes/Theme_Hellfire_PrimaryAsset_C
ContentTier         -> /Game/ContentTiers/Exclusive_PrimaryAsset_C
Wallpaper           -> /Game/Equippables/Melee/Hellfire/Hellfire_Collections_Background
Uuid                -> A70FD50844EA8DE33B30D3A7EB9DB42E
```

The skin's `UIData` carries `DisplayName = Primordium Vandal`, `DisplayNameAllCaps`, and `DisplayIcon`. The chroma
UIData carries `FullRender`, `Swatch`, and a chroma-specific display name. These are all recoverable from the pak.

### Level primary asset

`AK_Hellfire_Lv1_PrimaryAsset_C`:

```text
SkinAttachment -> AK_Hellfire_Lv1_Skin_C
UIData         -> AK_Hellfire_Lv1_UIData_C
StreamedVideo  -> /Game/Streamed/Movies/Hellfire/AK_Hellfire_Lv1_StreamedVideo_C
Uuid           -> 8820F9C143D355EBF15A53ABAAC6F49E
```

Level 4 adds `ModelViewerFXC`. The streamed videos are a separate 2,710-asset catalog; the UI never exposes them.

### Level skin (`*_Skin_C`)

This is where the actual per-level models and overrides live:

```text
Weapon 1P                  -> GN_AK_Hellfire_Skelmesh
1p MaterialOverrides       -> [AK_Hellfire_MI]
Magazine 1P                -> GN_AK_Magazine_Hellfire_Staticmesh
1pMagazine MaterialOverrides -> [AK_Hellfire_MI]
Weapon 3P                  -> GN_AK_Hellfire_Skelmesh
3p Material Overrides      -> [AK_Hellfire_3p_MI]
Magazine 3P                -> GN_AK_Magazine_Hellfire_Staticmesh
3pMagazineMaterial Overrides -> [AK_Hellfire_3p_MI]
BulletMeshOverride         -> Bullet_Hellfire_762_StaticMesh
BulletMaterialOverride     -> Bullets_Hellfire_MI
EffectContainerOverrides   -> {
    FXC_AK_Fire       -> FXC_AK_Hellfire_Fire_C
    FXC_AK_Equip      -> FXC_AK_Hellfire_Equip_C
    FXC_AK_FastEquip  -> FXC_AK_Hellfire_FastEquip_C
    FXC_AK_Inspect    -> FXC_AK_Hellfire_Inspect_C
    FXC_AK_Reload     -> FXC_AK_Hellfire_Reload_C
}
BuddyMount                 -> GN_Buddies_Mount_Hellfire_Skelmesh
BuddyMountMaterial         -> Buddy_Mount_Hellfire_MI
Shell Casing 1P/3P         -> Shell_Hellfire_762_StaticMesh
Shell Casing Material 1P   -> Bullets_Hellfire_MI
```

The exporter already uses the weapon/magazine meshes, material overrides and `AttachmentOverrides`
(`ExportHelpers.cs:220-399`). It does **not** read `BulletMeshOverride`, `Shell Casing`, `BuddyMount`,
`EffectContainerOverrides`, `StreamedVideo` or `Wallpaper`; those properties are currently ignored by the C# code.
The UI does not show the bullet mesh, shell casing, buddy mount, effect overrides, streamed video or level UUID. A
user cannot tell why a level looks different or which FX it replaces.

### Chroma

`AK_Hellfire_v3_PrimaryAsset_C`:

```text
EquippableSkinChroma  -> AK_Hellfire_v3_Chroma_C
UIData                -> AK_Hellfire_v3_UIData_C
AttachmentOverrides   -> .../Chromas/v3/Attachment_Hellfire_RedDot_v3_C
ModelViewerFXC        -> FXC_AK_Hellfire_Lv3-4_V3_Modelviewer_C
StreamedVideo         -> AK_Hellfire_v3_StreamedVideo_C
Uuid                  -> 3A39FD1E4A510D8D2D78FD9F7FC2FB84
```

The chroma is not just a color; it can change attachment models, model-viewer effects and preview video. The current
selector applies the chroma but does not expose these dependencies.

## 3. Explicit weapon animation slots

### What `weaponaudit` measured

The first-pass audit read `CharacterAnims*` maps from 20 gun families:

| Metric | Value |
|---|---:|
| Families | 20 |
| Explicit slot references | **561** |
| Literal `None` values | 2 |
| Non-null references missing from the 22,927 catalog | 0 |

Per-family slot counts range from 18 (AutoPistol) to 42 (HMG). The maps distinguish:

- `CharacterAnims1P`: look, look2, idle base, idle additive, jump, jump land, run, crouch walk, walk, crouch idle,
  disabled.
- `CharacterAnimsUpperBody3P`: crouch aim, idle aim, crouch, rope idle/look/turn, idle base, idle, rope idle
  additive.
- `CharacterAnimsAltModeUpperBody3P`: alt-mode equivalents.
- `CharacterAnimsLowerBody3P`: lower-body idle.

### All 1,443 skins (third pass)

The 561 figure is only 20 representative gun families. Loading every skin gives:

| Metric | Value |
|---|---:|
| Skins loaded | **1,443** |
| Explicit slots | **38,769** |
| `CharacterAnims1P` | 16,271 |
| `CharacterAnimsUpperBody3P` | 14,664 |
| `CharacterAnimsAltModeUpperBody3P` | 3,128 |
| `CharacterAnimsAltmode1P` | 2,539 |
| `CharacterAnimsLowerBody3P` | 2,127 |
| `CharacterAnimsAltModeLowerBody3P` | 40 |
| Literal `None` refs | 88 |
| `FP_NullAdd` placeholder refs | 150 |
| Other unresolved refs | **0** |

Slot counts range from 18 to 42; 180 skins (melee) have 29. The 38,769 total is 69× the representative 561 figure.
`FP_NullAdd` is a real placeholder asset outside `/anim`; it is not a missing animation. The UI must show per-skin
slots, not one family representative.

### The AK is not AK-only

`AssaultRifle_AK_C` proves that name-based pairing is unsafe:

```text
CharacterAnims1P:
  LookAnimSlot1P          -> Carbine/S0/1P/Anims/FP_Core_Carbine_S0_AimOffset
  Look2AnimSlot1P         -> Carbine/.../FP_Core_Carbine_S0_AimOffset2
  IdleBaseAnimSlot1P      -> AK/.../FP_Core_AK_S0_IdlePose
  IdleAdditiveAnimSlot1P  -> Burst/.../FP_Core_Burst_S0_IdleAdd
  JumpAnimSlot1P          -> Burst/.../FP_Core_Burst_S0_JumpAdd
  RunAnimSlot1P           -> Burst/.../FP_Core_Burst_S0_RunAdd
  WalkAnimSlot1P          -> Burst/.../FP_Core_Burst_S0_WalkAdd
  CrouchWalkAnimSlot1P    -> Burst/.../FP_Core_Burst_S0_WalkAdd
  DisabledAnimSlot1P      -> AK/.../FP_Core_AK_S0_GunDownPose
```

A search for “AK” or a folder filter for `Rifles/AK` would miss the Carbine aim offsets and Burst movement additives.
The explicit map is the only reliable evidence for these shared poses. This is the strongest argument for making
`AnimationRelationships` the first authority.

### One-shot actions still need a separate resolver

The `CharacterAnims*` maps are **state/pose maps**. They do not list every one-shot montage (Fire, Reload, Equip,
Inspect). Those clips live in `.../Anims` and are currently paired by name:

```text
FP_Core_AK_S0_Reload -> GN_Core_AK_S0_Reload
TP_Core_AK_S0_Reload_UB -> GNTP_Core_AK_S0_Reload
```

`animinventory` measured the limits of that heuristic:

| Metric | Value |
|---|---:|
| Distinct animation names under `/anim` | 22,721 |
| FP core gun-action clips paired with a gun clip | **2,046 / 3,465** |
| TP core gun-action clips paired with a gun clip | **95 / 297** |
| Core gun actions with no resolved gun pair | **3,936** |

The 3,936 “missing” pairs are not all defects; some actions legitimately have no gun animation, and some are skin
variants whose base gun clip is used. But the heuristic cannot tell the difference. The UI should label these as
“name-only” or “no gun pair,” not silently treat them as exact.

The right resolver order for one-shot actions is:

1. A direct montage/anim reference on the weapon, skin level, ability or animation blueprint, if present.
2. A montage section/slot relationship between the arm montage and gun montage.
3. Skeleton compatibility plus shared action slot.
4. Name convention, labeled as a guess.
5. No pair.

## 4. Melee is a full weapon category, not a knife afterthought

| Metric | Value |
|---|---:|
| Melee skins | **180** |
| Melee levels / chromas | **296 / 442** |
| Melee packages / assets | **25,895 / 32,601** |
| Melee animations | **3,236** |
| Melee explicit slots (all 180) | **5,220** (29/skin), 0 missing |
| Melee `ParticleSystem` | 3,194 |
| Melee `MaterialInstanceConstant` | 5,234 |
| Melee `Texture2D` | 3,459 |
| Melee `SkeletalMesh` | 302 |
| Melee `AnimBlueprintGeneratedClass` | 81 |

Every melee skin uses the same 29-slot schema: 2,520 1P, 2,340 UB 3P and 360 LB 3P references. The representative
`Melee_Nexus` map:

```text
1P      14 slots
UB 3P   13 slots
LB 3P    2 slots
Total   29 slots
```

Melee clips use `FP_Core_Melee_*` and `TP_Core_Melee_*` in addition to `EQ_*`. The melee animation filter accepts
only `EQ_` and `GN_` (`AnimationFilterOption.cs:66-70`), so it hides the majority of melee animation content. The
melee tab must not reuse the gun-family assumptions without a melee branch.

## 5. Attachments

### Inventory

| Metric | Value |
|---|---:|
| Attachment packages | 11,929 |
| Attachment assets | 15,118 |
| `Texture2D` | 3,816 |
| `MaterialInstanceConstant` | 2,914 |
| `ParticleSystem` | 833 |
| `StaticMesh` / `SkeletalMesh` | 481 / 253 |
| `AnimSequence` / `AnimMontage` | 139 / 92 |
| Registry attachment data assets | 30 raw / **15 normalized** |

Attachment families include ACOG, RedDot and Extra. Each skin line can override the base attachment model and each
chroma can override it again. The data model is:

```text
AKPrimaryAsset
  MaxAttachmentCost = 1
  ForcedAttachments = <set>
  DefaultSkin       = AssaultRifle_AK_Standard_PrimaryAsset

AK_Hellfire_PrimaryAsset
  AttachmentOverrides: base RedDot -> Hellfire RedDot

AK_Hellfire_v3_PrimaryAsset
  AttachmentOverrides: base RedDot -> Hellfire RedDot v3
```

The exporter reads `AttachmentOverrides` and replaces the attachment mesh when exporting a skin. This is good: the
relationship is not lost. The UI gap is discoverability. There is no attachment tab, no attachment slot list, no
attachment animation set, and no indication of which attachment a skin forces or overrides.

### Why a separate attachment browser is justified

- 11,929 packages is larger than the finisher family (7,562) and the totem family (1,270).
- 3,816 textures and 2,914 material instances are too many to hide inside a skin detail panel only.
- Attachments have their own skeletons (18), animation blueprints (17), animations (139 sequences/92 montages) and
  particle systems (833). They are a mini weapon family.
- The registry has only 15 normalized data assets, so an attachment browser can be a compact list of 15 entries plus
  the skin-line variants beneath each one. It does not need to list 11,929 packages flat.

## 6. Current UI vs source

| Feature | Current UI | Source evidence | Gap |
|---|---|---|---|
| Skin list | 1,443 tiles / family sidebar | `EquippableSkinDataAsset` | Good |
| Level selector | Yes | `Levels` array | Good |
| Chroma selector | Yes | `Chromas` array | Good |
| Theme / tier | Text | `Theme`, `ContentTier` | Good |
| Source path | Text | Package path | Good |
| Explicit slot summary | Text | 38,769 refs across 1,443 skins | Good, but only a summary; not authoritative for pairing |
| Attachments | Applied silently on export | `AttachmentOverrides` | No browser, no slot list |
| Level model overrides | Used on export | `Weapon 1P/3P` | Not shown |
| Bullet / shell / buddy mount | Not used/not shown | `BulletMeshOverride`, `Shell Casing`, `BuddyMount` | Missing |
| Effect container overrides | Not used | `EffectContainerOverrides` | Missing |
| Streamed video | Not shown | `StreamedVideo` | Missing |
| Wallpaper | Not shown | `Wallpaper` | Missing |
| UUID | Not shown | `Uuid` | Missing |
| Melee family | Knife tiles only | 180 skins / 5,220 slots | No melee family; slots unaudited in UI |
| Melee animations | Filter accepts EQ_/GN_ only | FP_/TP_ melee clips | Under-reported |
| One-shot pairing confidence | Name-based, no label | montage/anim references | Unverified |

## 7. Recommended data model

Add a `WeaponDetail` model with:

```text
Skin
  PackagePath, Uuid, DisplayName, Theme, ContentTier, Wallpaper
  Levels[]: LevelPath, Uuid, SkinAttachment, UIData, ModelViewerFXC, StreamedVideo
  Chromas[]: ChromaPath, Uuid, UIData, ModelViewerFXC, StreamedVideo, AttachmentOverrides
  Attachments[]: BaseAttachment, OverrideAttachment, Source (skin/chroma)
  ExplicitSlots[]: Map, Slot, ObjectPath, ClassName
  ActionPairs[]: ArmClip, GunClip, Confidence, Evidence
  Models[]: 1P/3P, Magazine, Bullet, Shell, BuddyMount
  Effects[]: BaseEffect, OverrideEffect
```

Melee is the same model with `Category = Melee`, `PathPart = /Equippables/Melee/`, and its own slot map.

## 8. Acceptance criteria

- The weapon tab shows 1,443 skins and 180 melee skins, with no family silently dropping melee.
- Every skin shows its levels, chromas, theme, tier, UUID, wallpaper and attachment overrides.
- Every level shows its 1P/3P model, magazine, bullet, shell, buddy mount and effect overrides.
- Every skin/chroma attachment override is visible and traceable to the attachment asset.
- Every explicit `CharacterAnims*` slot is visible; missing references are reported.
- One-shot pairs are labeled explicit/shared/name-only/unknown; no pair is presented as exact without evidence.
- Melee animations are scoped to the melee folder and show both FP/TP and EQ clips.
- A selected skin can export one Action set with the agent, gun and attachment armatures without duplicating meshes.

## 9. Evidence index

| Evidence | Artifact |
|---|---|
| Full skin CDO census | `skins.tsv`, `census.json`, `census.log` |
| AK skin/level/chroma dumps | `dump-skin-ak.txt`, `dump-skin-levels.txt`, `dump-skin-lv1-skin.txt`, `dump-skin-uidata.txt` |
| AK weapon slot dump | `dump-ak-weapon.txt` |
| Melee slot resolution | `animrelations-melee.txt` |
| Melee class scan | `classscan-Equippables_Melee_.json` |
| Attachment class scan | `classscan-Equippables_Guns_Attachments_.json` |
| Pairing inventory | `anim-inventory/inventory.json`, `animinventory.log` |
| UI source | `AssetCatalog.cs`, `AnimationFilterOption.cs`, `AnimationPairs.cs`, `ExportHelpers.cs` |
