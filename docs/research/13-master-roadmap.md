# Master roadmap and implementation specifications

This roadmap turns the audit findings into independently actionable tasks. It is Blender-first. Unreal export
remains deferred. No source code was changed in the documentation pass that produced this file.

Task IDs are stable and intended for later implementation agents.

## Priority summary

| Priority | Tasks |
|---|---|
| P0 | R-01 metadata index; R-02 animation index UI; R-03 resolver authority; R-04 tab inspectors; R-05 gun idle; R-06 Blender CI; R-07 ImageSharp |
| P1 | R-08 bulk animations/Action library; R-09 attachments/chroma/level; R-10 map inspector; R-11 map animations; R-12 VFX/effect-only; R-13 material/texture inspector; R-14 audio relationships |
| P2 | R-15 per-segment montage; R-16 cache/versioning hardening; R-17 full regression/benchmarks; R-18 Unreal readiness |

## R-01 — Unified metadata index

- **Problem:** `AssetIndex`, `AnimationIndex` and the harness `classscan` each scan package headers. The app has no
  single source of truth for classes, animations, dependencies and map levels.
- **Findings:** F-14, F-19, F-20.
- **Proposed solution:** one versioned `MetadataIndex` with views: package/class inventory, animation assets,
  dependency edges, map levels, primary-asset mapping. Header-only; persistent cache; atomic snapshot swap.
- **Alternatives:** keep separate caches (simpler but duplicated); full package load (too slow).
- **Affected files:** new `ValorantPorting/Export/MetadataIndex.cs`; refactor `AssetIndex`/`AnimationIndex` to consume
  it; `MainViewModel` catalogs.
- **Benefit:** complete discovery, faster warm start, one invalidation model.
- **Fidelity:** no direct change; better coverage/provenance.
- **Performance:** cold ~35 s full scan; warm target <5 s; incremental rescans by package size/timestamp.
- **Dependencies:** CUE4Parse provider.
- **Migration:** keep existing cache readers as fallback for one version.
- **Complexity:** M.
- **Risks:** cache size/corruption; concurrency with UI reads.
- **Tests:** stamp invalidation, corrupted cache, partial scan, concurrent read/swap, class counts.
- **Acceptance:** one cache, one progress UI, view counts match `classscan`/`animindex`.
- **Priority:** P0.

## R-02 — Animation index state and refresh

- **Problem:** 104 animations outside `/anim` are only visible after a background index build and restart.
- **Findings:** F-02.
- **Solution:** show “path-only / indexing / complete”, a rebuild button, progress, and refresh the Animations list
  when the build completes without restarting.
- **Affected files:** `AnimationIndex`, `MainViewModel.LoadAnimations`, `MainView.xaml`, animation filter.
- **Benefit:** complete animation catalog immediately after indexing.
- **Performance:** background scan; no UI block.
- **Complexity:** S-M.
- **Risks:** list refresh during selection; preserve selection/favorites.
- **Tests:** cold start, build completion, refresh count, selected item preserved, no duplicates.
- **Acceptance:** union count equals `animindex`; 104 examples are searchable without restart.
- **Priority:** P0.

## R-03 — Explicit animation resolver authority

- **Problem:** explicit source maps are read but pairing/filtering still uses names.
- **Findings:** F-03.
- **Solution:** `AnimationRelationships` as first authority; skeleton identity second; shared/verified third; naming
  fallback last. Return confidence labels and evidence.
- **Affected files:** `AnimationRelationships`, `AnimationPairs`, `AnimationFilterOption`, `MainViewModel.Scene`.
- **Benefit:** correct FP/TP/gun/face/glide pairings.
- **Complexity:** M.
- **Risks:** incomplete maps for older assets; must fall back.
- **Tests:** slot-by-slot audits; Wushu/AK, melee, alt-mode; confidence labels.
- **Acceptance:** every explicit non-null slot is represented; name-only pairs are labeled.
- **Priority:** P0.

## R-04 — Details/inspector panels

- **Problem:** tabs show tiles but not source/dependency/fidelity details.
- **Findings:** F-04, F-17.
- **Solution:** shared details model with source paths, class, dependencies, slots, metadata, fidelity.
- **Affected files:** `MainView.xaml`, `MainViewModel`, tab item models.
- **Benefit:** users can inspect why an asset is present/missing.
- **Complexity:** M.
- **Risks:** loading cost; async stale updates.
- **Tests:** each tab shows source path/counts; missing items visible.
- **Acceptance:** every tab has a details panel; no silent empty state.
- **Priority:** P0.

## R-05 — Gun idle alignment

- **Problem:** gun-only preview is 1.1 m from the hand until an idle animation is applied.
- **Findings:** F-11.
- **Solution:** after attach, apply the weapon’s `IdleBaseAnimSlot1P` (or a default idle) as a non-destructive
  preview action; provide “clear preview”.
- **Affected files:** `ValorantPortingBlender/__init__.py`, weapon import path.
- **Benefit:** gun looks held immediately.
- **Complexity:** S.
- **Risks:** fighting a user’s current action; only apply when no action is active or mark preview.
- **Tests:** gun-only send; `VP_WEAPON_CONTACT` <0.25 m; user action preserved if present.
- **Acceptance:** preview held; no duplicate action; documented.
- **Priority:** P0.

## R-06 — Blender regression CI

- **Problem:** Blender tests are manual.
- **Findings:** F-06.
- **Solution:** scheduled/self-hosted Windows runner with Blender 5.2; run action persistence, multi-action scene,
  LODs, markers, sockets, scene reuse.
- **Affected files:** `.github/workflows/ci.yml`, `tests/blender/*`.
- **Benefit:** protects the highest-risk subsystem.
- **Complexity:** M.
- **Risks:** runner availability, fixture paths.
- **Tests:** all six scripts.
- **Acceptance:** green Blender job on release commit; failures block release.
- **Priority:** P0.

## R-07 — ImageSharp advisory

- **Problem:** transitive 3.1.12 high advisory; 3.2.x license-gated.
- **Findings:** F-01.
- **Solution:** update/fork CUE4Parse-Conversion to ImageSharp 4.x or licensed 3.2.x; document exception until then.
- **Affected files:** `ValorantPorting.csproj`, CUE4Parse-Conversion.
- **Complexity:** M.
- **Tests:** clean advisory, texture regression.
- **Acceptance:** no shipped high advisory or signed exception.
- **Priority:** P0.

## R-08 — Bulk animation selection and Action library

- **Problem:** one animation per send; no Action library UI.
- **Findings:** F-05.
- **Solution:** multi-select/category selection; compatibility report; one export pipeline writes multiple Actions
  with fake users and source metadata; optional FP/TP scenes; no duplicate armatures.
- **Affected files:** `MainViewModel`, scene builder, `BlenderService`, add-on.
- **Benefit:** reusable project with many clips.
- **Complexity:** L.
- **Dependencies:** R-03, R-06.
- **Tests:** Wushu/AK set; reopen; all Actions; no duplicates; source paths.
- **Acceptance:** ≥3 synchronized actions in one project, persistent, independently selectable.
- **Priority:** P1.

## R-09 — Attachments, chroma and level browser

- **Problem:** attachments/levels/chromas are only selectors inside a skin.
- **Findings:** F-04.
- **Solution:** browsable lists with source paths, stats, attachment overrides, skin-specific montages.
- **Affected files:** `AssetCatalog`, `AssetHandlerViewModel`, `MainView.xaml`.
- **Benefit:** discover all 2,997 chromas/2,746 levels/30 attachments.
- **Complexity:** M.
- **Tests:** counts, selection, export uses selected variant.
- **Acceptance:** every normalized entry is reachable and exported correctly.
- **Priority:** P1.

## R-10 — Map inspector

- **Problem:** map tab is a flat list.
- **Findings:** F-08.
- **Solution:** level tree, actor/component/instance/light counts, unsupported list, animated props, size estimate,
  optional sublevel selection.
- **Affected files:** `MapExport`, `UnrealMapExport`, `MainViewModel`, `MainView.xaml`.
- **Benefit:** inspect before export; select sublevels.
- **Complexity:** M.
- **Tests:** Ascent 43 sublevels/counts; selection filters.
- **Acceptance:** inspector matches manifest; no silent omissions.
- **Priority:** P1.

## R-11 — Map environmental animations

- **Problem:** animated props are static in Blender.
- **Findings:** F-09.
- **Solution:** discover `AnimClass`/skeletal components/level sequences; export clips as Actions attached to props.
- **Affected files:** map export, Blender add-on, manifest.
- **Benefit:** doors/props animate.
- **Complexity:** M-L.
- **Tests:** SwitchRoom prop; persisted action.
- **Acceptance:** representative prop animates and reloads.
- **Priority:** P1.

## R-12 — VFX/effect-only browser

- **Problem:** effect-only abilities/finishers and most particle systems invisible.
- **Findings:** F-10.
- **Solution:** metadata-only browser: particle system, emitters, materials, textures, linked animation/audio; label
  reconstruction status. No fake Niagara parity.
- **Affected files:** new catalog, `MainView.xaml`.
- **Benefit:** discover supporting assets.
- **Complexity:** M.
- **Tests:** effect-only finisher/ability appears; links resolve.
- **Acceptance:** no effect-only asset silently absent.
- **Priority:** P1.

## R-13 — Material/texture inspector

- **Problem:** fidelity opaque.
- **Findings:** F-15.
- **Solution:** parent chain, textures, switches, scalar/vector values, mips, sRGB, approximation class.
- **Affected files:** material/texture export, details panel.
- **Benefit:** users can assess fidelity and missing parameters.
- **Complexity:** M.
- **Tests:** complex skin parameter comparison; switch count; mip/sRGB.
- **Acceptance:** selected skin shows a complete fidelity summary.
- **Priority:** P1.

## R-14 — Audio relationship inspector

- **Problem:** sound list is not linked to animations/abilities.
- **Findings:** F-12 (live endpoint separate), audio gaps in 18.
- **Solution:** show which clips/abilities use an event, timing, attenuation, variants; preserve export links.
- **Complexity:** M.
- **Tests:** animation sound timing under repeat/rate.
- **Priority:** P1.

## R-15 — Per-segment montage layout

- **Problem:** composed clip loses per-segment structure.
- **Findings:** F-05/06 earlier audit.
- **Solution:** export segment clips or Blender NLA strips with source timing/slots; keep composed clip optional.
- **Complexity:** L.
- **Priority:** P2.

## R-16 — Cache/versioning hardening

- **Problem:** coarse invalidation, no visible state.
- **Findings:** F-14.
- **Solution:** per-package timestamp/hash, atomic snapshots, cache stats, rebuild, corruption recovery, incremental
  game-update rescan.
- **Complexity:** M.
- **Tests:** forced invalidation, stale size, partial patch, concurrent read.
- **Priority:** P2 (foundation before scale).

## R-17 — Full regression and benchmark suite

- **Problem:** full 7,186-export and Ascent reload not re-run.
- **Findings:** F-07.
- **Solution:** reproducible commands, recorded counts/timings/peak memory/output size; CI or manual release gate.
- **Complexity:** M.
- **Acceptance:** all prior numbers reproduced or explained.
- **Priority:** P2 immediate before release.

## R-18 — Future Unreal readiness

- **Problem:** Blender-specific choices may lose source information needed later.
- **Findings:** F-16 and future-readiness doc.
- **Solution:** preserve source identity, dependencies, animation slots, material parameters, coordinates and
  provenance in the manifest; do not build a generic destination framework yet.
- **Complexity:** S-M.
- **Priority:** P2.

## Recommended sequence

1. R-01/R-02: complete, visible discovery.
2. R-03: evidence-based compatibility.
3. R-04/R-05: trustworthy UI/preview.
4. R-06/R-07: regression/security gates.
5. R-08: unified animation library.
6. R-09/R-10/R-12/R-13/R-14: expose remaining source data.
7. R-11/R-15/R-16/R-17: deeper reconstruction, caching, validation.
8. R-18: preserve future destination options.

## Migration safeguards

- Keep the old path scan as a fallback until the metadata index is proven.
- Never overwrite user Blender files; import into the current file and validate.
- Keep source paths/versions in every manifest and Action.
- Add tests before changing pairing/filtering.
- Do not remove existing UI fields without a replacement.
