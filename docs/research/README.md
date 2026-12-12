# ValorantPorting research library

This directory contains the deep research pass requested after the platform audit. It is intentionally
Blender-first: Unreal Engine is treated as the source asset technology, not as an active export destination.

The follow-up documentation pass recorded in files 11–20 is **documentation-only**: no source code was changed in
that pass. Earlier commits implemented the metadata index, explicit animation relationships, UI context and
multi-action Blender test that this documentation describes.

The documents are evidence-based and distinguish:

- source inventory
- discoverable assets
- parsed/indexed assets
- UI-visible assets
- exportable assets
- reconstructed assets
- validated assets

They also separate measured results from hypotheses and blocked investigations.

| Document | Scope |
|---|---|
| [00-executive-summary.md](00-executive-summary.md) | Headline findings, readiness, top recommendations |
| [01-environment-and-architecture.md](01-environment-and-architecture.md) | Repository, build, architecture, data flow, tests |
| [02-asset-inventory-and-tab-coverage.md](02-asset-inventory-and-tab-coverage.md) | Independent class inventory, primary types, tab coverage |
| [03-dependencies-and-explicit-relationships.md](03-dependencies-and-explicit-relationships.md) | Package graph, dependency closure, explicit animation maps |
| [04-animation-discovery-and-compatibility.md](04-animation-discovery-and-compatibility.md) | Full animation inventory, missing paths, compatibility model |
| [05-blender-integration-and-actions.md](05-blender-integration-and-actions.md) | Blender importer, Actions, LODs, markers, sockets, reuse |
| [06-fidelity-textures-materials-maps-effects.md](06-fidelity-textures-materials-maps-effects.md) | Geometry, textures, materials, maps, effects, audio |
| [07-ui-workflow-and-scaling.md](07-ui-workflow-and-scaling.md) | Tab-by-tab UX, missing details, cache, performance |
| [08-experiments-validation-security.md](08-experiments-validation-security.md) | Experiments A-L, validation framework, security/reliability |
| [09-recommendations-and-roadmap.md](09-recommendations-and-roadmap.md) | Architecture recommendations and prioritized roadmap |
| [10-limitations-and-references.md](10-limitations-and-references.md) | Blockers, unverified areas, references |
| [11-findings-catalog.md](11-findings-catalog.md) | Consolidated findings with evidence, status and acceptance |
| [12-tab-requirements.md](12-tab-requirements.md) | Per-tab completeness requirements and acceptance criteria |
| [13-master-roadmap.md](13-master-roadmap.md) | Detailed P0/P1/P2 implementation tasks |
| [14-research-log.md](14-research-log.md) | Chronology, measurements, contradictions and open questions |
| [15-future-unreal-readiness.md](15-future-unreal-readiness.md) | What to preserve for a future Unreal destination |
| [16-cache-and-update-strategy.md](16-cache-and-update-strategy.md) | Index/cache/versioning and game-update design |
| [17-map-animation-research.md](17-map-animation-research.md) | Map sublevels, environmental animations and inspector design |
| [18-abilities-effects-and-audio.md](18-abilities-effects-and-audio.md) | Ability models, VFX metadata and audio relationships |
| [19-upstream-and-dependency-analysis.md](19-upstream-and-dependency-analysis.md) | Fork divergence and dependency/licensing state |
| [20-asset-container-and-discovery.md](20-asset-container-and-discovery.md) | Container inventory, class scan and discovery gaps |

The earlier current-state audit remains at
[`../PLATFORM_AUDIT_2026-12-12.md`](../PLATFORM_AUDIT_2026-12-12.md).
