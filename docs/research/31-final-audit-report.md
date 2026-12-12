# Final audit report: findings, feasibility and roadmap

This is the capstone synthesis of the three research passes. It answers the assignment's core questions with
measured evidence and points to the detailed documents. It is documentation-only; no source code was changed.

## 1. Verdict

ValorantPorting is a working Blender-first extraction tool with a strong manifest, mesh/material/PSK pipeline and a
validated multi-action foundation. It is **not yet a complete asset-discovery platform**:

- The pak exposes far more than the UI shows: **178 ability objects / 130 ability roots**, **180 melee skins with
  5,220 explicit slots**, **11,929 attachment packages**, **2,746 levels / 2,997 chromas**, **28 maps / 915
  sublevels**, and **61 finisher folders (34 model / 27 effect-only)**.
- The agent/weapon explicit animation maps are readable and partially used (summary, scene filter, selected-clip
  context), but ability/totem maps are unread and one-shot pairing is still name-based.
- Blender delivery is fire-and-forget UDP; “Sent” is not proof of import.
- The highest-value work is **catalog completeness + relationship authority + delivery status**, not a rewrite.

## 2. Baseline

| Item | Value |
|---|---|
| Source baseline | `8e32932`; research commits through `a5f80e3` |
| Upstream | `barboncino2901/ValorantPorting` at `40405bc` (`1.17.0`) |
| Commits ahead / behind | 136 / 0 |
| .NET / CUE4Parse | 10.0.301 / 1.2.2.202612 |
| Blender | 5.2.2 LTS |
| Paks | 70 files / 32.28 GB |
| Full header scan | 293,283 packages / 368,434 assets / 74,724 classes / 0 failures / 34.55 s |
| Animation union | 22,927 (21,886 class-indexed; 104 outside `/anim`) |

## 3. The twenty core questions

### Q1 — What does the project do correctly?

- Local pak discovery and CUE4Parse integration; **0 failures** across 293,283 package headers.
- Registry normalization (`Foo.Foo` vs `Foo.Foo_C`) and the 30-agent / 1,443-skin catalogs.
- PSK/PSA/LOD/socket/collision/material/texture export; 3 LODs, 4 markers, 1 socket, 3 persisted Actions and a
  5-Action/5-armature multi-action scene validated in Blender 5.2.2.
- Manifest/fidelity reports with dependency provenance.
- 7,186-export audit and full Ascent native run from prior passes (not re-run on the latest HEAD).

### Q2 — What is documented but incomplete or unverified?

- The README's “scenes” are app-level step lists, not native Blender Scenes; the app still exports one animation at a
  time.
- Explicit animation maps are read for agents/guns but not authority for pairing, abilities or totems.
- Effect-only abilities/finishers are hidden rather than metadata-only.
- The 7,186-export and full Ascent runs are prior evidence, not latest-HEAD evidence.
- Blender tests are manual; no CI Blender runner.

### Q3 — What source assets are available but undiscovered?

| Family | Exact evidence |
|---|---|
| Abilities | **178** `AbilityPrimaryAsset` objects / 169 classes / **130 roots**; **69** roots without a model |
| Melee | **180** skins / **5,220** explicit slots / 3,236 animations |
| Attachments | **11,929** packages / 15,118 assets / 3,816 textures / 139+92 animations |
| Skins | **2,746** levels / **2,997** chromas; 965 skin attachment overrides |
| Buddies | 929 / 1 level each / **238** animation refs |
| Flexes | 24 / **8 with maps** / 39 slots / 282 animations |
| Maps | 28 data assets / **915 sublevels** / **853 `_BuiltData`** |
| Finishers | 61 / **34 model / 27 effect-only** / 65 model instances |
| Metadata | 2,710 streamed videos, 1,040 cards, 943 sprays, 461 titles, 465 themes |

### Q4 — What properties are parsed but discarded?

- Agent `UIData`: description, tags, portraits, gradients, minimap portrait.
- Agent `StartingEquippableClasses` (6–8 entries) and `UIData.Abilities` (130 entries).
- Ability `UIData`: description and pak `DisplayIcon` (only name/key read).
- Ability Blueprints: `CharacterAnims*`, `EquippableSlot`, `WarningFXC`, `AlwaysMovementRatio`.
- Skin levels/chromas: 1,599 effect overrides, 1,471 model-viewer FX, 1,883 videos, 943 chroma attachment overrides.
- Map `UIData`: name, description, coordinates, minimap transform, backgrounds; `MapToModeTags`.
- Buddy `CharmAnimation`/FXC; totem `CharacterAnims*`; finisher VFX/audio.

### Q5 — What assets are discovered but hidden from the UI?

- 69/130 ability roots (effect-only/script-spawned).
- 27/61 finishers (effect-only).
- 180 melee skins as a family and all 5,220 melee slots.
- Attachments and their 3,816 textures / animations.
- 3,816 map sublevels / 853 baked-lighting assets.
- 238 buddy animation links, 42 idle FX, 30 fire FX; 39 flex slots.
- Effect-only VFX and most material/texture metadata.

Pak-native display readiness: **10,636 of 10,636 non-empty icon/portrait references resolve to a package file**;
agent 150/150, buddy 929/929, flex 24/24, chroma full render 2,997/2,997. The 1,191 absent fields are missing source
properties (7 ability passives, 47 skins, 1,115 chroma fields, 22 map fields), not broken paths.

### Q6 — Where does information loss occur?

| Stage | Loss |
|---|---|
| Discovery | Path/name filters hide 104 animations and 69 ability roots; `WeaponFamilies` drops melee |
| Parsing | `StartingEquippableClasses`, ability/totem maps, map UIData and many skin fields are not read |
| Conversion | PSK path disables morph targets; complex material graphs become portable PBR; montage per-segment layout is metadata |
| Blender | Unused Actions can be lost without fake users; shared Objects do not give independent Scene animation state |
| Delivery | UDP write is treated as success; no ack/receipt |
| Validation | Manifests are descriptive, not checked against files |

### Q7 — Can the animation system identify every recoverable animation?

The class index finds 21,886 and the union is 22,927, including 104 outside `/anim`. The catalog is complete at the
path/class level. The **UI scope** is not: ability/melee/totem context filters are too narrow, and 69 ability roots
and 27 finishers are not represented at all.

### Q8 — Can agent/weapon synchronization use stronger evidence than naming?

Yes for state/pose slots:

- 30 agents / 211 explicit face/lower-body refs, 0 missing.
- 20 gun families / 561 explicit refs; **all 1,443 skins / 38,769 refs**, 0 non-placeholder missing.
- 180 melee skins / **5,220** refs, 0 missing.
- 109 ability roots / **2,098** refs; 8 flexes / 39 refs.

No for one-shot actions: Fire/Reload/Equip/Inspect montages are still name-paired. The accurate model is explicit
state maps + montage/skeleton evidence + labeled name fallback.

### Q9 — Can multiple synchronized sets go into one Blender file?

Yes, at the Action level: a fresh 6-step scene produced **8 Actions on 5 armatures**, all persisted after
save/reopen (`VP_ANIMSET_OK 8`). One caveat: the single gun armature was attached to FP, so the TP reload Action
had no gun/magazine/sight motion (F-39). The Action library works; per-perspective gun state is still needed.
What is missing is the UI and a set manifest that switches agent/gun/magazine/attachment/camera Actions together.

### Q10 — Can Blender reuse models/materials/textures/skeletons/animations?

Yes in principle; the add-on already reuses armatures (`VP_SCENE_REUSE_OK 5`) and Actions have fake users. The
unmeasured risks are full Valorant-rig Scene isolation, NLA switching, 50+ Actions, repeated-import data-block growth and
user-edit conflicts.

### Q11 — How accurately can materials/shaders be reconstructed?

Parameters, parent chains, textures and static switches are recoverable; the full cooked graph and compiled shader
behavior are not. The Blender path uses portable PBR masters. No numerical/visual material validation exists yet.
Sample: `AK_Hellfire_MI` has 8 textures / 8 scalars / 1 vector / 0 switches.

### Q12 — How accurate/complete is map reconstruction?

Prior Ascent run: 3,965 actors / 6,136 instances / 148 lights / 0 missing collision / 0.94 GB. It reconstructs
static meshes, ISM, skeletal meshes, lights and materials. It does not use **853 `_BuiltData`** assets, 915 sublevels
as a tree, landscape/gameplay actors, animated props or baked lighting.

### Q13 — What additional asset types are discoverable?

Abilities (data + VFX + animations), attachments, melee, buddy levels/animations, flex animation sets, finisher
VFX/audio, map UIData/sublevels/baked lighting, streamed videos, cards/sprays/titles/themes, contracts, missions,
game modes/queues, DataTables and gameplay tags. See docs 21/30.

### Q14 — What is fundamentally unavailable?

- Cooked material node graphs and compiled shader source.
- Runtime AI/behavior, networking, server logic and anti-cheat.
- Original artist source assets and uncompressed GPU payloads.
- Native level streaming/World Partition behavior in the current exporter.
- Exact cooked PhysX trimesh (complex-as-simple is used).
- Full Niagara/Cascade graph parity in Blender.

### Q15 — What architectural improvements matter most?

1. One metadata index with views (packages/classes/animations/dependencies/maps).
2. Explicit relationship resolver for agent/gun/melee/ability/totem/finisher, with confidence labels.
3. Ability/attachment/melee/map inspectors fed by primary assets, not path heuristics.
4. Delivery request/response protocol with import receipts.
5. Blender Action library + synchronized set manifest + optional preview Scenes.

### Q16 — How can the app scale?

Metadata-first tabs; lazy payload decode; virtualized lists; content-identity caches; shared Blender data blocks;
generate only selected sets; bound concurrency; show progress/cancel. The full header scan is ~35 s; 1,443 skin CDOs
load in 5.31 s; payload conversion is the expensive part.

### Q17 — How can game updates be handled?

Per-package fingerprint (size + mtime + optional hash), immutable index snapshots, atomic pointer swap, incremental
rescan, visible index age/state, cache quarantine, and re-running the coverage/export audit after each update.

### Q18 — How to preserve future Unreal readiness?

Keep source paths, classes, UUIDs, dependencies, explicit slots, montage metadata, skeleton identity, material
parameters/switches, map levels/actors, collision and fidelity classification in the manifest. Keep Blender-specific
choices out of the source contract. Do not build a multi-destination framework now.

### Q19 — Which improvements are feasible with evidence?

| Improvement | Feasibility | Evidence |
|---|---|---|
| Ability catalog | High | 178 objects / 130 roots / 2,098 slots loaded |
| Melee family | High | 180×29 slots, 0 missing |
| Attachment browser | High | 15 data assets / 11,929 packages |
| Pak-native names/icons | High | UIData fields loaded for agents/skins/abilities/maps |
| Per-level inspector | High | 1,599 effect overrides etc. counted |
| Buddy/flex animation sets | High | 238 buddy refs / 39 flex slots |
| Map inspector | High | 28/915/853 counted |
| Action library | High | 8 Actions persisted |
| Native Scene isolation | Medium | Synthetic shared-mesh/Action proof passed; full Valorant rig untested |
| 1:1 material/shader parity | Low | Cooked graph unavailable |
| Native baked lighting | Medium/low | Data present, no decoder/validation |

### Q20 — What should be first?

P0: ability catalog (R-19), ability/melee filter scope (R-20), delivery status (R-26), per-perspective gun (R-29),
resolver authority (R-03), tab inspectors (R-04), Blender CI (R-06). Then melee/attachments/pak metadata (R-21–R-25), maps/VFX/materials
(R-10–R-14/R-27), and regression/benchmarks (R-17/R-28).

## 4. Exact coverage matrix

Legend: S = source count, D = discoverable, P = parsed/indexed, U = UI-visible, E = exportable, R = reconstructed,
V = validated.

| Family | S | D | P | U | E | R | V |
|---|---|---|---|---|---|---|---|
| Agents | 30 | Y | Y | Y | Y | Y | Agent audit 0 failures |
| Agent ability roster | 130 entries | Y | P | P | P models | P | 30/30 loaded |
| Abilities | 178 objects / 130 roots | Y | P | P | P models | P | 61 roots with models |
| Ability anims | 8,750 catalog / 8,767 seq+montage | Y | Y | P | Y | Y | 2,098 slots |
| Melee | 180 skins / 5,220 slots | Y | Y | P | P | P | 0 missing |
| Skins | 1,443 | Y | Y | Y | Y | Y | 7,186 exports prior |
| Icons/portraits | 10,636 non-empty refs | Y | Y | P | N/A | N/A | 100% resolve |
| Levels/chromas | 2,746 / 2,997 | Y | Y | Y | Y | Y | 0 load errors |
| Attachments | 15 assets / 11,929 packages | Y | P | N | Y applied | Y | No audit |
| Buddies | 929 | Y | Y | Y | Y mesh | Y | 929 levels |
| Buddy anims | 238 refs | Y | Y | N | N | N | 42 idle/30 fire FX |
| Flexes | 24 / 39 slots | Y | Y | Y | Y mesh | Y | 8 with maps |
| Flex anims | 302 class / 282 catalog | Y | Y | N | N | N | 39 slots |
| Maps | 28 / 915 sublevels | Y | P | P | Y | Y | Ascent 3,965 actors |
| Map baked lighting | 853 | Y | N | N | N | N | No |
| Finishers | 61 / 34 model / 27 FX | Y | Y | P | P | P | 65 model instances |
| Animations | 22,927 | Y | Y | Y | Y | Y | Tests |
| Sounds | 22,154 | Y | Y | Y | Y | Y | Prior tests |
| VFX | 18,092 | Y | N | N | N | N | No |
| Materials/textures | 47,403 MIC / 61,385 tex | Y | P | P selected | Y | Y | No numeric validation |

## 5. Agent + weapon + ability animation feasibility

A future synchronized set can be built from:

```text
Agent
  ├── AnimationState (face/lower body)           211 refs, 0 missing
  ├── UIData.Abilities (130 entries)             Q/E/C/X/passive
  ├── StartingEquippableClasses (6–8)            executable ability classes
  └── models (TP/FP/CS)

Weapon / skin
  ├── CharacterAnims1P / UB3P / AltUB3P / LB3P   38,769 refs across 1,443 skins
  ├── Levels/chromas (2,746/2,997)               model/material/effect overrides
  └── one-shot montages                          still name-paired; needs montage evidence

Ability
  ├── 178 primary objects / 130 roots
  ├── 109 roots with CharacterAnims maps        2,098 slots
  ├── 8,750 folder animations
  └── 174 tuning DataTables / 678 particles
```

Feasible now: explicit state/pose synchronization, level/chroma selection, model/material export, Action persistence.
Not yet proven: exact one-shot montage pairing without a source reference, full Valorant-rig Scene isolation,
material parity. (Synthetic shared-mesh/Action isolation passed.)

## 6. Blender project feasibility

| Requirement | Status |
|---|---|
| Multiple reusable Actions | Proven (8 persisted) |
| LODs/markers/sockets | Proven (3/4/1) |
| Shared armature reuse | Proven (5 reused) |
| Melee scene | Proven (5 armatures, 1 Action) |
| Buddy-on-gun scene | Proven (8 armatures, contact 0.09/0.14 m) |
| Per-perspective gun state | Not implemented (F-39) |
| One-click synchronized set switching | Not implemented |
| Native Scene isolation | Synthetic passed; full Valorant rig untested |
| NLA/asset-browser library | Not implemented |
| Incremental add/conflict detection | Not implemented |
| 50+ Actions | Not measured |
| Import acknowledgement | Not implemented |

Recommended architecture: shared FP/TP Scenes + Action library + synchronized set manifest + optional preview Scenes.
Share mesh/armature/material/image data; keep Objects/AnimationData per perspective; never overwrite a user file.

## 7. Fidelity assessment

| Area | Class today |
|---|---|
| Source paths/UUIDs/relationships | Exact (where read) |
| Mesh structure | Structurally equivalent (PSK; LODs/sections/UVs/vertex colors) |
| Textures | Converted PNG with mips; no numerical color validation |
| Materials | Structurally partial (portable PBR; cooked graph unavailable) |
| Animations | Source clips + montage metadata; additive experimental |
| Maps | Structurally partial (static/ISM/lights; no baked lighting/landscape/gameplay) |
| VFX/audio | Metadata/approximation; no Niagara parity |
| Blender project | Action persistence proven; full project workflow partial |

No 1:1 fidelity claim is justified. The correct claim is: maximum recoverable **structural** fidelity for the sampled
assets, with explicit approximations.

## 8. Architecture recommendation

```text
Source pak
  -> MetadataIndex (classes/animations/dependencies/maps, cached)
  -> RelationshipResolver (agent/gun/melee/ability/totem; explicit > skeleton > shared > name)
  -> Catalog views (agents, abilities, weapons, melee, attachments, buddies, flexes, maps, finishers)
  -> ExportPlanner (closure, missing deps, size estimate, fidelity)
  -> BlenderSetBuilder (shared data, Actions, sets, optional Scenes)
  -> DeliveryStatus (sent/received/imported/failed/saved)
  -> Validation (manifest + file checks + fidelity tests)
```

Do not rewrite the working manifest/PSK/material pipeline. Add services around it.

## 9. Prioritized roadmap

| Priority | Tasks |
|---|---|
| P0 | R-19 ability catalog; R-20 ability/melee animation scope; R-26 delivery status; R-29 per-perspective gun; R-03 resolver authority; R-04 inspectors; R-06 Blender CI; R-07 ImageSharp |
| P1 | R-21 melee family; R-22 attachment browser; R-23 pak-native metadata; R-24 per-level overrides; R-25 buddy/flex sets; R-08 bulk Action library |
| P2 | R-10 map inspector; R-11 map animations; R-12 VFX/effect-only; R-13 material/texture inspector; R-14 audio relationships; R-27 baked lighting; R-17/R-28 regression |

Sequence: ability/melee/relations → delivery/inspectors → Action library → attachments/metadata → maps/VFX/materials →
regression/benchmarks.

## 10. Unknowns and blockers

- Full 7,186-export and Ascent native reload not re-run on latest HEAD.
- Ability per-slot refs not yet validated against the catalog in a loader test (2,098 slots measured).
- Full Valorant-rig Scene isolation, NLA switching, 50+ Actions, incremental import/conflict unmeasured.
- Morph target loss unmeasured; Blender PSK path disables them.
- Baked-lighting reconstruction not attempted.
- Material/texture numerical validation not performed.
- Blender CI absent; ImageSharp 3.1.12 advisory blocked.
- Live manifest endpoint DNS failed; local mode remains validated.

## 11. Deliverables

| Document | Role |
|---|---|
| `00-executive-summary.md` | Headline findings and readiness |
| `01`–`20` | Architecture, containers, animation, Blender, fidelity, UI, security, roadmap |
| `21` | Second-pass family inventory |
| `22` | Agent/ability/animation graph |
| `23` | Weapons/melee/attachments |
| `24` | Tab field matrix |
| `25` | Mesh/skeleton/texture/material fidelity |
| `26` | Blender project/Action architecture |
| `27` | Reliability/security/validation |
| `28` | Performance/scaling |
| `29` | References/reproduction |
| `30` | Exact third-pass catalog measurements |
| `31` | This final report |

The library is structured so an implementation agent can pick one task, read the linked finding and evidence, and
execute without re-running the discovery work.
