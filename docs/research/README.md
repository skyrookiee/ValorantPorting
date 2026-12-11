# ValorantPorting research library

This directory contains the deep research pass requested after the platform audit. It is intentionally
Blender-first: Unreal Engine is treated as the source asset technology, not as an active export destination.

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

The earlier current-state audit remains at
[`../PLATFORM_AUDIT_2026-12-12.md`](../PLATFORM_AUDIT_2026-12-12.md).
