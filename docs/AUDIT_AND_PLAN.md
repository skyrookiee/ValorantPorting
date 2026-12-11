# ValorantPorting - audit and remediation plan

> **Historical document.** The current-state audit is
> [PLATFORM_AUDIT_2026-12-12.md](PLATFORM_AUDIT_2026-12-12.md). This page is kept for history; statements such as
> "Unreal is sender-only" predate the native Unreal map/material/animation work.

Date: 2026-12-10  
Scope: repository/forks, game-data pipeline (AES + mappings), Blender agent/gun animation pipeline, C# app quality and release process.

---

## 0. Executive summary

- **The project is a fork, and now lives under your account.** `barboncino2901/ValorantPorting` is a GitHub fork of the archived `Ka1serM/ValorantPorting`; `barboncino2901/CUE4Parse` is a GitHub fork of `FabianFG/CUE4Parse`. We created `skyrvkh/ValorantPorting` and `skyrvkh/CUE4Parse`, moved `origin` to your forks, kept the barboncino repos as `upstream`, repointed `.gitmodules`, and pushed commit `5d22ab7`.
- **`E:\IDM\CUE4Parse-Natives.dll` is not a hardcoded path.** `BlenderAddonInstaller.AppFolder` is the directory of the running executable. The app embeds `CUE4Parse-Natives.dll`, extracts it beside `ValorantPorting.exe`, and CUE4Parse loads it from the assembly directory. Running the exe from `E:\IDM` therefore creates the DLL there. No source or history contains `E:\IDM`.
- **The AES key is stable and does not need to be extracted from the game executable.** The key in `UedbMappings.FallbackAesKey` is the same key `uedb.dev` returns as `mainAesKey`/`staticKey` for every published version from 11.04 through 13.09. The installed 13.11 paks decrypt with it. The key is a content key, not a value the shipping exe exposes; extracting it from the exe is not a practical or safe path (and process-memory dumping is an anti-cheat/ToS risk).
- **Mappings are the real patch-dependent artifact, and `uedb.dev` is already stale.** Its newest Valorant mapping is `VALORANT_13.09` (2026-10-27); the installed game is 13.11 (2026-12-01). We therefore tested static generation from the game executable.
- **`Ka1serM/UsmapGen` works on the real Valorant 13.11 executable.** Version 1.0.0 generated a 695 KB `.usmap` from `VALORANT-Win64-Shipping.exe` in **7.2 s**, without launching the game. CUE4Parse loaded it and **200/200 evenly spaced packages**, **40/40 “Characters”**, **40/40 “Ascent”**, **10/10 “Hush”** and **3/3 “Snowfall”** packages. It has more types than the stale uedb mapping (16,416 vs 16,303) and 246 types uedb lacks.
- **The agent+gun animation problem is a Blender add-on bug, not a modelling/export bug.** The dominant cause: every animation import overwrites the scene frame range, and the last scene step is normally the gun, so the scene ends at the gun animation’s end and the agent animation appears to stop/hold. Secondary causes: refused animations are treated as applied, missing `SceneTarget` values deselect the armature/import the gun unattached, and the scene exports all agent models even when only one is animated.
- **Local-first mapping/AES flow is both feasible and desirable.** `UsmapGen` can run from the app on the local exe; the fallback AES key and an optional local `aes.key` remove the need to contact `uedb.dev` at startup. Online lookup should remain only as a last-resort fallback.
- **Release/security debt is significant.** The self-updater can install an unsigned release when GitHub supplies no digest; live-mode chunking trusts an unverified third-party manifest and disables certificate revocation checks; several dependencies have known advisories; there is no push/PR CI, no tests in the release path, no app license/third-party notices, and the CUE4Parse fork is 159 upstream commits behind with 3 local patches.

### Progress since this audit (2026-12-10)

- Repositories: forks under `skyrvkh` created; remotes split; `.gitmodules` repointed (`5d22ab7`).
- Local mappings: embedded pinned UsmapGen (`a7b3735`), generator service (`d6bd2ce`), local-first mapping/AES
  resolution (`fef9b0a`), null-safe recovery (`8240b57`). Validated on the installed 13.11 build: 8.4 s first
  generation, 0.3 s cache hit, 694,998-byte mapping, 200/200 packages, local `aes.key` override works.
- Blender agent+gun: scene timeline union (`557775d`), refused-animation abort (`211b7d0`), missing-target abort
  (`14db186`), gun-view rig selection (`34fd1fc`), only-animated-model export (`839f8b2`), visible missing-socket
  error (`49ee46b`). Headless Blender 5.2 tests added (`c73b0ba`, extended in `49ee46b`).
- Still open: H6 (scope/main gun armature), H8 (scope selection), H9 (per-animation offset), H10 (action slots/NLA),
  Phase 3/4 release hardening, and the CUE4Parse rebase.

---

## 1. Repository, forks and supply chain

### 1.1 Fork verification

| Repo | GitHub relationship | Evidence |
|---|---|---|
| `barboncino2901/ValorantPorting` | Fork of `Ka1serM/ValorantPorting`; parent archived, “Succeeded by Verylia” | GitHub API `fork: true`, `parent.full_name = Ka1serM/ValorantPorting` |
| `barboncino2901/CUE4Parse` | Fork of `FabianFG/CUE4Parse` | GitHub API `fork: true`, `parent.full_name = FabianFG/CUE4Parse` |
| `skyrvkh/ValorantPorting` | New fork of barboncino’s repo | GitHub API/`gh repo fork`; `origin` now points here |
| `skyrvkh/CUE4Parse` | New fork of barboncino’s CUE4Parse | GitHub API/`gh repo fork`; `origin` now points here |

Local remote layout after the change:

- Main repo: `origin = skyrvkh/ValorantPorting`, `upstream = barboncino2901/ValorantPorting`.
- CUE4Parse: `origin = skyrvkh/CUE4Parse`, `barboncino = barboncino2901/CUE4Parse`, `upstream = FabianFG/CUE4Parse`.
- `.gitmodules` now points at `https://github.com/skyrvkh/CUE4Parse.git`, branch `valorantporting`.
- Main repo commit `5d22ab7` contains only the `.gitmodules` change.

### 1.2 CUE4Parse divergence

Checked-out commit: `6d8799ac` on `valorantporting` (also the submodule pin).

- Merge base with upstream: `eecbd416` (“MakeFromColorTemperature”, 2026-09-26).
- **159 upstream commits ahead / 3 fork-only commits ahead** (`git rev-list --left-right --count upstream/master...HEAD` = `159 3`).
- Fork-only commits:
  - `6cc775cf` — USD `OverrideVertexColors` for instanced meshes; `ExportSession.ReuseTexturesWrittenAfter` (used by map export).
  - `458fd82b` — optional Wwise on-demand sound-bank loading.
  - `6d8799ac` — on-demand Wwise mode skips missing media quietly.
- Upstream is very active; staying 2.5 months behind is a parser-correctness and security risk.

Recommendation: schedule a dedicated rebase/merge to a tested upstream commit, keep the three patches as a maintained patch set or upstream them, and add CI that builds the app against both the fork pin and upstream `master`.

### 1.3 Native DLL path (`E:\IDM`)

`BlenderAddonInstaller.cs`:

```csharp
private static string AppFolder =>
    Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
...
var target = Path.Combine(AppFolder, "CUE4Parse-Natives.dll");
```

`CUE4Parse-Natives.cs` loads the library by name with assembly-directory probing. There is **no** hardcoded `E:\IDM` or machine path in the repository. The app also embeds the Blender add-on ZIP and vgmstream; these are unpacked at runtime, not downloaded.

Caveat: `App.xaml.cs` uses `Directory.GetCurrentDirectory()` for `Assets`, `Exports` and `.data`, while natives/updates use the exe directory. A shortcut with a different working directory splits app data across two folders (see §4).

### 1.4 Build baseline

- `dotnet build` / project-reference build succeeds with the .NET 10 SDK.
- Nullable-reference warnings are pervasive (CS860x/CS861x), plus obsolete CUE4Parse API warnings and package vulnerability warnings (RestSharp, DotNetZip, ImageSharp, Microsoft.Bcl.Memory).
- No test project is part of the app build or release workflow.

### 1.5 Release/update trust

- Workflow is manually triggered (`workflow_dispatch`) and publishes `ValorantPorting.exe`, the natives DLL, the add-on ZIP and the standalone importer.
- `UpdateService` accepts a release asset with **no digest** (only verifies if GitHub supplies one) and starts the downloaded exe without Authenticode/signature verification. A compromised GitHub release is arbitrary code execution for users.
- No app `LICENSE`, `NOTICE`, or third-party notices; CUE4Parse is Apache-2.0, the PSK/PSA importer is GPL-2.0-or-later, UsmapGen is MIT.

---

## 2. Game-data pipeline: AES and mappings

### 2.1 Current flow

`CUE4ParseViewModel.Initialize()`:

1. `UedbMappings.ResolveMappings(MappingsDir)` always calls `https://uedb.dev/api/games/valorant`.
2. Downloads the newest ZStandard `.usmap`, verifies SHA-256 if supplied, saves it, and sets `AesKey` from `mainAesKey`.
3. Falls back to the newest local `*.usmap` and the hardcoded AES key if the network fails.
4. Loads the mapping into `FileUsmapTypeMappingsProvider`, downloads Oodle if needed, mounts paks, submits the AES key.

Problems:

- Network is contacted even when a valid local mapping and key already exist.
- The newest local mapping is selected by file mtime, not by game build, so a freshly downloaded stale mapping wins.
- uedb is at 13.09 while the installed game is 13.11.

### 2.2 AES key findings

- `FallbackAesKey` = `0x4BE71AF2459CF83899EC9DC2CB60E22AC4B3047E0211034BBABE9D174C069DD6`.
- `uedb.dev` returns that same value as `mainAesKey` for every version from 11.04 through 13.09, and as `staticKey`.
- The installed 13.11 paks decrypt successfully with it in the test harness.
- The key is not a build-specific secret embedded in the shipping exe. Static extraction from the exe is not a viable design; runtime memory dumping is an anti-cheat/ToS risk and should not be automated.
- Recommendation: **local-first key resolution** — optional `Mappings/aes.key` override, else the built-in key. Do not contact the network for the key. Keep online key retrieval only as part of the last-resort mappings fallback (or drop it entirely and document rotation).

### 2.3 UsmapGen spike (the important result)

Tool: `Ka1serM/UsmapGen` v1.0.0 (MIT), Windows binary 4,037,632 bytes, SHA-256 `A6F5D8C0D7189CB4639A3D873F6B4218EC5B9935047C6758D8A7D4311F3FF72F`.

Command:

```powershell
usmapgen.exe "F:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe" VALORANT.usmap
```

Result:

```
Reading ...VALORANT-Win64-Shipping.exe
Wrote ...VALORANT.usmap
warning: The usmap has no versioning: The executable has no build version string ...
EXIT=0 ELAPSED=00:00:07.2345582
VALORANT.usmap  694,998 bytes
```

Validation with CUE4Parse (same AES key and Oodle DLL, local 32 paks, 413,052 files):

| Mapping | Types | Enums | Packages loaded |
|---|---:|---:|---|
| UsmapGen 13.11 local | 16,416 | 2,801 | 200/200 evenly spaced |
| uedb 13.09 | 16,303 | 2,793 | 200/200 evenly spaced |
| UsmapGen local, “Characters” | — | — | 40/40 |
| UsmapGen local, “Ascent” | — | — | 40/40 |
| UsmapGen local, “Hush” | — | — | 10/10 |
| UsmapGen local, “Snowfall” | — | — | 3/3 |

Mapping diff (local vs uedb 13.09): 246 types only in the local mapping, 133 only in uedb (examples are `DEPRECATED_*`), 88 shared types with different property counts/super types (e.g. `InstancedStaticMeshComponent` 13 vs 11, several Riot UI classes). This is consistent with the executable being newer, not with a malformed mapping.

Caveats:

- UsmapGen v1.0.0 writes reflection/native types, not Blueprint-defined types; CUE4Parse still reads those from packages. Our package tests are the acceptance check for this.
- The output has no engine/package version header because Valorant’s exe has no `branch-CL-changelist` string. CUE4Parse’s `VersionContainer(EGame.GAME_Valorant)` supplied the versions in our tests.
- Map-struct-type overrides (`MapStructTypes.json`, PR #15) are not in the v1.0.0 release. If map export exposes missing struct types, either build a newer UsmapGen from a pinned commit or add the JSON overrides.
- UsmapGen must be pinned and hash-verified in CI. Do not silently download the latest release at runtime.
- `Ka1serM/UsmapGen` issue #18 (Riot TFT) failed on a packed binary; Valorant’s exe is not packed in the same way and succeeded here. This is version-specific and must be covered by a startup self-check.

### 2.4 Recommended local-first architecture

```
startup
  └─ resolve game exe from ArchivePath
      └─ reuse local mapping if cache key matches exe (size+mtime or SHA-256)
          └─ else run embedded usmapgen.exe → temp .usmap
              └─ validate with FileUsmapTypeMappingsProvider
                  └─ atomic rename to Mappings/VALORANT_local_<key>.usmap
                      └─ use it (no network)
  └─ if generation/validation fails → existing uedb.dev fallback
      └─ if that fails → newest local mapping
```

Rules:

1. **No network when a local mapping for this exe exists and validates.**
2. **No network for AES.** Use `Mappings/aes.key` (trimmed, 0x/64-hex) if present, else the built-in key. Validate length/format and log the source (never the full key).
3. Cache identity is the game exe, not a version string: use `Length + LastWriteTimeUtc.Ticks` in the filename/sidecar; optionally SHA-256 for stronger identity.
4. Generate to a temp file; validate by loading it; only then move it into `Mappings/`. Keep the old mapping on failure.
5. Run generation asynchronously (7 s observed; allow 60 s timeout) and log progress. Do not block the UI thread.
6. If `usmapgen.exe` is missing (dev build), skip straight to the existing online/local fallback.
7. Keep the online path for first run on machines where the exe is unavailable; it is a fallback, not the default.

### 2.5 Acceptance tests for §2

- With network disabled and a current local mapping: startup uses it, logs “local mapping”, makes zero HTTP requests.
- With a changed exe (mtime/size) and network disabled: startup generates a new mapping, validates it, uses it.
- With `usmapgen.exe` removed: startup falls back to the existing local/uedb path and still starts.
- With a corrupt `usmapgen.exe` output: temp file is discarded, old mapping remains, user sees an actionable error.
- `Mappings/aes.key` containing a valid key overrides the built-in key; malformed content is ignored with a warning.
- Generated mapping parses “Characters”, “Hush”, “Snowfall” and “Ascent” packages (the smoke set used in this audit).

---

## 3. Blender agent + gun animation diagnosis

### 3.1 Flow

- C# `SendScene` builds ordered steps: agent model, gun model (`SceneTarget = agent:<rig>`), ability, then agent/gun/ability animations (`MainViewModel.Scene.cs:379-445`). A scene is one `Data.Type = "Scene"` message.
- Blender `import_scene` maps armatures to `agent:TP/FP/CS`, `gun`, `ability`; gun import attaches the gun object with a `CHILD_OF` constraint to `R_WeaponPoint`; animation import creates pose-bone fcurves on the target armature (`__init__.py:1060-1078, 1354-1417, 2171-2208`).
- The object/bone split is sound: the gun object follows the hand, and gun actions animate gun bones. The problems are timeline handling, failure handling and target selection.

### 3.2 Findings, in priority order

**H1 — The last animation overwrites the scene timeline (agent “stops”).**  
`_apply_animation` calls `psaimport(..., bUpdateTimelineRange=True)` for every clip (`__init__.py:1368, 1376, 1393`). `psaimport` sets `scene.frame_start = 0` and `scene.frame_end` to that action’s end (`valorant_psk_psa_b5.py:2035-2042`). `import_scene` never unions the ranges. Gun animations are appended last, so `frame_end` becomes the gun’s end; the agent action continues past it but is not played.  
Repro: agent `Run` (repeat 3) + gun `Reload`; after import `frame_end` equals the reload end.  
Fix: apply scene steps with `bUpdateTimelineRange=False`, then set the scene range to the union of all armature actions after the loop.

**H2 — A refused animation is treated as applied.**  
`psaimport` returns `False` on skeleton mismatch (`valorant_psk_psa_b5.py:1569-1593`), but `_apply_animation` ignores the return (`__init__.py:1368, 1376, 1393`). `import_animation` then reads the armature’s existing action, adds sounds/effects to it, and records the failed step in presets (`__init__.py:1109-1147`).  
Repro: apply a valid gun animation, then a different-skeleton animation in Replace mode; the old action keeps playing and the preset records the failed one.  
Fix: return a success flag, abort on `False`, and verify a new action was actually assigned before side effects.

**H3 — Missing `SceneTarget` clears the selection / imports the gun unattached.**  
When `target not in rigs`, the code only `continue`s for animations (`__init__.py:2180-2186`). A gun falls through with `holder = None`, so `import_response` imports it without a constraint; only a log warning is emitted. Also `select_only(None)` deselects everything, so an animation step without a target then fails with “No armature selected.” C# can emit `agent:CS`/`agent:FP` targets the agent’s Models choice does not contain (`MainViewModel.Scene.cs:379-404, 422-423`).  
Fix: abort the step with a user-visible error when a requested target is missing; when target is null, leave the user’s selection alone.

**H4 — All agent models are exported, but only one is animated.**  
`needed` is computed at `MainViewModel.Scene.cs:401` but never used; `ExportSceneAsset(agent)` uses all `agent.Choices.Models`, and `ExportHelpers.Character` adds FP/TP/CS meshes (`ExportHelpers.cs:129-145`). A TP scene imports resting FP arms/CS body, which looks like a broken or missing gun.  
Fix: export only the needed model (plus any model the gun animation requires), or hide non-target armatures after import.

**H5 — Gun view fallback can put a 1P animation on the 3P rig.**  
`rig` defaults to TP when there is no agent animation (`MainViewModel.Scene.cs:379-380`), and `AskAboutGunView` only runs when `SceneAgentAnimation` exists (`:386-399`). A `GN_` (1P) gun animation then plays on `agent:TP` without a warning.  
Fix: derive the rig from the gun animation when no agent animation exists, and run the view check whenever the views differ.

**H6 — `rigs["gun"]` can select a scope/magazine armature.**  
If the gun body is static (not in `new_rigs`), the fallback picks the first `GN_` armature, often a scope (`__init__.py:2204-2206`). Animating that leaves the body static.  
Fix: carry the main gun armature id from C# or abort/warn when the resolved main is not an armature.

**H7 — `attach_to_bone` fails silently when the socket is absent.**  
It returns `False` if the bone is missing (`__init__.py:1062-1063`), and the gun import ignores the return (`:2410-2423`). A CS/ability rig without `R_WeaponPoint` leaves the gun unattached.  
Fix: check the socket, try documented fallbacks (`R_WeaponMaster`, `R_Hand`), and show an error if none exist.

**H8 — Standalone gun animations can target a selected scope.**  
Every new gun armature gets the same `vp_filter` (`__init__.py:2281-2285`), so selecting a scope reports a weapon and `import_animation` animates the scope instead of the body.  
Fix: set the filter only on the main gun armature, or resolve the body via `CHILD_OF` before applying.

**H9 — All actions start at frame 0; no per-animation offset.**  
`psaimport` writes keys at `i * frame_scale` (`valorant_psk_psa_b5.py:1958-1972`); the payload has no start-frame field (`BlenderService.cs:62-94`). Agent and gun animations share a rate but not an event timeline.  
Fix (later): optional `StartFrame` in the message, shift fcurves or use an NLA strip.

**H10 — Action-slot/NLA edge cases on re-application.**  
`psaimport` only sets `action_slot` when it is `None` (`valorant_psk_psa_b5.py:2030-2033`); old NLA tracks are not cleared/muted (`:1700-1714`). Applying a second animation can leave a stale slot or blend.  
Fix: always set the slot after assignment; mute/clear previous tracks for Replace mode.

### 3.3 Blender test plan

- Headless Blender 5.2 test that creates two armatures/actions with different lengths, runs the scene-union helper, and asserts `frame_end = max(lengths)`.
- Test that `_apply_animation` returns `False` on a skeleton mismatch and that no sounds/preset step are recorded.
- Test scene import with a missing `agent:FP` target: the gun is not imported unattached; the user gets one error.
- Manual: agent `Run` ×3 + gun `Reload`; scrub to the end, both continue; apply a 1P gun animation to a 3P scene and get the view prompt.

---

## 4. C# app audit (condensed)

| # | Severity | Finding | Evidence | Direction |
|---|---|---|---|---|
| 1 | High | Updater accepts releases without a digest and never verifies Authenticode | `UpdateService.cs:66-69, 99-100, 106-124` | Require SHA-256 + code-sign releases; verify signer in updater |
| 2 | High | Live mode trusts a third-party manifest, disables certificate revocation, accepts cached chunks on existence, can dereference null on non-200 | `ValorantApiEndpoint.cs:20, 69-79, 84-119, 255-266` | Validate chunk lengths/hashes, atomic `.tmp` writes, enable CRL, handle non-success |
| 3 | High | UI-thread blocking and forced compacting GC on tab loads; 10 s map wait; 1 ms pause spin | `MainView.xaml.cs:172`, `AssetHandlerViewModel.cs:148-153`, `MemoryHelper.cs:10-14`, `MainViewModel.cs:885-902`, `Pauser.cs:19-21` | Move loads off UI thread, background GC, cancellation/semaphore |
| 4 | High | Logging can crash startup before the UI logger exists; no durable log file; fatal errors are swallowed | `App.xaml.cs:31-54, 63-77`, `AppLog.cs:11-19` | Initialize buffered/file logger first, log stacks, exit safely after fatal |
| 5 | Medium | Invalid install leaves `Provider` null but `IsReady` true | `CUE4ParseViewModel.cs:30-45, 51-52`, `MainViewModel.cs:556-582` | Result type + fail-fast setup screen |
| 6 | Medium | Startup detection overwrites a valid user path; language setting ignored | `StartupViewModel.cs:31-44`, `AppSettings.cs:27`, `CUE4ParseViewModel.cs:21` | Only auto-detect when empty; apply language or remove it |
| 7 | Medium | Data roots are split between cwd and exe dir; settings load/save can throw | `App.xaml.cs:16-18`, `CUE4ParseViewModel.cs:23`, `AppSettings.cs:43-54` | Single data root, atomic writes, corruption defaults |
| 8 | Medium | Blender/Unreal transport uses ASCII, so non-ASCII paths corrupt; add-on replacement is non-atomic | `BlenderService.cs:143-145`, `UnrealService.cs:29`, `BlenderAddonInstaller.cs:124-127, 166-176` | UTF-8 protocol, extract-then-swap with rollback |
| 9 | Medium | Async/exception handling is inconsistent; English message matching; nullable derefs | `MainView.xaml.cs:40, 76, 192, 386`, `MainViewModel.cs:664, 1112-1191` | Catch per command, use `IOException`/HResult, guard selections |
| 10 | Medium | No push/PR CI, analyzers or tests; actions pinned to tags; version duplicated | Workflow lines 3-9, 19-27, 51; csproj line 8 | CI on push/PR, pin SHAs, validate version/changelog, add tests |
| 11 | Medium | Vulnerable/unused dependencies | csproj 26-35; build NU190x warnings | Remove DotNetZip/YamlDotNet, update RestSharp/MVVM/ImageSharp |
| 12 | Medium | Licensing/attribution missing from app/release | repo root; README credits | Add LICENSE/NOTICE/THIRD_PARTY_LICENSES, GPL source offer |
| 13 | Medium | CUE4Parse fork 159 commits behind with 3 local patches | §1.2 | Rebase/merge + CI against upstream |
| 14 | Low | Dead/misleading UI and code: Unreal send has no receiver, empty Blender settings, stale “natives not included” message, diagnostics always built | `MainView.xaml:1109`, `BlenderViewModel.cs:5-7`, `AnimationExport.cs:92-93`, `ExportHelpers.cs:431-532` | Remove/finish, compile out diagnostics |
| 15 | Low | Fallback AES key in source (now intentional local key) | `UedbMappings.cs:17` | Validate format, support local override, document rotation |

---

## 5. Remediation plan (small, buildable commits)

### Phase 0 — repository hygiene (done)

- `5d22ab7` — point CUE4Parse submodule at `skyrvkh` fork.
- Forks created; remotes split into `origin`/`upstream`; branches pushed.

### Phase 1 — local-first game data

| Commit | Work | Acceptance |
|---|---|---|
| `docs: add audit and remediation plan` | This document | Markdown review |
| `build: pin usmapgen 1.0.0 for local mapping generation` | CI download + SHA-256 check; embed conditional resource; MIT notice; `.gitignore` already excludes `Natives/` | `dotnet build` embeds the exe; missing file still builds |
| `feat: generate mappings from the game executable` | `LocalMappings` service: derive exe path, cache key, async run, validate, atomic move | Unit tests + manual run on installed game |
| `feat: prefer local mappings and AES key over online` | Rework `UedbMappings.ResolveMappings`: local mapping → generate → online fallback; `Mappings/aes.key` override; no key HTTP | Network-disabled test makes zero requests |
| `test: cover local mapping cache and key resolution` | Isolate pure helpers (version/cache/key parsing) | Tests pass in CI |

Implementation notes:

- Derive exe from `ArchivePath`: `..\..\..\Binaries\Win64\VALORANT-Win64-Shipping.exe` from `ShooterGame\Content\Paks`, with a `*Shipping.exe` fallback search under `ShooterGame\Binaries\Win64`.
- `FileVersionInfo` is empty for the Valorant exe; use `Length + LastWriteTimeUtc.Ticks` (or SHA-256) as cache identity.
- Do not put the generated mapping in the repo; write under the existing `Mappings/` directory.
- If `usmapgen.exe` is absent, log once and use the existing fallback.
- Keep online fallback code but make it last; never let it block startup when local data exists.

### Phase 2 — Blender agent+gun correctness

| Commit | Work |
|---|---|
| `fix(blender): keep scene timeline across agent and gun animations` | Pass `bUpdateTimelineRange=False` for scene steps; union action ranges afterward (H1) |
| `fix(blender): abort when an animation is refused` | Return success from `_apply_animation`; no sounds/preset on failure (H2) |
| `fix(blender): abort scene steps with missing targets` | No unattached gun, no `select_only(None)` (H3) |
| `fix(blender): animate only the exported agent model` | Use `needed`/hide non-target rigs (H4) |
| `fix(blender): resolve gun view and main armature` | H5/H6/H7/H8 |
| `test(blender): headless scene timeline and failure tests` | Blender 5.2 `--background` tests |

### Phase 3 — reliability and security

- Updater: require digest, verify Authenticode signer, separate updater process.
- Live mode: chunk length/hash validation, atomic writes, restore CRL checks, longer retry/timeout.
- Logging: file sink first, crash dialog with log path, global task exception handler.
- Data root: single root, atomic settings, migration.
- Transport: UTF-8, versioned protocol, ACK/retry.
- Dependencies: remove unused, update vulnerable, add `dotnet list package --vulnerable` to CI.
- Licensing: app LICENSE, NOTICE, third-party licenses, GPL source offer.

### Phase 4 — CUE4Parse and CI

- Rebase/merge to a tested upstream commit; keep the 3 patches; run `CUE4Parse.Tests`.
- Add push/PR workflow: restore, build, test, analyzers, vulnerability scan; pin action SHAs.
- Add `global.json`, lock files, SBOM/checksums, release signing.

### Phase 5 — documentation

- README: local mapping generation, AES key source/rotation, troubleshooting, Blender 5.2.
- CHANGELOG entries per small commit/feature.

---

## 6. Decisions and risks

1. **UsmapGen binary vs source build.** Start with the pinned v1.0.0 binary in CI (fast, reproducible via SHA-256). Revisit building from source if map-struct-type overrides are needed or the binary stops working on a new game build.
2. **Native-only mappings.** Local mappings omit Blueprint types; CUE4Parse reads those from packages. The 200-package + Characters/Ascent/Hush/Snowfall smoke set is the gate. If a real export regresses, merge local native mappings with the last known-good uedb mapping (complex, only if needed).
3. **AES rotation.** The key has been stable, but do not assume it forever. Local override file + clear decryption error + optional online fallback is the safety net.
4. **Anti-cheat.** Reading the signed exe as data and reading paks is passive. Do not add process injection, memory dumping, or game launching to the app.
5. **Large refactors.** The audit’s C# findings are not prerequisites for the local mapping/Blender fixes; schedule them as separate PR-sized commits to keep reviewable history.
