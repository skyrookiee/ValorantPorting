# Complete catalog measurements (third pass)

This document records an exhaustive third pass that loaded **every** primary asset in the agent, ability, melee,
buddy, flex, map, skin and finisher catalogs and read their source properties. It replaces the earlier estimates
where they differ.

The measurements were produced by an isolated research probe (`DeepProbe`) outside the repository. No application
source code was changed. The probe uses the same built `ValorantPorting.dll`, CUE4Parse provider and catalog rules as
the app, so the counts are directly comparable to the tabs.

## Method

```text
Load provider (local paks)
Build the animation catalog (22,823 path entries)
For each catalog:
  Agents:       AssetCatalog.Characters -> CDO -> UIData -> Character PC -> StartingEquippableClasses
  Abilities:    every AbilityPrimaryAsset_* package -> CDO -> Equippable/UIData -> CharacterAnims* maps
  Melee:        every /Equippables/Melee/ skin -> CDO -> AnimationRelationships.ForWeapon
  Buddies:      every EquipableCharmDataAsset -> CDO -> Levels -> CharmAttachment -> Charm/Animation/FXC
  Flexes:       every TotemDataAsset -> CDO -> Totem equippable -> CharacterAnims* maps
  Maps:         every MapDataAsset -> CDO -> UIData -> MapURL -> folder .umap/_BuiltData/.ubulk counts
  Skins:        every EquippableSkinDataAsset -> CDO -> Levels -> SkinAttachment -> Chromas
  Finishers:    FinisherExport.List -> FinisherExport.Models
```

Results are in `%TEMP%\opencode\deepprobe\out\` (`agents.json`, `abilities.json`, `melee.json`, `buddies.json`,
`totems.json`, `maps.json`, `skins.json`, `finishers.json`). They are research artifacts and are not committed.

## 1. Agents

| Metric | Value |
|---|---:|
| Playable agents | **30** |
| Load errors | **0** |
| Agents with a 5-entry `UIData.Abilities` map | **10** |
| Agents with a 4-entry map (no passive) | **20** |
| Explicit agent ability UIData entries | **130** |
| Agents with `CharacterTags` | 11 |
| Explicit animation slots | 6–10 per agent (211 total across face/lower body) |

`StartingEquippableClasses` distribution:

| Entries | Agents |
|---:|---:|
| 6 | 20 |
| 7 | 9 |
| 8 | 1 |

The 6-entry list is unarmed + melee + four abilities. The 7th is usually a passive (e.g. Jett glide); the 8th adds a
variant. This confirms the roster is **not** a fixed 30 × 5. A UI that assumes five abilities per agent is wrong for
20 of 30 agents.

Roles are present on all 30 and resolve to four role assets:

| Role asset | Agents |
|---|---:|
| `Assault_PrimaryDataAsset` | 9 |
| `Breaker_PrimaryDataAsset` | 7 |
| `Sentinel_PrimaryDataAsset` | 7 |
| `Strategist_PrimaryDataAsset` | 7 |

`UIData.Abilities` values are subobject paths (`...UIData.Default__..._C:UIData_..._0`), not asset paths. A resolver
must strip the `.Default__...:...` suffix to get the `UIData_*` asset. This is a concrete implementation detail for
R-19/R-23.

## 2. Abilities

### Coverage

| Metric | Value |
|---|---:|
| `AbilityPrimaryAsset_*` path objects | **178** |
| Unique `AbilityPrimaryAsset_*` classes (class scan) | 169 |
| Unique ability roots | **130** |
| Roots with a UI-eligible model | **61** |
| Roots without a UI-eligible model | **69** |
| Roots with a name | **130** |
| Roots with a description | **130** |
| Roots with `CharacterAnims*` maps | **109** |
| Roots with zero explicit slots | **22** |
| Explicit slots (root-representative, first primary row per root; includes 29 placeholders) | **2,098** |
| Explicit slots (non-placeholder union across a root's primary rows) | **2,090** |
| Explicit slots (per primary-asset row, raw) | **2,119** |
| Unique slot target paths | **1,622** |
| Ability-folder catalog animations | **8,750** |
| Ability `AnimSequence` + `AnimMontage` (class scan) | **8,767** |
| Ability `AimOffsetBlendSpace` (class scan) | 311 |
| Ability DataTables | 174 |
| Ability UIData | 123 |

The 178 primary assets vs 169 classes means some classes have multiple placements/objects. The 130 roots are the
meaningful UI grouping; 69 of them have no conventional mesh.

The 2,098 slot row is the **first primary row per root** projection (what this snapshot recorded), and it includes
29 source `None`/`FP_NullAdd` placeholder entries. The non-placeholder union across all primary rows is **2,090**;
the raw per-primary-asset sum is **2,119**. The live `abilityslotaudit` reproduces all three from the same source
and the deepprobe snapshot gives identical numbers; see `docs/research/14-research-log.md` (CAT-02).

### Slot distribution

| Slots | Roots |
|---:|---:|
| 0 | 22 |
| 1–9 | 12 |
| 10–19 | 27 |
| 20–29 | 50 |
| 30–39 | 15 |
| 40–49 | 2 |

Top ability slot counts:

| Ability | Agent | Key | Slots |
|---|---|---|---:|
| M-pulse | Iris | C | 49 |
| Suspension | Paprika | X | 46 |
| Dimensional Drift | Stealth | X | 36 |
| High Gear | Sprinter | E | 35 |
| Thrash | AggroBot | X | 33 |
| Stealth Drone | Cashew | C | 33 |
| Rendezvous | Deadeye | E | 32 |
| Regrowth | Guide | C | 30 |
| Bassquake | Iris | X | 29 |
| Kill Contract | Sequoia | X | 29 |

This is the strongest evidence yet that **abilities are animation-rich equippables**, not model-only props. The
Abilities tab currently ignores all 2,098 slots and all 8,750 folder animations except the flat global list.

### Effect-only roots

69 of 130 roots have no `Skelmesh`/`Staticmesh` directly under the root. They are not “missing”; they are represented
by particles, decals, script-spawned objects, or a different model location. A metadata-only row is required so the
tab does not look complete while hiding half the roster.

## 3. Melee

| Metric | Value |
|---|---:|
| Melee skins | **180** |
| Load errors | **0** |
| Explicit slots per skin | **29** (all 180) |
| Total explicit slots | **5,220** |
| Missing references | **0** |
| `CharacterAnims1P` refs | 2,520 |
| `CharacterAnimsUpperBody3P` refs | 2,340 |
| `CharacterAnimsLowerBody3P` refs | 360 |
| Levels / chromas (resolved) | **296 / 442** |
| Skin-level `AttachmentOverrides` | 0 |

Every melee skin uses the same 29-slot schema. This makes melee the largest measured explicit-slot population in the
project: 5,220 refs, all resolved against the 22,823-entry path catalog. The 20 gun families measured earlier
contribute 561 refs; the original 561 figure was never a total weapon-slot count.

### All weapon skins (third pass)

The exhaustive pass also loaded every one of the 1,443 skins (guns + melee) and read its `CharacterAnims*` maps:

| Metric | Value |
|---|---:|
| Skins loaded | **1,443** |
| Load errors | **0** |
| Total explicit slots | **38,769** |
| `CharacterAnims1P` | 16,271 |
| `CharacterAnimsUpperBody3P` | 14,664 |
| `CharacterAnimsAltModeUpperBody3P` | 3,128 |
| `CharacterAnimsAltmode1P` | 2,539 |
| `CharacterAnimsLowerBody3P` | 2,127 |
| `CharacterAnimsAltModeLowerBody3P` | 40 |
| Literal `None` refs | 88 |
| `FP_NullAdd` placeholder refs | 150 |
| Other unresolved refs | **0** |

Slot distribution:

| Slots | Skins |
|---:|---:|
| 18 | 56 |
| 20 | 41 |
| 21 | 326 |
| 24 | 58 |
| 25 | 68 |
| 26 | 280 |
| 27 | 126 |
| 28 | 70 |
| 29 | 180 (melee) |
| 36 | 53 |
| 37 | 5 |
| 38 | 92 |
| 39 | 48 |
| 42 | 40 |

The 38,769 total is **69×** the representative 561 gun-family figure. A UI that shows only the base family's 26 slots
is hiding the majority of the relationship data. `FP_NullAdd` is a real placeholder asset outside `/anim`; it is not
a missing animation. No non-placeholder reference is unresolved.

## 3c. UI icon and portrait resolvability

The third pass checked every `DisplayIcon`, portrait and swatch reference against the provider file set:

| Kind | Non-empty refs | Resolve | Absent fields |
|---|---:|---:|---:|
| Agent (icon, killfeed, minimap, portrait, background) | 150 | **150** | 0 |
| Ability `DisplayIcon` | 171 | **171** | 7 (passives) |
| Skin `DisplayIcon` | 1,396 | **1,396** | 47 |
| Chroma `FullRender` | 2,997 | **2,997** | 0 |
| Chroma `Swatch` | 2,111 | **2,111** | 886 |
| Chroma `DisplayIcon` | 2,768 | **2,768** | 229 |
| Buddy `DisplayIcon` | 929 | **929** | 0 |
| Flex `DisplayIcon` | 24 | **24** | 0 |
| Map icons/backgrounds | 90 | **90** | 22 |

**Every non-empty icon reference resolves to a package file.** The 1,191 “missing” fields are absent source
properties, not broken paths: 7 ability passives, 47 skins, 1,115 chroma fields (mostly swatches) and 22 map fields.
This means the UI can show pak-native icons/portraits for agents, buddies, flexes, chroma full renders and most
skins/maps without valorant-api. The fallback is needed only for the absent fields.

## 4. Buddies

| Metric | Value |
|---|---:|
| Normalized buddies | **929** |
| Load errors | **0** |
| Levels per buddy | **1** (all 929) |
| Level rows | 929 |
| Level rows with a `Charm Animation` | **238** |
| Level rows with an `Idle FXC` | **42** |
| Level rows with a `Fire FXC` | **30** |
| Level rows with a `Charm` mesh | **921** |
| Buddy `AnimSequence` assets (class scan) | 40 |
| Buddy animation blueprints | 5 |

The 238 animation references point at a small pool of 40 sequences; most buddies reuse an idle. The UI currently
exports only the mesh and shows the level count, so all 238 animation links, 42 idle FXCs and 30 fire FXCs are
invisible.

## 5. Flexes (totems)

| Metric | Value |
|---|---:|
| Normalized flexes | **24** |
| Load errors | **0** |
| Flexes with `CharacterAnims*` maps | **8** |
| Explicit slots | **39** |
| Flex-folder catalog animations | **282** |
| Flex `AnimSequence` + `AnimMontage` (class scan) | 302 |
| Flexes with `ModelViewerFXC` | **18** |
| Flexes with `FXC Inspect` | **5** |

Only 8 of 24 totems use explicit slot maps; the rest likely rely on an AnimBlueprint or a single action montage.
The UI cannot currently tell which case applies. The 18 model-viewer FX and 5 inspect FX are also unused.

## 6. Maps

| Metric | Value |
|---|---:|
| `MapDataAsset` entries | **28** |
| Load errors | **0** |
| `.umap` files under those folders | **915** |
| `_BuiltData` assets | **853** |
| `.ubulk` files | **585** |
| Map assets with no mode tags | 4 |

Mode-tag distribution:

| Mode tag | Maps |
|---|---:|
| `BombMode` | 12 |
| `AROS` | 9 |
| `FortCollins` | 8 |
| `HURM` | 5 |
| `Skirmish` | 5 |
| `BTMMode` | 1 |
| `NPEv2` | 1 |
| `Vulcan` | 1 |

Largest folders by sublevel count:

| Map | `.umap` | `_BuiltData` | `.ubulk` |
|---|---:|---:|---:|
| Gauntlet / AbilityDraft | 69 | 60 | 47 |
| Corrode | 54 | 51 | 36 |
| Basic Training | 53 | 46 | 26 |
| Haven | 51 | 49 | 32 |
| Split | 50 | 45 | 31 |
| Bind | 45 | 44 | 28 |
| The Range (Poveglia) | 44 | 41 | 33 |
| The Range (PovegliaV2) | 45 | 40 | 26 |
| Ascent | 43 | 40 | 25 |

The UI exposes 27 named maps; the pak has 28 data assets (two Range entries share a display name), 915 sublevels under
those folders and 853 baked-lighting assets. The flat map list is the largest structural omission after abilities.

## 7. Skins, levels and chromas

| Metric | Value |
|---|---:|
| Normalized skins | **1,443** |
| Load errors | **0** |
| Resolved levels | **2,746** |
| Resolved chromas | **2,997** |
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

The resolved 2,746/2,997 match the registry's normalized counts exactly. The earlier 2,754/3,000 figures were
**array lengths including null holes**; the resolved object counts are 2,746/2,997. This is now the authoritative
count.

The override counts are the strongest argument for a per-level/per-chroma inspector:

- 1,599 levels replace at least one effect container;
- 1,471 levels carry a model-viewer FXC;
- 1,883 levels carry a streamed video;
- 943 chromas replace at least one attachment;
- 983 chromas carry a model-viewer FXC;
- 895 chromas carry a video.

None of these counts is visible in the current tab.

## 8. Finishers

| Metric | Value |
|---|---:|
| Source folders | **61** |
| Load errors | **0** |
| Folders with ≥1 model | **34** |
| Effect-only folders | **27** |
| Total model instances | **65** |
| Folders with 0/1/2/3/14 models | 27 / 22 / 4 / 7 / 1 |
| Chromas | **52** |

The tab's model-only subset is **34**, not 61. The 27 effect-only finishers are not “missing”; they are particle /
shader-driven and should be metadata-only rows. The 14-model outlier is a useful stress case for the model list.

## 9. What this changes in the audit

| Previous statement | Corrected statement |
|---|---|
| 169 ability primary assets | **178** path objects / 169 classes / **130 roots** |
| 60/121 ability folders without a model | **69/130 roots** without a model; **61** with a model |
| 8,767 ability animations | **8,750** path-catalog entries; **8,767** sequence+montage class assets |
| 561 weapon explicit slots | **38,769 slots across all 1,443 skins**; 561 was 20 representative gun families |
| 180 melee skins, 29 slots representative | **all 180 have 29 slots; 5,220 refs; 0 missing** |
| 2,754 levels / 3,000 chromas | **2,746 / 2,997 resolved** (array lengths 2,754/3,000 include null holes) |
| 61 finisher folders shown? | **34 with models, 27 effect-only** |
| 40 buddy animations | 40 assets, **238 level references** |
| 302 flex animations | **282 path-catalog** entries; 302 sequence+montage class assets; only 8 flexes have maps |
| Ascent 43 sublevels | Ascent 43; **28 map assets / 915 sublevels / 853 BuiltData / 585 ubulk** total |

## 10. Tab acceptance criteria from the exact data

### Agents

- 30 rows, 130 ability UIData entries, 130 `StartingEquippableClasses` entries (6–8 per agent).
- Show which agents have a passive (10 with 5 UIData slots, 20 with 4).
- Show role, tags (11 agents have them), portraits and description.

### Abilities

- 178 primary-asset rows grouped under 130 roots.
- 61 model roots / 69 metadata-only roots; 109 roots with explicit maps; 2,098 root-representative slots (2,090
  non-placeholder union; 2,119 raw).
- 8,750 folder animations; 174 DataTables; 123 UIData.
- Every root has a name and description from UIData.

### Weapons / melee

- 1,443 skins with 2,746 levels and 2,997 chromas.
- 180 melee skins with 29 slots each; 5,220 refs, 0 missing.
- 965 skin-level attachment overrides; 943 chroma overrides.
- 1,599 level effect overrides; 1,471 model-viewer FX; 1,883 videos.

### Buddies / flexes

- 929 buddies, 1 level each; 238 animation links, 42 idle FX, 30 fire FX.
- 24 flexes; 8 with maps (39 slots), 282 folder animations, 18 model-viewer FX, 5 inspect FX.

### Maps

- 28 map assets; 915 sublevels; 853 `_BuiltData`; 585 ubulk; mode tags.
- Ascent: 43 / 40 / 25.

### Finishers

- 61 folders; 34 with models; 27 effect-only; 65 model instances; 52 chromas.

## 11. Reproduction

The probe is a temporary research tool, not part of the repository:

```powershell
cd C:\Users\WH04M1\AppData\Local\Temp\opencode\deepprobe
dotnet build -c Release
.\bin\Release\net10.0-windows\DeepProbe.exe agents
.\bin\Release\net10.0-windows\DeepProbe.exe abilities
.\bin\Release\net10.0-windows\DeepProbe.exe melee
.\bin\Release\net10.0-windows\DeepProbe.exe buddies
.\bin\Release\net10.0-windows\DeepProbe.exe totems
.\bin\Release\net10.0-windows\DeepProbe.exe maps
.\bin\Release\net10.0-windows\DeepProbe.exe skins
.\bin\Release\net10.0-windows\DeepProbe.exe finishers
```

The probe references the built app DLLs and uses `VALORANT_PAKS` if set. It writes JSON to
`%TEMP%\opencode\deepprobe\out\`. It does not modify the repository or Blender files.

## 12. Limitations

- The probe reads shallow CDOs and explicit maps; it does not decode every payload.
- 130 ability roots are derived from primary-asset folders; an ability defined only inside a character/ability
  Blueprint without a primary asset would not appear.
- Flex animation counts use the path catalog; the class scan's 302 sequence+montage assets include 20 outside the
  path catalog.
- Map counts are folder-based; a map can reference sublevels outside its folder.
- Finisher model counts depend on `FinisherExport.Models`'s visibility/material filters.
- The probe does not prove export success for any of these assets; it proves discovery and source relationships.
