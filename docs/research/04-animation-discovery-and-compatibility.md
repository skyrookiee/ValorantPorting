# Animation discovery and compatibility

## What the pak contains

The independent class scan found:

| Class | Count |
|---|---:|
| `AnimSequence` | 14,287 |
| `AnimMontage` | 6,847 |
| `AimOffsetBlendSpace` | 455 |
| `BlendSpace` | 140 |
| `BlendSpace1D` | 129 |
| `PoseAsset` | 23 |
| `AimOffsetBlendSpace1D` | 2 |

Character-folder inventory (`charcount` + `charload`):

| Metric | Value |
|---|---:|
| Character animation files | 10,727 |
| AnimSequence | 8,531 |
| AnimMontage | 1,597 |
| AimOffsetBlendSpace | 319 |
| BlendSpace | 130 |
| BlendSpace1D | 120 |
| PoseAsset | 23 |
| AimOffsetBlendSpace1D | 2 |
| Static meshes in anim folders | 2 |
| Load failures | 3 |
| Additive sequences | 4,041 |

Per-agent character animation counts range from 78 (Vampire) to 652 (`_Core`), with most agents in the 200–650
range. The distribution is evidence of different content maturity and ability complexity, not a reason to assume
missing data without checking.

## Catalog discovery

`AnimationCatalog.Build` unions:

1. the asset registry's `AnimSequence` entries (zero in this build);
2. every package path containing `/anim` or matching the finisher regex;
3. the class-based `AnimationIndex` entries when the cache exists.

Measured union:

| Metric | Value |
|---|---:|
| Path catalog | 22,823 |
| Class index | 21,886 |
| Union catalog | 22,927 |
| Animations outside `/anim` | 104 |
| Index scan failures | 0 |
| Cold scan | ~35 s |
| Warm cache + catalog | 4.51 s |

The class index is the authoritative animation inventory. The path catalog includes some non-animation packages
(blend spaces, pose assets, stray meshes) and misses 104 assets; the union is the best current catalog.

## Explicit relationship evidence

### Agent face/lower-body

`animstateaudit` loaded every playable agent, followed `Character` to the character CDO, read
`AnimationState_GEN_VARIABLE`, and extracted `AnimsFace3P`/`AnimsLowerBody3P`:

- 30 agents
- 211 references
- 0 missing from the 22,927-entry catalog
- 6–7 face slots per agent
- Wushu has 3 lower-body slots (glide, rope nav, rope idle additive)

This is direct evidence that face and glide/rope animation sets exist and are explicitly linked to agents.

### Weapon slots

`weaponaudit` loaded each family's skin → primary asset → weapon CDO and read `CharacterAnims*` maps:

- 20 families
- 561 slot references
- 2 literal `None` values
- 0 non-null references missing from the catalog

The slots are the game's own compatibility evidence. They distinguish 1P, 3P upper body, alt-mode upper body,
lower body and alt-mode lower body. The app currently ignores them.

### Montages

`AnimationMontages.Classify` identifies:

- wrappers: montages that play one already-listed animation (hidden from the list);
- sequences: montages that play several clips in a row (marked "(sequence)");
- additive clips;
- non-animation entries in `/anim` folders (blend spaces, aim offsets, pose assets).

The montage source data includes sections, slots and segments. The manifest preserves them; the Unreal path applies
sections/slots through the plugin; the Blender path converts notifies/sections to pose markers. Per-segment layout
remains metadata-only because the native montage uses a composed clip.

## Compatibility model

Recommended confidence levels for a resolver:

| Level | Evidence |
|---|---|
| Explicit | Source `CharacterAnims*`, `AnimsFace3P`, `AnimsLowerBody3P`, montage slot/segment reference |
| Exact skeleton | Same skeleton path/GUID and reference pose |
| Verified shared | Same clip used by the same agent/weapon family in source |
| Name-inferred | Prefix/action naming only (current behavior) |
| Retarget required | Compatible hierarchy but different proportions/reference pose |
| Incompatible | Different skeleton or explicit mismatch |
| Unknown | No evidence |

A resolver should emit the evidence source with every pairing. This lets the UI show "explicit", "shared",
"name-only" or "unknown" instead of presenting every pair as equally valid. The Animations tab now has an
"Explicit slots for scene agent + gun" filter backed by the source maps; the remaining pairing/filtering code still
uses names as a fallback.

## Synchronized animation sets

The `animset` command demonstrates the foundation:

| Set | Actions | PSAs | Notes |
|---|---:|---:|---|
| Wushu + AK base | 3 | 12 | EquipFast, Equip, Reload; FP + TP UB/LB + GN/GNTP where present |
| Wushu + AK Circle | 3 | 12 | skin-specific Equip/Reload; base S0 fallback for missing GNTP |

The bundle contains the paired clip names and PSA paths. It is headless; the app UI still exports one animation at a
time. A production version should:

1. use explicit slots for action selection;
2. include face/lower-body/glide/rope clips when relevant;
3. include montage sections/notifies and audio/effect timing;
4. write one Blender scene or Action set per synchronized group;
5. preserve independent source clips as separate Actions.

## Findings

### AN-01 — High — Explicit animation maps are the missing compatibility authority

The app's name-based pairing is useful, but the source provides exact slot maps for 20 weapon families and 30
agents. Using them would eliminate a large class of incorrect or missing pairings.

### AN-02 — High — 104 animations were previously undiscoverable

The class index fixes the inventory, but the UI must surface indexing progress and refresh, otherwise users still
see the old list until restart.

### AN-03 — Medium — Face/lower-body animations are not presented as relationships

The Animations tab lists them but does not group them by agent slot. A user cannot tell that `TP_Wushu_S0_Face_ADS`
is Wushu's face ADS clip or that `TP_Wushu_S0_PassiveGlide_LB` is her glide lower body.

### AN-04 — Medium — Bulk synchronized export is not in the UI

`animset` proves the pairing/export path, but users cannot select multiple actions and export a reusable set.

### AN-05 — Medium — Additive and montage semantics are only partially represented

Additive clips are flagged; montage wrappers/sequences are classified. Per-segment layout and slot names remain
metadata-only in the Blender path. This is acceptable for visual playback but not structural fidelity.
