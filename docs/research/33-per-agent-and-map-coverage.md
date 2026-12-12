# Per-agent and per-map coverage tables

This document turns the third-pass JSON into two directly usable tables. An implementation agent can use them as
the expected source catalog for the Agents/Abilities and Maps tabs.

Data source: `%TEMP%\opencode\deepprobe\out\agents.json`, `abilities.json`, `maps.json`. No repository source was
changed.

## 1. Per-agent ability coverage

Columns:

- **UIData abilities:** entries in the agent UIData `Abilities` map (4 or 5; not always 5).
- **Starting classes:** entries in `StartingEquippableClasses` (unarmed, melee, abilities, passive).
- **Roots:** unique ability roots associated with the agent codename.
- **Model roots:** roots with at least one UI-eligible `Skelmesh`/`Staticmesh`.
- **Slots:** explicit `CharacterAnims*` slots on those roots.
- **Anims:** unique path-catalog animations under those roots.
- **Ability names:** source UIData names.

| Agent | Codename | Role | UIData abilities | Starting classes | Roots | Model roots | Slots | Anims | Ability names |
|---|---|---|---:|---:|---:|---:|---:|---:|---|
| Astra | Rift | Strategist | 5 | 7 | 5 | 0 | 8 | 122 | Gravity Well, Nebula, Astral Form, Nova Pulse, Cosmic Divide |
| Breach | Breach | Breaker | 4 | 6 | 4 | 0 | 86 | 283 | Aftershock, Fault Line, Flashpoint, Rolling Thunder |
| Brimstone | Sarge | Strategist | 4 | 6 | 4 | 2 | 63 | 214 | Sky Smoke, Incendiary, Orbital Strike, Stim Beacon |
| Chamber | Deadeye | Sentinel | 4 | 6 | 4 | 4 | 55 | 582 | Trademark, Rendezvous, Headhunter, Tour De Force |
| Clove | Smonk | Strategist | 4 | 6 | 4 | 2 | 67 | 232 | Pick-me-up, Ruse, Meddle, Not Dead Yet |
| Cypher | Gumshoe | Sentinel | 4 | 6 | 4 | 4 | 41 | 241 | Trapwire, Spycam, Cyber Cage, Neural Theft |
| Deadlock | Cable | Sentinel | 4 | 6 | 4 | 4 | 96 | 448 | GravNet, Barrier Mesh, Sonic Sensor, Annihilation |
| Fade | BountyHunter | Breaker | 5 | 7 | 5 | 3 | 66 | 296 | Prowler, Haunt, Seize, Nightfall, Terror Trails |
| Gekko | AggroBot | Breaker | 5 | 7 | 5 | 4 | 108 | 447 | Mosh Pit, Dizzy, Wingman, Thrash, Globule |
| Harbor | Mage | Strategist | 4 | 6 | 4 | 1 | 87 | 297 | Storm Surge, Cove, High Tide, Reckoning |
| Hush | Paprika | Assault | 5 | 7 | 5 | 3 | 113 | 606 | Flow, Displacement, Flashbulb, Suspension, Telekinesis |
| Iso | Sequoia | Assault | 5 | 7 | 5 | 0 | 79 | 317 | Contingency, Double Tap, Undercut, Kill Contract, Focus |
| Jett | Wushu | Assault | 5 | 7 | 5 | 1 | 29 | 259 | Cloudburst, Tailwind, Updraft, Blade Storm, Drift |
| KAY/O | Grenadier | Breaker | 4 | 6 | 4 | 3 | 62 | 327 | FLASH/drive, ZERO/point, FRAG/ment, NULL/cmd |
| Killjoy | Killjoy | Sentinel | 4 | 6 | 4 | 4 | 59 | 238 | Nanoswarm, TURRET, ALARMBOT, Lockdown |
| Miks | Iris | Strategist | 4 | 6 | 4 | 1 | 127 | 412 | M-pulse, Waveform, Harmonize, Bassquake |
| Neon | Sprinter | Assault | 5 | 8 | 5 | 0 | 37 | 290 | Fast Lane, High Gear, Relay Bolt, Overdrive, Battery |
| Omen | Wraith | Strategist | 4 | 6 | 4 | 1 | 68 | 150 | Dark Cover, Shrouded Step, Paranoia, From the Shadows |
| Phoenix | Phoenix | Assault | 5 | 7 | 5 | 0 | 34 | 189 | Hot Hands, Curveball, Blaze, Run it Back, Inner Fire |
| Raze | Clay | Assault | 4 | 6 | 4 | 4 | 64 | 364 | Paint Shells, Boom Bot, Blast Pack, Showstopper |
| Reyna | Vampire | Assault | 5 | 7 | 5 | 0 | 45 | 64 | Leer, Dismiss, Devour, Empress, Vitality |
| Sage | Thorne | Sentinel | 4 | 6 | 4 | 1 | 64 | 124 | Slow Orb, Barrier Orb, Healing Orb, Resurrection |
| Skye | Guide | Breaker | 4 | 6 | 4 | 3 | 101 | 424 | Regrowth, Guiding Light, Trailblazer, Seekers |
| Sova | Hunter | Breaker | 4 | 6 | 4 | 4 | 50 | 460 | Shock Bolt, Owl Drone, Recon Bolt, Hunter's Fury |
| Tejo | Cashew | Breaker | 4 | 6 | 4 | 4 | 92 | 359 | Stealth Drone, Guided Salvo, Special Delivery, Armageddon |
| Veto | Pine | Sentinel | 4 | 6 | 4 | 0 | 79 | 384 | Crosscut, Interceptor, Chokehold, Evolution |
| Viper | Pandemic | Strategist | 5 | 7 | 5 | 4 | 48 | 153 | Poison Cloud, Toxic Screen, Snake Bite, Viper's Pit, Toxin |
| Vyse | Nox | Sentinel | 4 | 6 | 4 | 2 | 95 | 365 | Razorvine, Arc Rose, Shear, Steel Garden |
| Waylay | Terra | Assault | 4 | 6 | 4 | 0 | 74 | 290 | Saturate, Refract, Lightspeed, Convergent Paths |
| Yoru | Stealth | Assault | 4 | 6 | 4 | 2 | 101 | 388 | FAKEOUT, GATECRASH, BLINDSIDE, DIMENSIONAL DRIFT |

### What the table proves

- **Abilities are not 5 per agent.** 20 agents have 4 UIData entries, 10 have 5.
- **Model roots are not the same as ability roots.** Astra, Breach, Iso, Neon, Phoenix, Reyna, Veto and Waylay have
  0 model roots; their abilities are effect-only or script-spawned. The current model-only tab would show nothing
  for them.
- **Slots are uneven.** Jett has 29 slots, Miks 127, Hush 113; a fixed five-slot UI is wrong.
- **Animation counts are uneven.** Reyna 64, Hush 606. A UI must show counts, not assume a shared library covers all.
- **Starting classes exceed ability entries** by unarmed/melee/passive (6–8 vs 4–5).

## 2. Per-map coverage

The 28 `MapDataAsset` entries include one blank base asset (`BaseMapPrimaryAsset` with no `MapURL`) and two “The
Range” entries. The UI's 27 named maps are the non-base unique display names.

| Map | MapURL | MapID | Mode tags | Sublevels | `_BuiltData` | `.ubulk` |
|---|---|---|---:|---:|---:|---:|
| *(base asset)* | — | — | — | 0 | 0 | 0 |
| Abyss | `/Game/Maps/Infinity/Infinity` | `MapID::NewEnumerator13` | BombMode, AROS | 40 | 39 | 26 |
| Ascent | `/Game/Maps/Ascent/Ascent` | `MapID::NewEnumerator2` | BombMode, AROS, FortCollins | 43 | 40 | 25 |
| Basic Training | `/Game/Maps/NPEV2/NPEV2` | — | NPEv2 | 53 | 46 | 26 |
| Bind | `/Game/Maps/Duality/Duality` | `MapID::NewEnumerator0` | BombMode, FortCollins | 45 | 44 | 28 |
| Breeze | `/Game/Maps/Foxtrot/Foxtrot` | `MapID::NewEnumerator8` | BombMode, AROS | 36 | 35 | 25 |
| Corrode | `/Game/Maps/Rook/Rook` | `MapID::NewEnumerator14` | BombMode, AROS, FortCollins | 54 | 51 | 36 |
| District | `/Game/Maps/HURM/HURM_Alley/HURM_Alley` | — | HURM | 19 | 17 | 12 |
| Drift | `/Game/Maps/HURM/HURM_Helix/HURM_Helix` | — | HURM | 22 | 22 | 18 |
| Fracture | `/Game/Maps/Canyon/Canyon` | `MapID::NewEnumerator9` | — | 34 | 31 | 22 |
| Gauntlet | `/Game/Maps/AbilityDraft/AbilityDraft` | — | Vulcan | 69 | 60 | 47 |
| Glitch | `/Game/Maps/HURM/HURM_HighTide/HURM_HighTide` | — | HURM | 21 | 21 | 18 |
| Haven | `/Game/Maps/Triad/Triad` | `MapID::NewEnumerator1` | BombMode, BTMMode, FortCollins | 51 | 49 | 32 |
| Icebox | `/Game/Maps/Port/Port` | `MapID::NewEnumerator6` | BombMode, AROS | 36 | 31 | 4 |
| Kasbah | `/Game/Maps/HURM/HURM_Bowl/HURM_Bowl` | — | HURM | 21 | 20 | 14 |
| Lotus | `/Game/Maps/Jam/Jam` | `MapID::NewEnumerator11` | BombMode, FortCollins | 38 | 33 | 27 |
| Pearl | `/Game/Maps/Pitt/Pitt` | `MapID::NewEnumerator10` | BombMode, AROS | 39 | 38 | 25 |
| Piazza | `/Game/Maps/HURM/HURM_Yard/HURM_Yard` | — | HURM | 17 | 17 | 10 |
| Skirmish A | `/Game/Maps/Duel/Duel_1/Skirmish_A` | — | Skirmish | 12 | 12 | 9 |
| Skirmish B | `/Game/Maps/Duel/Duel_2/Skirmish_B` | — | Skirmish | 12 | 12 | 9 |
| Skirmish C | `/Game/Maps/Duel/Duel_3/Skirmish_C` | — | Skirmish | 12 | 12 | 9 |
| Skirmish D | `/Game/Maps/Duel/Duel_Platform/Skirmish_D` | — | Skirmish | 12 | 12 | 10 |
| Skirmish E | `/Game/Maps/Duel/Duel_Heady/Skirmish_E` | — | Skirmish | 13 | 13 | 12 |
| Split | `/Game/Maps/Bonsai/Bonsai` | `MapID::NewEnumerator7` | BombMode, AROS, FortCollins | 50 | 45 | 31 |
| Summit | `/Game/Maps/Plummet/Plummet` | `MapID::NewEnumerator15` | BombMode, FortCollins, AROS | 35 | 33 | 21 |
| Sunset | `/Game/Maps/Juliett/Juliett` | `MapID::NewEnumerator12` | BombMode, AROS, FortCollins | 42 | 39 | 30 |
| The Range | `/Game/Maps/Poveglia/Range` | `MapID::NewEnumerator4` | — | 44 | 41 | 33 |
| The Range | `/Game/Maps/PovegliaV2/RangeV2` | — | — | 45 | 40 | 26 |

### What the table proves

- **A flat map list is not enough.** The smallest mode map has 12 sublevels; the largest has 69. Ascent has 43
  (full per-sublevel tree in `34-ascent-sublevel-tree.md`).
- **Baked lighting is real.** Every real map has `_BuiltData`; Icebox has only 4 `.ubulk` while Corrode has 36.
- **Mode tags are source-defined.** BombMode/AROS/FortCollins/HURM/Skirmish/BTMMode/NPEv2/Vulcan are all present;
  four entries have no tags.
- **Map URLs are stable source identifiers.** The UI should use `MapURL`/`MapID` and UIData names, not API names.
- **The base/duplicate entries need explicit labels.** Do not silently merge The Range Poveglia/PovegliaV2.

## 3. UI acceptance from these tables

### Agents tab

- Show the per-agent ability count (4/5), starting class count (6–8), roots, model roots, slots and unique animation
  count.
- Show ability names from UIData; link each to its ability root.
- Do not hide an agent because it has 0 model roots; show an “effects only” badge.

### Abilities tab

- 178 primary objects grouped into 130 roots; 61 model / 69 effect-only.
- Each root shows the owner agent, key, UIData name, model status, slots and animation count.
- A root with 0 slots still appears (e.g. some passives).

### Maps tab

- 28 data assets; 27 unique displayed names + base/duplicate labels.
- Each map shows sublevel count, BuiltData count, ubulk count and mode tags.
- Ascent opens a 43-level tree; the inspector counts must match this table.

## 4. Reproduction

```powershell
cd C:\Users\WH04M1\AppData\Local\Temp\opencode\deepprobe
.\bin\Release\net10.0-windows\DeepProbe.exe agents
.\bin\Release\net10.0-windows\DeepProbe.exe abilities
.\bin\Release\net10.0-windows\DeepProbe.exe maps
```

The tables are generated from `agents.json`, `abilities.json` and `maps.json`. The probe is temporary and not part
of the repository.

## 5. Caveats

- The per-agent slot/animation totals are the union of the agent's ability roots; they do not include the agent's
  face/lower-body slots (211 refs) or weapon slots (38,769 refs).
- Some ability roots share names (e.g. a passive and a gun variant); the table uses the UIData names as-is.
- Map counts are folder-based; a map may reference sublevels outside its folder.
- The blank base asset is retained for completeness; the UI should not show it as a playable map.
