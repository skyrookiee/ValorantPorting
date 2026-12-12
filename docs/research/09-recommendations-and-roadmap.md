# Architecture recommendations and prioritized roadmap

## Recommended architecture

Do not rewrite the application. Extend the existing manifest/index architecture with four focused services:

```text
Source packages
  -> MetadataIndex (classes, animations, dependencies, map levels)
  -> RelationshipResolver (explicit maps + skeleton identity + name fallback)
  -> ExportPlanner (closure, missing deps, estimated files/size, compatibility)
  -> BlenderSetBuilder (shared data + Actions + optional preview scenes)
```

The second-pass research adds a fifth cross-cutting service: **DeliveryStatus**, which reports
sent/received/imported/failed separately instead of treating a UDP write as a successful Blender export.

### 1. MetadataIndex

Consolidate `AssetIndex`, `AnimationIndex` and `classscan` into one cached, versioned header index with views:

- package/class inventory;
- animation assets;
- dependency edges;
- map/world/level entries;
- primary asset registry mapping.

Cache key: schema + app version + game update + provider file count. Expose hit/miss/age and a rebuild command.

### 2. RelationshipResolver

Use source evidence first:

1. explicit `CharacterAnims*`, `AnimsFace3P`, `AnimsLowerBody3P`, montage slot/segment references — including
   melee, ability and totem maps;
2. skeleton path/GUID and reference pose;
3. verified shared clips;
4. naming conventions as a last resort.

Return a confidence/evidence label with every pairing.

### 3. ExportPlanner

Before export, show:

- requested assets;
- resolved packages/assets;
- missing project/engine packages;
- cycles/back edges;
- expected files/size;
- compatibility/fidelity warnings.

Use the existing `AssetIndex.PlanMany`; add an estimated-size model from package sizes and known texture/mesh
counts.

### 4. BlenderSetBuilder

- Import agent/gun once.
- Apply idle pose after attachment.
- Import selected clips as Actions with fake users.
- Store source path/slot on each Action.
- Optionally create perspective preview scenes.
- Support incremental update and never overwrite user edits without confirmation.

## Implemented in this pass

- `AnimationRelationships` reads agent `AnimsFace3P`/`AnimsLowerBody3P` and weapon `CharacterAnims*` maps.
- `animrelations` validates a selected agent/weapon against the union catalog.
- The agent/weapon detail panel shows the explicit-slot summary with the full slot list in its tooltip.
- `AnimationIndex` and the union catalog make the previously missed 104 animations discoverable.
- A multi-action Blender scene prototype imports 4 synchronized FP/TP animation steps as 5 Actions on 5 armatures;
  save/reopen preserves all 5 with fake users (`test_animset_scene.py`).

These are foundations; filtering, pairing and bulk selection still need to consume the resolver.

## Roadmap

### P0 — correctness and visibility

| ID | Task | Problem | Solution | Complexity | Dependencies | Acceptance |
|---|---|---|---|---|---|---|
| P0-1 | Metadata index service | Three scanners duplicate header work; UI cannot show coverage | Consolidate `AssetIndex`/`AnimationIndex`/`classscan` views; expose stats | M | CUE4Parse | One cache, one refresh command, tests for stamp invalidation |
| P0-2 | Animation index UI state | 104 assets invisible until restart | Show "path-only / indexing / complete", rebuild action, refresh list | S | P0-1 | UI shows index state and refreshes without restart |
| P0-3 | Explicit animation resolver | Name-based pairing ignores 561+211 source refs | Read source maps; fallback to naming; emit confidence | M | P0-1 | Resolver reports explicit/shared/name-only/unknown; tests |
| P0-4 | Details/inspector panel | Users cannot see source metadata | Add per-tab details with paths, slots, theme/tier, dependencies, fidelity | M | P0-1 | Every tab has a details panel; source paths visible |
| P0-5 | Gun idle alignment | Gun-only preview can look detached | Apply idle pose after attach or add "align to idle" | S | Blender add-on | `VP_WEAPON_CONTACT` < 0.25 m after send without animation |
| P0-6 | Blender regression job | Tests are manual | Add Blender job for action persistence/LOD/marker/socket/reuse | M | CI runner with Blender | CI green on all five tests |
| P0-7 | ImageSharp advisory | Transitive 3.1.12 advisory | Update CUE4Parse-Conversion/ImageSharp or document exception | M | Upstream | `dotnet list --vulnerable` clean or explicit exception |

### P1 — collection workflow

| ID | Task | Problem | Solution | Complexity | Dependencies | Acceptance |
|---|---|---|---|---|---|---|
| P1-1 | Bulk animation selection | One clip per send | Multi-select/categories; plan; export synchronized set | L | P0-3 | User selects Reload/Walk/etc.; one export produces paired Actions |
| P1-2 | Blender Action library | Actions exist but are not organized | Fake users, source properties, NLA/action sets, optional preview scenes | M | P1-1 | Reopen shows all Actions; switching set updates all armatures |
| P1-3 | Map inspector | Map tab is a list | Level tree, actor/component counts, animated props, sublevel selection | M | P0-1 | Ascent shows 43 sublevels and counts; selection works |
| P1-4 | VFX/audio metadata browser | Effect-only assets invisible | List particle systems/emitters/textures/audio links; metadata-only badge | M | P0-1 | Effect-only finisher/ability visible with source paths |
| P1-5 | Chroma/level/attachment browser | Only skin-level selector | Add explicit lists and details | S | P0-4 | All 2,997 chromas / 2,746 levels / 30 attachments browsable |
| P1-6 | Material/texture inspector | Fidelity is opaque | Show parent chain, textures, switches, mips, sRGB, approximations | M | P0-4 | Selected skin shows material/texture fidelity report |

### P2 — deeper reconstruction

| ID | Task | Problem | Solution | Complexity | Dependencies | Acceptance |
|---|---|---|---|---|---|---|
| P2-1 | Per-segment montage layout | Composed clip only | Export segment clips; native segments or Blender NLA strips | L | P1-1 | Source montage sections/segments represented |
| P2-2 | Environmental animation export | Animated props indexed but not exported | Discover from map actors; export Actions/objects | M | P1-3 | SwitchRoom door animation imports |
| P2-3 | VFX proxy reconstruction | No Niagara | Basic particle/mesh proxies or metadata-only | L | P1-4 | Declared approximation, not fake parity |
| P2-4 | Native level streaming | Single level | Sublevels/streaming in Unreal path (deferred) | L | Unreal milestone | Deferred |
| P2-5 | PhysX trimesh | Complex-as-simple proxy | Decode cooked trimesh | L | CUE4Parse research | Exact collision or documented fallback |
| P2-6 | Unified asset library | One file per selection | Shared external libraries/asset browser | L | P1-2 | Reuse across projects without duplication |

## Sequencing

1. P0-1/P0-2: make discovery complete and visible.
2. P0-3: make compatibility evidence-based.
3. P0-4/P0-5: make the UI and preview trustworthy.
4. P0-6/P0-7: lock regressions and security.
5. P1-1/P1-2: deliver the unified Blender set workflow.
6. P1-3/P1-4/P1-5/P1-6: expose the remaining source data.
7. P2: deepen reconstruction only after the collection workflow is stable.

## Risks

- Explicit maps may be incomplete for older/unusual assets; always keep a fallback and report confidence.
- Bulk Blender imports can duplicate data; use the existing `ReuseExistingArmatures` and validate data-block counts.
- Background indexing can race with UI reads; publish an immutable index snapshot and swap atomically.
- Map/VFX reconstruction can be mistaken for parity; keep fidelity classifications and metadata-only labels.
- Upstream CUE4Parse changes may break header parsing; pin versions and test.
