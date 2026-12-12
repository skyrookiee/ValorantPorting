# Cache, indexing and game-update strategy

## Existing caches

| Cache | Location | Key | Scope |
|---|---|---|---|
| Asset index | app `.data/asset-index.json`; harness audit folder | schema + app version + newest pak timestamp + provider file count; per-package size | package headers, dependencies, asset names |
| Animation index | app `.data/animation-index.json`; harness audit folder | schema + app version + pak timestamp + provider file count | animation classes/objects |
| Montage sort cache | app `.data/montage-sort-cache.json` | app version + game update + item count + rules version | hidden wrappers/sequences/additive |
| Texture reuse | `Assets` tree | file timestamp vs game update | decoded PNGs/mips |
| Mappings | `Mappings/` | game build/version | `.usmap` and AES key |
| Names | `.data/valorant-names.json` | API/cache | agent/gun/skin/map names |

## Measured behavior

| Operation | Cold | Warm |
|---|---:|---:|
| Wushu package graph | 4.93 s / 641 MB | 3.44–3.51 s / 498–501 MB |
| Full class scan | 34.55 s, 293,283 packages | n/a (harness only) |
| Animation index | ~35 s cold | 4.51 s warm + catalog |
| `selftest` | <1 s | <1 s |

The full class scan is header-only. It is suitable as a one-time background build per game update, not as a
blocking startup task.

## Current weaknesses

1. **Coarse stamp.** Provider file count + newest pak timestamp can miss a patch that changes a package without
   changing the newest timestamp or count (rare, but possible). Per-file size is checked for index hits; timestamp
   or content hash would be stronger.
2. **No incremental rescan.** A stamp mismatch rebuilds the whole index. A patch usually changes a small subset.
3. **No visible state.** The UI does not show whether the animation list is path-only or class-index complete.
4. **Restart for new entries.** Background animation index completion requires a restart to include new entries.
5. **Duplicate scanners.** `AssetIndex`, `AnimationIndex` and `classscan` each read headers.
6. **Cache size.** Full index with edges/asset lists can be large; no compaction/eviction policy.
7. **Concurrent writes.** Atomic temp+move is used, but no reader/writer versioning; concurrent exports can race.
8. **Corruption recovery.** JSON parse failure falls back to rescan, which is safe but expensive.

## Recommended design

### One MetadataIndex

```text
MetadataIndex (versioned, header-only)
  Packages: path, size, mtime, exports/assets, class counts
  Animations: package, object, class
  Dependencies: imports/soft/depends
  Maps: world, level, actor/component summary (optional lazy)
  PrimaryAssets: registry mapping
```

Views are materialized on demand; caches can be split by view to control size.

### Stamp and invalidation

- Stamp: schema + app parser version + mappings hash + game build/manifest id + provider file count.
- Per-package: path, size, mtime, optional content hash (first/last block + size) for cheap validation.
- Game update: compare package fingerprints; rescan changed/new; remove deleted.
- Parser/schema update: bump schema; rebuild animation/dependency views, keep raw package headers if compatible.
- Blender add-on update: invalidate Blender-specific caches only, not source metadata.

### Publication

- Build into an immutable snapshot in a temp folder.
- Validate counts and a sample before publishing.
- Atomically swap `current.json` pointer; readers keep their snapshot.
- Keep one previous snapshot for rollback.

### UI

- Show “Index: path-only / building / complete”, entry counts, age, game update.
- Provide “Rebuild index” and “Cancel”.
- On completion, refresh catalogs without restart; preserve search/selection/favorites.
- Show cache hits/misses and failed package count.

### Resource budgets

- Header-only scans; no payloads.
- Bounded parallelism (half cores by default; configurable).
- Max cache size/age; compaction; optional per-view caches.
- Disk-space check before map export.

## Game updates

1. Detect installed build/mappings change (existing `UedbMappings`, pak timestamp).
2. Invalidate/rebuild mappings if needed.
3. Fingerprint packages; rescan differences.
4. Rebuild animation/dependency views.
5. Re-run coverage counts and report deltas.
6. Keep old snapshot until new one is validated.

## Tests

- Cold build, warm load, corrupted cache, truncated cache.
- Changed package (same size/different mtime) invalidates.
- Deleted package removes entries.
- Parser/schema bump invalidates.
- Concurrent read during swap returns a consistent snapshot.
- Index counts match `classscan`/`animindex` on a fixed game build.
- UI refresh preserves selection/search/favorites.

## Acceptance

- Cold build ≤60 s on the audit machine for the full pak.
- Warm start ≤5 s for the catalog views used by the UI.
- No stale animation/dependency entries after a forced game-update stamp change.
- Visible progress and no blocking startup.
