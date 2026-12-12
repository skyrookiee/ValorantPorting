# Platform audit and modernization baseline

Date: 2026-12-12  
Baseline: `a1bf415` (`docs: count collision coverage by unique source mesh`)  
Fork: `skyrvkh/ValorantPorting`; upstream: `barboncino2901/ValorantPorting` at `40405bc` (`1.17.0`)  
Scope: repository, build/release, discovery, extraction, Blender/Unreal reconstruction, validation, performance,
security, documentation and technical debt.

This report is deliberately evidence-first. It distinguishes what was measured in this audit from what was
validated in earlier export runs and recorded in the repository. It does not claim 1:1 fidelity where the pipeline
still declares an approximation.

## 1. Executive summary

The fork is a working, unusually capable extraction pipeline: it has a destination-neutral manifest, a Blender
importer, a native Unreal map path, source collision, ISM instances, montage sections/slots, material reconstruction
and per-export fidelity reports. Earlier validation covered 1,443 skins, 2,746 levels, 2,997 chromas and 7,186
exports with zero failures, and a full Ascent native map with 3,965 actors and 6,136 ISM instances.

The main risks are not missing basic functionality; they are **platform risks**:

1. **Known vulnerable dependencies**: DotNetZip was removed and RestSharp was upgraded in this audit; one transitive
   ImageSharp 3.1.12 advisory remains because CUE4Parse-Conversion pins it and the patched 3.2.x line is
   license-gated.
2. **The in-app updater was hardcoded to the upstream fork's release repository**, not this fork's release channel.
   This audit makes the repository a build-time setting and points it at `skyrvkh/ValorantPorting`.
3. **There was no automated build/test gate**. A CI workflow and a dependency-free harness selftest were added.
4. **Discovery is still mostly path-, UI- or external-name-driven**. The pak contains 292,356 `.uasset` packages and
   927 `.umap` files; the app did not maintain a general package/dependency index. This audit added a persistent
   `AssetIndex`, `graph`/`plan` diagnostics and per-export dependency provenance; the app's catalogs still need to
   consume the index for pre-export discovery.
5. **Fidelity gaps remain explicit**: cooked PhysX trimeshes, per-segment montage layout, native level streaming,
   Niagara/VFX reconstruction, landscapes/shapes/gameplay actors and native sound cues.

The fork is therefore best described as **production-capable for the validated Blender/Unreal paths, but not yet a
fully destination-independent platform**: the shared contract exists, while discovery, planning and several
reconstruction adapters are still coupled to specific paths and destination scripts.

### Deep research addendum

A follow-up deep-research pass is recorded in [`docs/research/`](research/README.md). It adds independent
package-header inventory and Blender experiments on top of this audit. The most important new evidence:

- A full header scan of **293,283** packages found **368,434** assets, **74,724** class names and **0 failures**.
- A class-based animation index found **21,886** animation assets; the path catalog found **22,823**, and the union
  is **22,927**. **104** animation assets were outside the old `/anim` path scan (live narrative, finisher VFX,
  skin-specific gun montages, buddy/totem clips, environmental props).
- **30** agents expose **211** explicit face/lower-body animation references, all covered by the union catalog.
- **20** gun families expose **561** explicit animation-slot references (`CharacterAnims*`), with only two
  literal `None` values. The new `AnimationRelationships` service now reads these maps; pairing is still partly
  name-based. The 561 figure excludes **180 melee skins**; a representative melee skin exposes 29 slots.
- Blender 5.2.2 tests passed for FP Action persistence (3 Actions), LODs (3), event markers (4), sockets (1) and FP
  scene reuse (5 armatures). The gun contact diagnostic showed a **1.1 m** rest-pose gap that drops to **0.03–0.20 m**
  after the authored idle/reload pose.
- Source tab catalogs: 30 agents, 1,443 skins, 20 families, 929 buddies, 24 flexes, 100 ability model files,
  927 `.umap` packages, 28 map data assets, 22,154 sounds, 61 finisher source folders.

The second-pass deep-pak research (files 21–29) adds:

- **14,684 ability packages / 17,982 assets / 169 `AbilityPrimaryAsset` / 123 UIData / 174 DataTables /
  8,767 animations**; only 61 of 121 ability folders have a UI-eligible model, so 60 are hidden effect-only or
  script-spawned abilities.
- **11,929 attachment packages / 15,118 assets / 3,816 textures** with no browser, and **180 melee skins /
  299 levels / 442 chromas / 3,236 animations** outside the family audit.
- **1,443 skin CDOs load in 5.31 s** with 2,754 levels and 3,000 chromas, exposing per-level bullet/shell/
  buddy-mount/effect/video overrides that are not surfaced.
- Pak-native UIData names/descriptions/icons/map transforms exist; the UI still depends on valorant-api + cache.
- Blender delivery is fire-and-forget UDP; “Sent” is not an import acknowledgement.
- Ascent has **43 sublevels / 40 `_BuiltData` / 25 `.ubulk`**; baked lighting and UIData are unused.

A third pass (`docs/research/30-complete-catalog-measurements.md`) loaded every primary asset and produced exact
counts: **178 ability objects / 169 classes / 130 roots / 61 with models / 69 effect-only / 2,098 slots**;
**180 melee skins × 29 slots = 5,220 refs, 0 missing**; **2,746 resolved levels / 2,997 resolved chromas**;
**929 buddies with 238 animation refs**; **24 flexes with 8 maps / 39 slots**; **28 maps / 915 sublevels / 853
`_BuiltData`**; **61 finishers, 34 with models / 27 effect-only**.

The research library includes the evidence, experiment results, validation framework, architecture
recommendations and a P0/P1/P2 roadmap. It does not claim 1:1 fidelity or completion of the remaining
reconstruction gaps.

## 2. Repository and upstream divergence

| Item | Value | Evidence |
|---|---|---|
| HEAD | `a1bf415` | `git log -1` |
| Upstream | `40405bc` (`1.17.0`) | `git log upstream/master` |
| Local version | `1.17.1` | `ValorantPorting.csproj` |
| Commits ahead of upstream | 121 | `git log --oneline upstream/master..HEAD` |
| Upstream commits missing locally | 0 | `git rev-list --count HEAD..upstream/master` |
| Diff size | 117 files, +17,663 / -336 | `git diff --stat upstream/master..HEAD` |
| Origin | `https://github.com/skyrvkh/ValorantPorting.git` | `git remote -v` |
| Upstream remote | `https://github.com/barboncino2901/ValorantPorting.git` | `git remote -v` |

> These are the audit-time numbers (`a1bf415`). The later research baseline is `8e32932` with 136 commits ahead,
> 139 files and +22,518/−368; see `research/19-upstream-and-dependency-analysis.md` for the current values.

The fork adds substantial destination work: native Unreal map export, source collision, native ISM, montage
sections/slots, fidelity reports, material reconstruction, LOD/socket persistence, audio attenuation, VFX metadata
and the optional `ValorantPortingEditor` plugin. Upstream has no commits that are absent locally, so the fork is a
strict superset at this baseline. The risk is future merge conflicts in the heavily modified
`ValorantPorting/Export/`, `unreal/` and `tests/export/` areas, not a current divergence.

## 3. Architecture

```text
CUE4Parse provider (paks, mappings, AES)
        |
        v
AssetCatalog / AnimationCatalog / AbilityResolver / Map catalog
        |
        v
ExportData (parts, materials, textures, sockets, attachments, effects)
        |
        v
ExportManifest (destination-neutral contract, fidelity report)
        |
        +--> Blender: PSK/PSA + scene JSON + add-on importer
        |
        +--> Unreal: glTF/FBX + native PBR materials + import_manifest.py
        |
        +--> Unreal native map: actor/component manifest + import_map_native.py
        |
        +--> Optional C++ plugin: collision hulls, persistent ISM, montage sections/slots
```

Strengths:

- One manifest contract is shared by both destinations; destination-specific fields are additive.
- Every export writes `<name>.fidelity.md` with coverage, missing/unsupported items and declared approximations.
- The native map path uses source actor/component data rather than reconstructing from the USD visual reference.
- The optional C++ plugin is the correct escape hatch for UE 5.8 Python API gaps.

Structural weaknesses:

- `MainViewModel` is a large WPF view model with static `AppVM` access and UI-driven loading.
- Discovery rules are spread across `AssetCatalog`, `AnimationCatalog`, `AbilityResolver`, `MainViewModel.LoadMaps`,
  `FinisherExport` and path scans; there is no single package/dependency index used by the app.
- Export code is destination-aware in several places even though the manifest is destination-neutral.
- The diagnostic harness is outside the solution and hardcoded to one machine's paths before this audit.

## 4. Inventory and discovery

Measured with `GoldExport.exe inventory` (3.4 s; 456–592 MB peak across runs, depending on GC):

| Category | Count | Notes |
|---|---:|---|
| Registry entries (`AssetDataBuffers`) | 40,787 | Raw asset-registry records |
| `.uasset` packages | 292,356 | Full provider file list |
| `.umap` packages | 927 | Map packages |
| Characters (normalized, playable) | 30 | `CharacterDataAsset`, templates excluded |
| Weapon skins (normalized) | 1,443 | `EquippableSkinDataAsset` |
| Weapon families | 20 | `Guns/<category>/<gun>` grouping |
| Gun buddies / charms (normalized) | 929 | `EquippableCharmDataAsset` |
| `MapDataAsset` (normalized) | 28 | Pak-side map data assets |
| `Map` primary type | 927 | One per map package |
| Registry `AnimSequence` entries | 0 | Registry is empty for animations in this build |
| Animation packages (path scan + finisher rule) | 22,823 | `AnimationCatalog.Build` input |

### 4.1 Registry duplication is real and material

The registry contains both the generated class (`Foo.Foo_C`) and the object it was generated for (`Foo.Foo`) for
most primary assets. Raw vs normalized counts:

| Primary type | Raw | Normalized | Ratio |
|---|---:|---:|---:|
| `CharacterDataAsset` | 64 | 32 | 2.0x |
| `EquippableSkinDataAsset` | 2,886 | 1,443 | 2.0x |
| `EquippableCharmDataAsset` | 1,858 | 929 | 2.0x |
| `MapDataAsset` | 56 | 28 | 2.0x |

Before this audit, `census` used raw registry paths, reported 2,886 skins and could not derive the weapon family
(`unknown` for all rows). It now uses `AssetCatalog.NormalizeObjectPath` and `AssetCatalog.WeaponFamilies`, so the
audited count is 1,443 skins and 20 families. This was a **reporting bug, not an export bug** — the export audit
already normalized through `AssetCatalog.WeaponSkins` — but it shows why a single normalization rule is required.

### 4.2 Discovery gaps

- Animations are found by a path scan for `/anim` plus a finisher regex because the shipped registry has zero
  `AnimSequence` entries. This is complete today but fragile: a future path rename or a partial registry changes the
  result.
- Maps are listed from `ValorantNames.Maps` (valorant-api.com) and then required to exist at an exact `.umap` path.
  The pak has 927 map packages and 28 `MapDataAsset`s; a map that is present in the pak but absent from the external
  name list was previously invisible. `AssetCatalog.MapWorlds` now derives 27 world candidates from the 28
  `MapDataAsset`s, of which 20 have a matching `.umap`; `LoadMaps` unions them as an offline/patch-lag fallback.
- Abilities use folder/name heuristics in `AbilityResolver`; there is no dependency graph deciding which models,
  animations and effects belong to an ability.
- `AssetIndex` was added in this audit and now caches package headers for diagnostics, but the app's catalogs do not
  consume it yet.

## 5. Dependency graph evidence

`GoldExport.exe graph 0 "Characters/Wushu"` builds a package graph from exports, imports, soft paths and cooked
depends data. Results for the Wushu character folder:

| Metric | Value |
|---|---:|
| Candidate packages | 694 |
| Scanned packages | 694 |
| Failed packages | 0 |
| Exports / imports | 7,648 / 15,346 |
| Assets (top-level exports) | 849 |
| Dependency edges | 4,955 |
| Missing packages | 33 (all `/Engine`, 715 references) |
| Missing project packages | 0 |
| Cycles | 5 |
| Top asset classes | 190 `AnimSequence`, 147 `BlueprintGeneratedClass`, 84 `MaterialInstanceConstant`, 80 `AnimMontage`, 44 `Texture2D`, 41 `ParticleSystem`, 39 `Material`, 21 `StaticMesh`, 7 `SkeletalMesh` |

The five cycles are genuine Blueprint/gameplay cycles, for example:

```text
Ability_Wushu_Passive_Glide -> ForceModule_Wushu_Glide -> Ability_Wushu_Passive_Glide
Ability_Wushu_X_Dagger_Production -> Comp_FXC_Wushu_X_DaggerThrowBurst -> Ability_Wushu_X_Dagger_Production
```

This is why a naive recursive dependency walk is unsafe: any export planner must use a visited set and report
cycles rather than recursing forever. The graph also shows that project dependencies are complete for this character
(0 missing `/Game` packages); the only unresolved references are engine content that is not mounted in the pak.

### 5.1 Persistent index and cache

`AssetIndex` caches each package's header by normalized package path and file size. The cache stamp includes the
schema, app version, newest pak timestamp and provider file count. Measured for the 694 Wushu packages:

| Run | Time | Peak memory | Cache |
|---|---:|---:|---|
| Cold (build index) | 4.93 s | 640.9 MB | 0 hits / 694 misses |
| Warm (reuse index) | 3.44–3.51 s | 498–501 MB | 694 hits / 0 misses |

This is the first foundation for an export planner: a full 292,356-package scan is not acceptable interactively, but
a filtered or closure-driven scan can be cached and reused. The index is currently only used by the diagnostic
harness; wiring it into the app's catalogs is a P0 follow-up.

### 5.2 Export planner foundation

`GoldExport.exe plan <package-or-object> [maxDepth] [maxPackages]` walks the dependency closure from a root using
the cached index. It reports package/asset/edge counts, asset classes, missing project vs engine packages, back
edges (cycles/revisits), truncation and cache hits/misses, and writes `plan-<root>.json` with the package and asset
lists. This is the first way to answer "what will this export actually contain?" before running an export.

Validated closures:

| Root | Packages | Assets | Edges | Missing project | Missing engine | Back edges |
|---|---:|---:|---:|---:|---:|---:|
| `TP_Wushu_S0_Skelmesh` (3P model) | 38 | 38 | 85 | 0 | 19 | 22 |
| `CS_Wushu_S0_CharSelect_Montage` | 84 | 92 | 132 | 0 | 4 | 42 |

The 3P model closure includes 17 textures, 4 material instances, 3 materials, the skeletal mesh, skeleton, physics
asset and physical material. The CharSelect montage closure includes the two animation sequences, the montage, 7
audio events, 7 particle systems and the VFX meshes/materials behind them.

Every export now runs the same closure while writing its manifest and records a `Dependencies` summary (roots,
packages, assets, edges, missing project/engine packages, back edges, truncation and class counts) in the manifest
and the fidelity report. Map exports add each visual sublevel as a root, because sublevels are separate packages. A
3-actor Ascent probe produced 2 roots, 1,608 packages, 2,108 assets, 14,215 edges, 0 missing project packages, 62
missing engine packages and 11,035 back edges, without truncation. The app's export buttons still do not show the
planner before export; the summary is provenance written after the fact.

### 5.3 Synchronized animation set builder

`GoldExport.exe animset <agent> <weapon> [skin] [maxActions]` selects the FP arms, TP upper/lower body and gun clips
for the common actions (equip, reload, fire, inspect, idle, gun down), exports their PSAs and writes
`animset-<name>.json` with the paired clip paths. It uses the same `AnimationPairs` rules as the app's gun-in-hand
scenes and prefers skin-specific clips when a skin is named, falling back to the base `S0` clip when the skin has no
counterpart.

Validated for Wushu + AK:

| Set | Actions | PSAs | Notes |
|---|---:|---:|---|
| Base | 3 | 12 | EquipFast, Equip, Reload; Equip/Reload pair FP + TP UB/LB + GN/GNTP |
| `Circle` skin | 3 | 12 | skin-specific Equip/Reload arm + gun clips; base `S0` fallback where the skin has no GNTP clip |

This is a headless foundation for bulk animation selection; the app UI still exports one animation at a time.

## 6. Extraction and fidelity status

### 6.1 What is validated

The `coverage` diagnostic parses exported manifests and checks that every file they reference exists. Over the 20
manifests currently in the audit export folder it reported 20 parsed / 0 failed, 3,111 referenced files with **0
unresolved**, 1,261 parts, 1,822 materials, 4,511 textures, 14 animation clips, 16 animation steps, 2 sounds, 16
effects, 3,987 map actors, 6,136 instances, 514 collision meshes / 552 elements and 206 explicitly unsupported items.
This is a sample of the export set, not the full 7,186-export run.

These numbers come from earlier validated runs recorded in the repository and the conversation baseline, not from a
new full export in this audit:

| Area | Result |
|---|---|
| Weapon skins / levels / chromas | 1,443 skins, 2,746 levels, 2,997 chromas, 7,186 exports, 0 failures |
| Full Ascent native map | 3,965 actors: 2,203 static + 1,612 native ISM + 2 skeletal + 148 lights; 6,136 instances; 0 flattened |
| Source collision | 514 meshes / 552 hulls applied, 0 failures; 663 complex-as-simple; 11 placed meshes box-only |
| Reload verification | 1,188 collision meshes, 563 simple shapes, 663 complex-as-simple, 0 missing; 1,598 materials, 1,228 overrides, 0 missing |
| Wushu montage | 2 sections (`Default`, `Loop`), `DefaultSlot`; 2 notifies; `sections_metadata_only=0`; persisted on reload |
| Full export size | 10,805 files / 0.94 GB, including 552 collision GLBs |

### 6.2 Declared approximations / gaps

- **VFX**: source spawn/module data is preserved in the manifest, but there is no Niagara/Cascade reconstruction.
- **Native level streaming**: not implemented; the native map is a single reconstructed level.
- **Cooked PhysX trimesh**: not decoded. Meshes without simple `AggGeom` use the render mesh as complex-as-simple
  collision; the remaining 11 placed meshes use boxes.
- **Montage layout**: section names/next links/times and slot names are native, but per-segment layout remains
  metadata-only because the native montage uses the composed clip.
- **Materials**: portable PBR masters preserve textures, parameters and static-switch values, but the original
  Valorant material graph and switch branches are not recovered.
- **Landscapes / shapes / gameplay actors**: not reconstructed as native Unreal actors.
- **Sound cues**: Wwise attenuation and WAVs are preserved; native SoundCue/MetaSound graphs are not rebuilt.
- **LODs**: higher LODs are a native chain; source LODs omitted by the glTF writer are reported rather than
  fabricated.
- **Additive clips**: self-base additive composition is experimental pending an authorized visual reference.

The fidelity reports are the correct place for these statements; the audit's concern is that the README/plan must
not imply 1:1 parity where the reports still declare an approximation.

## 7. Build, test and release

### 7.1 Build

| Item | Result |
|---|---|
| Solution build | `dotnet build ValorantPorting.sln -c Release`, 0 errors, 6.29 s |
| App project warnings | 590 unique warning lines: 280 `CS8618`, 122 `CS8600`, 30 `CS8602`, 24 `CS8604`, 20 `CS8625`, 16 `NU1903`, 16 `CS0649`, 12 `CS8601`, 12 `CS8603`, 12 `CS0108`, 10 `CS0618`, 8 `NU1902`, plus smaller groups |
| Native note | `CUE4Parse-Natives` build prints `cmake` not found and continues; the NuGet package still supplies the native decompressor used by the app |
| Harness | Builds separately; `GoldExport.exe selftest` passes 11/11 |

The 590 warnings are not just noise: `CS8618`/`CS8600`/`CS8602` indicate nullability assumptions in a codebase that
loads optional game data, and `CS0649` indicates fields that are never assigned. There is no warnings-as-errors gate.

### 7.2 Tests

- There is no unit-test project in `ValorantPorting.sln`; the solution contains only the app and the CUE4Parse
  projects.
- `tests/blender/` contains valuable headless Blender regressions (action persistence, event markers, LODs, material
  switches, scene animation, scene reuse, sockets), but they are manual and require a Blender install plus exported
  fixtures.
- `tests/export/` is a diagnostic harness, not a test runner; it hardcoded one machine's pak and output paths before
  this audit.
- The new `selftest` covers class/package path normalization, map-world derivation, safe file names and the
  manifest/fidelity contract without paks. It is intentionally small; it is a smoke test, not a replacement for export
  regressions.

### 7.3 Release

- `.github/workflows` previously contained only the manual release workflow: checkout, restore, download pinned
  vgmstream/usmapgen, publish single-file exe, zip add-on, release.
- It did not build the diagnostic harness, run any test, or check dependency advisories.
- The in-app updater downloaded `ValorantPorting.exe` from `barboncino2901/ValorantPorting` regardless of the fork
  that built the app. This audit makes the repository a build-time `AssemblyMetadata` value
  (`UpdateRepository=skyrvkh/ValorantPorting`) with a fallback to the historical upstream repository.
- The updater verifies GitHub's SHA-256 digest when the release provides one; older releases without a digest would
  be installed without a checksum. Requiring a digest is a recommended hardening step.

## 8. Performance and resource baseline

| Measurement | Result | Command |
|---|---:|---|
| Solution build | 6.29 s | `dotnet build ValorantPorting.sln -c Release` |
| Inventory | 3.36–3.51 s, 456–592 MB peak | `GoldExport.exe inventory` |
| Census (1,443 CDOs) | 4.69–4.74 s, 488–492 MB peak | `GoldExport.exe census` |
| Graph, cold | 4.93 s, 640.9 MB peak | `GoldExport.exe graph 0 "Characters/Wushu"` |
| Graph, warm | 3.44–3.51 s, 498–501 MB peak | same, second run |
| Full provider | 292,356 `.uasset`, 927 `.umap` | `inventory` |
| Full export (prior) | 10,805 files / 0.94 GB | full Ascent run |

The app's README claims ~0.6 GB memory instead of ~5 GB; the measured 592 MB baseline is consistent. The risk is not
steady-state memory; it is repeated package loading during discovery and export, and the absence of a benchmark
suite that would catch regressions in these numbers.

## 9. Security and supply chain

### 9.1 Known vulnerable packages

`dotnet list ValorantPorting/ValorantPorting.csproj package --vulnerable --include-transitive` after the dependency
cleanup in this audit:

| Package | Resolved | Severity | Advisory |
|---|---:|---|---|
| SixLabors.ImageSharp | 3.1.12 (transitive) | High / Moderate | GHSA-v76p-62qx-wwq2, GHSA-j3p4-wp97-rph4, GHSA-j9gm-c75j-xc9q, GHSA-jjfr-hcj7-qf5w, GHSA-gwg2-r3hj-4w44, GHSA-wmxv-xphr-5c9g |

Resolved in this audit:

- **DotNetZip 1.16.0 (high)** was removed. `CustomFileProvider` now uses `System.IO.Compression.ZipArchive`, and the
  manifest zlib decompression uses `System.IO.Compression.ZLibStream`.
- **RestSharp 108.0.3-alpha.0.5 (moderate)** was upgraded to 114.1.0; `MaxTimeout` became `Timeout`, and the manifest
  request now throws a clear error when the response has no bytes. The unused Newtonsoft serializer package was
  removed.

ImageSharp remains because CUE4Parse-Conversion pins `SixLabors.ImageSharp` to exactly `[3.1.12]`. The patched 3.2.x
line requires a Six Labors commercial license at build time (`No Six Labors license found`), so this cannot be fixed
locally without a licensed build or an upstream CUE4Parse-Conversion update to ImageSharp 4.x. The practical exposure
is texture decode of game/custom images; the main game pak is trusted, but a custom provider can supply untrusted
images. A CI advisory gate should keep this visible until the upstream fix lands.

Runtime validation of the upgraded RestSharp was limited to compilation and the new error path: the live manifest
endpoint failed DNS resolution during this audit (`manifestprobe`), so live-install mode still needs a network test.

### 9.2 Download and update paths

- Release workflow downloads vgmstream and usmapgen with pinned SHA-256 checks. Good.
- Oodle DLL download goes through CUE4Parse's helper without a project-specific checksum. It is a known-good GitHub
  source, but pinning/verifying would be stronger.
- The updater checks GitHub's digest when present, then swaps the running executable. Code signing is not used.
- `SafeName` is applied to export folder/file names; the game-derived paths themselves are trusted inputs. No
  traversal issue was found in the audited export paths.

## 10. Findings

Severity: **High** = can break trust, safety or a primary workflow; **Medium** = correctness/maintainability risk;
**Low** = cleanup.

### F-01 — High — Known vulnerable dependencies

- **Subsystem:** build/release, texture/image input.
- **Evidence:** `dotnet list ... --vulnerable --include-transitive` now reports only transitive
  `SixLabors.ImageSharp 3.1.12`; DotNetZip and RestSharp advisories are gone.
- **Root cause:** CUE4Parse-Conversion pins ImageSharp to exactly `[3.1.12]`; the patched 3.2.x line is gated by a
  Six Labors commercial license at build time.
- **Impact:** texture decode of an untrusted custom-provider image could trigger a known ImageSharp advisory; the
  main game pak is trusted. Release builds still carry the advisory warning.
- **Recommendation:** update/fork CUE4Parse-Conversion to ImageSharp 4.x (or use a licensed 3.2.x build), then add a
  blocking CI advisory check.
- **Complexity:** M.
- **Dependencies:** upstream CUE4Parse-Conversion; texture regression tests.
- **Validation:** `dotnet list package --vulnerable` clean; export a skin with all texture channels; custom-provider
  image decode.
- **Status:** **partially mitigated** (DotNetZip removed, RestSharp upgraded; ImageSharp blocked upstream).

### F-02 — High — Updater release channel was hardcoded to upstream

- **Subsystem:** release/update.
- **Evidence:** `UpdateService.Repository` was `barboncino2901/ValorantPorting`; origin is `skyrvkh/ValorantPorting`.
- **Root cause:** the updater was inherited from the upstream fork and never parameterized.
- **Impact:** this fork's releases would not be discovered; users could be moved to a different fork's binary.
- **Recommendation:** make the repository a build-time setting; point it at the fork's release channel; require a
  SHA-256 digest for every downloaded asset.
- **Complexity:** S.
- **Dependencies:** release workflow/tag ownership.
- **Validation:** inspect the built assembly metadata; dry-run `FindNewerReleaseAsync` against the configured repo.
- **Status:** **mitigated in this audit** (`AssemblyMetadata UpdateRepository=skyrvkh/ValorantPorting`; fallback kept).

### F-03 — High — No automated regression gate

- **Subsystem:** build/test/release.
- **Evidence:** solution has no test project; release workflow had no test step; Blender tests are manual.
- **Root cause:** the project grew as a desktop tool with ad-hoc diagnostic harnesses.
- **Impact:** regressions in 17k C# lines and 15.7k Python lines can reach a release unnoticed.
- **Recommendation:** keep the new CI build + `selftest` + Python syntax gate; add a small xUnit project for
  catalog/manifest/index rules; schedule the Blender headless tests on a machine with Blender and fixtures.
- **Complexity:** M.
- **Dependencies:** CI runner with Blender; fixtures.
- **Validation:** CI green on push/PR; a deliberately broken normalization test fails.
- **Status:** **partially mitigated** (`.github/workflows/ci.yml` and `selftest` added).

### F-04 — High — Discovery is not dependency-driven

- **Subsystem:** asset discovery/export planning.
- **Evidence:** 292,356 packages; `AnimationCatalog` path scan; `MainViewModel.LoadMaps` external-name + exact path;
  `AbilityResolver` folder heuristics; no app-level package index.
- **Root cause:** incremental growth around UI tabs; registry and path scans were sufficient for the first use cases.
- **Impact:** hidden assets, slow scans, fragile behavior after game patches, no way to answer "what will this export
  actually contain?" before running it.
- **Recommendation:** wire `AssetIndex` into catalogs; add a dependency-closure export planner; use registry map
  assets as a fallback; report cycles and missing project dependencies.
- **Complexity:** L.
- **Dependencies:** `AssetIndex`, catalog normalization, export manifest.
- **Validation:** inventory/coverage counts match; planner closure for Wushu includes all 849 assets and reports 0
  missing project packages; no cycles cause hangs.
- **Status:** **foundation added** (`AssetIndex`, `inventory`, `graph`, `plan`, and a dependency summary in every
  export manifest); a pre-export UI preflight is still open.

### F-05 — High — Remaining fidelity gaps are real

- **Subsystem:** Unreal reconstruction, VFX, animation, collision.
- **Evidence:** fidelity reports and prior validation; sections 6.2 above.
- **Root cause:** cooked PhysX/Niagara/streaming formats and UE Python API limits; some data is metadata-only by
  design.
- **Impact:** exports are high-fidelity but not 1:1; users must read the fidelity report.
- **Recommendation:** prioritize per-segment montage layout, native level streaming, Niagara adapter, PhysX trimesh
  decoding and landscape/shape actors; keep the approximation declarations.
- **Complexity:** L (each item is a project).
- **Dependencies:** CUE4Parse decoders, UE plugin, visual references.
- **Validation:** numeric reload checks plus visual comparison per item.
- **Status:** open.

### F-06 — Medium — Registry duplication caused misleading inventory

- **Subsystem:** catalogs/audits.
- **Evidence:** 2,886 raw skins vs 1,443 normalized; 1,858 charms vs 929; 64 characters vs 32; 56 `MapDataAsset` vs
  28; census reported `unknown` families before the fix.
- **Root cause:** registry contains both `Foo.Foo` and `Foo.Foo_C`; census bypassed `AssetCatalog`.
- **Impact:** double loading, misleading counts, potential duplicate UI entries if raw paths are used.
- **Recommendation:** use `AssetCatalog.NormalizeObjectPath`/`NormalizedPrimaryAssets` everywhere; add a regression
  check for raw-vs-unique counts.
- **Complexity:** S.
- **Dependencies:** none.
- **Validation:** `inventory` reports the normalized counts; census reports 1,443 skins and 20 families.
- **Status:** **resolved for audited catalogs**.

### F-07 — Medium — Map discovery depends on external names and exact paths

- **Subsystem:** map catalog/UI.
- **Evidence:** `MainViewModel.LoadMaps` waits for `ValorantNames.Maps`, then checks
  `ShooterGame/Content/<MapUrl>.umap`; pak has 927 map packages and 28 `MapDataAsset`s.
- **Root cause:** display names come from valorant-api.com; the pak-side map assets are not used as a fallback.
- **Impact:** a new/renamed map could be present but invisible; offline name failures hid maps.
- **Recommendation:** union the external list with `MapDataAsset`/`Map` registry paths, derive a fallback display name
  from the asset/world, and cache the result.
- **Complexity:** M.
- **Dependencies:** `AssetCatalog.MapAssets`, world/package inspection.
- **Validation:** `MapWorlds` yields 27 candidates / 20 existing `.umap` packages; the Maps tab keeps the external
  names when available and still lists the fallback when offline.
- **Status:** **partially mitigated** (`AssetCatalog.MapWorlds` + `LoadMaps` union added).

### F-08 — Medium — Nullability and warning debt

- **Subsystem:** app code quality.
- **Evidence:** 590 unique warning lines, dominated by `CS8618` (280), `CS8600` (122), `CS8602` (30), `CS8604` (24),
  `CS8625` (20); 16 `NU1903` + 8 `NU1902` advisory lines.
- **Root cause:** nullable enabled without a cleanup pass; optional game data is treated as non-null in many places.
- **Impact:** latent null-reference crashes on unusual assets; noisy builds hide new warnings.
- **Recommendation:** enable warnings-as-errors for new code, fix `CS8618` in models first, then `CS8600/CS8602` in
  export paths; keep advisory warnings visible.
- **Complexity:** M.
- **Dependencies:** none.
- **Validation:** warning count trend; no new warnings in CI.
- **Status:** open.

### F-09 — Medium — Audit documentation is stale

- **Subsystem:** docs/decision-making.
- **Evidence:** `docs/AUDIT_AND_PLAN.md` still describes Unreal as "sender only, no `.uplugin`/`.uproject`"; the
  repository now has `unreal/ValorantPortingEditor` and native map export.
- **Root cause:** docs were written before the Unreal work and not superseded.
- **Impact:** contributors and users make decisions from outdated claims.
- **Recommendation:** add a superseded banner pointing to this report; keep the historical docs but mark their scope.
- **Complexity:** S.
- **Dependencies:** none.
- **Validation:** docs link check; README/plan claims match the fidelity reports.
- **Status:** **this report supersedes the current-state sections**; old docs still need banners.

### F-10 — Medium — Index cache is diagnostic-only and coarsely invalidated

- **Subsystem:** discovery/performance.
- **Evidence:** `AssetIndex` is used by the harness `graph` command; stamp is schema + app version + newest pak
  timestamp + provider file count; per-package reuse checks file size only.
- **Root cause:** first incremental step; app catalogs still use their original scans.
- **Impact:** no app-level speedup yet; a patch that changes a package without changing its size could reuse a stale
  record.
- **Recommendation:** wire the index into catalogs/planner; include pak manifest/version and a content hash or
  per-file timestamp in the stamp; expose cache stats.
- **Complexity:** M.
- **Dependencies:** `AssetIndex`.
- **Validation:** warm/cold graph timings; forced game-update invalidation; stale-size synthetic test.
- **Status:** open (foundation added).

### F-11 — Low — Melee skins are outside `WeaponFamilies`

- **Subsystem:** audit grouping.
- **Evidence:** 180 of 1,443 skins are under `/Equippables/Melee/` and report family `unknown`; `WeaponFamilies` only
  parses `Guns/<category>/<gun>`.
- **Root cause:** the family grouping was written for guns.
- **Impact:** audit reports under-group melee; the UI uses a separate external gun list, so this is not currently a
  missing-tab bug.
- **Recommendation:** add a `Melee` family or a separate melee catalog; keep the UI's external list as the display
  source until the registry fallback lands.
- **Complexity:** S.
- **Dependencies:** none.
- **Validation:** `inventory`/census report 180 melee skins in a named family, total remains 1,443.
- **Status:** open.

### F-12 — Low — Harness paths were machine-specific

- **Subsystem:** diagnostics/reproducibility.
- **Evidence:** `tests/export/Program.cs` hardcoded `C:\Users\WH04M1\...` and `F:\Riot Games\...`.
- **Root cause:** the harness was written for one workstation.
- **Impact:** CI/other machines cannot run it without edits.
- **Recommendation:** use `VALORANT_PAKS` and `VALORANT_PORTING_AUDIT_OUT` with the old paths as defaults.
- **Complexity:** S.
- **Dependencies:** none.
- **Validation:** `selftest` runs without paks; `inventory` honors the env vars.
- **Status:** **resolved in this audit**.

### F-13 — Low — Graph logic is duplicated in the harness

- **Subsystem:** diagnostics/maintainability.
- **Evidence:** `AssetIndex` owns package scanning; `Program.cs` still owns node/edge/cycle assembly and `GraphNode`
  types.
- **Root cause:** the graph command predates the index.
- **Impact:** two places to change when dependency semantics evolve.
- **Recommendation:** move graph/closure construction into a reusable `AssetGraph` service in the app library.
- **Complexity:** S.
- **Dependencies:** `AssetIndex`.
- **Validation:** graph output is byte-identical before/after refactor.
- **Status:** open.

### F-14 - Medium - Live install mode depends on one third-party manifest endpoint

- **Subsystem:** live installation discovery/API.
- **Evidence:** `ValorantApiEndpoint` downloads
  `https://fmodel.fortnite-api.com/valorant/v2/manifest`; `manifestprobe` failed with a DNS resolution error during
  this audit, while the local install path worked.
- **Root cause:** the live path inherits a single community endpoint with no fallback.
- **Impact:** live mode cannot start when the endpoint is unavailable or renamed; local mode is unaffected.
- **Recommendation:** add a fallback to the local manifest/installed paks, surface the endpoint status in the UI, and
  keep the error message actionable.
- **Complexity:** M.
- **Dependencies:** Riot manifest access; endpoint ownership.
- **Validation:** `manifestprobe` succeeds against the configured endpoint; a simulated DNS failure produces a clear
  message and local-mode fallback.
- **Status:** open (error handling improved in this audit; endpoint not revalidated).

## 11. Prioritized roadmap

### P0 — platform safety and reproducibility (this iteration)

- [x] Normalize registry objects and fix census counts.
- [x] Add `AssetIndex` with persistent header cache.
- [x] Add `inventory`, `graph`, `plan` and `coverage` diagnostics with dependency/cycle/missing-root/file-existence
  reporting.
- [x] Add harness `selftest` and env-configurable paths.
- [x] Add CI build + selftest + Python syntax workflow.
- [x] Make the updater release repository a build-time setting.
- [x] Remove DotNetZip and upgrade RestSharp to remove their advisories.
- [ ] Update CUE4Parse-Conversion/ImageSharp and make the advisory check blocking.
- [ ] Add superseded banners to stale audit docs and refresh README/plan claims.
- [x] Add a pak-side map fallback (`AssetCatalog.MapWorlds` + `LoadMaps` union).
- [x] Record the dependency closure in every export manifest and fidelity report.
- [ ] Add a pre-export dependency preflight in the UI and wire the index into the remaining catalogs.

### P1 — destination-independent discovery and reconstruction

- [x] Dependency-closure planner (`plan`) and per-export dependency provenance in the manifest.
- [ ] Pre-export UI preflight with estimated files and missing dependencies before the export starts.
- [x] Headless synchronized animation set builder (`animset`) for FP/TP/gun clip pairs.
- [ ] Bulk animation selection/export in the app UI.
- [ ] Per-segment montage layout (native sections/slots/times).
- [ ] Native level streaming.
- [ ] Niagara/VFX reconstruction adapter.
- [ ] PhysX trimesh decoding or a verified complex-collision alternative.
- [ ] Landscape/shape/gameplay actor reconstruction.

### P2 — hardening and parity

- [ ] Full benchmark suite (cold/warm discovery, export time, peak memory, output size).
- [ ] Cross-destination parity tests for meshes, materials, animations and maps.
- [ ] Plugin build automation (MSVC/UBT) in CI or a documented reproducible container.
- [ ] Cache versioning/invalidation tests and index compaction.
- [ ] Code signing and mandatory update checksums.

## 12. Reproduction

Prerequisites: .NET 10 SDK, a local Valorant install, and the CUE4Parse submodule.

```powershell
dotnet build ValorantPorting.sln -c Release
dotnet build tests/export/GoldExport.csproj -c Release -o ValorantPorting/bin/Release/net10.0-windows

# No game files required:
ValorantPorting/bin/Release/net10.0-windows/GoldExport.exe selftest

# Game files required:
$env:VALORANT_PAKS = "F:\Riot Games\VALORANT\live\ShooterGame\Content\Paks"
$env:VALORANT_PORTING_AUDIT_OUT = "C:\Users\<user>\AppData\Local\Temp\opencode\gold-export"
ValorantPorting/bin/Release/net10.0-windows/GoldExport.exe inventory
ValorantPorting/bin/Release/net10.0-windows/GoldExport.exe census
ValorantPorting/bin/Release/net10.0-windows/GoldExport.exe graph 0 "Characters/Wushu"
ValorantPorting/bin/Release/net10.0-windows/GoldExport.exe plan "/Game/Characters/Wushu/S0/3P/Models/TP_Wushu_S0_Skelmesh" 4
ValorantPorting/bin/Release/net10.0-windows/GoldExport.exe coverage "<export-root>"
```

Expected key outputs:

```text
INVENTORY registry=40787 packages=292356 maps=927 characters=30 skins=1443 families=20 charms=929 map_assets=28 anim_registry=0 anim_packages=22823
GRAPH ... "CandidatePackages":694 ... "FailedPackages":0 ... "MissingProjectPackages":0 ... "Cycles":5 ...
```

The `graph` command writes `asset-index.json` (cache), `graph-<filter>.json`, `graph-<filter>.edges.tsv` and
`graph-<filter>.cycles.txt` under the audit output folder.

## 13. Appendix — current fidelity declaration

The manifest report is authoritative per export. The current platform-level approximations are:

- VFX: metadata-only for Unreal; Blender uses particle proxies.
- Collision: source simple hulls where available; render-mesh complex-as-simple where only cooked collision exists;
  box fallback for the remainder.
- Materials: portable PBR masters, not the original Valorant graph.
- Montages: native sections/slots/notifies, composed clip per segment; per-segment layout metadata-only.
- Maps: native actor/component reconstruction; no native level streaming; no landscape/shape/gameplay actor rebuild.
- Audio: WAV/attenuation preserved; native sound graphs not rebuilt.
- LODs: native chain; omitted source LODs reported.
- Additive animations: experimental self-base composition.

Any future claim of 1:1 parity must remove the corresponding line from this list and add a numeric/visual validation
reference to the relevant fidelity report.
