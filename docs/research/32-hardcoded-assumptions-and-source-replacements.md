# Hardcoded assumptions and source-derived replacements

This document audits the places where the application still decides what exists, what pairs, or what is displayed
from **hardcoded names, folders, prefixes or external API data** rather than from the pak. It is documentation-only;
no source code was changed.

The third-pass source data gives a replacement for most of these assumptions. Each row lists the exact code, the
assumption, the measured source evidence, the failure mode, and the source-derived replacement.

## 1. Inventory

| # | Location | Hardcoded assumption | Measured source evidence | Failure mode | Source-derived replacement | Priority |
|---|---|---|---|---|---|---|
| H-01 | `Export/AnimationPairs.cs:84-94` | `WeaponFamilies` is a fixed 22-token set (`AK`, `Carbine`, `Melee`, …) | 1,443 skins in 21 gun/melee families; ability/attachment content uses other tokens | New/renamed weapons fall through to no pair; shared Carbine/Burst refs are missed | Derive family from `Equippables/Guns/<category>/<gun>/` and `Equippables/Melee/<skin>/`; use the explicit map for state slots | P0 |
| H-02 | `AnimationPairs.cs:91-97` | `GunActions` is a fixed 17-token list (`Equip`, `Fire`, `Reload`, …) | 38,769 `CharacterAnims*` slots; many actions use `IdlePose`, `IdleAdd`, `AimOffset`, `Alt*`, skin/level suffixes | New action tokens or skin-specific montages are not paired | Read the action slot/explicit map first; use montage sections/slots; keep tokens only as a last-resort label | P0 |
| H-03 | `Views/Controls/AnimationFilterOption.cs:44-70` | Filter keys are `agent|`, `ability|`, `item|`, `finisher|`, `weapon|`; prefixes are fixed per key | 130 ability roots, 180 melee skins, 24 flexes, 61 finishers; 8,750 ability-folder anims, 2,068 `FP_Core_Melee_*` files | Ability filter hides FP/TP clips; melee filter hides FP/TP clips; totems have no first-class key | Scope by selected asset root/folder + explicit map; use prefixes only for view labels; add `totem|`/`melee|` | P0 |
| H-04 | `ViewModels/MainViewModel.cs:393-395` | Ability model regex: `Characters/<agent>/S0/Ability_*/.../(Skelmesh|Staticmesh).uasset` | 178 primary objects / 130 roots; 61 with models, 69 effect-only; models can sit in `Console/Gun` subfolders | 69 roots invisible; multi-part/console abilities dropped; model-only tab | Enumerate `AbilityPrimaryAsset_*`; classify `model`/`effect-only`; keep model selector | P0 |
| H-05 | `ViewModels/MainViewModel.cs:418` | Ability list is built from model files | 169 classes / 178 objects / 123 UIData / 174 DataTables | No ability name/key/description/icon/slot for model-less abilities | Build from primary assets + UIData; resolve models as an attribute | P0 |
| H-06 | `ViewModels/MainViewModel.cs:1141-1155` | Finisher list only includes folders where `Models()` returns >0 | 61 folders: 34 with models, 27 effect-only | 27 finishers invisible | List all 61; mark effect-only metadata; show VFX/audio | P1 |
| H-07 | `Export/AssetCatalog.cs:89-101` | Family grouping requires a `Guns` segment | 180 melee skins have no `Guns` segment | Melee excluded from `WeaponFamilies`, `weaponaudit`, family UI | Add melee family; derive root by `/Equippables/Melee/` | P0 |
| H-08 | `Services/Endpoints/ValorantNames.cs:20-21, 45-64` | Gun list/agent names/map names come from valorant-api + cache | `Name`/`Description`/icons exist in UIData for 130 abilities, 30 agents, 1,443 skins, 28 maps | Offline first run shows no gun sidebar/technical names | Use UIData first; API only as optional overlay; pak path fallback for groups | P1 |
| H-09 | `ValorantNames.cs:80` | Ability slots are `Ability1/2/Grenade/Ultimate` → Q/E/C/X | 130 entries; 20 agents have 4 slots, 10 have 5 (passive) | Passive is dropped; slot naming assumes fixed five | Read `UIData.Abilities` keys/map; normalize `ECharacterAbilitySlot::*`; include Passive | P1 |
| H-10 | `ValorantNames.cs:157` | `ClassOrder` is a fixed display order | 21 families incl. melee | New categories sort last/incorrectly | Sort by source category + display metadata; fallback alphabetical | P2 |
| H-11 | `Export/FinisherExport.cs:24-25` | Finishers are under `Equippables/Finishers/` and match `FXC_Finisher_*Victim` | 61 folders / 34 model / 27 effect-only | Folders without that FXC or a different victim naming are missed | Discover by `Finisher` data/primary asset + FXC properties; keep path as fallback | P1 |
| H-12 | `Export/AnimationCatalog.cs:16-18, 35` | Animations are `/anim` or finisher-name regex | 21,886 class-indexed; 104 outside `/anim`; ability/melee/totem folders use `/Anims/` and other roots | 104 assets invisible until class index | Class-index first; path scan only a fast fallback | P0 |
| H-13 | `Export/AbilityResolver.cs:29-30` | Ability files are `Characters/<agent>/S0/Ability_*`; excludes `/Console/`, `/NPE/`, `Prototype`, `Gungame`, `_Archive` | 130 roots; 169 classes; `Console/Gun` variants exist | Legitimate variants excluded; non-standard folders missed | Primary-asset discovery; exclusion only for explicit test/deprecated flags | P1 |
| H-14 | `ViewModels/MainViewModel.cs:1108-1139` | Map display names/URLs come from valorant-api; fallback derives technical name | 28 `MapDataAsset`; UIData has name/description/coords/minimap transform; 915 sublevels | Offline names are technical; sublevels/modes/lighting absent | MapDataAsset + UIData first; API overlay; level tree from world package | P1 |
| H-15 | `ValorantPortingBlender/__init__.py:1085-1107` | Weapon socket is `R_WeaponPoint`; a fixed `HOLD_SOCKETS` map | AK 7 sockets; agent `CS_WeaponPoint`; melee/ability/totem sockets vary | New rigs/sockets attach wrongly | Read source sockets/attachment properties; keep map as fallback | P1 |
| H-16 | `Export/ExportHelpers.cs:515` | Weapon mesh detection uses fixed bone names (`Muzzle`, `Mag_Holder`, `Hammer`, `Gun_Buddy`, `Magazine_Extra`) | Sockets differ per weapon; 7 AK sockets | Some cosmetic meshes misclassified | Use skeleton socket table/`bHasVertexColors`/mesh section count; bone names only a hint | P2 |
| H-17 | `Export/ExportHelpers.cs:305-306` | Attachment sockets are `Reflex`/`Barrel` with fixed mesh fields | 15 attachment data assets / 11,929 packages; per-skin/chroma overrides | New attachment types not recognized | Read attachment data asset + `AttachmentOverrides`; socket from data | P1 |
| H-18 | `Export/SoundNamer.cs:237-249` | Folder-word exclusion list and `Knife`→Melee alias | 22,154 events; ability/weapon/finisher folders | New folder words leak into skin names | Derive subject from event path + UIData/skin index; keep list as fallback | P2 |
| H-19 | `ViewModels/MainViewModel.cs:1040-1067` | Scene filter keys are built by string splitting/prefix (`agent|`, `weapon|`, `item|`) | 130 ability roots; 180 melee; 24 flexes | Melee uses a 2-segment folder; ability/totem keys inconsistent | Typed `AssetRef` (domain, root, variant) instead of strings | P1 |
| H-20 | `ViewModels/MainViewModel.cs:1094-1104` | Shared agent animations are detected by `Characters/_` or `_Core_` names | Shared clips can live in `Equippables/Guns/...` and ability/totem folders | Shared clips missed or over-included | Use explicit slot maps + skeleton identity + catalog folder ownership | P1 |

## 2. What is already source-derived (keep)

Do not replace these with new heuristics:

- `AssetCatalog.NormalizeObjectPath` and registry primary-type normalization.
- `AnimationRelationships` for `AnimsFace3P`, `AnimsLowerBody3P`, `CharacterAnims*` (agent/gun; extend to melee/ability/totem).
- `AbilityResolver`'s IoStore import graph for model→ability ownership.
- `ExportManifest` dependency/provenance fields.
- `AnimationIndex` class-based discovery.
- `FinisherExport.Models` component traversal (keep, but list effect-only too).
- `ExportHelpers` material/attachment override chain.

## 3. Replacement architecture

```text
Source-derived Catalog
  ├── AssetCatalog (registry primary types)
  ├── AbilityCatalog (178 objects / 130 roots / UIData)
  ├── WeaponCatalog (1,443 skins / 2,746 levels / 2,997 chromas / 38,769 slots)
  ├── MeleeCatalog (180 skins / 5,220 slots)
  ├── AttachmentCatalog (15 data assets / overrides)
  ├── BuddyCatalog (929 / 238 animation refs)
  ├── FlexCatalog (24 / 8 maps / 39 slots)
  ├── MapCatalog (28 / 915 sublevels / 853 BuiltData)
  └── FinisherCatalog (61 / 34 model / 27 effect-only)

RelationshipResolver
  explicit map > direct object reference > skeleton identity > shared folder > name-only label

DisplayMetadata
  UIData first (names/icons/descriptions/map transforms); API optional; technical path fallback

DeliveryStatus
  sent > received > imported > failed > saved/reopened
```

Keep old name/path logic only as a **labeled fallback** until the source-derived path is proven for every family.

## 4. Testing the replacements

| Test | Expected |
|---|---|
| All 1,443 skins resolved by `WeaponCatalog` | 1,443 / 38,769 slots; no non-placeholder missing |
| All 180 melee skins | 29 slots each; 5,220 refs; 0 missing |
| All 178 ability objects | 130 roots / 61 model / 69 effect-only / 2,098 slots |
| Agent ability roster | 130 entries; 20×4 + 10×5; 6–8 starting classes |
| Finishers | 61 rows; 34 model / 27 effect-only |
| Maps | 28 assets / 915 sublevels / 853 BuiltData |
| Icons | 10,636/10,636 non-empty refs resolve; 1,191 absent fields labeled |
| No hardcoded weapon/agent names | A renamed/new fixture family still appears and pairs from source maps |
| Fallback labels | Every name-only pair is marked `name-only`; no silent exact claim |

## 5. Acceptance criteria

- No tab depends on a fixed agent/weapon/ability list.
- Every catalog count comes from a primary-asset/property scan, not a folder regex.
- Every pairing carries an evidence label.
- Every display name/icon has a UIData source or an explicit “absent” state; API is an overlay.
- The old path/name logic is isolated in a `Fallback` class with tests and a log/metric.
- A new game update with a new weapon/ability/map still appears without a code change.

## 6. Findings

- H-01/H-02: F-03, F-23.
- H-03: F-22.
- H-04/H-05: F-21.
- H-06: F-10.
- H-07: F-23.
- H-08/H-09/H-10: F-25, F-30.
- H-11: F-10.
- H-12: F-02.
- H-13: F-21.
- H-14: F-29.
- H-15/H-16/H-17: F-11, F-26.
- H-18: F-14 (audio relationships).
- H-19/H-20: F-03, F-22.

The consolidated finding IDs remain in `11-findings-catalog.md`; this document is the implementation map for
removing the assumptions.
