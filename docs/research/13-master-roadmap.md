# Master roadmap and implementation specifications

This roadmap turns the audit findings into independently actionable tasks. It is Blender-first. Unreal export
remains deferred. No source code was changed in the documentation pass that produced this file.

Task IDs are stable and intended for later implementation agents.

## Priority summary

| Priority | Tasks |
|---|---|
| P0 | R-01 metadata index; R-02 animation index UI; R-03 resolver authority; R-04 tab inspectors; R-05 gun idle; R-06 Blender CI; R-07 ImageSharp; R-19 ability catalog; R-20 ability/melee animation scope; R-26 Blender delivery status; R-29 per-perspective gun |
| P1 | R-08 bulk animations/Action library; R-09 attachments/chroma/level; R-10 map inspector; R-11 map animations; R-12 VFX/effect-only; R-13 material/texture inspector; R-14 audio relationships; R-21 melee family; R-22 attachment browser; R-23 pak-native metadata; R-24 per-level overrides; R-25 buddy/flex sets |
| P2 | R-15 per-segment montage; R-16 cache/versioning hardening; R-17 full regression/benchmarks; R-18 Unreal readiness; R-27 map baked lighting; R-28 source fallback |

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
2. R-03/R-19/R-20: evidence-based compatibility, ability catalog and animation scope.
3. R-04/R-05/R-26: trustworthy UI/preview/delivery status.
4. R-06/R-07: regression/security gates.
5. R-08: unified animation library.
6. R-09/R-21/R-22/R-23/R-24/R-25: expose melee, attachments, pak metadata, overrides, buddy/flex sets.
7. R-10/R-12/R-13/R-14/R-27: expose maps, VFX, materials, audio, baked lighting.
8. R-11/R-15/R-16/R-17/R-28: deeper reconstruction, caching, validation, fallback.
9. R-18: preserve future destination options.

## Migration safeguards

- Keep the old path scan as a fallback until the metadata index is proven.
- Never overwrite user Blender files; import into the current file and validate.
- Keep source paths/versions in every manifest and Action.
- Add tests before changing pairing/filtering.
- Do not remove existing UI fields without a replacement.

## Second-pass tasks (R-19–R-28)

### R-19 — Ability catalog from primary assets and UIData

- **Problem:** the Abilities tab lists 100 model files; the source has **178 `AbilityPrimaryAsset_*` path objects / 169 classes / 130 roots**, 123 `UIData`, 174 tuning DataTables, 2,098 explicit slots and **69/130 roots without a model**.
- **Findings:** F-21, F-25.
- **Solution:** enumerate `AbilityPrimaryAsset_*`; group by root; load `Equippable` + `UIData`; classify `model`/`effect-only`/`script-spawned`/`unknown`; show slot, owner agent, description, icon, UUID, source path, DataTables, animations, VFX/audio.
- **Affected:** new `AbilityCatalog`; `MainViewModel.BuildAbilityList`; `AbilityItem`; `MainView.xaml`.
- **Benefit:** complete ability discovery; no silent effect-only omissions.
- **Complexity:** M.
- **Dependencies:** UIData resolver, ability slot audit.
- **Tests:** 178 rows / 130 roots; 61 model roots; 69 effect-only; 2,098 slots; agent link resolves.
- **Acceptance:** every primary asset is represented; effect-only is labeled; no duplicate folder/model row.
- **Priority:** P0.

### R-20 — Ability and melee animation scope

- **Problem:** ability filter accepts only AB/ABTP/ABCS; melee filter accepts only EQ/GN; most folder clips use FP_/TP_.
- **Findings:** F-22.
- **Solution:** scope by selected asset folder + explicit maps; use prefixes only as view labels; add “all clips in folder” and “explicit slots only” options.
- **Affected:** `AnimationFilterOption.Parse`, `MainViewModel.AnimationMatchesFilter`, Animations tab.
- **Benefit:** correct ability/melee animation sets.
- **Complexity:** S-M.
- **Dependencies:** R-19, R-03.
- **Tests:** Wushu E folder count; Melee Nexus FP/TP/EQ clips; no agent/gun regressions.
- **Acceptance:** every clip under the folder is visible or explicitly filtered with a reason.
- **Priority:** P0.

### R-21 — Melee family and slot audit

- **Problem:** 180 melee skins / 296 levels / 442 chromas are outside `WeaponFamilies` and `weaponaudit`; all 180 expose 29 slots (5,220 refs, 0 missing).
- **Findings:** F-23.
- **Solution:** add a melee family; reuse `AnimationRelationships.ForWeapon`; audit every melee skin; add melee path/variant support to UI and pairing.
- **Affected:** `AssetCatalog.WeaponFamilies`, `weaponaudit`, `AnimationPairs`, weapon UI.
- **Benefit:** melee becomes first-class; complete slot coverage.
- **Complexity:** M.
- **Dependencies:** R-20.
- **Tests:** 180/180 skins; 29 slots each; 5,220 refs; 0 missing; representative export.
- **Acceptance:** no melee skin is excluded; every non-null slot is reported.
- **Priority:** P1.

### R-22 — Attachment browser

- **Problem:** 11,929 attachment packages / 15 data assets / 3,816 textures / 139+92 animations; no browser.
- **Findings:** F-24.
- **Solution:** list 15 attachment data assets + skin-line variants; show slot, forced/default, per-skin/chroma overrides, models, animations, FX, source path.
- **Affected:** new attachment catalog; `AssetCatalog`; `MainView.xaml`; export settings.
- **Benefit:** discoverability, correct attachment selection.
- **Complexity:** M.
- **Dependencies:** skin/chroma override parser.
- **Tests:** every override resolves; selected attachment used on export.
- **Acceptance:** all 15 assets and every override reachable.
- **Priority:** P1.

### R-23 — Pak-native display metadata

- **Problem:** names/groups depend on valorant-api + cache; UIData has names/descriptions/icons/map transforms.
- **Findings:** F-25, F-30.
- **Solution:** UIData-first resolver for agents, skins, chromas, abilities, buddies, flexes, maps; API overlay optional; pak path fallback for groups.
- **Affected:** `ValorantNames`, `AssetHandlerViewModel`, `AbilityItem`, `MapItem`.
- **Benefit:** offline correctness; fewer external dependencies.
- **Complexity:** M.
- **Dependencies:** UIData field mapping per type.
- **Tests:** no network/no cache; all tabs show names/icons.
- **Acceptance:** every tab has a pak-native fallback.
- **Priority:** P1.

### R-24 — Per-level and per-chroma override inspector

- **Problem:** 1,599 levels carry effect overrides, 1,471 model-viewer FX, 1,883 videos, 556 bullets, 537 shells and 593 buddy mounts; 943 chromas override attachments. These are unread/unshown.
- **Findings:** F-26.
- **Solution:** parse and display all non-null overrides; classify exportable/metadata-only; include in manifest.
- **Affected:** `ExportHelpers`, weapon detail model, `MainView.xaml`.
- **Benefit:** fidelity and provenance.
- **Complexity:** M.
- **Dependencies:** R-09.
- **Tests:** AK Lv1–Lv4 / v1–v3; every override displayed.
- **Acceptance:** no silent override; export records selected variant.
- **Priority:** P1.

### R-25 — Buddy and flex animation sets

- **Problem:** 238 buddy animation refs, 42 idle FX, 30 fire FX and 8 flexes with 39 explicit slots are not grouped/exported.
- **Findings:** F-27.
- **Solution:** read `CharmAnimation`/FXC and totem `CharacterAnims*`; show/export the set; attach to the correct socket/hold.
- **Affected:** `ExportHelpers`, add-on, Buddies/Flexes tabs.
- **Benefit:** animated buddies/flexes; source relationships visible.
- **Complexity:** S-M.
- **Dependencies:** R-03.
- **Tests:** Afterglow idle; Airhorn equip/idle; 238 buddy refs / 39 flex slots.
- **Acceptance:** one buddy and one flex export with animation + FX metadata.
- **Priority:** P1.

### R-26 — Blender delivery status protocol

- **Problem:** UDP send has no ack; UI reports “Sent” as success.
- **Findings:** F-28, F-31, F-33.
- **Solution:** message IDs, token, received/imported/failed acks, timeout, receipt counts, temp cleanup, UI status.
- **Affected:** `BlenderService`, add-on socket loop, `MainViewModel` logs.
- **Benefit:** trustworthy workflow; actionable failures.
- **Complexity:** M.
- **Dependencies:** add-on protocol version.
- **Tests:** closed Blender, broken import, partial import, success, temp cleanup.
- **Acceptance:** terminal state is imported/failed, never “Sent”.
- **Priority:** P0.

### R-27 — Map baked lighting and UIData inspector

- **Problem:** 40 Ascent `_BuiltData`, 25 `.ubulk`, map UIData and sublevels are unused.
- **Findings:** F-29.
- **Solution:** map inspector with UIData, 43-level tree, counts, unsupported list, animated props, baked-lighting classification; optional lightmap experiment.
- **Affected:** `MapExport`, `UnrealMapExport`, `MainViewModel.LoadMaps`, `MainView.xaml`.
- **Benefit:** map fidelity and discoverability.
- **Complexity:** M-L.
- **Dependencies:** R-10.
- **Tests:** Ascent 43 levels; UIData name/coords; BuiltData count; representative animated prop.
- **Acceptance:** inspector matches manifest; baked lighting status explicit.
- **Priority:** P2.

### R-28 — Source fallback and full regression

- **Problem:** first-run grouping depends on API; full 7,186-export/Ascent reload not re-run.
- **Findings:** F-30, F-07.
- **Solution:** pak path fallback for groups; re-run export audit and Ascent native reload; record counts/timings; add regression gate.
- **Affected:** `ValorantNames`, audit harness, release workflow.
- **Benefit:** offline correctness; release confidence.
- **Complexity:** S-M (process) + runtime.
- **Dependencies:** local paks/UE project.
- **Tests:** no-network start; full export audit; Ascent reload.
- **Acceptance:** prior counts reproduced or differences explained.
- **Priority:** P2.

### R-29 — Per-perspective gun armatures for synchronized scenes

- **Problem:** a fresh FP+TP scene uses one gun armature attached to FP; the TP reload action has no gun/magazine/sight motion (F-39).
- **Findings:** F-39.
- **Solution:** emit one gun armature per perspective (sharing mesh/material/skeleton data), or attach the gun to the active perspective; include the gun target in the scene step/manifest.
- **Affected:** `MainViewModel.Scene`, scene JSON, Blender add-on attachment, `test_animset_scene.py`.
- **Benefit:** complete TP and FP synchronized sets.
- **Complexity:** M.
- **Dependencies:** R-26, R-08.
- **Tests:** FP+TP Equip/Fire/Reload; both perspectives have gun tracks; save/reopen; no “no gun attached” warning.
- **Acceptance:** TP reload moves gun/magazine/sight; 8+ Actions persist.
- **Priority:** P0.
