# Agent, ability and animation relationship graph

This document answers the part of the assignment that asks for a stronger agent → ability → animation relationship
than folder names: **what does the pak explicitly say, what does the app use, and what is missing?**

It is documentation-only. The implementation tasks are in `13-master-roadmap.md` and the new R-19/R-20 entries.

## 1. Agent source model

A playable agent is a `CharacterDataAsset`. `dumpasset` on `Wushu_PrimaryAsset_C` exposes:

| Property | Value | Used by the app? |
|---|---|---|
| `CharacterID` | `CharacterID::NewEnumerator0` | No |
| `Character` | `/Game/Characters/Wushu/Wushu_PC.Wushu_PC_C` | Yes, to reach the character BP |
| `UIData` | `/Game/Characters/Wushu/Wushu_UIData.Wushu_UIData_C` | Partially (icon/name via `AssetHandlerViewModel`) |
| `Role` | `/Game/Characters/_Core/Roles/Assault_PrimaryDataAsset_C` | Yes (role label) |
| `FullPortrait` | `TX_Character_FullPortrait_Wushu2` | No |
| `CharacterBackground` | `TX_Character_BgName_Wushu` | No |
| `CharacterSelectFXC` | `FXC_CharacterSelect_Wushu_C` | No |
| `IntendedCharacterPerformance` | `Wushu_PerformanceData_C` | No |
| `DeveloperName` | `Wushu` | Yes (codename) |
| `ShippingName` | `Jett` | Yes |
| `bIsPlayableCharacter` | `True` | Filtered indirectly |
| `bExcludeFromContentCatalog` | `False` | No |
| `bAvailableForTest` | `True` | No |
| `bBaseContent` | `True` | No |
| `Uuid` | `ADD6443A41BDE414F6ADE58D267F4E95` | No |

The agent tab currently shows the model selector, source path, role/codename/shipping name and the explicit
face/lower-body slot summary. It does not show the portrait, background, character-select FXC, performance data,
UUID, tags, description or the ability roster.

### Agent UIData

`Wushu_UIData_C` is much richer than the two fields the app reads:

```text
DisplayName                  = Jett
DisplayNameAllCaps           = JETT
Description                  = Representing her home country of South Korea, Jett's agile...
DisplayIcon                  = TX_Character_Thumb_Wushu
KillfeedPortrait             = TX_Killfeed_Jett
MinimapPortrait              = TX_MinimapPortrait_Jett
CharacterTags                = { Evasion, Mobility }
WwiseStateName               = Wushu
PickMeVOEvent                = Play_VO_Wushu_PickMe
BackgroundGradientColor1..4  = 25607A / 0F1923 / 0F1923 / 25607A
BackgroundAgentTextColor     = 2B6F8C
AgentSummaryTextColor        = 8EDEEC
BloomlineFlourishColor2/3    = 1A2C3F / 90CDE0
BloomlineFlourishBackground  = TX_UI_PortraitAccent_TextScrollTiling_Wushu
Abilities                    = {
    Ability1  -> UIData_Wushu_Q_C
    Ability2  -> UIData_Wushu_E_C
    Grenade   -> UIData_Wushu_4_C
    Ultimate  -> UIData_Wushu_X_C
    Passive   -> UIData_Wushu_Passive_C
}
```

**The agent → ability map is explicit and pak-native.** It is a `TMap<ECharacterAbilitySlot, UIData*>` on the agent
UIData. The current app does not read it. Instead, the Abilities tab builds a flat list from
`.../Ability_*/.../(Skelmesh|Staticmesh).uasset` paths (`MainViewModel.cs:393-425`) and derives the agent from the
folder name.

The exhaustive third pass found **130 entries across 30 agents**: 20 agents have four entries (Q/E/C/X) and 10 have
five (including `Passive`). A UI must not assume every agent has five.

### Character PC

`Wushu_PC_C` exposes `StartingEquippableClasses`:

```text
0 Equippable_Unarmed_C
1 Ability_Melee_Base_C
2 Ability_Wushu_4_Smoke_C
3 Ability_Wushu_E_Dash_C
4 Ability_Wushu_Q_CycloneBoost_C
5 Ability_Wushu_X_Dagger_Production_C
6 Ability_Wushu_Passive_Glide_C
```

This is the in-game equip slot list: unarmed, melee, then the ability slots plus the passive. Across 30 agents the
list has **6 entries for 20 agents, 7 for 9 and 8 for 1**; it is not always six. The app does not read this property.
It is a
stronger canonical ability roster than folder scanning and should be used together with `UIData.Abilities`:
`UIData.Abilities` gives the slot labels and display metadata, `StartingEquippableClasses` gives the executable
Blueprint class for each slot.

Other recoverable agent metadata on the character PC:

```text
NumPointsNeededForUltimate            = 8
DesignPlaytestNumPointsNeededForUltimate = 8
OptimalRange                          = CharacterRange::Short
PurchasableClassAssets                = { LightArmorPurchasable, HeavyArmorPurchasable }
AbilityHUDWidgetTemplate              = Widget_BottomHUD_C
```

These are configuration values, not gameplay systems. They are safe to surface as read-only metadata.

## 2. Ability source model

### Primary asset and UIData

`AbilityPrimaryAsset_Wushu_E_C` is only a small link object:

```text
Equippable -> Ability_Wushu_E_Dash_C
UIData     -> UIData_Wushu_E_C
Uuid       -> E896009E4F106FD059CF8AA2B407DAC4
```

`UIData_Wushu_E_C` carries the human-readable ability:

```text
DisplayName = Tailwind
Description = INSTANTLY prepare a dash. REACTIVATE to dash forward or in your movement direction.
              Resets every two kills.
DisplayIcon = TX_Wushu_Dash
```

The current `AbilityItem.ReadAbilityInfo` reads only `DisplayName` and the localization key for the Q/E/C/X label
(`AbilityItem.cs:151-178`). The description and icon are discarded. The icon shown in the tab comes from
valorant-api, not from the pak, even though `DisplayIcon` is present.

### Ability Blueprint

The ability itself is an equippable Blueprint. `Ability_Wushu_E_Dash_C` exposes:

```text
EquippableSlot                 = EAresItemSlot::Ability2
CharacterAnimsUpperBody3P      = { IdleAimUpperBody3P -> TP_null_AimOffset (AimOffsetBlendSpace) }
AlwaysMovementRatio            = 0.85
OverrideHolstering             = True
WarningFXC                     = FXC_Wushu_E_PrimeEndingWarning_C
ContinuousNoiseLabel           = WushuDash
NoiseEvent                     = <struct>
AbilityHUDWidgetClass          = Widget_Ability_Signature_KillReset_C
Mesh1P / Mesh3P                = WeaponMesh1P / WeaponMesh3P
Meshes                         = { WeaponMesh1P (SkeletalMeshComponent), WeaponMesh3P (...) }
InventoryIcon                  = TX_Hud_Icons_Abilities_Wushu3
```

This confirms three things:

1. Abilities use the same explicit `CharacterAnims*` map schema as weapons. A future ability resolver can reuse
   `AnimationRelationships` rather than inventing a new format.
2. Abilities are equippables with 1P/3P mesh components, a state machine and FXC. They are not just static models.
3. Some ability configuration is recoverable from the Blueprint CDO; cooldowns/costs may live in the 174
   `AbilityTuning_*` DataTables and gameplay-effect classes, not in this CDO.

### Ability folder census

| Metric | Value |
|---|---:|
| Ability packages | 14,684 |
| Ability assets | 17,982 |
| Distinct classes | 3,323 |
| Ability roots | **130** |
| Roots with a UI-eligible `Skelmesh`/`Staticmesh` | **61** |
| Roots without one | **69** |
| Roots with `CharacterAnims*` maps | **109** |
| Explicit slots (root de-duplicated) | **2,098** |
| Explicit slots (per primary-asset row) | **2,119** |
| `AbilityPrimaryAsset_*` path objects | **178** |
| `AbilityPrimaryAsset_*` unique classes | **169** |
| `UIData_*` | **123** |
| `AbilityTuning_*` DataTables | **174** |
| Ability-folder catalog animations | **8,750** |

**Only 61 of 130 roots can produce a row in the current model-based Abilities tab.** The other 69 are not
“missing assets”; they are effect-only, script-spawned, or use a different representation. The current code hides
them, which makes the tab look complete when it is not.

> Reconciliation note: the registry reports **356 raw / 178 normalized `AbilityDataAsset`**, matching the **178**
> `AbilityPrimaryAsset_*` path objects. The 169 figure is the unique class count, not the total. The 130 roots are
> the correct UI grouping; 178 objects include multiple placements/variants under the same root.

### Ability animation coverage

The ability class scan finds:

| Class | Count |
|---|---:|
| `AnimSequence` | 7,343 |
| `AnimMontage` | 1,424 |
| **Total ability animations** | **8,767** |
| `AimOffsetBlendSpace` | 311 |
| `BlendSpace` / `BlendSpace1D` | 106 / 116 |

Filename prefixes in the ability folders:

| Prefix | Files |
|---|---:|
| `TP_` | 5,876 |
| `FP_` | 2,808 |
| `AB_` | 770 |
| `ABTP_` | 412 |
| `ABCS_` | 10 |
| `CS_` | 4 |
| `GN_` | 4 |

The ability-scoped animation filter accepts only `AB_`, `ABTP_`, `ABCS_` (`AnimationFilterOption.cs:57-58`). It
therefore excludes the `FP_`/`TP_` clips that make up the majority of ability animation content. The global
Animations tab still lists them, but selecting an ability does not show them.

This is a concrete, reproducible filter defect. The fix is not “add more prefixes” only; the ability folder itself is
the natural scope. The filter should accept every animation under the selected ability folder (or the explicit
ability `CharacterAnims*` maps when present), then use prefixes only to label the perspective.

## 3. The relationship graph the pak actually supports

A source-faithful resolver can be built without hardcoded agent or ability names:

```text
CharacterDataAsset
  ├── UIData
  │     ├── DisplayName / Description / portraits / colors / tags
  │     └── Abilities map (Ability1/2/Grenade/Ultimate/Passive -> UIData_*)
  ├── Character PC
  │     ├── StartingEquippableClasses (Unarmed, Melee, Q/E/C/X, passive)
  │     └── AnimationState_GEN_VARIABLE
  │           ├── AnimsFace3P
  │           └── AnimsLowerBody3P
  └── models
        ├── TP_* Skelmesh
        ├── FP_* Skelmesh
        └── CS_* Skelmesh

AbilityPrimaryAsset
  ├── Equippable -> Ability_* BP
  │     ├── EquippableSlot
  │     ├── CharacterAnims1P / UpperBody3P / LowerBody3P
  │     ├── Mesh1P / Mesh3P
  │     └── FXC / HUD / noise
  └── UIData -> DisplayName / Description / DisplayIcon
```

This graph is explicit up to the ability → model and ability → animation edges. Some edges are stored on the ability
Blueprint and some on the ability's `Equippable` property; both are readable with the existing `UObject` API.

### Recommended confidence model

| Confidence | Evidence |
|---|---|
| **Explicit** | A direct `FSoftObjectPath`/`FPackageIndex`/`TMap` entry from the selected agent, skin, ability, charm or totem. |
| **Skeleton-compatible** | Same skeleton/ref-skeleton and compatible bone hierarchy, but no direct reference. |
| **Shared library** | Clip lives in `Characters/_Core`, `Equippables/Guns/_Core`, or another shared folder and is referenced by a compatible asset. |
| **Name-only** | Current heuristic (`FP_…` ↔ `GN_…`, prefix/suffix matching). Must be labeled, never silently treated as explicit. |
| **Retargeted** | Generated by a retarget operation; must be marked generated. |
| **Unknown/incompatible** | No evidence; do not pair. |

The UI should display this label beside every pairing and every animation row. A user should be able to see whether
a reload pair is explicit, shared or guessed.

## 4. What the current app does

| Area | Current behavior | Source evidence | Gap |
|---|---|---|---|
| Agent list | `CharacterDataAsset` normalized, templates excluded | `AssetCatalog.Characters` | Good |
| Agent metadata | role, codename, shipping name, source path, slot summary | `MainViewModel` | Description, tags, portraits, colors, performance, UUID missing |
| Agent ability roster | Not read | `UIData.Abilities`, `StartingEquippableClasses` | Missing |
| Ability list | 100 model files from folder regex | `MainViewModel.cs:393-425` | 69 roots hidden; 178 primary assets not listed |
| Ability metadata | Name + key from nearest UIData; icon from API | `AbilityItem.ReadAbilityInfo` | Description/DisplayIcon from pak missing |
| Ability animations | Global list; ability filter accepts only AB/ABTP/ABCS | `AnimationFilterOption.cs:57-58` | FP/TP ability clips excluded by the filter |
| Ability explicit maps | Not read | `CharacterAnims*` on ability BP | Missing |
| Agent animation relationships | Face/lower-body maps read and shown | `AnimationRelationships.ForAgent` | Not used as pairing authority |
| Weapon animation relationships | Maps read and shown | `AnimationRelationships.ForWeapon` | Not used as pairing authority; one-shot actions still name-based |
| Ability/totem relationships | Not read | `CharacterAnims*` on ability/totem BP | Missing |

## 5. Experiments

### E-ABL-1 — Inventory reconciliation

- **Question:** why does the tab show 100 models when 178 ability primary assets exist?
- **Procedure:** enumerate `AbilityPrimaryAsset_*` packages, load each `_C` CDO, read `Equippable` and `UIData`,
  group by root, count roots with/without a UI-eligible mesh.
- **Measured:** 178 primary assets, 169 classes, 130 roots, 123 UIData, 61 roots with a model, 69 without.
- **Conclusion:** the tab is a model subset, not an ability catalog. The missing 69 are mostly effect-only or
  script-spawned.
- **Implication:** add metadata-only ability rows; do not claim the tab is complete.

### E-ABL-2 — Ability-scoped animation filter

- **Question:** how many ability-folder animations are visible when an ability is selected?
- **Procedure:** select an ability folder; apply `AnimationFilterOption.Parse("ability|…")`; compare with the
  folder's animation classes.
- **Measured:** filter accepts only `AB_`/`ABTP_`/`ABCS_`; ability folders contain 5,876 `TP_` and 2,808 `FP_`
  files (not all animations, but the majority of animation content).
- **Conclusion:** the filter is too narrow; most ability animation content is not shown in ability context.
- **Implication:** filter by folder first, then by explicit map, then by prefix for labels.

### E-ABL-3 — Explicit ability map

- **Question:** does an ability expose animation slots like a weapon?
- **Procedure:** `dumpasset Ability_Wushu_E_Dash_C`; inspect `CharacterAnims*`.
- **Measured:** `CharacterAnimsUpperBody3P` with `IdleAimUpperBody3P -> TP_null_AimOffset`.
- **Conclusion:** yes. The schema is reusable; 109/130 roots expose maps and 2,098 slots were measured. A full
  per-slot catalog validation is still required.

### E-ABL-4 — Add an ability set to a Blender scene

- **Question:** can an ability model + its animations be added to the multi-action scene without breaking existing
  actions?
- **Procedure:** extend `test_animset_scene.py` with an ability step; import the ability mesh, then apply two ability
  clips; save/reopen; count Actions.
- **Expected:** the ability armature gets its own Actions; existing agent/gun Actions are untouched.
- **Status:** not yet run. This is the acceptance experiment for R-19/R-20.

## 6. Requirements for the next implementation

### Agents tab

- Show the ability roster from `UIData.Abilities` (slot, display name, icon, description) and link each row to its
  `AbilityPrimaryAsset`.
- Show `StartingEquippableClasses` as the executable class list, including unarmed/melee/passive.
- Show `CharacterTags`, portraits, background, select FXC, performance data, UUID and playable flags.
- Show the face/lower-body slot groups (idle, fire, hit, death, ADS, melee; glide/rope) with links to the clips.

### Abilities tab

- List every `AbilityPrimaryAsset`, not every model file.
- Mark model status: `model`, `effect-only`, `script-spawned`, `unknown`.
- Show UIData name/description/icon, slot, owner agent, source path, UUID.
- Show the ability's `CharacterAnims*` maps, animation count, VFX/audio references and tuning DataTables.
- Keep a model selector for multi-part abilities; do not collapse distinct parts.

### Animations tab

- Ability filter: folder scope + explicit map; show all clips under the ability, not only `AB_` prefixes.
- Label each clip with explicit/shared/name-only/retargeted/unknown confidence.
- Group by agent ability slot and by 1P/3P/LB/UB/alt.
- Support “select all ability animations” for a chosen ability or agent.

## 7. Acceptance criteria

- The Abilities tab shows 178 primary assets / 130 roots or explains every omission.
- No root with a model is absent; no effect-only root is silently absent.
- Selecting an ability shows all animations under its root and labels their perspective.
- Selecting an agent shows its 4–5 ability slots and links to the same ability rows.
- An ability's explicit `CharacterAnims*` map is visible, with missing references reported.
- A Blender scene can contain at least one ability with two Actions, persisted after save/reopen, without
  duplicating the agent or gun armatures.

## 8. Evidence index

| Evidence | Artifact |
|---|---|
| Global class scan | `classscan-all.json` |
| Ability class scan | `classscan-Ability_.json`, `classscan-ability.log` |
| Ability primary asset / UIData dumps | `dump-ability-wushu.txt`, `dump-uidata-wushu.txt`, `dump-abilitybp-wushu.txt` |
| Agent primary asset / UIData dumps | `dump-agent-wushu.txt`, `dump-agent-uidata.txt`, `dump-agent-bp-wushu.txt`, `dump-agents-abilities.txt` |
| Ability path inventory | `search-ability-paths.txt` |
| Existing animation audit | `animstateaudit.json`, `weaponaudit.json`, `animrelations.json` |
| UI source code | `MainViewModel.cs`, `AbilityItem.cs`, `AnimationFilterOption.cs`, `AnimationRelationships.cs` |
