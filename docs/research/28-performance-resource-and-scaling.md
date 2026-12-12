# Performance, resource consumption and scaling

This document records the measured performance of the current pipeline and the scaling limits implied by the source
inventory. It does not invent missing benchmarks; unmeasured areas are marked.

Documentation-only; no source code was changed.

## 1. Measured baseline

| Operation | Result | Notes |
|---|---:|---|
| Full package-header class scan | **34.55 s** | 293,283 packages, 368,434 assets, 74,724 classes, 0 failures |
| Animation index cold | **~35 s** | 292,356 packages, header-only |
| Animation index warm + catalog | **4.51 s** | Cache hit + catalog build |
| Wushu package graph cold | **4.93 s / 641 MB** | 694 packages, 849 assets, 4,955 edges |
| Wushu package graph warm | **3.44–3.51 s / 498–501 MB** | Cache hits |
| All 1,443 skin CDOs (`census`) | **5.31 s** | Levels/chromas read; 0 errors |
| `selftest` | <1 s | 11/11 |
| Prior full export audit | 2,746 levels / 2,997 chromas / **7,186 exports** | 0 failures, prior run |
| Prior Ascent native map | 3,965 actors / 6,136 instances / 148 lights | 10,805 files / 0.94 GB |

Environment: Windows, .NET 10.0.301, CUE4Parse 1.2.2.202612, 70 pak/ucas files (32.28 GB), Blender 5.2.2 LTS.
The class scan and index are header-only; the export/map numbers are full reconstruction runs from earlier passes.

## 2. New workload sizes

The second pass measured families that a complete UI would have to represent:

| Family | Packages | Assets | If loaded eagerly |
|---|---:|---:|---|
| Ability folders | 14,684 | 17,982 | 8,767 animation objects + 678 particle systems + 174 DataTables |
| Attachments | 11,929 | 15,118 | 3,816 textures + 2,914 MICs |
| Melee | 25,895 | 32,601 | 5,234 MICs + 3,459 textures + 3,236 animations |
| Finishers | 7,562 | 7,851 | 2,490 MICs + 1,189 textures + 718 particles |
| Buddies | 13,147 | 17,909 | 4,996 textures + 2,149 MICs |
| Totems | 1,270 | 1,503 | 302 animations + 95 particles |

These are header counts, not decoded-memory counts. A UI that eagerly decodes all of them would be unusable; a
metadata-only index is the only viable first step.

The all-skin slot audit is a concrete metadata workload: **1,443 skins / 2,746 levels / 2,997 chromas / 38,769
explicit slot entries**, plus **10,636 icon references**. It is feasible as a cached metadata view, but not as
eager Blender reconstruction.

## 3. Where the time goes

The current pipeline has three distinct cost classes:

1. **Header scans** — cheap per package, parallelizable, dominated by I/O and package mapping. 293K packages in
   34.55 s is the upper bound for a full inventory.
2. **CDO/property loads** — 1,443 skin CDOs in 5.31 s shows that shallow metadata loads are cheap once packages are
   warm. Ability/buddy/totem CDOs are in the same order.
3. **Payload conversion** — mesh/texture/material/animation decoding is the expensive part. A 10,805-file / 0.94 GB
   map is the extreme; a single skin is seconds to tens of seconds depending on textures and LODs.

The warm graph is ~500 MB for 694 packages because the graph holds package/asset/edge objects. Memory scales with
graph size, not just package count. A full 293K graph would be much larger and should not be loaded eagerly.

## 4. Combinatorial growth

A naive “precompute every combination” strategy is not viable:

```text
30 agents × 1,443 skins × 2 perspectives × 20 action categories = 1,731,600 sets
```

Add levels/chromas/attachments and the number grows further. Most combinations are invalid (wrong skeleton, no
explicit slot, skin-specific override). The correct model is:

- index metadata for all assets;
- resolve compatibility on demand;
- generate only the selected set;
- cache decoded resources by canonical asset identity;
- reuse Blender data blocks.

Do not pre-generate every agent/weapon pair or duplicate a model per animation.

## 5. Asset identity and deduplication

### Identity

A stable key should combine:

```text
canonical package path
+ source object name
+ asset class
+ game update / manifest id
+ conversion schema version
+ Blender version (for Blender-specific caches)
```

Where available, add the source `Uuid` (agents/skins/levels/chromas/abilities/buddies/flexes/maps) and a content
hash for cached derivatives.

### Deduplication by type

| Type | Key | Notes |
|---|---|---|
| Mesh | source path + LOD + conversion options | Same mesh in FP/TP scene can share data |
| Material | source path + parameter set + schema | Do not merge visually similar materials |
| Texture | source path + mip + decode options | Same texture across skins shares image |
| Skeleton | source path + ref pose | Same skeleton across agents/weapons |
| Action | source clip + target + slots | Same clip can be reused; edits duplicate |
| Node group | template + schema | Material templates |
| Audio | event path + variant + decode options | WAV cache |
| Map instance | source mesh + transform | ISM instances share mesh data |

Do not merge assets solely because names look alike. `FP_Core_AK_S0_Reload` and a skin-specific reload may be
different clips with different timing.

## 6. Lazy loading and on-demand processing

Recommended layers:

```text
Layer 0: registry/primary-asset tags            (small, fast)
Layer 1: header metadata: package/class/exports  (full scan, cached)
Layer 2: shallow CDO metadata: UIData/links      (on tab open or detail click)
Layer 3: payload decode: mesh/texture/anim       (on export/preview)
Layer 4: Blender reconstruction                  (on send)
Layer 5: validation/report                       (on demand)
```

The UI should never block startup on Layer 1. It should show:

- “Index: path-only / building / complete”;
- entry counts and age;
- a rebuild button;
- per-tab loaded/source counts.

The current app already builds the animation index in the background but requires a restart to include new entries.
That is a Layer 1/2 refresh bug, not a fundamental performance limit.

## 7. Cache strategy

Existing caches:

| Cache | Key | Weakness |
|---|---|---|
| Asset index | schema + app version + newest pak timestamp + provider file count; per-package size | Coarse invalidation |
| Animation index | schema + app version + pak timestamp + provider file count | Same |
| Montage sort | app version + game update + item count + rules version | Rules changes require bump |
| Texture reuse | file timestamp vs game update | Timestamp-only |
| Mappings | game build/version | Needs update detection |
| Names | API/cache | External dependency |

Recommended:

- one `MetadataIndex` with views (packages/classes, animations, dependencies, maps);
- per-package size + mtime + optional cheap hash;
- immutable snapshots + atomic `current.json` swap;
- one previous snapshot for rollback;
- cache stats/age in the UI;
- quarantine corrupt caches;
- incremental rescan on game update.

See `16-cache-and-update-strategy.md` for the full design.

## 8. Resource budgets

Proposed defaults (to be validated on representative hardware):

| Resource | Budget |
|---|---|
| Startup metadata load | <2 s warm; no full scan on startup |
| Background full scan | ≤60 s; progress visible; cancelable |
| UI tab open | <500 ms for metadata; payloads lazy |
| Single skin export | <30 s typical; warn above 60 s |
| Map export | warn above 5 GB output / 8 GB peak |
| Blender message | <48 KB inline; larger via file; cap 50 MB |
| Concurrent exports | 1 by default; configurable |
| Worker threads | half cores for scans; configurable |
| Texture cache | LRU with size cap; user-configurable |
| Temp files | cleaned after terminal state |

Do not assume a high-end workstation. The app should degrade gracefully on 16 GB RAM and a mid-range GPU.

## 9. Benchmark plan

| ID | Benchmark | Metrics |
|---|---|---|
| B-01 | Cold/warm startup | seconds, peak MB |
| B-02 | Full class scan | seconds, peak MB, failures |
| B-03 | Animation index cold/warm | seconds, entries, cache size |
| B-04 | Skin CDO census | seconds, errors (5.31 s measured) |
| B-05 | Ability CDO census | seconds, errors (not yet measured) |
| B-06 | Single agent export | seconds, files, MB |
| B-07 | Single skin export (levels/chromas) | seconds, files, MB |
| B-08 | 10-skin batch | seconds/skin, peak MB |
| B-09 | Map export (Ascent) | seconds, files, GB, peak MB |
| B-10 | Blender import (1/5/50 Actions) | seconds, file size, peak MB |
| B-11 | Repeated import | object/data-block growth |
| B-12 | Cache invalidation | rebuild time, correctness |
| B-13 | Search/filter latency | ms for 22,927 animations |
| B-14 | UI tab switch | ms, loaded/source counts |

Record hardware, OS, .NET, CUE4Parse, Blender, game build, pak count/size and configuration with every result.

## 10. Scalability recommendations

1. **Metadata index first.** Do not load payloads to populate tabs.
2. **Virtualize lists.** 22,927 animations and 1,443 skins should not create 22,927 heavyweight controls.
3. **Cache decoded resources by content identity.** Texture decode is the most expensive repeated operation.
4. **Share Blender data blocks.** Meshes/armatures/materials/images should be shared; only objects/animation data
   are per perspective.
5. **Generate only selected sets.** No combinatorial pre-generation.
6. **Bound concurrency.** Header scans can use half cores; payload exports should be serialized or capped.
7. **Show progress and cancellation.** A 35 s scan is acceptable if visible; an unexplained freeze is not.
8. **Estimate before export.** Package/asset/texture counts and output size.
9. **Fail one asset, not the batch.** Continue and report.
10. **Keep an incremental path.** Game updates should rescan changed packages, not everything.

## 11. What is not measured

- Peak memory for a full class scan (the aborted polling attempt was invalid; do not cite it).
- Ability/buddy/totem CDO load time (only skin CDOs measured).
- GPU memory during Blender import (not measured).
- 50+ Action Blender project size/open time.
- Repeated-import data-block growth.
- Cold vs warm texture decode across the full catalog.
- Full 7,186-export and full Ascent reload on the latest HEAD.

These are explicit benchmark gaps, not hidden assumptions.

## 12. Findings

| ID | Severity | Finding |
|---|---|---|
| F-35 | Medium | Index/cache state is not visible; a background build requires restart to include new entries. |
| F-36 | Medium | Full-catalog metadata is cheap (5.31 s for 1,443 CDOs) but payload decode is not; the UI has no lazy-load contract. |
| F-37 | Medium | Repeated exports/imports have no measured dedup or data-block growth budget. |
| F-38 | Low | Full class-scan peak memory and ability/totem CDO timing are unmeasured. |

## 13. Evidence index

| Evidence | Artifact |
|---|---|
| Full class scan | `classscan-all.json` |
| Animation index | `animindex.json`, `animation-index.json` |
| Skin census | `census.log`, `skins.tsv` |
| Wushu graph | `graph-Characters_Wushu.json` |
| Coverage | `coverage.json` |
| Prior map/export | docs/06, docs/17 |
| Code | `AssetIndex.cs`, `AnimationIndex.cs`, `MainViewModel.cs`, `ExportHelpers.cs` |
