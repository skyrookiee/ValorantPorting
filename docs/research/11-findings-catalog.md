# Consolidated findings catalog

This is the canonical finding list for the deep audit. Findings from the earlier platform audit are repeated only
where the deep research changed their status or evidence. Severity is about user-visible correctness, trust and
maintainability, not only crash risk.

Status legend: **open**, **mitigated**, **resolved**, **blocked**, **verification gap**.

## Summary

| ID | Severity | Subsystem | Finding | Status |
|---|---|---|---|---|
| F-01 | High | Security/supply chain | Transitive ImageSharp 3.1.12 advisory is blocked by CUE4Parse-Conversion pin/license | blocked |
| F-02 | High | Animation discovery | 104 animation assets were invisible to the `/anim` path scan | mitigated |
| F-03 | High | Animation compatibility | Explicit agent/weapon slot maps were unused; pairing is name-based | partial |
| F-04 | High | UI/catalog | Tabs expose only a fraction of 101 primary types and source relationships | open |
| F-05 | High | Blender workflow | Bulk synchronized animation selection/Action library is missing in the UI | partial (headless proof) |
| F-06 | High | QA | No automated Blender regression job; tests are manual | mitigated (local tests) |
| F-07 | High | Verification | Full 7,186-export and full Ascent reload were not re-run after recent changes | verification gap |
| F-08 | Medium | Maps | Map tab is a flat list; no sublevel/actor/animated-prop inspector | open |
| F-09 | Medium | Maps/VFX | Environmental animations are indexed but not exported | open |
| F-10 | Medium | Effects | Effect-only abilities/finishers and most VFX are not discoverable in the UI | open |
| F-11 | Medium | Blender | Gun-only preview sits at the rest socket (1.1 m from the hand) until an idle is applied | open |
| F-12 | Medium | Live mode | Live manifest endpoint failed DNS; no fallback to local manifest | open |
| F-13 | Medium | Build quality | 590 unique warnings, dominated by nullability and advisory lines | open |
| F-14 | Medium | Cache/update | Index state is not visible; cache invalidation is coarse | open |
| F-15 | Medium | Fidelity | Material/texture/map visual fidelity has only sampled, not numerical, validation | open |
| F-16 | Medium | Upstream | 136-commit divergence has no merge/regression policy | open |
| F-17 | Medium | UI metadata | Agent/weapon/buddy/flex source metadata is only partially surfaced | mitigated |
| F-18 | Low | Tests | `test_scene_reuse.py` assumes an FP armature and fails on a TP scene | open |
| F-19 | Low | Architecture | Three package-header scanners duplicate logic | open |
| F-20 | Low | Harness | Some diagnostics still use hardcoded filters/paths | mitigated |

## Detailed findings

### F-01 — Transitive ImageSharp advisory remains

- **Severity:** High (advisory); practical exposure medium for trusted game paks.
- **Category:** security, supply chain, texture decode.
- **Subsystem:** `ValorantPorting.csproj`, `CUE4Parse-Conversion`.
- **Evidence:** `dotnet list ValorantPorting/ValorantPorting.csproj package --vulnerable --include-transitive` shows
  only `SixLabors.ImageSharp 3.1.12` high. DotNetZip and RestSharp advisories were removed. The 3.2.x build fails with
  `No Six Labors license found`.
- **Description:** CUE4Parse-Conversion pins ImageSharp to exactly `[3.1.12]`; the patched 3.2.x line requires a
  commercial license. The app cannot locally upgrade without a licensed build or an upstream change.
- **Impact:** a malicious custom-provider image could trigger a known decode advisory; the main game pak is trusted.
- **Root cause:** upstream dependency pin and license gate.
- **Recommendation:** update/fork CUE4Parse-Conversion to ImageSharp 4.x, or use a licensed 3.2.x build. Keep the
  advisory check visible in CI; document the exception until fixed.
- **Alternatives:** replace the texture decode path; accept a documented exception.
- **Complexity:** M.
- **Dependencies:** upstream CUE4Parse-Conversion; texture regression tests.
- **Tests:** `dotnet list package --vulnerable` clean; texture export of a skin with alpha/emissive/mips.
- **Acceptance:** no high/critical advisory in the shipped app, or a signed exception with compensating controls.
- **Confidence:** high (direct build/tool output).
- **Status:** blocked.

### F-02 — Animations outside `/anim` were undiscovered

- **Severity:** High.
- **Category:** discovery, animation inventory.
- **Subsystem:** `AnimationCatalog`, new `AnimationIndex`, UI Animations tab.
- **Evidence:** `animindex` found 21,886 class-indexed animation assets vs 22,823 path-catalog entries; union 22,927;
  **104** assets only in the class index. Examples: `NPE_Hunter_S0_*`, finisher VFX montages, attachment montages,
  skin-specific gun montages, buddy/totem clips, `SwitchRoom_0_SwitchBox_Anim`.
- **Description:** the path scan (`/anim` + finisher regex) missed animation assets stored in non-`/anim` folders.
- **Impact:** hidden clips, incomplete weapon/skin/finisher animation sets, missing environmental animations.
- **Root cause:** discovery based on directory/name heuristics rather than export class.
- **Recommendation:** make the class index authoritative for animation discovery; prebuild/cache it; show indexing
  state/refresh in the UI. Use path scan only as a fast fallback.
- **Alternatives:** broader name patterns (fragile); full class scan at startup (too slow).
- **Complexity:** M (index added; UI refresh still needed).
- **Dependencies:** `AnimationIndex`, game-update stamp.
- **Tests:** `animindex` reports 104 missing; after UI rebuild, the list count equals the union and contains examples.
- **Acceptance:** no class-indexed animation is absent from the catalog after indexing completes; UI exposes progress.
- **Confidence:** high.
- **Status:** mitigated (class index and app cache path added; refresh UX open).

### F-03 — Explicit animation slot maps are not authoritative

- **Severity:** High.
- **Category:** animation compatibility, agent/weapon synchronization.
- **Subsystem:** `AnimationRelationships` (new), `AnimationPairs`, `AnimationFilterOption`, scene workflow.
- **Evidence:** 30 agents expose 211 `AnimsFace3P`/`AnimsLowerBody3P` references; 20 weapon families expose 561
  `CharacterAnims*` references; only two literal `None`. No pre-audit C# code referenced these properties. The new
  resolver, filter and selected-clip context validate 0 missing references.
- **Description:** the app still uses filename-based pairing for many paths; explicit source maps are shown in the UI
  and used by the new scene filter, but not yet by all pairing/compatibility logic.
- **Impact:** incorrect or missing pairings; face/glide/rope and alt-mode slots are not consistently used.
- **Root cause:** historical name-heuristic implementation; source maps not parsed.
- **Recommendation:** make `AnimationRelationships` the first authority; use naming only when maps are absent; expose
  confidence labels (explicit/shared/name-only/unknown/retarget).
- **Alternatives:** keep name heuristics with a manual override.
- **Complexity:** M-L.
- **Dependencies:** `AnimationRelationships`, skeleton identity, test fixtures.
- **Tests:** slot-by-slot audit of 20 families/30 agents; pairings report explicit evidence; no missing non-null slot.
- **Acceptance:** every explicit slot is represented or explicitly reported; name-only pairings are labeled.
- **Confidence:** high.
- **Status:** partial (resolver + filter + detail context implemented; pairing authority open).

### F-04 — Tabs expose only a fraction of the source catalog

- **Severity:** High.
- **Category:** UI/catalog completeness.
- **Subsystem:** `AssetHandlerViewModel`, `MainView.xaml`, `MainViewModel`.
- **Evidence:** 101 primary types; UI directly gates 4 (`CharacterDataAsset`, `EquippableSkinDataAsset`,
  `EquippableCharmDataAsset`, `TotemDataAsset`) plus specialized animations/maps/sounds/finishers. No attachments,
  chroma/level, buddy-level, player-card, spray, title, theme, map-sublevel, VFX, material or texture browser.
- **Description:** the app is a catalog browser for a subset, not a complete source browser.
- **Impact:** users cannot discover or inspect large categories of recoverable data; some assets are exportable but
  invisible.
- **Root cause:** incremental UI growth around the first use cases.
- **Recommendation:** add details/inspector panels and first-class browsers for attachments, chroma/levels, buddy
  levels, map sublevels, VFX metadata and material/texture metadata.
- **Complexity:** L across tabs; can be split.
- **Dependencies:** metadata index, relationship resolver.
- **Tests:** source count vs loaded count per tab; every primary type has a defined destination (tab/details/metadata).
- **Acceptance:** no primary type is silently dropped; every tab has a details view and a source count.
- **Confidence:** high.
- **Status:** open (source paths and some metadata added; browsers missing).

### F-05 — Bulk synchronized animation workflow is only headless

- **Severity:** High.
- **Subsystem:** Animations tab, scene builder, Blender add-on.
- **Evidence:** `animset` produces synchronized FP/TP/gun bundles; a 4-step scene imported 5 Actions on 5 armatures,
  all persisted after save/reopen. The app UI still applies one animation at a time (or a scene with one animation per
  target).
- **Description:** the add-on can hold multiple Actions, but the UI does not let users select many clips/categories,
  review compatibility, or build a reusable Action library.
- **Impact:** repetitive manual work; no scalable way to produce a usable animation library.
- **Root cause:** UI is built around a single selected animation and a single scene bar.
- **Recommendation:** add multi-select/category selection, a compatibility report using explicit slots, and one
  “export set” path that writes multiple Actions and optional perspective scenes.
- **Complexity:** L.
- **Dependencies:** F-03 resolver, Blender multi-action test, shared-data model.
- **Tests:** select Reload + Equip + Fire for Wushu/AK; one export; reopen; all Actions present and independently
  selectable; no duplicate armatures.
- **Acceptance:** at least 3 actions in one project, all persistent, source metadata on each Action.
- **Confidence:** high for headless feasibility; UI unverified.
- **Status:** partial (headless proof and test exist).

### F-06 — Blender regression suite is manual

- **Severity:** High.
- **Subsystem:** `tests/blender`, CI.
- **Evidence:** action persistence, multi-action, LODs, markers, sockets and scene reuse all pass locally, but CI
  only builds the app/harness and checks Python syntax. No Blender runner.
- **Impact:** regressions in the most expensive-to-validate subsystem can reach users.
- **Root cause:** Blender is not available on the standard CI runner.
- **Recommendation:** add a self-hosted/scheduled Windows runner with Blender 5.2, fixtures and the six tests.
- **Complexity:** M.
- **Dependencies:** Blender install, test fixtures, artifact storage.
- **Tests:** all Blender tests run on push/nightly; failures block release.
- **Acceptance:** green Blender job on the release commit.
- **Confidence:** high.
- **Status:** mitigated locally; CI open.

### F-07 — Full regression baseline was not re-run

- **Severity:** High (verification gap, not known defect).
- **Subsystem:** export audit, native map.
- **Evidence:** prior runs recorded 1,443 skins / 7,186 exports / 0 failures and full Ascent 3,965 actors / 6,136
  instances. This pass added animation index/resolver/UI changes but did not repeat those long runs.
- **Impact:** cannot claim the latest HEAD preserves all prior results.
- **Root cause:** long-running validations are manual and expensive.
- **Recommendation:** re-run `exportaudit`, full Ascent native export/import/reload and Wushu montage after the
  current changes; record counts/timings.
- **Complexity:** M (runtime), S (process).
- **Dependencies:** local paks, UE project, plugin build.
- **Tests:** existing commands; fidelity/coverage reports.
- **Acceptance:** prior counts reproduced or differences explained.
- **Confidence:** high that the gap exists.
- **Status:** verification gap.

### F-08 — Map tab has no inspector

- **Severity:** Medium.
- **Subsystem:** Maps tab, `MapItem`, `MapExport`, `UnrealMapExport`.
- **Evidence:** 927 `.umap` packages, 28 map data assets, 27 named maps; Ascent alone has 43 sublevels, 3,965 actors,
  6,136 instances, 148 lights. UI shows name/export buttons only.
- **Impact:** users cannot inspect sublevels, actor/component counts, missing/unsupported components, animated props
  or material/lighting coverage before/after export.
- **Recommendation:** add a map inspector with level tree, counts, unsupported list, animated prop list and optional
  sublevel selection.
- **Complexity:** M.
- **Dependencies:** world DTO, map manifest, metadata index.
- **Tests:** Ascent shows 43 sublevels, 3,965 actors and 6,136 instances; selection filters export.
- **Acceptance:** inspector counts match the map manifest; unsupported components are listed.
- **Confidence:** high.
- **Status:** open.

### F-09 — Environmental animations are not exported

- **Severity:** Medium.
- **Subsystem:** native map export, Blender map import.
- **Evidence:** class index finds `SwitchRoom_0_SwitchBox_Anim` and other environmental animations; map export treats
  props as static meshes and never attaches animation.
- **Impact:** doors/props are static in Blender; source animation data is lost from the map reconstruction.
- **Recommendation:** discover animated components via `AnimClass`/SkeletalMeshComponent/LevelSequence, export their
  clips as Actions and attach them to the corresponding prop objects.
- **Complexity:** M-L.
- **Dependencies:** map inspector, animation export.
- **Tests:** import Ascent SwitchRoom prop with its action; verify playback.
- **Acceptance:** at least one representative environmental animation imports and persists.
- **Confidence:** medium (asset exists; export path unvalidated).
- **Status:** open.

### F-10 — Effect-only abilities/finishers are invisible

- **Severity:** Medium.
- **Subsystem:** Abilities/Finishers tabs, VFX.
- **Evidence:** 18,092 ParticleSystem assets; 61 finisher source folders; UI filters to models and hides effect-only
  entries (e.g. smokes/walls/fire, particle-only finishers).
- **Impact:** users cannot discover supporting effects, textures, audio or source paths.
- **Recommendation:** add a metadata-only VFX/effect browser; mark reconstruction as metadata-only, not failed.
- **Complexity:** M.
- **Dependencies:** effect metadata extraction, material/texture references.
- **Tests:** effect-only ability/finisher appears with source path and linked assets.
- **Acceptance:** no effect-only asset is silently absent; no fake visual parity claim.
- **Confidence:** high.
- **Status:** open.

### F-11 — Gun-only preview is detached until idle

- **Severity:** Medium.
- **Subsystem:** Blender add-on attachment, preview workflow.
- **Evidence:** `VP_WEAPON_CONTACT` reports 1.09–1.13 m before animation and 0.03–0.20 m after idle/reload. The gun is
  on `R_WeaponPoint`; the rest pose does not hold it.
- **Impact:** sending a gun without an animation can look broken.
- **Recommendation:** apply a base idle pose after attach, or add “Align to idle” and document the behavior.
- **Complexity:** S.
- **Dependencies:** add-on, source idle slot (`IdleBaseAnimSlot1P`).
- **Tests:** send gun alone; contact <0.25 m; no duplicated action.
- **Acceptance:** gun-only preview is visually held.
- **Confidence:** high.
- **Status:** open.

### F-12 — Live mode depends on one endpoint

- **Severity:** Medium.
- **Subsystem:** `ValorantApiEndpoint`, startup.
- **Evidence:** `manifestprobe` failed DNS for `fmodel.fortnite-api.com`; local mode works; error message improved.
- **Impact:** live mode cannot start when the endpoint is down/renamed.
- **Recommendation:** fall back to local paks/manifest; surface endpoint status.
- **Complexity:** M.
- **Dependencies:** Riot manifest/endpoint ownership.
- **Tests:** probe success; simulated DNS failure yields clear fallback.
- **Acceptance:** live mode degrades gracefully.
- **Confidence:** high.
- **Status:** open.

### F-13 — Warning debt

- **Severity:** Medium.
- **Subsystem:** app code quality.
- **Evidence:** 590 unique warnings: 280 CS8618, 122 CS8600, 30 CS8602, 24 CS8604, 20 CS8625, 16 NU1903, 16 CS0649,
  12 CS8601/8603/0108, 10 CS0618, 8 NU1902, etc.
- **Impact:** null-reference risk on unusual assets; new warnings hidden by noise.
- **Recommendation:** warnings-as-errors for new code; fix models/export paths first.
- **Complexity:** M.
- **Tests:** warning count trend; no new warnings.
- **Status:** open.

### F-14 — Cache state/invalidation is coarse

- **Severity:** Medium.
- **Subsystem:** `AssetIndex`, `AnimationIndex`, UI.
- **Evidence:** stamps use schema/app version/game update/provider file count; per-package reuse checks file size.
  The UI does not show index age/state; a background build requires a restart to include new entries.
- **Impact:** stale/missed entries; users cannot tell whether the list is complete.
- **Recommendation:** one metadata index, per-file timestamp/hash, atomic snapshots, visible state/rebuild, cache stats.
- **Complexity:** M.
- **Tests:** forced game-update invalidation; stale-size synthetic test; UI refresh.
- **Status:** open.

### F-15 — Material/texture/map fidelity is sampled

- **Severity:** Medium.
- **Subsystem:** materials/textures/maps.
- **Evidence:** fidelity reports and probes exist; this pass did not perform pixel/parameter/render comparisons.
  Materials use portable PBR masters; static switches are preserved but not fully branched; map lighting is
  reconstructed, not baked lightmaps.
- **Impact:** unknown numerical/visual deviation; no basis for 1:1 claims.
- **Recommendation:** build controlled comparison fixtures for representative skins/maps; classify fidelity.
- **Complexity:** L.
- **Dependencies:** Blender render setup, source parameter dumps.
- **Tests:** parameter comparison, texture channel/pixel comparison, reference renders.
- **Status:** open.

### F-16 — Large upstream divergence without merge policy

- **Severity:** Medium.
- **Subsystem:** repository/release.
- **Evidence:** 136 commits ahead, 139 files, +22,518/-368; upstream archived/less active.
- **Impact:** future upstream changes conflict; no defined fork baseline.
- **Recommendation:** record baseline per release; regression gate; document fork-only features.
- **Complexity:** S.
- **Status:** open.

### F-17 — Source metadata partially surfaced

- **Severity:** Medium (was higher before the UI additions).
- **Subsystem:** details panels.
- **Evidence:** source paths, roles, theme/tier, explicit slots, buddy levels, flex totem added. Attachments,
  chroma/level lists, buddy levels as selectable items, map sublevels and material/texture details remain absent.
- **Status:** mitigated.

### F-18 — Scene reuse test is FP-specific

- **Severity:** Low.
- **Subsystem:** tests.
- **Evidence:** `test_scene_reuse.py` selects an `FP_` armature; a TP scene fails with “gun is not attached”. The
  production attachment is on the TP agent; the test selector is wrong.
- **Recommendation:** choose the armature from the scene target.
- **Status:** open (test-only).

### F-19 — Duplicate package-header scanners

- **Severity:** Low.
- **Subsystem:** `AssetIndex`, `AnimationIndex`, harness `classscan`.
- **Evidence:** three separate header scans with similar package/export iteration.
- **Recommendation:** one `MetadataIndex` with views.
- **Status:** open.

### F-20 — Harness filters/paths still partly hardcoded

- **Severity:** Low.
- **Subsystem:** `tests/export`.
- **Evidence:** many probes default to Wushu/AK paths; `animset` uses a fixed matrix fixture; classscan filter defaults.
- **Recommendation:** keep defaults but document them; derive from catalogs/args where practical.
- **Status:** mitigated (env vars for paks/output added).
