# Dependencies and explicit asset relationships

## Package graph and closure

`AssetIndex` caches package headers by normalized path and file size. It scans exports, imports, soft object paths
and cooked `DependsMap` edges. `graph` and `plan` build dependency graphs/closures from that cache.

Validated Wushu graph:

| Metric | Value |
|---|---:|
| Packages | 694 |
| Assets | 849 |
| Edges | 4,955 |
| Missing project packages | 0 |
| Missing engine packages | 33 (715 references) |
| Cycles | 5 |
| Cache | 694 hits on the warm run |

The cycles are genuine Blueprint/gameplay cycles, e.g. `Ability_Wushu_Passive_Glide -> ForceModule_Wushu_Glide ->
Ability_Wushu_Passive_Glide`. A recursive resolver must use a visited set.

Validated planner closures:

| Root | Packages | Assets | Edges | Missing project | Missing engine | Back edges |
|---|---:|---:|---:|---:|---:|---:|
| `TP_Wushu_S0_Skelmesh` | 38 | 38 | 85 | 0 | 19 | 22 |
| `CS_Wushu_S0_CharSelect_Montage` | 84 | 92 | 132 | 0 | 4 | 42 |

Every export now records a `Dependencies` summary in its manifest and fidelity report. A 3-actor Ascent probe
produced 2 roots, 1,608 packages, 2,108 assets, 14,215 edges, 0 missing project packages, 62 missing engine packages
and 11,035 back edges.

## Explicit animation relationships

### Weapon slots

`dumpweapon` on `AssaultRifle_AK` shows explicit maps:

- `CharacterAnims1P` — 11 slots: look, look2, idle base, idle additive, jump, jump land, run, crouch walk, walk,
  crouch idle, disabled.
- `CharacterAnimsUpperBody3P` — 10 slots: crouch aim, idle aim, crouch, rope idle, rope look, rope turn left,
  idle base, rope turn right, idle, rope idle additive.
- `CharacterAnimsAltModeUpperBody3P` — 4 alt-mode slots.
- `CharacterAnimsLowerBody3P` — 1 slot.

`weaponaudit` across 20 families:

| Family | Total slot refs | 1P | UB 3P | Alt UB 3P | LB 3P | Alt LB 3P | Missing |
|---|---:|---:|---:|---:|---:|---:|---:|
| HMG | 42 | 11 | 12 | 4 | 10 | 1 | 1 null |
| LMG | 39 | 11 | 10 | 4 | 4 | — | 1 null |
| AK | 26 | 11 | 10 | 4 | 1 | — | 0 |
| BattleRifle | 37 | 11+11 alt | 10 | 4 | 1 | — | 0 |
| Burst | 26 | 11 | 10 | 4 | 1 | — | 0 |
| Carbine | 26 | 11 | 10 | 4 | 1 | — | 0 |
| AutoShotgun | 24 | 13 | 10 | — | 1 | — | 0 |
| PumpShotgun | 21 | 10 | 10 | — | 1 | — | 0 |
| AutoPistol | 18 | 11 | 6 | — | 1 | — | 0 |
| BasePistol | 21 | 10 | 10 | — | 1 | — | 0 |
| Compact | 21 | 12 | 8 | — | 1 | — | 0 |
| Luger | 21 | 12 | 8 | — | 1 | — | 0 |
| Revolver | 28 | 10+3 alt | 10 | 4 | 1 | — | 0 |
| Slim | 20 | 9 | 10 | — | 1 | — | 0 |
| Boltsniper | 38 | 11+12 alt | 10 | 4 | 1 | — | 0 |
| DMR | 25 | 10 | 10 | 4 | 1 | — | 0 |
| Doublesniper | 38 | 11+12 alt | 10 | 4 | 1 | — | 0 |
| Leversniper | 36 | 11+10 alt | 10 | 4 | 1 | — | 0 |
| MP5 | 27 | 12 | 10 | 4 | 1 | — | 0 |
| Vector | 27 | 12 | 10 | 4 | 1 | — | 0 |

Only two values are literal `None`. The union catalog covers every non-null reference. Before this pass, **no C#
code referenced these properties**; `AnimationPairs` used name conventions instead. The new
`AnimationRelationships` service now reads the maps and exposes them to the UI and the `animrelations` diagnostic.
The pairing/filtering code still needs to consume the resolver (see the roadmap).

**Important correction from the second pass:** this 561-reference audit covers only the 20 gun families returned by
`WeaponFamilies`. It excludes the **180 melee skins**, because melee paths have no `Guns` segment
(`AssetCatalog.cs:89-101`). A representative melee skin (`Melee_Nexus`) exposes **29** explicit slots with 0 missing
(`animrelations-melee.txt`). The full melee slot population is not yet measured; do not present 561 as the total
weapon slot count.

The second pass also found explicit `CharacterAnims*` maps on ability Blueprints (e.g. Wushu E) and totem
equippables (e.g. Airhorn), which `AnimationRelationships` does not read. Ability and flex animation relationships
are therefore additional unparsed source evidence, not just weapon/agent gaps.

### Agent slots

`AnimationStateComponent` on each character package exposes `AnimsFace3P` and, for Wushu, `AnimsLowerBody3P`:

- 30 agents, 211 references, 0 missing from the 22,927-entry catalog.
- Face slots: idle, firing, hit react, death, ADS, ADS firing, melee (6–7 per agent).
- Wushu lower body: glide, rope nav horizontal, rope idle additive.

The UI lists these animations in the flat Animations tab and now shows an explicit-slot summary in the agent detail
panel, a scene-slot filter and selected-clip context. It still does not group the list by face/glide/rope slot or use
the maps as the final compatibility authority; that remains R-03/R-20.

### Import graph

`AbilityResolver` builds an IoStore import graph from `StoreEntries` and `ImportedPackages`. It uses this to map a
model to the ability folder that uses it, including indirect users and multi-part placements. This is stronger than
a path scan and is a good model for future relationship work.

## Missing animations from the path scan

`AnimationIndex` found 104 animation assets that the old `/anim` path scan did not:

| Class | Count |
|---|---:|
| AnimMontage | 81 |
| AnimSequence | 23 |

By root:

| Root | Count |
|---|---:|
| `/Game/Equippables/Guns` | 59 |
| `/Game/Equippables/Melee` | 7 |
| `/Game/Characters/Hunter` | 6 |
| `/Game/GameModes/GunGame` | 5 |
| `/Game/Characters/Wushu` | 4 |
| `/Game/Equippables/Finishers` | 3 |
| `/Game/Equippables/Totems` | 3 |
| `/Game/VFX/Finishers` | 3 |
| `/Game/Characters/Paprika` | 2 |
| `/Game/Characters/Sarge` | 2 |
| `/Game/Characters/Thorne` | 2 |
| `/Game/Equippables/Buddies` | 2 |
| `/Game/GameModes/Orbs` | 2 |
| `/Game/GameModes/SnowballFight` | 2 |
| other | 4 |

Representative examples:

- `NPE_Hunter_S0_Idle`, `NPE_Hunter_S0_Fidget`, `NPE_Hunter_S0_Montage`
- `FP_Paprika_X_Item_Equip`, `TEMP_FP_Wraith_4_SmokeMissile_Fire_Montage`
- `TP_Core_Death_Comicbook_Finisher_Victim_Montage`
- `GN_RedDot_Burst_CyberPunk_Close_Montage`
- `GN_Buddies_Magepunk_Charm_Anim`, `GN_Buddies_RankEP2_Anim`
- `SwitchRoom_0_SwitchBox_Anim` (Ascent prop)
- `TP_SpookyGhosts_Idle` (game mode orb)

The class index now makes these discoverable. The app uses a cached index on later starts and builds it in the
background on first use.

## Findings

### D-01 — High — Source animation relationships are now readable but not yet authoritative

The pak exposes 561 weapon slot references and 211 agent face/lower-body references. `AnimationRelationships` now
reads them and the UI shows a summary under the source path. The pairing/filtering logic is still name-based, so
the next step is to make the resolver the compatibility authority and keep naming only as a fallback.

### D-02 — High — Path-based discovery was incomplete

At least 104 animation assets were invisible to the old catalog. The index fixes discovery, but the app still needs
a visible indexing state and a refresh path so users do not have to restart to see new entries.

### D-03 — Medium — Dependency closure is recorded but not used for preflight

Manifests now contain package/asset/missing counts after export. The UI does not show the plan before export, so a
user cannot see missing dependencies or expected size until the export is already done.

### D-04 — Low — Multiple package-header scanners duplicate work

`classscan`, `AssetIndex` and `AnimationIndex` each read package headers. They should share one metadata index
service with multiple views (classes, animations, dependencies).
