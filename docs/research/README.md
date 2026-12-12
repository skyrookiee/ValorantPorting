# ValorantPorting research library

This directory contains the deep research pass requested after the platform audit. It is intentionally
Blender-first: Unreal Engine is treated as the source asset technology, not as an active export destination.

The follow-up documentation pass recorded in files 11–29 is **documentation-only**: no source code was changed in
that pass. Earlier commits implemented the metadata index, explicit animation relationships, UI context and
multi-action Blender test that this documentation describes. Files 21–29 are the second deep-pak pass; they add the
ability, attachment, melee, buddy/flex, map, fidelity, Blender and reliability evidence that the first pass did not
measure.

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
| [21-deep-pak-inventory-and-uncatalogued-assets.md](21-deep-pak-inventory-and-uncatalogued-assets.md) | Second-pass inventories: abilities, attachments, melee, finishers, buddies, totems, maps, metadata |
| [22-agent-ability-animation-graph.md](22-agent-ability-animation-graph.md) | Agent → ability → animation relationships, explicit maps and filter gaps |
| [23-weapon-skins-melee-and-attachments.md](23-weapon-skins-melee-and-attachments.md) | Skin/level/chroma fields, melee, attachments, one-shot pairing limits |
| [24-tab-field-matrix.md](24-tab-field-matrix.md) | Tab-by-tab source fields, current coverage, missing fields and acceptance |
| [25-mesh-skeleton-texture-material-fidelity.md](25-mesh-skeleton-texture-material-fidelity.md) | Geometry/skeleton/texture/material fidelity, map lighting, validation |
| [26-blender-project-and-action-architecture.md](26-blender-project-and-action-architecture.md) | Action library, shared data, native Scenes vs NLA, incremental export |
| [27-reliability-security-and-validation.md](27-reliability-security-and-validation.md) | UDP delivery semantics, local trust, updater, parser/cache safety, tests |
| [28-performance-resource-and-scaling.md](28-performance-resource-and-scaling.md) | Benchmarks, workloads, dedup, lazy loading, budgets |
| [29-references-and-reproduction.md](29-references-and-reproduction.md) | Report map, evidence index, source references, reproduction commands |
| [30-complete-catalog-measurements.md](30-complete-catalog-measurements.md) | Exhaustive per-tab counts from every primary asset (third pass) |
| [31-final-audit-report.md](31-final-audit-report.md) | Final synthesis: 20 core questions, coverage, feasibility, roadmap |
| [32-hardcoded-assumptions-and-source-replacements.md](32-hardcoded-assumptions-and-source-replacements.md) | Code-level hardcoded assumptions and source-derived replacements |
| [33-per-agent-and-map-coverage.md](33-per-agent-and-map-coverage.md) | 30-agent ability coverage table and 28-map sublevel/BuiltData table |
| [34-ascent-sublevel-tree.md](34-ascent-sublevel-tree.md) | Exact Ascent 43-sublevel hierarchy and component counts |
| [35-melee-and-buddy-blender-experiments.md](35-melee-and-buddy-blender-experiments.md) | Fresh melee/buddy scene reconstruction and contact results |
| [36-preserved-prior-plan.md](36-preserved-prior-plan.md) | Preserved earlier FP/TP/CS/socket/calibration plan (superseded by `../../plan.md`) |

`29-references-and-reproduction.md` contains the authoritative mapping from the assignment's proposed 00–29
structure to these consolidated files. Use it when a later task refers to a section number rather than a filename.

The earlier current-state audit remains at
[`../PLATFORM_AUDIT_2026-12-12.md`](../PLATFORM_AUDIT_2026-12-12.md).

The executable implementation plan built from this library is
[`../../plan.md`](../../plan.md).
