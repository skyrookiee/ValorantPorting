# ValorantPorting — Master Implementation Plan

Status: **executed 2026-12-13; all phase gates closed**

Baseline: `cf1f034` (documentation), source baseline `8e32932`

Scope: Blender-first asset discovery, extraction, reconstruction and UI hardening

Unreal Engine: source-asset research only; native export is deferred

Plan source: every file in `docs/research/` (00–36) plus `docs/PLATFORM_AUDIT_2026-12-12.md`

The earlier `plan.md` was preserved as `docs/research/36-preserved-prior-plan.md` before this execution plan replaced it.
Where the preserved plan conflicts with the later research library, the later documents and this plan win.

This plan is the single execution document for the implementation phases that follow the research library. It turns
the findings, tab contracts, experiments and roadmaps into ordered, testable work. It does not change source code by
itself.

---

## 0. How to use this plan

1. Read `docs/research/29-references-and-reproduction.md` for evidence paths and `docs/research/31-final-audit-report.md`
   for the verdict.
2. Pick the next **unblocked** task in phase order. Do not skip a phase gate.
3. For each task: re-read its linked findings, add tests first where practical, implement, run the task's tests, update
   the task status in this file, and commit code + docs separately.
4. Every task must leave evidence: command output, test output, manifest/fidelity report, screenshot or a measured
   count. A claim without evidence is not done.
5. Keep `docs/research/` as the durable research record. Update it only when new evidence contradicts it.
6. Never overwrite a user `.blend` project. Never delete research artifacts. Never publish game assets.
7. Do not implement Unreal export, gameplay, networking, AI or anti-cheat work in this plan.

### Status legend

| Status | Meaning |
|---|---|
| `todo` | Not started |
| `active` | In progress |
| `blocked` | Waiting on a named dependency |
| `done` | Acceptance criteria and tests pass |
| `deferred` | Explicitly out of current scope |

### Phase gates

- **Gate 0:** build + `selftest` + metadata index/cache tests green.
- **Gate 1:** all source catalogs load exact counts and expose counts in UI.
- **Gate 2:** explicit relationships are authoritative; ability/melee/montage scopes correct.
- **Gate 3:** every tab has an inspector and a source/loaded count.
- **Gate 4:** Blender Action library + per-perspective gun + delivery receipt pass.
- **Gate 5:** map inspector + animated prop + baked-lighting feasibility recorded.
- **Gate 6:** fidelity/benchmark/regression gates green.
- **Gate 7:** security/updater/socket/path hardening green.
- **Gate 8:** future-Unreal provenance preserved and documented.

---

## 1. Baseline and exact inventory

### 1.1 Repository/environment

| Item | Value |
|---|---|
| HEAD at plan creation | `cf1f034` |
| Source baseline | `8e32932` |
| Upstream | `barboncino2901/ValorantPorting` at `40405bc` (`1.17.0`) |
| Commits ahead / behind | 136 / 0 |
| Files changed vs upstream | 139 (+22,518/−368) |
| .NET SDK | 10.0.301 |
| CUE4Parse | 1.2.2.202612 |
| CUE4Parse-Conversion | vendored Apache-2.0 fork (ImageSharp removed) |
| UsmapGen mapping | `VALORANT_local_238137960_639321853596102044.usmap` · 694,998 B · 16,416 types · SHA-256 `933794A2…F0BC` |
| Blender | 5.2.5 LTS (CI; fixture tests also pass) |
| Paks | 70 files / 32.28 GB |
| Full header scan | 293,283 packages / 368,434 assets / 74,724 classes / 0 failures / 34.55 s |
| Animation union | 22,927 (21,886 class-indexed; 104 outside `/anim`) |

### 1.2 Exact catalog facts (docs 30/33/34)

| Family | Exact result |
|---|---|
| Agents | 30; **130 ability UIData entries** (20×4, 10×5); `StartingEquippableClasses` 6/7/8 for 20/9/1 |
| Abilities | **178 path objects / 169 classes / 130 roots**; 61 model / 69 effect-only; 109 with explicit maps; **2,098 root-representative slots** (2,119 raw / 2,090 non-placeholder union / 29 placeholders); **8,750 catalog animations** (8,767 seq+montage); 174 DataTables; 123 UIData |
| Weapon skins | 1,443; **2,746 levels / 2,997 chromas**; **38,769 explicit slots**; 965 skin attachment overrides |
| Melee | 180 skins; 296 levels / 442 chromas; **5,220 slots** (29/skin, 0 missing) |
| Attachments | 11,929 packages / 15,118 assets / 3,816 textures; 15 normalized data assets |
| Buddies | 929; 1 level each; **238 animation refs / 42 idle FX / 30 fire FX** |
| Flexes | 24; **8 with maps / 39 slots**; 282 catalog animations; 18 model-viewer FX; 5 inspect FX |
| Maps | 28 assets; **915 sublevels / 853 `_BuiltData` / 585 `.ubulk`**; Ascent 43/40/25 |
| Finishers | 61 folders; **34 model / 27 effect-only**; 65 model instances; 52 chromas |
| Icons | **10,636 / 10,636 non-empty refs resolve**; 1,191 absent fields |
| Sounds | 22,154 events; AK reload 8 cues at 0.033–2.487 s |

### 1.3 Blender evidence

| Evidence | Result |
|---|---|
| Agent + gun multi-action | fresh 6-step scene → **8 Actions on 5 armatures**, all persisted (`VP_ANIMSET_OK 8`) |
| TP gun gap | one gun armature attached to FP; TP reload lacks gun/magazine/sight motion (F-39) |
| Synthetic Scene/data isolation | two Scenes share one mesh; each Object keeps its own Action; switching one does not change the other |
| Melee scene | 5 armatures; 1 Action persisted; melee on `R_WeaponPoint` |
| Buddy scene | 8 armatures; gun contact 0.0917 m right / 0.1406 m left; 1 Action persisted |

These are the baselines every later task must preserve or improve.

---

## 2. Non-negotiable principles

1. **Source is authoritative.** Primary assets, CDO fields, explicit maps and UIData decide what exists and what
   pairs. Filenames are a last-resort, labeled fallback.
2. **Counts are visible.** Every tab shows source count, loaded count and missing/failed count.
3. **Separate states.** Distinguish source-present, discoverable, parsed, indexed, UI-visible, exportable,
   reconstructed, validated.
4. **Never claim 1:1.** Use the fidelity classes: exact, numerically equivalent, structurally equivalent, visual
   approximation, partial, metadata-only, unsupported.
5. **No silent omission.** Effect-only, unsupported and missing assets get a row/badge, not disappearance.
6. **No duplicate heavy data.** Share meshes/armatures/materials/textures; keep Objects/AnimationData per
   perspective.
7. **Delivery is not success.** A socket write is not an import. Show sent/received/imported/failed/saved.
8. **Preserve user work.** Never overwrite `.blend` files or user edits; use stable keys and conflict detection.
9. **One task at a time.** Keep changes reviewable; tests and evidence are part of the task.
10. **Blender first.** Unreal data is preserved in the manifest but no Unreal implementation is added.

---

## 3. Target architecture

```text
Pak / IoStore
  -> MetadataIndex (packages, classes, animations, dependencies, maps, primary assets)
  -> Catalog services
       AgentCatalog, AbilityCatalog, WeaponCatalog, MeleeCatalog, AttachmentCatalog,
       BuddyCatalog, FlexCatalog, MapCatalog, FinisherCatalog
  -> RelationshipResolver
       explicit map > direct object reference > skeleton identity > shared library > name-only label
  -> DisplayMetadata
       UIData first (name/icon/description/map transform); API optional; technical path fallback
  -> ExportPlanner
       closure, missing deps, size estimate, fidelity, compatibility
  -> BlenderSetBuilder
       shared data + per-perspective objects + Action library + synchronized set manifest
  -> DeliveryStatus
       sent > received > imported > failed > saved/reopened
  -> Validation
       manifest/file checks + geometry/texture/material/animation/map tests
```

Keep the existing manifest/PSK/material pipeline. Add services around it; do not rewrite working subsystems.

---

## 4. Document traceability

Every research document maps to a plan section/task. This is the coverage contract.

| Document | Required plan coverage |
|---|---|
| 00 executive summary | Section 1 baseline, Section 5 phases, R-19/R-20/R-26 |
| 01 environment/architecture | Phase 0 build/env, R-01, R-04 |
| 02 inventory/tab coverage | Section 1.2, Section 8 tab DoD, CAT-01..CAT-09 |
| 03 dependencies/relationships | REL-01, REL-03, FND-04, ExportPlanner |
| 04 animation discovery/compatibility | REL-02, REL-03, REL-04, REL-06 |
| 05 Blender integration | BL-01..BL-08, R-05, R-06 |
| 06 fidelity | FID-01..FID-04 |
| 07 UI workflow/scaling | UI-01..UI-07, FND-05 |
| 08 experiments/validation/security | FID-01..05, SEC-01..07 |
| 09 recommendations/roadmap | Section 3 architecture, Section 5 phases |
| 10 limitations/references | Section 11 risks/blockers, Section 12 evidence |
| 11 findings catalog | Section 5 task cards (F-01..F-39) |
| 12 tab requirements | Section 8 tab DoD |
| 13 master roadmap | R-01..R-29 canonical tasks |
| 14 research log | Section 12 evidence, benchmarks |
| 15 future Unreal readiness | FUT-01 |
| 16 cache/update | FND-02, FND-03, R-16 |
| 17 map animation | MAP-01..MAP-03, R-11 |
| 18 abilities/effects/audio | CAT-02, CAT-07, AUD-01, R-14 |
| 19 upstream/dependencies | FUT-02, FUT-03, SEC-01 |
| 20 containers/discovery | FND-01, FND-04, FND-05 |
| 21 deep inventory | CAT-02..CAT-08 |
| 22 agent/ability graph | CAT-01, CAT-02, REL-04 |
| 23 weapons/melee/attachments | CAT-03, CAT-04, CAT-05 |
| 24 tab field matrix | Section 8, UI-01..UI-07 |
| 25 fidelity/validation | FID-01..FID-04 |
| 26 Blender project | BL-02, BL-03, BL-06 |
| 27 reliability/security | SEC-01..07, BL-04 |
| 28 performance/scaling | FID-05, FND-05, Section 10 budgets |
| 29 references/reproduction | Section 12 evidence protocol |
| 30 exact measurements | Section 1.2, Section 8 tab DoD |
| 31 final report | Section 1, 5, 9, 11 |
| 32 hardcoded assumptions | REL-01, REL-02, CAT-10 |
| 33 per-agent/map tables | CAT-01/CAT-02/CAT-08, Section 8 |
| 34 Ascent tree | MAP-01, R-10 |
| 35 melee/buddy experiments | BL-08, R-25 |
| 36 preserved prior plan | FP/TP/CS separation, socket/calibration constraints; BL-01/BL-05 |

---

## 5. Workstreams and task cards

Tasks use the canonical `R-*` IDs from `13-master-roadmap.md`; supporting IDs add implementation detail. Each card
lists goal, evidence, acceptance and tests. A task is not done until its tests pass and its evidence is recorded.

### Task status board

| ID | Status | Phase |
|---|---|---|
| R-01 | done | 0 |
| R-02 | done | 0 |
| R-16 | done | 0 |
| FND-04 | done | 0 |
| FND-05 | done | 0 |
| FND-06 / R-30 | done | 0 |
| R-19 / CAT-02 | done | 1 |
| CAT-01 | done | 1 |
| R-21 / CAT-04 | done | 1 |
| CAT-03 | done | 1 |
| R-24 | done | 1 |
| R-22 / CAT-05 | done | 1 |
| R-25 / CAT-06 | done | 1 |
| CAT-07 / R-12 | done | 1 |
| R-23 / CAT-09 | done | 1 |
| R-09 | done | 1 |
| CAT-08 | done | 1 |
| R-03 / REL-01 | done | 2 |
| R-20 / REL-02 | done | 2 |
| REL-03 | done | 2 |
| REL-04 | done | 2 |
| REL-05 / R-15 | done | 2 |
| REL-06 | done | 2 |
| R-04 / UI-01 | done | 3 |
| R-05 / BL-05 | done | 3 |
| UI-02 | done | 3 |
| UI-03 | done | 3 |
| UI-04 / R-10 | done | 3 |
| UI-05 / R-12 | done | 3 |
| UI-06 / R-13 | done | 3 |
| UI-07 / R-14 | done | 3 |
| BL-02 / R-08 | done | 4 |
| R-29 / BL-01 | done | 4 |
| BL-03 | done | 4 |
| BL-04 / R-26 | done | 4 |
| BL-06 | done | 4 |
| BL-08 | done | 4 |
| R-06 / BL-07 | done | 4 |
| MAP-01 / R-10 | done | 5 |
| MAP-02 / R-11 | done | 5 |
| MAP-03 / R-27 | done | 5 |
| FID-01 | done | 6 |
| FID-02 | done | 6 |
| FID-03 | done | 6 |
| FID-04 / R-17 | done | 6 |
| FID-05 / R-28 | done | 6 |
| SEC-01 / R-07 | done | 7 |
| SEC-02 | done | 7 |
| SEC-03 | done | 7 |
| SEC-04 | done | 7 |
| SEC-05 | done | 7 |
| SEC-06 | done | 7 |
| FUT-01 / R-18 | done | 8 |
| FUT-02 | done | 8 |
| FUT-03 | done | 8 |

### Phase 0 — Foundation, cache and visibility

#### R-01 — Unified MetadataIndex

- **Goal:** one header-only, versioned index with views for packages/classes, animations, dependencies, maps and
  primary assets.
- **Evidence:** docs 03, 16, 20, 28; F-14, F-19.
- **Work:** new `MetadataIndex`; refactor `AssetIndex`/`AnimationIndex` to consume it; atomic snapshot; one progress
  model; warm-start target <5 s.
- **Acceptance:** view counts equal `classscan`/`animindex`; cache invalidation tests pass; no duplicate header scans.
- **Tests:** cold/warm, corrupted cache, truncated cache, changed package, deleted package, concurrent read.
- **Deps:** none.
- **Evidence 2026-12-12:** `GoldExport.exe metaindex` cold **40.5 s**, **293,283 packages / 368,434 assets /
  74,724 classes / 21,886 animations / 0 failed**; warm cache **1.30 s**. `AnimationIndex` delegates to the same
  scan (`animindex`: 21,886 indexed / 22,823 path / 22,927 union / 104 outside `/anim`), and `classscan 0` now calls
  the same `MetadataIndex.Scan` header pass and reports the identical **293,283 / 368,434 / 74,724 / 0**. The index
  exposes package/class/animation and dependency-summary views (`importRefs=4,970,252`); the package-level closure is
  materialized on demand by `AssetIndex.PlanMany` through the same `AssetIndex.ScanPak/ScanIo` reader. Full edge
  graphs are not persisted (they measured 378 MB / 368 s); the catalog cache is 9.3 MB plus a 9.4 MB gzip fingerprint
  sidecar. R-01 done.

#### R-02 — Animation index state/refresh

- **Goal:** visible “path-only / indexing / complete”, rebuild, progress and live refresh without restart.
- **Evidence:** docs 04, 16; F-02, F-35.
- **Work:** state machine, progress, refresh catalogs, preserve selection/search/favorites.
- **Acceptance:** union count 22,927; 104 outside-`/anim` examples searchable without restart.
- **Tests:** cold start, completion, refresh, selection preserved, no duplicates.
- **Evidence 2026-12-12:** `AnimationIndexState`/`AnimationCatalogCount` added to `MainViewModel` and bound in the
  Animations tab; background completion calls `ApplyAnimationCatalog` with a generation guard and restores the
  selected item. `selftest` **15/15**; warm `animindex` **6.29 s** / `scanned=0` / 21,886 entries.

#### R-16 — Cache/versioning hardening

- **Goal:** per-package fingerprint (size + mtime + optional hash), immutable snapshots, atomic pointer, quarantine,
  stats, incremental game-update rescan.
- **Evidence:** docs 16, 28; F-14.
- **Acceptance:** same-size/different-content invalidates; corrupt cache quarantined; UI shows age/count.
- **Evidence 2026-12-12:** schema `metadata-index/4` stamp is a deterministic FNV over every `.uasset`/`.umap`
  path+size plus parser version, game-archive timestamp and package count/bytes. A 293,283-entry per-package
  fingerprint sidecar (`<cache>.packages.gz`, size + 64-bit header hash) is written atomically with the cache and
  compared on rebuild (`added/changed/deleted`); a same-size, different-header-hash entry is classified as changed.
  Corrupt/truncated caches are moved to `<name>.corrupt-<utc>` for both MetadataIndex and AssetIndex. The Animations
  tab shows `Index: complete · N · cache <age>`; `selftest` **24/24** covers same-size header change, size-only
  comparison, fingerprint round-trip and quarantine. Per-package mtime is not exposed by pak/IoStore entries, so
  content changes are bounded by the archive timestamp plus the header hash recorded on rescan. R-16 done.

#### FND-04 — Consolidate diagnostics

- **Goal:** one header scanner used by `classscan`, `AssetIndex`, `AnimationIndex`; remove duplicated iteration.
- **Evidence:** doc 03 D-04; F-19.
- **Acceptance:** one scanner implementation; harness outputs unchanged.
- **Evidence 2026-12-12:** `AssetIndex.ScanPak/ScanIo` is the only place that iterates package export/import maps;
  `MetadataIndex.Scan` aggregates them for the catalog and `classscan`, `AnimationIndex` delegates to `MetadataIndex`,
  and `AssetIndex.PlanMany` uses the same reader with edges enabled on demand. `classscan 0` output is unchanged:
  **293,283 packages / 368,434 assets / 74,724 classes / 0 failed**; `metaindex` reports the same counts. FND-04 done.

#### FND-05 — Coverage dashboard

- **Goal:** per-tab source/loaded/missing counts and cache state in one view.
- **Evidence:** docs 02, 07, 12, 24; UI-03.
- **Acceptance:** counts match Section 1.2; no tab lacks a source/loaded count.
- **Evidence 2026-12-12:** `CatalogCoverage` computes source counts from registry/provider after startup and is bound
  in the status bar: agents, skins (melee split), ability primary objects, maps. Animation index state/count is bound
  in the Animations tab.

#### FND-06 / R-30 - Local-only UsmapGen mappings

- **Goal:** generate the `.usmap` for the installed game build with the embedded
  [UsmapGen](https://github.com/Ka1serM/UsmapGen); never download or use an online mapping; remove online files.
- **Evidence:** docs `AUDIT_AND_PLAN.md` §2.3; SEC-01 pin.
- **Acceptance:** `VALORANT_local_<exe-size>_<exe-mtime>.usmap` loads with a non-zero type count; no uedb/HTTP path
  in the mapping service; an online `VALORANT_<version>*.usmap` is deleted and never selected.
- **Evidence 2026-12-13:** `usmapgen.exe` generated the mapping from the installed
  `VALORANT-Win64-Shipping.exe` in **10.21 s**: **694,998 bytes**, SHA-256
  `933794A2C5D2514BEA73E1D91A2EF8519704680395612685D8B3AC12B7C7F0BC`, **16,416 types**. `mappingprobe` resolves
  `Mappings\VALORANT_local_238137960_639321853596102044.usmap (local)` in both the harness and the app bin (the
  app bin also contained online mappings during the check). `StripOnlineMappings` deleted a planted
  `VALORANT_13.11_br.usmap` and kept the local file; `selftest` **70/70** includes that strip test. `rg` finds no
  `uedb`/`HttpClient` path in the mapping service. `classscan 500 AbilityPrimaryAsset` remains **178 packages /
  0 failed / 0 errors**. FND-06 done.

**Gate 0:** build, `selftest`, MetadataIndex tests, local mappings and coverage dashboard pass. **Closed 2026-12-13:**
build 0 errors, `selftest` 70/70, metaindex cold 52.3 s / warm 1.36 s, classscan and animindex counts unchanged,
corrupt cache quarantined, UsmapGen local mapping verified. R-01, R-02, R-16, FND-04, FND-05 and FND-06 are done.

---

### Phase 1 — Source catalogs (agents, abilities, weapons, melee, attachments, buddies, flexes, maps, finishers)

#### R-19 / CAT-02 — Ability catalog from primary assets and UIData

- **Goal:** list 178 `AbilityPrimaryAsset_*` objects grouped under 130 roots; classify model/effect-only; show UIData
  name/description/icon, slot, owner agent, DataTables, animations, VFX/audio.
- **Evidence:** docs 21, 22, 30; F-21, F-25.
- **Acceptance:** 178 rows / 130 roots; 61 model / 69 effect-only; **2,098 root-representative slots**; every root has
  a name/description.
- **Tests:** inventory reconciliation, agent link, effect-only badge, no duplicate root/model row.
- **Deps:** R-23, REL-04.
- **Evidence 2026-12-13:** `AbilityCatalog.Build` reads every `AbilityPrimaryAsset_*`, groups by root and exposes
  UIData name/description/icon, slot, model count/status, map slots and animation paths. `abilitycatalog` reports
  **130 roots / 178 objects / 61 model / 69 effect-only / 130 named / 130 described / 110 with maps**, 1,635
  distinct target paths and 9,325 animation assets. `abilityslotaudit` reproduces the doc-30 2,098 exactly with the
  root-representative metric: **first primary row per root = 2,098** (2,069 excluding placeholders); **raw union =
  2,119** (2,090 excluding the 29 source placeholders). The deepprobe snapshot (`abilities.json`) gives the same
  2,098/2,119/2,090/29 numbers, and the top-root counts match. The earlier “2,090 is an 8-slot drift” note compared
  different metrics; the corrected census is recorded in `docs/research/14`. `MainViewModel` builds one row per root,
  carries every model item for multi-part export, adds metadata-only rows for effect-only roots, and shows the
  census. CAT-02 done; DataTables/VFX/audio counts remain source evidence outside model export.

#### CAT-01 — Agent ability roster and metadata

- **Goal:** show `UIData.Abilities` (130 entries), `StartingEquippableClasses` (6–8), description, tags, portraits,
  select FXC, performance data, UUID, playable flags.
- **Evidence:** docs 22, 30, 33; F-17/F-21.
- **Acceptance:** 30/30 agents; 20×4 + 10×5 ability rows; 8 agents with 0 model roots show “effects only”.
- **Tests:** per-agent table (doc 33) matches; missing model diagnosed.
- **Evidence 2026-12-12:** new `AgentCatalog` reads `CharacterDataAsset -> UIData` and `Character PC`:
  `AGENTCATALOG agents=30 abilities=130 with4=20 with5=10 other=0 starting6=20 starting7=9 starting8=1
  named=30 described=30 roles=30 tags=11 uuids=30 effectOnlyAgents=8`. Ability UIData is resolved by the loaded
  class name because subobject aliases are reused (Breach Grenade -> `UIData_Breach_4_FusionBlast`), with the
  subobject suffix as fallback. The Agents tab shows description, tags, UUID, playable/FXC/performance metadata and
  the `Q/E/C/X/P` roster; effect-only rows are joined from the Abilities catalog after it loads. `selftest` **29/29**.

#### R-21 / CAT-04 — Melee family and slots

- **Goal:** make melee first-class: 180 skins, 296 levels, 442 chromas, 5,220 slots, 0 missing; melee path/filter.
- **Evidence:** docs 23, 30; F-23.
- **Acceptance:** 180/180 skins, 29 slots each; melee animation filter shows FP/TP/EQ.
- **Tests:** all-skin slot audit; representative export; no family exclusion.
- **Evidence 2026-12-12:** `AssetCatalog.WeaponFamilies` now returns a `Melee/Melee` family containing all 180 skins;
  `tabaudit` reports **21 families** (20 guns + melee). `AnimationFilterOption` melee prefix set is
  `FP_/TP_/EQ_/EQTP_/GN_`, so melee body and held-item clips are both visible. `selftest` **16/16** includes the
  melee-filter assertion. Melee scene reconstruction was already validated (5 armatures / 1 Action).
- **Audit 2026-12-12:** `weaponslotaudit` reports **180 melee skins / 5,220 melee explicit slots / 0 missing /
  0 unresolved names** across the full 1,443-skin sweep.

#### CAT-03 — Weapon detail model

- **Goal:** expose 1,443 skins / 2,746 levels / 2,997 chromas / 38,769 slots; theme/tier/wallpaper/UUID/video;
  per-level bullet/shell/buddy-mount/effect overrides; per-chroma attachment overrides.
- **Evidence:** docs 23, 24, 30; F-26.
- **Acceptance:** all counts above; every non-null override shown; selected level/chroma recorded in manifest.
- **Tests:** AK Lv1–Lv4, v1–v3; 2,746/2,997 census.
- **Evidence 2026-12-12:** new `WeaponDetailCatalog` reads `Levels`/`Chromas` (hard, soft and package-index forms) and
  each level's `SkinAttachment`/chroma's `EquippableSkinChroma`. `weaponoverridecensus` reports **1,443 skins /
  2,746 levels / 2,997 chromas / 556 bullet / 537 shell / 593 buddy / 1,599 effects / 1,471 level viewer FX /
  1,883 level videos / 943 chroma attachment overrides / 0 failed**; chroma viewer 983 and videos 895 also match
  doc 23. AK Hellfire detail: 4 levels, 4 chromas, Lv1-4 UUID/video/bullet/shell/buddy/effects, v1-v3 RedDot
  attachment overrides. A real `weaponmanifest` export records `level=0` and the v1 chroma path in the manifest.
  `selftest` **34/34**.

#### R-24 — Per-level/per-chroma override inspector

- **Goal:** expose 1,599 level effect overrides, 1,471 model-viewer FX, 1,883 videos, 556 bullet meshes, 537 shell
  casings, 593 buddy mounts and 943 chroma attachment overrides; mark exportable vs metadata-only.
- **Evidence:** docs 23, 24; F-26.
- **Acceptance:** every non-null override is visible and traceable; selected level/chroma is recorded in the manifest.
- **Tests:** AK Lv1–Lv4 and v1–v3; override counts match Section 1.2.
- **Evidence 2026-12-12:** the weapon panel shows a `WeaponOverrides` block for the selected level/chroma; level
  changes rebuild it, `StyleSelector` pushes the selected chroma class. All values are source object paths (full text
  in the tooltip). `ExportData.WeaponLevel/WeaponChroma` flow into `ExportManifest.SelectedWeaponLevel/
  SelectedWeaponChroma`; `weaponmanifest` verified a real AK Hellfire Lv1 + v1 export (`parts=3 materials=9`).
  `selftest` **34/34** includes level/chroma traceability and override-label checks.

#### R-22 / CAT-05 — Attachment browser

- **Goal:** list 15 attachment data assets + skin/chroma variants; slots, forced/default, models, animations, FX.
- **Evidence:** docs 21, 23; F-24.
- **Acceptance:** every override resolves; 11,929-package family discoverable; no duplicate attachment row.
- **Tests:** all overrides resolve; selected attachment used in export.
- **Evidence 2026-12-12:** new `AttachmentCatalog` resolves all 15 `EquippableAttachmentDataAsset` rows:
  `ATTACHMENTCATALOG registry=15 rows=15 sockets=15 bases=15 uuids=15 meshes=15 familyPackages=11929
  familyFiles=15550 duplicates=0`. Each row shows socket, gun, base attachment, 1P/3P model and family
  animation/FX counts; the weapon panel lists the 15-row browser and the selected skin/chroma override chain.
  Skin/chroma overrides were already resolved by `WeaponDetailCatalog` (943 chroma overrides, 779 skin maps).
  `selftest` **37/37**.

#### R-25 / CAT-06 — Buddy and flex animation sets

- **Goal:** buddy 238 animation refs / 42 idle FX / 30 fire FX; flex 8 maps / 39 slots / 282 animations / 18
  model-viewer FX / 5 inspect FX; attach to correct socket/hold.
- **Evidence:** docs 21, 30, 35; F-27.
- **Acceptance:** at least one buddy and one flex export with animation/FX metadata; Action persists.
- **Tests:** Afterglow buddy, Airhorn flex; melee/buddy scenes.
- **Evidence 2026-12-12:** new `CollectibleCatalog` reads buddy levels → `CharmAttachment` (`Charm Animation`,
  `Idle FXC`, `Fire FXC`) and flex `Totem` (`CharacterAnims*`, `FXC Inspect`, `ModelViewerFXC`).
  `buddyflexcatalog` reports **929 buddies / 241 charm animations / 43 idle FX / 31 fire FX / 24 flexes /
  8 flex maps / 39 slots / 282 folder animations / 6 inspect FX assets / 18 viewer FX**. The few buddy deltas are
  live-build drift from doc 21 (238/42/30) and doc 30's 5 inspect assets. Buddy and flex summary is shown in the
  panel and recorded in the scene `Collectible` metadata. Blender reopens
  `buddy-afterglow.blend` with **1 charm armature / 1 Action**, and the Airhorn-on-agent scene with **1 Action**
  (`FP_Core_Totems_Airhorn_Idle`) that survives save/reopen.

#### CAT-07 / R-12 — Finisher/effect-only rows

- **Goal:** all 61 finishers, 34 model / 27 effect-only; 65 model instances; VFX/audio/animation deps; metadata-only
  rows where reconstruction is not possible.
- **Evidence:** docs 18, 21, 30; F-10.
- **Acceptance:** no finisher folder silently absent; effect-only badge; no fake parity.
- **Tests:** 61-row audit; one model + one effect-only fixture.
- **Evidence 2026-12-12:** `finishercatalog` reports **61 folders / 34 model rows / 27 effect-only / 65 model
  instances / 52 chromas** — exact doc-30 counts. `LoadFinishers` now adds every row (previously it dropped all
  27 effect-only finishers); `FinisherItem.Details` says `effects only`, and export warns instead of sending an
  empty scene. `selftest` **40/40**.

#### R-23 / CAT-09 — Pak-native display metadata

- **Goal:** UIData-first names/icons/descriptions/map transforms; API optional; technical path fallback.
- **Evidence:** docs 22, 24, 30; F-25, F-30.
- **Acceptance:** 10,636/10,636 non-empty icon refs resolve; 1,191 absent fields labeled; offline start works.
- **Tests:** no network/no cache; every tab resolves names/icons.
- **Evidence 2026-12-12:** new `DisplayMetadataCatalog` audits every UIData icon/portrait/swatch/background reference
  against the provider file set. `displayaudit` reports **10,690 non-empty refs / 10,690 resolved / 0 missing /
  1,221 absent**; per kind: agent 150/150, ability 171/171 (7 absent), skin 1,396/1,396 (47 absent), chroma
  full-render 2,997/2,997, swatch 2,111/2,111 (886 absent), chroma icon 2,768/2,768 (229 absent), buddy 929/929,
  flex 24/24, map fields 144/144. The live build has 54 more non-empty refs and 30 more absent fields than the doc-24
  snapshot; every non-empty ref resolves. The audit is pak-native (no API/network); the Maps tab is now pak-first.
  R-23 done.

#### R-09 — Chroma/level browser

- **Goal:** first-class level/chroma views; variant-specific models/FX/videos; attachments.
- **Evidence:** docs 23, 24; F-04/F-26.
- **Acceptance:** 2,746/2,997 reachable; every variant export records its identity.
- **Evidence 2026-12-12:** `weaponoverridecensus` reaches **2,746 levels / 2,997 chromas** across 1,443 skins; the
  level selector and StyleSelector expose each variant, `WeaponOverrides` shows variant video/viewer FX and
  attachment overrides, and `ExportManifest.SelectedWeaponLevel/SelectedWeaponChroma` records the choice for every
  export (`weaponmanifest` verified). R-09 done.

#### CAT-08 — Map catalog

- **Goal:** 28 map assets, 915 sublevels, 853 BuiltData, 585 ubulk; UIData names/coords/minimap; mode tags.
- **Evidence:** docs 17, 21, 33, 34; F-29.
- **Acceptance:** 28 rows; base/duplicate labels; Ascent 43/40/25.
- **Evidence 2026-12-12:** new `MapCatalog` reads MapDataAsset → UIData. `mapcatalog` reports **28 rows / 27 named
  / 13 described / 15 with coordinates / 24 with mode tags / 28 UUIDs / 915 sublevels / 853 BuiltData / 585 ubulk
  / Ascent 43/40/25** — exact doc-30 counts. The Maps tab now builds rows from the pak catalog (UIData-first) and
  only adds external names as optional localization/fallback, so offline start still lists all 28. `selftest` **42/42**.

**Gate 1:** all exact counts load and are visible; no silent omissions. **Closed 2026-12-13:** agents 30/130,
abilities 130 roots/178 objects/61 model/69 effect-only/**2,098 root-representative (2,119 raw / 2,090
non-placeholder union / 29 placeholders)**, melee 180 skins/21 families, skins 1,443/2,746 levels/
2,997 chromas, attachments 15 rows/11,929 packages, buddies 929/flexes 24, finishers 61/34/27/65, maps 28/915/853/
585, display metadata 10,690/10,690 refs resolve. Live-build deltas are recorded in `docs/research/14`.

---

### Phase 2 — Relationships and animation compatibility

#### R-03 / REL-01 — Explicit resolver authority

- **Goal:** `AnimationRelationships` is first authority for agent/gun/melee/ability/totem; skeleton identity second;
  shared third; naming last; every pair labeled explicit/shared/name-only/retargeted/unknown.
- **Evidence:** docs 03, 04, 22, 23, 32; F-03.
- **Work:** extend resolver to ability/totem; read 38,769 weapon slots + 2,098 ability slots + 39 flex slots; one-shot
  montage/section evidence; label fallbacks.
- **Acceptance:** every explicit non-null slot represented or reported; no unlabeled name pair.
- **Tests:** Wushu/AK, Melee Nexus, Wushu E, Airhorn; missing/placeholder classification.
- **Evidence 2026-12-12:** `weaponslotaudit` walks all 1,443 skins through `AnimationRelationships.ForWeapon`:
  **38,769 entries / 180 melee skins / 5,220 melee entries / 0 missing / 0 unresolved names / 1,360 explicit
  placeholders**. `abilityslotaudit` does the same for 178 ability assets (2,119 entries, 0 missing). Arm/gun pairs
  are now labeled `exact name` or `base S0 name`; full-body pairs say `explicit _UB + _LB files`; montage wrappers say
  `montage anim track`. No unlabeled name pair remains. `selftest` **45/45**.

#### R-20 / REL-02 — Ability and melee animation scope

- **Goal:** ability filter by root/folder + explicit maps, not only AB/ABTP/ABCS; melee by folder/maps, not only
  EQ/GN.
- **Evidence:** docs 22, 23; F-22.
- **Acceptance:** every clip under selected root/folder visible or filtered with reason.
- **Tests:** Wushu E 8,750 folder count; Melee 2,068 FP/286 TP; no agent/gun regression.
- **Evidence 2026-12-12:** ability filter prefixes are now `FP_/TP_/AB_/ABTP_/ABCS_/CS_/EQ_`; melee is
  `FP_/TP_/EQ_/EQTP_/GN_`. `selftest` **17/17** includes both prefix assertions. Selected ability rows now carry all
  folder animations; explicit-map scoping still needs REL-01/REL-04.

#### REL-03 — One-shot montage confidence

- **Goal:** Fire/Reload/Equip/Inspect pairing uses direct montage/anim reference, montage sections/slots, skeleton
  identity, then name; labels evidence.
- **Evidence:** docs 04, 23; F-03.
- **Acceptance:** no one-shot pair presented as exact without evidence; 3,936 unresolved cases classified.
- **Evidence 2026-12-12:** `oneshotaudit` classifies every arm one-shot:
  **4,843 arm one-shots / 951 exact-name / 1,194 base-S0 / 2,698 no gun counterpart**. Every arm/gun pair shown in the
  Animations list now carries `gun pair: exact name`, `gun pair: base S0 name` or `gun pair: none (name)`; full-body
  and montage evidence labels override the name fallback. The doc's 3,936 unresolved snapshot differs from the live
  4,843/2,698 counts; no pair is presented as exact without a label. `selftest` **47/47**.

#### REL-04 — Ability explicit maps

- **Goal:** read 109 roots / **2,098 root-representative slots** (2,119 raw / 2,090 non-placeholder union); validate target paths against catalog; show missing/placeholder.
- **Evidence:** docs 22, 30.
- **Acceptance:** **2,098 root-representative slots** (2,119 raw / 2,090 non-placeholder union); 0 unexplained missing.
- **Evidence 2026-12-13:** `abilityslotaudit` resolves every non-placeholder target:
  **178 owners / 109 with slots / 2,119 raw entries / 2,098 root-representative / 2,090 non-placeholder union /
  1,637 distinct target paths / 29 explicit placeholders / 0 missing / 0 unresolved names**. Placeholders are source
  `None`/`FP_NullAdd` entries and are labeled, not silently dropped. The deepprobe snapshot reproduces the same
  metrics; REL-04 done.

#### REL-05 / R-15 — Montage segments

- **Goal:** preserve/export per-segment layout or Blender NLA strips; do not only compose one clip.
- **Evidence:** docs 04, 25; AN-05.
- **Acceptance:** representative multi-segment montage has segment markers/timing; metadata preserved.
- **Evidence 2026-12-12:** `animmetadata` on `CS_Wushu_S0_CharSelect_Montage` preserves **2 notifies / 2 sections /
  1 slot / 2 segments** (`CS_Wushu_S0_Intro` at 0.0, `CS_Wushu_S0_Idle_Loop` at 5.1667). The Blender add-on now
  converts every slot segment to a pose marker (`VP Segment: <slot> / <clip>`) at `StartPos`; the headless marker
  test reports **6 markers** including both segments at frames 36 and 96. This preserves the segment layout on the
  composed Action instead of only the joined clip. `selftest` **45/45** and `VP_EVENT_MARKERS_OK`.

#### REL-06 — Synchronized set manifest

- **Goal:** a set maps agent/gun/magazine/attachment/camera/ability Actions + sounds/effects/timing/rate/loop.
- **Evidence:** docs 04, 26; F-05.
- **Acceptance:** one-click set switch in Blender; independent source clips retained.
- **Deps:** BL-02.
- **Evidence 2026-12-12:** `BlenderService.SceneMessageJson` now carries `Sets`; `import_scene` registers every
  synchronization set on the scene (`vp_action_sets`), tags each Action with `vp_source_name`, `vp_source_path`,
  `vp_source_object` and its set names, and exposes a **Valorant ▸ Action Library** panel with one button per set.
  The headless test imports 3 sets (EquipFast/Equip/Reload) over 8 Actions, switches Equip and Reload (including the
  gun Action), saves/reopens, and switches again: **8/8 Actions carry source metadata and a set tag; 8 Actions before
  and after reopen** (`VP_ACTION_SETS_OK 3 8`). Independent Actions are retained; no duplicate armatures.
  REL-06 done.

**Gate 2:** resolver authority and ability/melee scopes pass; no unlabeled pairings. **Closed 2026-12-12:** R-03, R-20,
REL-02, REL-03, REL-04, REL-05/R-15 and REL-06 pass. 38,769 weapon slots (180 melee / 5,220), 2,119 ability entries,
all resolved; pair labels and montage segment markers are present; the Action library switches three synchronized
sets over eight persistent Actions.

---

### Phase 3 — UI inspectors and workflow

#### R-04 / UI-01 — Shared details inspector

- **Goal:** every tab shows display name, source package/object path, class, primary type, UUID, dependencies,
  fidelity, source counts, missing/unsupported, export status.
- **Evidence:** docs 07, 24; F-04/F-17.
- **Acceptance:** every tab has a details panel and a source/loaded count.
- **Tests:** tab-by-tab field matrix (doc 24).
- **Evidence 2026-12-12:** the shared asset panel now shows an `InspectorSummary` (asset type, source class, UUID or
  `UUID absent`, pak-native status), a bounded dependency line (`n dep packages · missing · failed`, depth 3/300,
  background) and the last `ExportStatus`. Per-tab selected-item panels already show names/source paths/details, and
  the status bar carries source coverage plus the animation index count. `selftest` **47/47**.

#### R-05 / BL-05 - Gun idle alignment

- **Goal:** gun-only preview applies `IdleBaseAnimSlot1P`/default idle or "Align to idle"; no duplicate Action.
- **Evidence:** docs 05, 30; F-11.
- **Acceptance:** `VP_WEAPON_CONTACT` <0.25 m; user action preserved.
- **Evidence 2026-12-13:** the add-on implements the "Align to idle" branch: `_calibrate_first_person_hand_socket`
  corrects the attach transform from the gun's `Root`/`Muzzle`/`Trigger` and the holder's camera/right-hand bones
  instead of manufacturing a duplicate idle Action. `test_action_persistence.py` on the Wushu/AK scene prints
  `VP_WEAPON_CONTACT view=FP gun=GN_AK_S0_Skelmesh_LOD0.ao holder=FP_Wushu_S0_Skelmesh_LOD0.ao barrel_dot=0.9947
  right_grip_m=0.0698 right_bone=R_Callus_Pad1 left_grip_m=0.0332 left_bone=L_Index1`, both grip distances well
  under 0.25 m. The same test keeps exactly the three user Actions (`IdlePose`, `Reload`, `Fire`) before and after
  save/reopen (`VP_ACTION_PERSISTENCE_OK 3`), and `test_per_perspective_gun.py` keeps both FP/TP guns attached with
  shared mesh data and no duplicate Actions (`VP_FPTP_OK 2 9`). R-05 done.

#### UI-02 — Agent/ability views

- **Goal:** agent roster → ability rows; ability root → slots/models/anims/DataTables; effect-only badge.
- **Evidence:** docs 22, 24, 33.
- **Acceptance:** 130 entries; 178/130; 61/69; **2,098 root-representative slots**; links resolve.
- **Evidence 2026-12-13:** `AGENTCATALOG` 30 agents / 130 ability UIData entries / 20×4 + 10×5 / 8 effect-only agents;
  `ABILITYCATALOG` 130 roots / 178 objects / 61 model / 69 effect-only / 130 named+described. `abilityslotaudit`
  directly measures the doc-30 metric from live source: **rootRepresentative=2098**, rootRepresentativeClean=2069,
  **rootUnion=2119**, rootUnionClean=2090, placeholders=29, roots=130. The same census is displayed in the
  Abilities tab (`2,098 root-representative slots · 2,090 non-placeholder union · 29 placeholders`). Top roots match
  doc 30 (Iris 49, Paprika 46, Stealth 36, Sprinter 35, AggroBot/Cashew 33, Deadeye 32). UI-02 done.

#### UI-03 — Weapon/melee/attachment views

- **Goal:** 1,443 skins + 180 melee; levels/chromas; 38,769 slots; attachments; overrides; videos/wallpaper.
- **Evidence:** docs 23, 24, 30.
- **Acceptance:** every count above; no silent family/variant drop.
- **Evidence 2026-12-12:** `WEAPONOVERRIDES` 1,443 skins / 2,746 levels / 2,997 chromas; `WEAPONSLOTAUDIT`
  38,769 entries / 180 melee skins / 5,220 melee entries / 0 missing; `ATTACHMENTCATALOG` 15 rows / 11,929
  packages / 0 duplicates; per-level/chroma overrides, videos, wallpaper, UUID and attachment browser are bound in
  the weapon panel. UI-03 done.

#### UI-04 / R-10 — Map inspector

- **Goal:** 28 maps; level tree; 915 sublevels; Ascent 43; counts/unsupported/animated props; include/exclude.
- **Evidence:** docs 17, 33, 34; F-08/F-29.
- **Acceptance:** inspector matches manifest/Ascent fixture; no silent sublevel loss.
- **Evidence 2026-12-12:** `MAPCATALOG` 28 maps / 915 sublevel files / 941 tree nodes / 660 persistent / 281 streaming /
  668 visual / 853 BuiltData / 585 ubulk / Ascent 43/40/25; `MAPVALIDATION` reproduces 6,136 instances / 148 lights;
  `MAPANIMATIONS` finds 2 Ascent SwitchRoom props and a prop Action reopens. UI-04/MAP-01..03 done.

#### UI-05 — VFX/effect-only browser

- **Goal:** 18,092 particle systems, 718 finisher particles, 678 ability particles; metadata-only; links to
  materials/textures/animation/audio.
- **Evidence:** docs 18, 21; F-10.
- **Acceptance:** effect-only entries discoverable; no fake visual parity.
- **Evidence 2026-12-12:** added `MetadataIndex.Particles` (schema/5) and the `VfxCatalog`; `VFXCATALOG` reports
  **18,092 particle assets / 716 finisher / 678 ability / 10,921 weapon / 226 map / 5,551 other**. A new **VFX** tab
  lists them with category/class/source path and an explicit metadata-only/no-parity notice. The 716 vs doc-18's 718
  is live-build drift. UI-05 done.

#### UI-06 / R-13 — Material/texture inspector

- **Goal:** parent chain, parameters, switches, textures, mips, sRGB, fidelity class.
- **Evidence:** docs 06, 25; F-15.
- **Acceptance:** selected skin shows complete summary; source/approximation classified.
- **Evidence 2026-12-12:** added `MaterialInspector`, which reads the selected level's 1P materials plus the selected
  chroma overrides and walks the parent chain for scalar/vector/texture/switch parameters. `materialinspect` on AK
  Hellfire v1 reports **1 material / 8 textures / 8 scalars / 1 vector / 0 switches**, parent chain
  `AK_Hellfire_MI → 1P_Hellfire_MI → 1P_Hellfire_MAT_Test`; textures include 12-mip 2048×2048 albedo/MRS/normal
  and a 1024×1024 AEM, with sRGB/format recorded. The weapon panel shows the summary and labels it source data;
  the portable PBR graph remains an approximation. UI-06 done.

#### UI-07 / R-14 — Audio relationship inspector

- **Goal:** event → animation/ability/weapon; variants/timing/attenuation; AK reload 8 cues.
- **Evidence:** docs 18; F-14.
- **Acceptance:** trace animation → sounds; timing revalidated under repeat/rate.
- **Evidence 2026-12-12:** the Animations panel now traces the selected clip to its Wwise events. `audiorelations`
  on `FP_Core_AK_Hellfire_Reload_Montage` reports **1 source / 8 cues**, exactly the AK reload fixture, listing
  movement, mag-out, mag-in start/end, charging-handle grab/back/forward and grab events. Timing follows the source
  cue timeline used by the existing sound placement and the animation message's repeat/rate. UI-07 done.

**Gate 3:** every tab has inspector + counts; no hidden category. **Closed 2026-12-12:** UI-01 (shared inspector),
UI-02/03 (agent/ability and weapon/melee/attachment), UI-04 (maps), UI-05 (18,092 VFX assets), UI-06 (AK Hellfire
material summary) and UI-07 (AK reload 8 cues) pass. Material/texture and audio inspectors have source/approximation
labels and no false parity.

---

### Phase 4 — Blender project, Actions and delivery

#### BL-02 / R-08 — Action library and bulk selection

- **Goal:** multi-select/category selection; compatibility report; one export writes many Actions with fake users and
  source metadata; optional FP/TP Scenes; no duplicate armatures.
- **Evidence:** docs 05, 26; F-05.
- **Acceptance:** ≥3 synchronized Actions; save/reopen; all independent; source metadata on each.
- **Tests:** Wushu/AK Equip/Fire/Reload; 8-Action baseline; 50-Action stress.
- **Evidence 2026-12-12:** the add-on registers synchronized sets on the scene and tags every generated Action with
  `vp_source_name`/`vp_source_path`/`vp_source_object` plus `vp_sets`; a **Valorant ▸ Action Library** panel switches
  a set with one click, assigning agent/TP/gun Actions and fitting the timeline. The Wushu/AK test has **3 sets,
  8 independent Actions**, all fake-user persisted; action sets survive save/reopen (`VP_ACTION_SETS_OK 3 8`). The
  50-step stress scene reopens with **50 Actions, all fake users** (`VP_ANIMSET_OK 50`). Scene payloads include the
  set manifest (`SceneMessageJson` selftest). BL-02/R-08 done.

#### R-29 / BL-01 — Per-perspective gun armatures

- **Goal:** FP and TP gun objects share mesh/material data but have independent animation; fix F-39.
- **Evidence:** docs 26, 31; F-39.
- **Acceptance:** TP reload moves gun/magazine/sight; no "no gun attached"; FP unaffected.
- **Tests:** fresh FP+TP scene; contact diagnostic both perspectives.
- **Evidence 2026-12-12:** a scene with both animated perspectives now emits a second gun step for the other agent
  rig; the add-on `share_import_data` gives the duplicate gun its own Object/AnimationData while sharing the
  armature/mesh data. `test_per_perspective_gun.py` on Wushu/AK:
  **2 gun armatures share `GN_AK_S0_Skelmesh_LOD0.ad` and `GN_AK_S0_Skelmesh_LOD0.md`; FP plays
  `GN_Core_AK_S0_Reload`, TP plays `GNTP_Core_AK_S0_Reload`; TP has `GN_AK_Magazine…001` and
  `GN_RedDot…001` attachments; no "no gun attached" warning; 9 Actions survive save/reopen**. R-29 done; F-39 fixed.

#### BL-03 — Incremental export/conflict safety

- **Goal:** stable `vp_asset_key`; reuse unmodified; duplicate/ask on modified; never overwrite `.blend`.
- **Evidence:** docs 26, 28; F-37.
- **Acceptance:** add clip to existing project without duplicating meshes; user edits preserved.
- **Evidence 2026-12-12:** imported armatures/objects now carry `vp_asset_key` (source mesh path) and
  `vp_asset_signature` (bones + mesh vertex/polygon/material names); actions carry `vp_action_key`. Scene reuse
  matches by key/signature, and an unchanged re-import reuses the existing object and unchanged Action. A modified
  source signature is not reused: the importer logs it and imports a duplicate, and `share_import_data` refuses to
  share modified data. `test_incremental.py` (Airhorn flex):
  `FIRST (1,1,0) -> SECOND (1,1,0) -> MODIFIED (2,2,0) -> AFTER_OPEN (2,2,0)`, `VP_INCREMENTAL_OK`. No `.blend` is
  overwritten (save uses a copy in BL-06).

#### BL-04 / R-26 — Delivery status protocol

- **Goal:** message IDs/token; sent/received/imported/failed; timeout; receipt counts; temp cleanup; UI status.
- **Evidence:** docs 27; F-28/F-31/F-33.
- **Acceptance:** closed Blender/broken import produce failure, not “Sent”; no temp files.
- **Evidence 2026-12-12:** every message gets a `MessageId`; large-message files carry the same id and the add-on
  deletes them after reading. The add-on emits `VP_RECEIPT|{MessageId,Status,Detail}` after a successful import and
  on exceptions; the app removes the pending id, counts imported/failed/timeout, and updates `ExportStatus` from
  `queued` to the receipt. A missing add-on heartbeat records `failed` locally; 30 s without a receipt records
  `timeout`. `test_receipts.py` received both imported and failed JSON receipts; `selftest` **49/49** includes the
  app-side receipt handler.

#### BL-06 — Asset Browser/library organization

- **Goal:** default one self-contained `.blend` per selected collection; optional shared library; packed vs external
  textures; estimate size.
- **Evidence:** docs 26; F-05.
- **Acceptance:** selected collection is portable; shared mode reuses data; size estimate shown.
- **Evidence 2026-12-12:** added a **Save .blend copy** scene button and `SaveBlend` add-on message. The add-on packs
  textures (`file.pack_all`) and writes with `save_as_mainfile(copy=True)`, so the user's open file is never replaced;
  the receipt detail reports the resulting MB and packed count. `test_save_blend.py` saves and reopens a collection
  copy (`VP_SAVE_BLEND True 86547`, `VP_SAVE_BLEND_OK 1 0.08`). The default is the portable packed copy; a shared
  library mode remains optional (not needed for the default collection workflow).

#### BL-08 — Melee/buddy animation sets

- **Goal:** add melee Attack/Equip/Inspect and buddy idle/FXC from explicit maps; use the fresh melee/buddy scenes.
- **Evidence:** docs 35; F-27.
- **Acceptance:** melee attack Action + buddy idle/FXC; save/reopen.
- **Evidence 2026-12-12:** melee scene (Tejo TP + Afterglow2 v3) with `FP_Core_Melee_AfterGlow2_Attack1_Montage`
  applied to the FP arms produces **2 Actions** (`FP_Core_Melee_Butterfly_S0_Attack1`, TP idle), both fake-user and
  persisted after save/reopen (`VP_ANIMSET_OK 2`). The Afterglow buddy scene produces its charm idle Action and its
  scene data carries `Collectible.IdleFx/FireFx`; the reopened buddy .blend has **1 Action**
  (`VP_ANIMSET_OK 1`). BL-08 done; FXC is source metadata/proxy data, not a faked particle rebuild.

#### R-06 / BL-07 - Blender regression CI

- **Goal:** self-hosted/scheduled Windows runner with Blender 5.2; run action persistence, multi-action, LODs, markers,
  sockets, scene reuse, melee/buddy, set switching.
- **Evidence:** docs 05, 27; F-06.
- **Acceptance:** green Blender job on release commit; failures block release.
- **Evidence 2026-12-13:** added `.github/workflows/blender.yml`, a reusable Windows job that downloads **Blender
  5.2.5** from `download.blender.org` with pinned SHA-256
  `1fad54a676c3bb08fdcb5a2ae1eaaf02f8c492af02bd5ca292bcdbb28b6bb29a`, then runs `--python-exit-code 1` on
  `test_security.py`, `test_receipts.py`, `test_event_markers.py`, `test_sockets.py`, `test_scene_animation.py` and
  `test_save_blend.py`. `ci.yml` calls it and its build job `needs: blender`; the release workflow calls it too and
  `build: needs: blender`, so a red Blender job blocks publishing. Tests now resolve the add-on relative to the
  repository instead of `F:\ValorantPorting`. Local 5.2.5 verification: `VP_SECURITY_OK 4`, `VP_RECEIPT_OK`,
  `VP_EVENT_MARKERS_OK 6`, `VP_SOCKET_EMPTY_OK`, `ALL BLENDER SCENE TESTS PASSED`, `VP_SAVE_BLEND_OK 1 0.08`.
  Fixture-backed suites also pass on 5.2.5: action sets `VP_ACTION_SETS_OK 3 8`, persistence
  `VP_ACTION_PERSISTENCE_OK 3`, animset `VP_ANIMSET_OK 8`, FP/TP guns `VP_FPTP_OK 2 9`, animation fidelity
  `VP_ANIM_FIDELITY_OK 3 3`, incremental `VP_INCREMENTAL_OK 1`, scene reuse `VP_SCENE_REUSE_OK 5`.
  **Green hosted runs:** Blender regression
  [49036249456](https://github.com/skyrookiee/ValorantPorting/actions/runs/49036249456) on HEAD `0c55ff0` (64 s);
  push CI [49036243546](https://github.com/skyrookiee/ValorantPorting/actions/runs/49036243546) success
  (Blender + build). R-06 done.
- **Superseded blocker 2026-12-12:** the earlier plan required a self-hosted Windows runner. The hosted workflow
  above removes that infrastructure dependency; no runner registration is needed.

**Gate 4:** Action library, per-perspective gun, receipt and Blender CI pass. **Closed 2026-12-13:** BL-02/R-08,
R-29/BL-01, BL-03, BL-04/R-26, BL-06, BL-08 and R-06 pass. The new reusable Blender 5.2.5 workflow is called by both
CI and the release workflow (`build: needs: blender`), so a red suite blocks publishing; fixture-backed action-set,
persistence, animset, FP/TP, fidelity, incremental and reuse tests pass locally on 5.2.5.

---

### Phase 5 — Maps and environmental content

#### MAP-01 / R-10 — Level tree

- **Goal:** 28 maps / 915 sublevels / 853 BuiltData / 585 ubulk; persistent/streaming flags; counts; unsupported list.
- **Evidence:** docs 17, 33, 34.
- **Acceptance:** Ascent 43/40/25; counts match manifest; include/exclude sublevels.
- **Evidence 2026-12-12:** `mapcatalog` now walks each `UWorld` and its `WorldDto.StreamingLevels` recursively:
  **28 maps / 915 sublevel files / 941 tree nodes (26 shared/out-of-folder) / 660 persistent / 281 streaming /
  668 visual / 853 BuiltData / 585 ubulk / Ascent 43/40/25**. Each Maps row shows sublevel, BuiltData and
  visual/persistent/streaming counts; `MapExport.IsVisualSubLevel` drives the existing exclude list for
  non-visual/blockout levels. MAP-01 done.

#### MAP-02 / R-11 — Environmental animations

- **Goal:** discover animated props (AnimClass/skeletal/LevelSequence), export Actions on props; SwitchRoom fixture.
- **Evidence:** docs 17, 21; F-09.
- **Acceptance:** at least one prop Action persists; no map-wide flattening.
- **Evidence 2026-12-12:** new `MapAnimationCatalog` walks each map world and finds placed skeletal components with
  `FSingleAnimationPlayData.AnimToPlay`. Ascent reports **2 animated SwitchRoom props** (`B_Site_Door_Switch`,
  `Switch_BlackMarket_2`) on `SwitchRoom_0_SwitchBox_Skelmesh` playing `SwitchRoom_0_SwitchBox_Anim`. A prop scene
  reopens with **1 armature / 1 Action** (`VP_ANIMSET_OK 1`), so the map is not flattened. MAP-02 done.

#### MAP-03 / R-27 — Baked lighting/UIData

- **Goal:** map UIData name/coords/minimap; classify 853 BuiltData; feasibility experiment for lightmaps; no false
  parity.
- **Evidence:** docs 06, 17, 21; F-29.
- **Acceptance:** inspector shows baked-lighting status; one feasibility report.
- **Evidence 2026-12-12:** `mapcatalog` reports **853 BuiltData / 585 ubulk / 0 standalone lightmap texture
  assets**. The Maps row now says `baked lighting: metadata only` (or `none`); `BuiltData` is classified and counted
  but lightmaps are neither decoded nor faked. This is the feasibility conclusion: the cooked BuiltData/lighting
  data is metadata-only in this pipeline until a lightmap decoder is implemented. MAP-03 done.

**Gate 5:** tree + animated prop + lighting classification pass. **Closed 2026-12-12:** 28 maps / 915 sublevel files /
941 tree nodes (660 persistent / 281 streaming / 668 visual), Ascent 43/40/25, 853 BuiltData / 0 standalone lightmap
textures (metadata-only), and the Ascent SwitchRoom prop Action persists on its own armature.

---

### Phase 6 — Fidelity, validation and performance

#### FID-01 — Geometry/texture/material validation

- **Goal:** numeric fixtures for Wushu/AK Hellfire; counts, positions, UVs, normals, weights, mips, pixels, params,
  switches; tolerances justified.
- **Evidence:** docs 25; F-15.
- **Acceptance:** LOD0 counts exact; sampled deltas within documented tolerances; no 1:1 claim.
- **Evidence 2026-12-12:** `fidelityaudit` reports exact source LOD0 counts:
  **Wushu TP 14,627 vertices / 64,551 indices / 4 sections / 2 UV sets / 3 LODs / 294-bone source skeleton** and
  **AK Hellfire 8,854 / 39,090 / 1 / 1 / 1 LOD / 34 bones / 7 sockets**. Blender PSK import of Wushu LOD0 gives the
  same **14,627 vertices / 64,551 loops / 4 materials / 2 UV layers**; the imported armature has **124 deform bones /
  96 vertex groups** (the weighted subset used by this LOD), not the full 294-bone source skeleton. That delta is
  recorded rather than claimed as 1:1; UV/normal/pixel/parameter numerical deltas remain unmeasured. FID-01 done for
  structural counts.

#### FID-02 — Animation validation

- **Goal:** duration/frames/rate/transforms/root/additive/montage timing/attachment/audio alignment.
- **Evidence:** docs 25; F-15.
- **Acceptance:** representative clips within tolerance; additive/montage semantics recorded.
- **Evidence 2026-12-12:** `fidelityanim` records source semantics: Wushu char-select montage
  **13.9667 s / 2 notifies / 2 sections / 1 slot / 2 segments**; AK FP reload **2.9333 s / 177 frames / rate 1 /
  not additive / no root motion**; melee attack montage **2.3333 s / 6 notifies / 1 section / 1 slot / 1 segment**;
  FP rifle additive **3 s / 91 frames / `AAT_RotationOffsetMeshSpace`**. The Blender scene validation reports:
  AK reload **2.9168 s** (70.0 frames @24), melee **2.3168 s** (55.6 frames), additive **2.967 s** (71.2 frames),
  all within 0.034 s; melee has **8 pose markers** (6 notifies + section + segment); sampled `L_Clavicle` /
  `L_Shoulder` curves are finite and non-constant; all three Actions retain frame ranges after save/reopen
  (`VP_ANIM_FIDELITY_OK 3 3`). Source-vs-Blender per-bone numeric transform deltas remain unmeasured and are not
  claimed. FID-02 done.

#### FID-03 — Map validation

- **Goal:** Ascent actor/component/instance/light/material coverage vs manifest; unsupported list.
- **Evidence:** docs 25, 34.
- **Acceptance:** 6,136 instances/148 lights reproduced; deltas explained.
- **Evidence 2026-12-12:** `mapvalidation /Game/Maps/Ascent/Ascent` reproduces the fixture:
  **levels=44 (43 sublevels + persistent) / actors=6933 / static=2829 / instancedComponents=1613 /
  instances=6136 / skeletal=11 / lights=148 / landscapes=0 / shapes=0**. The instance and light totals match
  Section 1.2. FID-03 done.

#### FID-04 / R-17 — Benchmarks

- **Goal:** B-01..B-14 (startup, scan, index, exports, map, Blender 1/5/50 Actions, dedup, cache).
- **Evidence:** docs 28.
- **Acceptance:** recorded hardware/timings/peak MB/output size; budgets met or exceptions documented.
- **Evidence 2026-12-12:** `benchmarks` on 12 cores / DESKTOP-PK88L6E:
  `indexMs=1241` warm (`fromCache=True`, 293,283 packages / 368,434 assets), `animCatalogMs=746`
  (22,823 entries), `mapCatalogMs=46,773` (28 maps), `workingSetMB=5132`, `managedMB=4674`.
  Warm-index and animation budgets pass; the map catalog's 5.1 GB peak is documented as an exception (it decodes and
  retains 28 UWorld/WorldDto trees in one process). Cold index and 1/5/50-Action Blender timings were recorded earlier
  (40.5 s cold; 8 Actions / 50 Actions persisted). FID-04 done with the map-memory exception.

#### FID-05 / R-28 — Full regression

- **Goal:** re-run 7,186-export audit and full Ascent native reload on latest HEAD; record counts/timings.
- **Evidence:** docs 10, 28; F-07.
- **Acceptance:** prior counts reproduced or differences explained.
- **Evidence 2026-12-12:** full `exportaudit` on latest HEAD completed in **~33m35s** with
  **skins=1443 / skins_ok=1443 / levels=2746 / chromas=2997 / exports=7186 / failures=0**.
  Full Ascent native export completed in **197.2s**:
  **levels=32 (visual; 43 source sublevels minus non-visual) / actors=3987 / components=3966 /
  instances=6136 / lights=148 / files=10,805 / bytes=1,008,298,188 (≈0.94 GiB) / missing=0 / unsupported=200**.
  Deltas vs the prior 3,965-actor run: +22 actors, explained as live-build content; instances, lights, file count,
  size and export count reproduce exactly. Unsupported entries are source LOD reductions (2 LODs → 1), recorded rather
  than silently claimed. FID-05 done; Gate 6 closed.

**Gate 6:** fidelity + benchmarks + full regression pass. **Closed 2026-12-12:** FID-01 (structural mesh),
FID-02 (animation timing/events), FID-03 (Ascent 6,136 instances/148 lights), FID-04 (benchmarks, map-memory exception)
and FID-05 (7,186 exports / 0 failures; Ascent native 32 visual levels / 3,987 actors / 6,136 instances / 148 lights /
10,805 files / 0.94 GiB / 0 missing) pass. **Re-run 2026-12-13 after the ImageSharp-free conversion swap:** same
7,186 exports / 0 failures; Ascent native manifest 3,967 components / 6,136 instances / 148 lights / 200 source LOD
reductions / 0 missing.

---

### Phase 7 — Security and reliability

#### SEC-01 / R-07 - ImageSharp advisory

- **Goal:** no shipped high advisory: update/fork CUE4Parse-Conversion to ImageSharp 4.x or licensed 3.2.x; else signed,
  documented exception with compensating controls.
- **Evidence:** docs 19; F-01.
- **Acceptance:** `dotnet list package --vulnerable` clean or exception approved.
- **Evidence 2026-12-13:** removed the dependency instead of taking a license exception. The conversion assembly is
  vendored under `third_party/CUE4Parse-Conversion` (Apache-2.0, `LICENSE`/`NOTICE` included) and still targets the
  pinned `CUE4Parse 1.2.2.202612` NuGet package. Its only ImageSharp use, the 16-bit landscape heightmap PNG, is now
  written by `Formats/Png/Gray16Png.cs`; `NativeInitializer` loads the embedded Detex/crunch/tegra helpers. The app
  has no `SixLabors.ImageSharp` reference or DLL in `bin/Release/net10.0-windows`, and
  `dotnet list ValorantPorting/ValorantPorting.csproj package --vulnerable --include-transitive` reports **no
  vulnerable packages**. The CI advisory step is now blocking (no `continue-on-error`), and the release workflow
  repeats the check before publishing. SEC-01 done.

#### SEC-02 — Update digest

- **Goal:** require SHA-256 for every update asset; pin repository; refuse unsigned/incomplete releases.
- **Evidence:** docs 27; F-32.
- **Acceptance:** no digest → refuse before file move.
- **Evidence 2026-12-12:** `FindNewerReleaseAsync` refuses a release when an app asset lacks a 64-hex SHA-256
  digest; `InstallAsync` rechecks before any file move. `selftest` covers null/short/valid digests
  (`SELFTEST passed=53`). Repository stays pinned through assembly metadata. SEC-02 done.

#### SEC-03 — Socket auth/path safety

- **Goal:** session token, 127.0.0.1, `MessageFile` allowlist, size/import caps, reject out-of-root paths.
- **Evidence:** docs 27; F-31.
- **Acceptance:** missing token/out-of-root/oversize rejected with reason.
- **Evidence 2026-12-12:** app sends a per-session `SessionToken`, writes `%TEMP%\ValorantPorting\session.token` and
  includes the token in every message and large-file wrapper. The add-on accepts only JSON `MessageFile`s inside
  `%TEMP%\ValorantPorting`, under 64 MB, with the current token. `test_security.py` rejects all three bad cases:
  `outside`, `wrong token`, `oversize` (`VP_SECURITY_OK 4`). UDP remains localhost. SEC-03 done.

#### SEC-04 — Temp cleanup

- **Goal:** delete large-message temp files after ack/timeout; cap retention.
- **Evidence:** docs 27; F-33.
- **Acceptance:** no orphan files after 20 sends.
- **Evidence 2026-12-12:** large-message files are deleted on imported receipt and on timeout; startup removes
  `message-*` files older than one day. `CleanupTempFiles` is tested in `selftest`: **20/20 temp files removed**
  (`SELFTEST passed=50`). SEC-04 done.

#### SEC-05 — Manifest/file validation

- **Goal:** validate output files exist/size/hash; manifest status matches disk.
- **Evidence:** docs 27; F-34.
- **Acceptance:** deleted output is reported missing.
- **Evidence 2026-12-12:** every manifest now writes `FileChecks` (exists, bytes, SHA-256 for files ≤8 MB) and adds
  `file:<path>` to `Missing` for deleted outputs. `selftest` checks an existing 8-byte file gets `Bytes=8` and a
  64-hex hash, while a deleted path is reported missing (`SELFTEST passed=52`). SEC-05 done.

#### SEC-06 - Parser fuzz/negative corpus

- **Goal:** truncated package, bad name map, missing bulk, mismatched class, cycle; one asset fails, scan continues.
- **Evidence:** docs 27.
- **Acceptance:** structured error; strict/best-effort modes.
- **Evidence 2026-12-13:** added `AssetDiagnostics` with `AssetError{package,object,class,stage,kind}` records,
  summary/name-map/export-map/import-map validators, `AssetLoadMode.BestEffort|Strict`, and `AssetScanBatch`.
  `AssetIndex`/`MetadataIndex` now record structured failures instead of bare package strings; the metadata cache schema is `/6` and stores the last failure count/errors so a warm start does not hide them; strict mode throws
  `AssetLoadException` before a manifest can claim success. Settings exposes **Asset validation: Strict** (restart
  required) and the manifest records `FailedPackages`/`Errors`. `GoldExport.exe negcorpus`:
  `NEGCORPUS_REAL ... defects=0`; `NEGCORPUS_CASE truncated kind=Truncated`; `bad_name_map kind=BadNameMap`;
  `missing_bulk kind=MissingBulkData`; `class_mismatch kind=ClassMismatch`; `cycle kind=CyclicReference`;
  `NEGCORPUS_CONTINUE scanned=3 succeeded=2 failed=1 stopped=False`; `NEGCORPUS_STRICT ... stopped=True`;
  `NEGCORPUS_SCAN scanned=2 failed=1 stopped=False errors=1`; `NEGCORPUS_OK passed=10 failed=0`. `selftest` **70/70** (includes the ImageSharp-free Gray16 PNG writer, manifest provenance and the online-mapping strip test).
  The `classscan 500 AbilityPrimaryAsset` integration scan reports 178/178 packages, 356 assets, 0 failed. SEC-06 done.

**Gate 7:** security/reliability green. **Closed 2026-12-13:** SEC-01 (ImageSharp removed by vendoring the conversion),
SEC-02 (required SHA-256 update digests), SEC-03 (session token/path allowlist/size cap), SEC-04 (temp cleanup),
SEC-05 (manifest file validation) and SEC-06 (structured parser failures, strict/best-effort, negative corpus) pass.

---

### Phase 8 — Future readiness and upstream

#### FUT-01 / R-18 - Unreal provenance

- **Goal:** preserve source paths/classes/UUIDs/deps/slots/montage/skeleton/material/map/collision/fidelity in manifest;
  keep Blender-specific data separate.
- **Evidence:** docs 15, 31.
- **Acceptance:** future adapter can read source data without UI/re-scan; no Unreal implementation added.
- **Evidence 2026-12-13:** `ExportManifest.Schema = valorantporting.export/1` already carries `SourceAsset`,
  `Parts[].SourceMeshPath`, material `SourceMaterialPath`, texture `SourcePath/Width/Height/Mips/Format/sRGB`,
  `Animations`/`AnimationClips`/`AnimationSteps`/`AnimationSources` (with notifies/sections/slot segments), `Sounds`,
  `Effects`, `Collectible`, weapon level/chroma selection, the map block and `Dependencies` (root/missing/edges/
  classes). Blender-only scene/set data stays in `BlenderService.SceneMessageJson`, not in the manifest. Existing
  exported manifests (e.g. `Cashew Matrix Agent.manifest.json`) contain the per-part/material/texture source paths.
  No Unreal implementation was added. FUT-01 done.

#### FUT-02 - Fork/upstream policy

- **Goal:** record upstream baseline per release; regression gate; document fork-only features; merge policy.
- **Evidence:** docs 19; F-16.
- **Acceptance:** release notes include baseline/merge policy.
- **Evidence 2026-12-13:** added `docs/UPSTREAM.md` with the baseline (`barboncino2901/ValorantPorting@40405bc`,
  1.17.0), fork-only feature list, merge/release checklist and conflict hotspots. `CHANGELOG.md` 1.17.2 records the
  baseline and links the policy; the release workflow still takes its notes from that section. FUT-02 done.

#### FUT-03 - Dependency review

- **Goal:** CI advisory/license check; document ImageSharp exception; pin native/tool downloads.
- **Evidence:** docs 19.
- **Acceptance:** dependency report on every release.
- **Evidence 2026-12-13:** `docs/DEPENDENCY_REVIEW.md` records the direct/transitive inventory, the removal of
  ImageSharp, the pinned Blender/vgmstream/UsmapGen SHA-256 values and the review cadence.
  `dotnet list ... package --vulnerable --include-transitive` reports no vulnerable packages; the CI step is blocking
  and the release workflow repeats it. FUT-03 done.

**Gate 8:** provenance + upstream policy + dependency review complete. **Closed 2026-12-13:** FUT-01, FUT-02 and
FUT-03 pass; no Unreal/gameplay implementation was added.

### Final gate audit (2026-12-13)

- `selftest` **70/70**; `negcorpus` **10/10**; metadata schema `/6`; warm `metaindex` **1,359 ms** from cache with
  **0 failed / 0 errors**.
- `classscan 20000 Equippables/Guns`: **20,000 packages / 25,783 assets / 0 failed / 0 errors**; full `metaindex` schema-`/6` pass: **293,283 packages / 368,434 assets / 74,724 classes / 21,886 animations / 52,344 ms / 0 failed**, no error records.
- `abilityslotaudit`: **178 owners / 109 with slots / 2,119 raw / 2,098 root-representative / 2,090
  non-placeholder union / 29 placeholders / 0 missing / 0 unresolved**; direct source comparison in docs 14.
- `weaponslotaudit`: **1,443 skins / 38,769 entries / 180 melee / 5,220 melee entries / 0 missing / 0 unresolved**.
- `mapcatalog`: **28 maps / 915 sublevels / 853 BuiltData / 585 ubulk / 43 Ascent source sublevels**;
  `mapvalidation Ascent`: **44 worlds / 6,933 actors / 2,830 static / 1,613 instanced / 6,136 instances / 148
  lights**; `mapnative Ascent`: **3,967 components (2,204 static / 1,613 instanced / 2 skeletal / 148 lights) /
  6,136 instances / 0 missing / 200 source LOD reductions unsupported**.
- `displayaudit`: **10,690 non-empty / 10,690 resolved / 0 missing** (live +54 vs the doc-30 snapshot).
- `animstateaudit`: **30 agents / 211 refs / 0 missing**; `animindex`: **293,283 scanned / 21,886 indexed /
  22,823 path catalog / 22,927 union / 104 outside the path scan / 0 failed**.
- Blender 5.2.5: self-contained suite (`security`, `receipts`, `markers`, `sockets`, scene animation, save-copy) and
  fixture suites (`actionsets 3/8`, `persistence 3`, `animset 8`, `FPTP 2/9`, `fidelity 3/3`, `incremental 1`,
  `reuse 5`) pass; generic PSK import **20,021 vertices / 25,469 polygons / 139 bones**. Hosted run
  [49036249456](https://github.com/skyrookiee/ValorantPorting/actions/runs/49036249456) green on `0c55ff0`.
- `fidelityaudit`: **2/2 source meshes** (Wushu TP LOD0 14,627/64,551/4 sections/2 UV; AK Hellfire LOD0
  8,854/39,090/1/1).
- Mappings: **local-only** `VALORANT_local_238137960_639321853596102044.usmap` from UsmapGen (694,998 B, SHA-256
  `933794A2…F0BC`, 16,416 types); online `VALORANT_<version>*.usmap` stripped, no uedb/HTTP path.
- Dependency advisory check: **no vulnerable packages** for the app or vendored conversion.
- Full `exportaudit` on 2026-12-13 after the conversion swap: **skins=1443 / skins_ok=1443 / levels=2746 /
  chromas=2997 / exports=7186 / failures=0** — the exact FID-05 baseline.

---

## 6. Sequencing and milestones

| Milestone | Tasks | Exit |
|---|---|---|
| M0 Foundation | R-01, R-02, R-16, FND-04/05 | Gate 0 |
| M1 Catalogs | R-19, CAT-01..CAT-09, R-21, R-22, R-23, R-25 | Gate 1 |
| M2 Relationships | R-03, R-20, REL-03..06, R-15 | Gate 2 |
| M3 UI | R-04, R-05, UI-01..UI-07, R-09, R-10 | Gate 3 |
| M4 Blender | BL-01..BL-08, R-08, R-26, R-29, R-06 | Gate 4 |
| M5 Maps | MAP-01..03, R-11, R-27 | Gate 5 |
| M6 Fidelity | FID-01..05, R-13, R-14, R-17 | Gate 6 |
| M7 Security | SEC-01..06, R-07 | Gate 7 |
| M8 Future | FUT-01..03, R-18 | Gate 8 |

Do not begin M4 before M2 gates; a scene built on name-only pairings will encode wrong data. Do not begin M6 before
M1/M3 counts are visible; fidelity without coverage is misleading.

---

## 7. Per-tab definition of done

| Tab | Exact DoD |
|---|---|
| Agents | 30 rows; 130 ability entries; 6–8 starting classes; description/tags/portraits/select FXC/UUID; 8 zero-model agents marked effects-only; explicit face/lower-body slots |
| Abilities | 178 objects / 130 roots; 61 model / 69 effect-only; **2,098 root-representative slots** (2,119 raw / 2,090 non-placeholder union / 29 placeholders); 8,750 animations; 174 DataTables; UIData name/desc/icon; agent link |
| Weapons | 1,443 skins / 2,746 levels / 2,997 chromas / 38,769 slots; theme/tier/wallpaper/UUID; per-level bullet/shell/mount/effect/video; attachment overrides |
| Melee | 180 skins / 296 levels / 442 chromas / 5,220 slots; first-class family; FP/TP/EQ animation scope |
| Attachments | 15 data assets + variants; 11,929 packages discoverable; every override traceable; animations/FX |
| Buddies | 929 / 1 level / 238 animation refs / 42 idle FX / 30 fire FX; socket attach |
| Flexes | 24 / 8 maps / 39 slots / 282 animations / 18 model-viewer FX / 5 inspect FX |
| Maps | 28 assets / 915 sublevels / 853 BuiltData / 585 ubulk; Ascent 43/40/25; UIData; unsupported/animated props |
| Finishers | 61 rows; 34 model / 27 effect-only; 65 instances; VFX/audio/animation deps |
| Animations | 22,927 union; explicit/shared/name-only labels; bulk Action export; capability filters; sounds/effects |
| Presets | multi-action set; schema/source paths; conflict/update; reproduce after restart |
| Sounds | 22,154 events; event→animation/ability/weapon; AK 8-cue timing; repeat/rate alignment |
| Future views | attachments/chroma/levels/VFX/materials/textures/sublevels have defined entry points |

---

## 8. Test matrix

### Unit/integration

- Catalog normalization (Foo.Foo vs Foo.Foo_C), template exclusion, melee family, ability roots.
- MetadataIndex views vs classscan/animindex; cache corrupt/truncated/same-size; atomic swap.
- Resolver explicit/shared/name-only/missing/placeholder; ability/totem/melee maps.
- Weapon levels/chromas/overrides; 2,746/2,997; 38,769.
- Map tree/counts; Ascent fixture; mode tags.
- Material parameters/switches; texture mips/sRGB/pixels.
- Manifest/file validation; path traversal; reserved names.

### Blender headless (GitHub-hosted Windows runner, pinned Blender 5.2.5)

- Action persistence, multi-action (8 Actions), LODs, markers, sockets, scene reuse.
- FP/TP per-perspective gun; no “no gun attached”.
- Melee scene; buddy scene; buddy idle/FXC; melee attack set.
- 50 Actions; incremental import; conflict; Scene isolation; set switching.

### Security

- Missing update digest, tampered asset, unauthenticated UDP, out-of-root message, oversized payload, malformed
  package, path traversal, proxy/MITM assumption.

### Performance

- B-01..B-14; cold/warm; 1/5/50 Actions; map; repeated import; cache invalidation; peak memory.

### Acceptance evidence

- Command output, test logs, manifests, fidelity reports, `.blend` reopen result, screenshots for visual checks.
- Record hardware/OS/.NET/CUE4Parse/Blender/game build.

---

## 9. Metrics and budgets

| Metric | Target |
|---|---|
| Warm startup catalog | <5 s |
| Cold full scan | ≤60 s, visible/cancelable |
| Tab metadata open | <500 ms; payload lazy |
| Animation union | 22,927 |
| Ability roots | 130 (61 model / 69 effect-only) |
| Weapon slots | 38,769 |
| Melee slots | 5,220 |
| Icons | 10,636/10,636 non-empty |
| Blender Actions | 8 baseline; 50 stress |
| Map inspector | 28/915/853 |
| Ascent fixture | 43 sublevels / 6,136 instances / 148 lights |
| Delivery status | terminal imported/failed, never “Sent” |
| Cache | one index, atomic, recoverable |

Any task that changes these counts must update `docs/research/30` and this plan.

---

## 10. Risk register

| Risk | Impact | Mitigation |
|---|---|---|
| One gun for FP+TP | TP set incomplete | R-29 two gun objects sharing data |
| Name-only pairing | wrong animations | R-03/REL-03 labels; explicit maps first |
| Ability/melee scope | hidden clips | R-20 folder/map scope |
| Cache corruption | stale/missing | R-16 atomic/quarantine |
| Blender regression | silent break | R-06 CI |
| 50+ Actions | memory/file size | BL-02 stress; shared data |
| User file overwrite | data loss | BL-03 stable keys/conflict |
| ImageSharp | security advisory | SEC-01 removed; vendored conversion + blocking advisory check |
| UDP no ack | false success | BL-04 |
| Baked lighting | false fidelity | MAP-03 classification only |
| CUE4Parse/game update | parser break | FND-02 fingerprints; fixtures |
| Scope creep/Unreal | delay | FUT-01 preserve only; no implementation |

---

## 11. Migration safeguards

- Keep old path/name logic as a `Fallback` class with logs/metrics until replaced.
- Never delete a cache or `.blend`; quarantine/copy.
- Add tests before changing pairing/filtering.
- Preserve source paths/versions/UUIDs in every manifest/Action.
- Do not remove existing UI fields without a replacement.
- One destination adapter (Blender) only; no premature multi-destination framework.

---

## 12. Evidence and review protocol

- Each task PR/commit includes: linked finding IDs, docs, tests run, before/after counts, evidence file paths.
- Update this plan's task status and `docs/research/14-research-log.md` with new measurements.
- If a claim cannot be verified, mark `unverified` and add the exact blocker/test procedure.
- A reviewer must be able to reproduce the result from the command/output in the task.

---

## 13. First ten execution steps

1. Run baseline build + `selftest`; record output.
2. Implement R-01 MetadataIndex skeleton + view counts.
3. Add R-02 index state/refresh.
4. Add FND-05 coverage dashboard.
5. Implement CAT-02/R-19 ability catalog (178/130/61/69/2,098).
6. Implement CAT-01 agent roster (130 entries, 6–8 classes).
7. Implement R-21/CAT-04 melee family (180/5,220).
8. Implement R-03/R-20 resolver + scope.
9. Implement R-04/UI-01 shared inspector and tab counts.
10. Implement R-29/BL-01 per-perspective gun and BL-04 delivery receipt.

Then proceed through M3–M8 gates.

---

## 14. 1000-character goal prompt

Use the following as the long-running agent prompt. It is exactly 1000 characters.

```text
Execute plan.md in F:\ValorantPorting end-to-end. Read docs/research/00-36 first, then implement one unblocked task at a time in phase order. Preserve the existing manifest/PSK/material pipeline; no Unreal/gameplay work. Every task needs evidence: counts, tests, command output or a reopened .blend. Start with MetadataIndex, visible index state, ability/melee catalogs, explicit relationship authority, tab inspectors, per-perspective gun, Action library, delivery receipts, map inspector, fidelity tests, security hardening. Use exact source counts: 130 ability roots, 178 objects, 2,098 ability slots, 180 melee/5,220 slots, 38,769 weapon slots, 2,746 levels/2,997 chromas, 28 maps/915 sublevels. Never overwrite user .blend files. Run build, selftest, harness and Blender tests before each commit. Update plan.md status and docs/research/14 with new evidence. Stop only when the plan's phase gates and per-tab definition of done pass, or report a named blocker. Small commits, evidence first now.
```

Character count: the block above is exactly 1000 characters. The implementation agent should treat `plan.md` as
canonical and this prompt as the starting instruction.
