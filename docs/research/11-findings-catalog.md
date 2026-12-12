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

### Second-pass findings (F-21–F-38)

| ID | Severity | Subsystem | Finding | Status |
|---|---|---|---|---|
| F-21 | High | Abilities | Ability tab is model-only: 178 primary assets / 130 roots, 69/130 roots and effect-only abilities absent | open |
| F-22 | High | Animation filters | Ability filter hides FP_/TP_ ability clips; melee filter hides FP_/TP_ melee clips | open |
| F-23 | High | Weapons/melee | 180 melee skins / 296 levels / 442 chromas / 5,220 explicit slots are outside the family audit | open |
| F-24 | High | Attachments | 11,929 attachment packages have no browser or dedicated audit | open |
| F-25 | Medium | UI metadata | Pak UIData names/descriptions/icons/map transforms are unused; API/cache is the name source | open |
| F-26 | Medium | Weapon fidelity | 1,599 level effect overrides, 1,471 model-viewer FX, 1,883 videos and other per-level fields are unread/unshown | open |
| F-27 | Medium | Buddies/flexes | 238 buddy animation refs, 42 idle FX, 30 fire FX and 39 flex slots are not grouped/exported | open |
| F-28 | High | Blender delivery | UDP send has no ack; UI reports “Sent” as success | open |
| F-29 | Medium | Maps | Map UIData, 915 sublevels, 853 `_BuiltData` and 585 `.ubulk` are not exposed/used | open |
| F-30 | Low | Discovery fallback | First-run gun list/agent names/maps depend on external API when cache is empty | open |
| F-31 | Medium | Security | Local UDP messages have no token and accept arbitrary `MessageFile` paths | open |
| F-32 | Medium | Update | Checksum verification is conditional on release digest | open |
| F-33 | Low | Reliability | Large-message temp files are not cleaned | open |
| F-34 | Low | Validation | Manifests are descriptive, not validated against files on disk | open |
| F-35 | Medium | Cache/UI | Index state/age invisible; new animation entries need restart | open |
| F-36 | Medium | Performance | Payload decode has no lazy-load contract; metadata is cheap, assets are not | open |
| F-37 | Medium | Blender | Repeated import/dedup growth is unmeasured; no incremental conflict policy | open |
| F-38 | Low | Benchmarks | Full class-scan peak memory and ability/totem CDO timing unmeasured | open |
| F-39 | High | Blender scene | One gun armature cannot serve FP and TP; the TP reload action lacks gun/magazine/sight motion | open |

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
- **Evidence:** 30 agents expose 211 `AnimsFace3P`/`AnimsLowerBody3P` references; 20 representative weapon
  families expose 561 `CharacterAnims*` refs; the third pass loaded all 1,443 skins and found **38,769 refs**
  (88 literal `None`, 150 `FP_NullAdd` placeholders, 0 other missing). No pre-audit C# code referenced these
  properties. The new resolver, filter and selected-clip context validate 0 missing references.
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
- **Evidence:** 18,092 ParticleSystem assets; 61 finisher folders, **34 with models / 27 effect-only**; **69/130
  ability roots without a model**; the UI filters to models and hides effect-only entries (e.g. smokes/walls/fire,
  particle-only finishers).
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

## Second-pass detailed findings

### F-21 — Ability tab is a model subset, not an ability catalog

- **Severity:** High.
- **Subsystem:** Abilities tab, `AssetCatalog`, `AbilityResolver`, `MainViewModel.BuildAbilityList`.
- **Evidence:** third pass loaded every primary asset: 178 `AbilityPrimaryAsset_*` path objects / 169 classes / 130
  roots; 123 UIData; 174 DataTables; 8,750 path-catalog animations (8,767 sequence+montage class assets); 109 roots
  with `CharacterAnims*` maps (2,098 root slots); 61 roots with a model, 69 without. The tab builds from
  `.../Ability_*/.../(Skelmesh|Staticmesh).uasset` only (`MainViewModel.cs:393-425`).
- **Description:** effect-only and script-spawned abilities are invisible; 178 primary assets are not listed.
- **Impact:** users cannot discover most ability data; the tab looks complete while omitting more than half the roots.
- **Root cause:** discovery by model file path rather than primary asset/UIData.
- **Recommendation:** list `AbilityPrimaryAsset_*`, mark model/effect-only status, link UIData and DataTables; keep
  the model selector for multi-part abilities.
- **Alternatives:** keep the model list and add a separate “effects” tab (less integrated).
- **Complexity:** M.
- **Dependencies:** UIData resolver, ability slot audit.
- **Tests:** 169 rows or explained omissions; 60 effect-only rows; no duplicate primary asset.
- **Acceptance:** every ability primary asset is represented; effect-only is labeled, not hidden.
- **Confidence:** high.
- **Status:** open.

### F-22 — Ability and melee animation filters exclude most source clips

- **Severity:** High.
- **Subsystem:** `AnimationFilterOption.Parse`, Animations tab.
- **Evidence:** ability filter accepts only `AB_`/`ABTP_`/`ABCS_` (`AnimationFilterOption.cs:57-58`); ability folders
  contain 5,876 `TP_` and 2,808 `FP_` files. Melee filter accepts only `EQ_`/`GN_` (`:66-70`); melee `/Anims/`
  contains 2,068 `FP_` and 286 `TP_` files.
- **Description:** selecting an ability or melee weapon hides the majority of its animations.
- **Impact:** users see an incomplete animation set and cannot pair FP/TP clips in context.
- **Root cause:** prefix whitelist instead of folder + explicit map scope.
- **Recommendation:** scope by asset folder and explicit `CharacterAnims*` maps; use prefixes only for labels.
- **Alternatives:** add more prefixes (fragile, still misses future naming).
- **Complexity:** S-M.
- **Dependencies:** ability/totem relationship resolver.
- **Tests:** select Wushu E, count all folder animations; select Melee Nexus, count FP/TP/EQ clips.
- **Acceptance:** every animation under the selected asset folder is visible or explicitly filtered with a reason.
- **Confidence:** high.
- **Status:** open.

### F-23 — Melee is outside the weapon-family audit

- **Severity:** High.
- **Subsystem:** `AssetCatalog.WeaponFamilies`, `weaponaudit`, weapon UI.
- **Evidence:** third pass loaded all 180 melee skins: 29 slots each, **5,220 refs**, 0 missing (2,520 1P / 2,340
  UB 3P / 360 LB 3P); 296 levels / 442 chromas. `WeaponFamilies` only accepts `Guns` paths
  (`AssetCatalog.cs:89-101`).
- **Description:** the 20-family / 561-slot gun audit excludes all melee; the UI treats melee as one "Knife" row.
- **Impact:** melee slot coverage is complete in the audit but absent from the product/UI model; variants are not
  first-class.
- **Root cause:** gun-path assumption in family grouping and audit.
- **Recommendation:** add a melee family with the same slot/variant model; audit all 180 skins.
- **Alternatives:** keep a single Knife family but audit every melee skin.
- **Complexity:** M.
- **Dependencies:** melee slot resolver, animation filter fix.
- **Tests:** 180 skins; representative slot counts; 0 missing.
- **Acceptance:** melee is first-class in the catalog and audit; no skin silently excluded.
- **Confidence:** high for the gap; full slot count unmeasured.
- **Status:** open.

### F-24 — Attachments have no browser

- **Severity:** High.
- **Subsystem:** Weapons tab, `ExportHelpers` attachment path.
- **Evidence:** 11,929 attachment packages / 15,118 assets / 3,816 textures / 2,914 MICs / 139 sequences / 92
  montages; registry has 15 normalized attachment data assets. `AttachmentOverrides` is used on export
  (`ExportHelpers.cs:242-399`) but not exposed.
- **Description:** attachments are silently applied; users cannot browse or inspect them.
- **Impact:** missing discoverability of a large family; no way to verify which attachment a skin uses.
- **Root cause:** attachment relationship handled only inside export.
- **Recommendation:** attachment list (15 entries + skin variants), slot/override details, animations/FX, source
  paths.
- **Alternatives:** show overrides inside each skin only (insufficient for 3,816 textures).
- **Complexity:** M.
- **Dependencies:** skin/chroma override parser.
- **Tests:** every override resolves; no duplicate attachment row.
- **Acceptance:** all 15 data assets and every skin/chroma override are reachable.
- **Confidence:** high.
- **Status:** open.

### F-25 — Pak-native UI metadata is unused

- **Severity:** Medium.
- **Subsystem:** `ValorantNames`, agent/skin/ability/map details.
- **Evidence:** `Wushu_UIData` has Description, portraits, tags, colors and an `Abilities` map; skin/chroma UIData
  has display names/icons/swatches; `Ascent_UIData` has name/description/coordinates/minimap transform. The app
  fetches names/groups from valorant-api and caches them (`ValorantNames.cs:45-118`).
- **Description:** the pak already contains most UI strings and images; the app depends on an external cache.
- **Impact:** offline first run shows technical names; missing/renamed API entries hide content.
- **Root cause:** historical API-first naming.
- **Recommendation:** make UIData the primary name/icon/description source; keep API as an optional enhancement.
- **Alternatives:** ship a static name table (stale, hardcoded).
- **Complexity:** M.
- **Dependencies:** UIData resolver per asset type.
- **Tests:** no network/no cache; names/icons still resolve from pak.
- **Acceptance:** every tab has a pak-native display name/icon fallback.
- **Confidence:** high.
- **Status:** open.

### F-26 — Per-level and per-chroma overrides are unread/unshown

- **Severity:** Medium.
- **Subsystem:** weapon export/UI.
- **Evidence:** `AK_Hellfire_Lv1_Skin_C` exposes `BulletMeshOverride`, `BulletMaterialOverride`, `Shell Casing`,
  `BuddyMount`, `EffectContainerOverrides`; `AK_Hellfire_v3` exposes `ModelViewerFXC`, `StreamedVideo`,
  `AttachmentOverrides`, `Uuid`. Third pass: 1,599 levels with effect overrides, 1,471 with model-viewer FXC, 1,883
  with video, 556 with bullet, 537 with shell, 593 with buddy mount; 943 chromas with attachment overrides, 983 with
  model-viewer FXC, 895 with video. C# references only `Weapon 1P`, magazine and material overrides.
- **Description:** level-specific bullets, shells, buddy mounts, FX and videos are ignored.
- **Impact:** visual fidelity and provenance gaps; users cannot inspect why a level differs.
- **Root cause:** exporter implemented the first visible mesh/material path only.
- **Recommendation:** parse and surface all level/chroma overrides; export or classify each.
- **Alternatives:** metadata-only listing first, export later.
- **Complexity:** M.
- **Dependencies:** weapon detail model.
- **Tests:** AK Lv1–Lv4 and v1–v3 override comparison.
- **Acceptance:** every non-null override is shown; exported or explicitly marked metadata-only.
- **Confidence:** high.
- **Status:** open.

### F-27 — Buddy/flex animation sets are not grouped or exported

- **Severity:** Medium.
- **Subsystem:** Buddies/Flexes tabs, export.
- **Evidence:** 929 buddies, 1 level each; 238 level animation refs, 42 idle FXC, 30 fire FXC, 921 charm meshes. 24
  flexes; 8 with explicit maps (39 slots), 282 path-catalog animations, 18 model-viewer FX, 5 inspect FX.
  `Gunbuddy_Attachment_Afterglow_C` has `Charm Animation`, `Idle FXC`, `Fire FXC`;
  `Equippable_Airhorn_Totem_C` has `CharacterAnims1P/UpperBody3P`.
- **Description:** only the model is exported; animations/FXC/sockets are not grouped.
- **Impact:** buddies/flexes look static; source animation data is undiscoverable.
- **Root cause:** model-first tab design.
- **Recommendation:** show the animation set and FX per buddy/flex; add to scene with the correct socket/hold.
- **Alternatives:** expose animations only in the global Animations tab (poor context).
- **Complexity:** S-M.
- **Dependencies:** explicit map resolver.
- **Tests:** Afterglow buddy idle; Airhorn flex equip/idle; Action persistence.
- **Acceptance:** at least one buddy and one flex export with animation + FX metadata.
- **Confidence:** high.
- **Status:** open.

### F-28 — Blender delivery has no acknowledgement

- **Severity:** High.
- **Subsystem:** `BlenderService`, UI logs.
- **Evidence:** `SendMessage` sends UDP chunks + `MessageFinished` (`BlenderService.cs:126-153`); no receive/ack;
  `PingServer` exists but is unused; callers log “Sent” (`MainViewModel.cs:445/1224`, `Scene.cs:554`).
- **Description:** transmission is treated as success.
- **Impact:** users believe an import succeeded when Blender was closed or the import failed.
- **Root cause:** one-way UDP protocol.
- **Recommendation:** message IDs, received/imported/failed acks, timeout, receipt counts, temp-file cleanup.
- **Alternatives:** file-based command queue with a status file.
- **Complexity:** M.
- **Dependencies:** add-on protocol versioning.
- **Tests:** closed Blender, broken import, partial import, success.
- **Acceptance:** UI never says “Sent” as the terminal state; it shows imported/failed.
- **Confidence:** high.
- **Status:** open.

### F-29 — Map UIData, sublevels and baked lighting are not exposed

- **Severity:** Medium.
- **Subsystem:** Maps tab, `MapExport`, `UnrealMapExport`.
- **Evidence:** 28 map assets; **915 `.umap`, 853 `_BuiltData`, 585 `.ubulk`** under their folders; Ascent alone has
  43/40/25. `Ascent_UIData_C` has name, tactical description, coordinates, icons and minimap transform; no code
  references `BuiltData`/`LightMap`/`MapToModeTags`.
- **Description:** the map tab is a flat name/export list; source structure/lighting is unused.
- **Impact:** users cannot inspect sublevels, animated props, unsupported components or lighting fidelity.
- **Root cause:** name-list-first map UI.
- **Recommendation:** map inspector with level tree, counts, UIData, unsupported list, animated props and baked
  lighting classification.
- **Alternatives:** metadata-only inspector first; native lighting later.
- **Complexity:** M-L.
- **Dependencies:** world DTO, map manifest.
- **Tests:** Ascent 43 levels; UIData name/coords; BuiltData count.
- **Acceptance:** inspector matches manifest; baked lighting status is explicit.
- **Confidence:** high.
- **Status:** open.

### F-30 — First-run catalog grouping depends on the external name API

- **Severity:** Low.
- **Subsystem:** `ValorantNames`.
- **Evidence:** `GunList`, agent names and map names are built from valorant-api JSON with a cache fallback
  (`ValorantNames.cs:45-118`); if neither network nor cache exists, the sidebar is empty and animations show
  codenames.
- **Description:** pak paths contain enough information to group guns/melee/agents even without display names.
- **Impact:** degraded first run offline; no hardcoded fallback for groups.
- **Root cause:** API-first naming/catalog.
- **Recommendation:** derive technical groups from pak paths/primary assets; overlay API/UIData names when
  available.
- **Complexity:** S-M.
- **Tests:** delete cache, disable network, open tabs.
- **Acceptance:** weapon/agent/map groups still populate with technical names.
- **Confidence:** high.
- **Status:** open.

### F-31 — Local UDP messages are unauthenticated

- **Severity:** Medium.
- **Subsystem:** Blender add-on socket, `BlenderSelectionListener`.
- **Evidence:** add-on binds `localhost:24283`, reads JSON and `MessageFile` paths; app listens on 24284; no
  token/signature/origin check.
- **Description:** any local process can trigger imports or path reads.
- **Impact:** local denial of service/unexpected file access; not remote code execution.
- **Root cause:** trusted-local design.
- **Recommendation:** session token, path allowlist, size/import caps, explicit 127.0.0.1 bind.
- **Complexity:** S-M.
- **Tests:** missing token, out-of-root file, oversized message.
- **Acceptance:** invalid messages rejected with a reason.
- **Confidence:** high.
- **Status:** open.

### F-32 — Update checksum verification is conditional

- **Severity:** Medium.
- **Subsystem:** `UpdateService`.
- **Evidence:** `if (asset.Sha256 != null && !Sha256Of(file).Equals(...))` (`UpdateService.cs:104`).
- **Description:** releases without a digest install without verification.
- **Impact:** supply-chain integrity depends on GitHub always providing a digest.
- **Root cause:** backward compatibility with older releases.
- **Recommendation:** require a digest; refuse unsigned releases; sign binaries.
- **Complexity:** S.
- **Tests:** release without digest; tampered digest.
- **Acceptance:** no install without checksum.
- **Confidence:** high.
- **Status:** open.

### F-33 — Large-message temp files are not cleaned

- **Severity:** Low.
- **Subsystem:** `BlenderService`, add-on.
- **Evidence:** messages >48 KB are written to `%TEMP%\ValorantPorting\message-<guid>.json`
  (`BlenderService.cs:135-148`); no delete after receipt.
- **Description:** repeated exports accumulate JSON files.
- **Impact:** disk clutter; stale data.
- **Recommendation:** delete after ack/timeout; cap retained files; log cleanup failures.
- **Complexity:** S.
- **Tests:** send 20 large messages; temp folder empty after terminal states.
- **Acceptance:** no orphan message files.
- **Confidence:** high.
- **Status:** open.

### F-34 — Manifests are not validated against files

- **Severity:** Low.
- **Subsystem:** `ExportManifest`, coverage.
- **Evidence:** manifest/fidelity reports describe parts/materials/textures/animations; no `File.Exists`/hash check
  in `ExportManifest.cs`.
- **Description:** a manifest can claim output that failed to write.
- **Impact:** provenance/reproducibility risk.
- **Recommendation:** validate file existence/size/hash before marking an export complete; record missing files.
- **Complexity:** S-M.
- **Tests:** delete one output file; manifest reports it.
- **Acceptance:** manifest status matches disk.
- **Confidence:** high.
- **Status:** open.

### F-35 — Index state/age is invisible

- **Severity:** Medium.
- **Subsystem:** `AssetIndex`, `AnimationIndex`, UI.
- **Evidence:** background build; restart needed for new animation entries; no state/age/count UI.
- **Description:** users cannot tell whether a list is complete.
- **Impact:** stale/missed entries; confusing “missing” assets.
- **Recommendation:** visible state/count/age, rebuild button, live refresh.
- **Complexity:** S-M.
- **Tests:** cold build, completion refresh, selection preserved.
- **Acceptance:** UI shows path-only/building/complete and refreshes without restart.
- **Confidence:** high.
- **Status:** open.

### F-36 — No lazy-load contract for payloads

- **Severity:** Medium.
- **Subsystem:** tabs/catalogs.
- **Evidence:** metadata is cheap (1,443 CDOs in 5.31 s) but payloads are heavy (3,816 attachment textures, 8,767
  ability animations, 10,805-file map).
- **Description:** tabs risk eager loading or blocking on decode.
- **Impact:** memory/time spikes; poor scaling.
- **Recommendation:** metadata-first tabs; decode on selection/export; virtualize lists; show counts.
- **Complexity:** M.
- **Tests:** tab open with 22,927 animations; memory/time.
- **Acceptance:** tab open under 500 ms; no payload decode until requested.
- **Confidence:** high.
- **Status:** open.

### F-37 — Incremental import/dedup is unmeasured

- **Severity:** Medium.
- **Subsystem:** Blender add-on/project.
- **Evidence:** scene reuse works for 5 armatures; no test for 50 Actions, repeated imports or user-modified assets;
  no conflict policy.
- **Description:** project growth and overwrite safety are unknown.
- **Impact:** duplicate data or lost user edits.
- **Recommendation:** stable asset keys, reuse/duplicate policy, incremental manifest, conflict detection.
- **Complexity:** M.
- **Tests:** repeated import, modified mesh, 50 Actions.
- **Acceptance:** no silent overwrite; no unnecessary duplication.
- **Confidence:** high that the gap exists.
- **Status:** open.

### F-38 — Some benchmark numbers are missing

- **Severity:** Low.
- **Subsystem:** performance.
- **Evidence:** full class-scan peak memory polling was invalid; ability/buddy/totem CDO timing not measured;
  GPU/file-size for 50 Actions not measured.
- **Description:** performance claims are partial.
- **Impact:** capacity planning uncertainty.
- **Recommendation:** run B-01..B-14 with recorded hardware.
- **Complexity:** S-M.
- **Tests:** benchmark suite.
- **Acceptance:** every budget has a measured baseline.
- **Confidence:** high.
- **Status:** open.

### F-39 — One gun armature cannot serve FP and TP synchronized sets

- **Severity:** High.
- **Subsystem:** scene assembly, Blender add-on attachment, multi-action export.
- **Evidence:** fresh `animset Wushu AK Hellfire 4` + headless Blender 5.2.2 produced 8 Actions on 5 armatures and
  persisted them (`VP_ANIMSET_OK 8`), but logged:
  `Reload agent:TP: no gun is attached to TP_Wushu_S0_Skelmesh_LOD0.ao; its gun animation was not applied.`
  The scene's single `Weapon` step has no `SceneTarget`; the gun is attached to the FP agent.
- **Description:** the FP and TP animations both export, but the TP reload Action has no gun/magazine/sight motion.
- **Impact:** TP synchronized sets are incomplete; a user sees the agent reload without the weapon.
- **Root cause:** one animated gun Object cannot be attached to two holders at once; the scene builder emits one
  Weapon step without a per-perspective target.
- **Recommendation:** create FP and TP gun armatures sharing mesh/material data (or attach the gun to the active
  perspective); add a scene-level “gun per perspective” policy; test both perspectives.
- **Alternatives:** duplicate the gun object (simple, duplicates animation data); one gun hidden/unhidden per
  perspective (still one animation state).
- **Complexity:** M.
- **Dependencies:** R-26 delivery status, R-08 Action library.
- **Tests:** fresh FP+TP scene; both `agent:FP` and `agent:TP` Actions contain gun/magazine/sight tracks; save/reopen.
- **Acceptance:** TP reload visually moves the gun and magazine; no “no gun attached” warning.
- **Confidence:** high (fresh headless run).
- **Status:** open.
