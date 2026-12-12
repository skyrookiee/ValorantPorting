# Reliability, security and validation

This document covers the failure boundaries that matter for a tool that reads untrusted game containers, writes
files and drives Blender over a local socket. It separates direct observations from hardening proposals.

Documentation-only; no source code was changed.

## 1. Blender delivery is fire-and-forget

### Observation

`BlenderService.SendMessage` serializes the export, splits it into 4 KB UDP chunks, sends them to
`localhost:24283`, then sends the literal `MessageFinished` (`BlenderService.cs:126-153`). The add-on receives chunks
until `MessageFinished` and starts the import (`ValorantPortingBlender/__init__.py:64-101`). There is **no
acknowledgement** back to the app and no import result.

The callers log success immediately:

```text
Sent {name} (upper + lower body) to BLENDER in 0.123s.
Sent {item.Title} to BLENDER in 0.123s.
Sent {data.Name} (N models, M animated) to BLENDER in 0.123s.
Sent scene {name} (N steps) to BLENDER in 0.123s.
```

(`MainViewModel.cs:337`, `445`, `1224`; `MainViewModel.Scene.cs:554`; `MainViewModel.Sounds.cs:250`.)

`SocketServiceBase.PingServer()` exists and sends/receives `"Ping"`, but `BlenderService` never calls it. A stale
`BlenderSelectionListener.LastHeard` check only produces a warning after 10 seconds; it does not prevent the send.

### Impact

- If Blender is closed, the app still says “Sent”.
- If the add-on receives the message but the import fails, the app still says “Sent”.
- If the import partially succeeds (mesh imported, animation failed), the user sees success.
- Large messages (>48 KB) are written to `%TEMP%\ValorantPorting\message-<guid>.json`; the file is not deleted after
  the add-on reads it. Repeated exports accumulate temp files.

### Recommendation

Add a request/response protocol with message IDs:

```text
app -> addon: { id, type, payload }
addon -> app: { id, state: "received" }
addon -> app: { id, state: "imported", objects: N, actions: M, errors: [...] }
addon -> app: { id, state: "failed", error: "..." }
```

The UI should display the states separately: **prepared → sent → received → imported → saved → reopened**. A
timeout should mark “no response”, not “success”. Reuse `PingServer` as a preflight. Delete the temp message file
after the add-on acknowledges receipt or after a timeout.

### Acceptance

- Closing Blender before a send produces a visible failure, not “Sent”.
- A deliberately broken import produces a failed state with the add-on error.
- A successful import reports object/Action counts.
- No temp message file remains after a successful or failed import.

## 2. Local socket trust boundary

### Observation

- The add-on binds a UDP socket to `localhost:24283`.
- The app listens on `localhost:24284` for selection/preset messages.
- Messages are plain JSON/text; there is no authentication, nonce, signature or origin check.
- Large messages can point the add-on at an arbitrary local JSON file (`MessageFile`), and the JSON contains local
  filesystem paths (`AssetsRoot`, `AnimationPath`, `MapPath`).
- The add-on imports files from those paths; it does not execute arbitrary code from the JSON.

### Impact

Any local process can send a message that makes Blender import local assets, allocate memory or write markers. The
blast radius is local and limited to the add-on's import behavior; it is not remote code execution. Still, a
malicious local process could cause denial of service, unexpected file access or confusion.

### Recommendation

- Bind to `127.0.0.1` explicitly (already `localhost`, but be explicit).
- Add a per-session random token in the add-on hello and require it in every message.
- Validate `MessageFile` exists under the app temp folder and is a regular file.
- Cap message size, chunk count and import counts.
- Reject paths outside the configured assets root or the temp message folder.
- Keep the selection channel read-only (it currently only parses tags/preset JSON).

### Acceptance

- A message without the session token is rejected.
- A `MessageFile` outside the allowed folder is rejected.
- A 100 MB message is rejected before allocation.
- The add-on logs the rejection reason.

## 3. Update integrity

### Observation

`UpdateService` reads GitHub release assets and verifies SHA-256 when the release provides a `digest`
(`UpdateService.cs:71-105`). The check is conditional:

```csharp
if (asset.Sha256 != null && !Sha256Of(file).Equals(asset.Sha256, ...))
    throw ...
```

If an older release lacks a digest, the download is accepted without a checksum. Release binaries are not
code-signed.

### Recommendation

- Require a digest for every asset; refuse to install a release without one.
- Pin the expected repository/owner and do not follow arbitrary download URLs.
- Add a release manifest signed by the project key (or at least a SHA-256 file hosted with the release).
- Code-sign the executable and add-on ZIP if distribution scale justifies it.
- Verify the add-on ZIP contents (no path traversal, expected files only) before installation.

### Acceptance

- A release without a digest is refused with a clear message.
- A tampered asset fails before any file is moved.
- The updater does not leave `.old` files on failure.

## 4. Parser robustness

### Measured

| Scan | Packages/objects | Failures |
|---|---:|---:|
| Full class scan | 293,283 packages | **0** |
| Ability class scan | 14,684 packages | **0** |
| Attachment class scan | 11,929 packages | **0** |
| Melee class scan | 25,895 packages | **0** |
| Finisher class scan | 7,562 packages | **0** |
| Buddy class scan | 13,147 packages | **0** |
| Totem class scan | 1,270 packages | **0** |
| Skin CDO census | 1,443 CDOs | **0** |
| Character animation load | 10,727 files | **3** |
| Agent animation state audit | 30 agents / 211 refs | **0 missing** |

The zero-failure header scans are strong evidence that the provider mapping handles this game build. They do not
prove that every object payload is robust: class scans read headers, and the CDO census reads a narrow set of
properties. Malformed/unsupported payloads can still throw.

### Recommendation

- Add a fuzz/negative corpus: truncated package, bad name map, missing bulk data, mismatched class, cyclic import.
- Wrap every object load in a per-asset try/catch with a structured error record (path, class, stage, message).
- Distinguish “unsupported class” from “corrupt data” from “missing dependency”.
- Add a `--strict` mode that fails the export if any requested object could not be read.
- Keep the three known character-animation load failures as a fixture; explain or fix them.

### Acceptance

- A corrupted package fails one asset, not the whole scan.
- The error record identifies the package/object/stage.
- The UI can export “best effort” or “strict”; the difference is visible.

## 5. File and path safety

### Observation

- `ExportManifest.SafeName` replaces `Path.GetInvalidFileNameChars()`; it does not add a length limit or reserved-name
  handling.
- Export paths are built from source names and manifest names; the code generally uses `Path.Combine`.
- The add-on receives absolute paths from the app and imports them; it does not independently validate the root.
- Temp message files use a GUID and a fixed folder.

### Recommendation

- Add a `SafeRelativePath` helper that rejects rooted paths, `..`, alternate data streams and reserved device names.
- Enforce a maximum path length (Windows 260 legacy vs long-path support).
- Normalize and verify every output path stays under the export root.
- Write to a temp file and atomically move on success; clean partial files on failure.
- Log the resolved absolute path for every export.

### Acceptance

- A crafted asset name cannot escape the export root.
- A failed export leaves no partial manifest claiming success.
- Long paths either work or fail with a clear message.

## 6. Cache integrity

### Observation

`AssetIndex` and `AnimationIndex` write JSON to a GUID temp file and `File.Move(..., overwrite: true)`
(`AssetIndex.cs:443-445`, `AnimationIndex.cs:155-157`). This is atomic on the same volume. Cache keys include schema,
app version, game update and provider file count; per-package hits check file size. A parse failure falls back to a
rescan.

Weaknesses:

- provider file count + newest timestamp can miss a patch;
- per-package timestamp/hash is not checked;
- no visible cache state/age in the UI;
- no corruption quarantine or statistics;
- a background index build requires a restart to include new entries.

### Recommendation

- Use per-package size + mtime, optionally a cheap content hash of the first/last block.
- Publish immutable snapshots and swap a `current.json` pointer.
- Validate counts and a sample before publishing.
- Quarantine corrupt caches with a timestamped rename; never silently delete user data.
- Show cache age, game update, entry count, failed packages and a rebuild button.

### Acceptance

- A same-size/different-content package is detected by mtime/hash.
- A truncated cache is quarantined and rebuilt.
- The UI shows whether the animation list is path-only, building or complete.

## 7. Export success semantics

The current pipeline has these stages, but the UI collapses them:

| Stage | Evidence today | User-visible? |
|---|---|---|
| Export plan | `AssetIndex` graph/plan | No |
| Object read | Export exceptions logged | Log only |
| PSK/PSA/GLB written | Files on disk | No per-file status |
| Manifest written | `.manifest.json` / `.fidelity.md` | File only |
| Message sent | UDP `Send` returns | “Sent” |
| Add-on received | No ack | No |
| Add-on imported | No ack | No |
| Blender saved | User action | No |
| Reopened/validated | Manual test | No |

A successful socket transmission must not be presented as a successful Blender export. The minimum fix is the
request/response protocol in section 1. The stronger fix is a small `ExportReceipt` written by the add-on with
object/Action counts and errors, which the app reads and displays.

## 8. Validation and test strategy

### Unit / integration

| Area | Tests |
|---|---|
| Catalog normalization | `Foo.Foo` vs `Foo.Foo_C`, case-insensitive dedupe, template exclusion |
| Class scan | Fixed package fixture: counts, classes, failures |
| Animation index | Cold/warm, cache invalidation, outside-`/anim` entries |
| Explicit resolver | Agent/weapon/ability/totem maps, missing refs, confidence labels |
| Skin variants | Levels/chromas/attachments, null holes, per-level overrides |
| Map levels | 43 Ascent sublevels, actor/component/instance counts |
| Material parameters | Parent chain, scalars/vectors/textures/switches |
| Texture mips | Count, size, alpha, sRGB flag |
| Path safety | Traversal, reserved names, long paths |
| Cache | Corrupt/truncated/same-size package/concurrent swap |
| Socket protocol | Ack, timeout, token, oversize rejection |

### Blender (headless, self-hosted runner)

| Test | Current |
|---|---|
| Action persistence | Pass locally |
| Multi-action scene | Pass locally |
| LODs | Pass locally |
| Markers | Pass locally |
| Sockets | Pass locally |
| Scene reuse | Pass for FP; test selector fails on TP (test bug) |
| Native Scene isolation | Not implemented |
| NLA switching | Not implemented |
| Incremental import/conflict | Not implemented |
| 50+ Actions | Not implemented |
| Import failure reporting | Not implemented |

### Security

| Test | Expected |
|---|---|
| Update without digest | Refused |
| Tampered asset | Refused before install |
| Unauthenticated UDP message | Rejected |
| `MessageFile` outside temp | Rejected |
| Path traversal asset name | Contained |
| Oversized message | Rejected |
| Malformed package | One asset fails, scan continues |

### Performance

| Test | Metric |
|---|---|
| Cold/warm catalog | Seconds, peak MB |
| Full class scan | Seconds, failures |
| Skin CDO census | Seconds, errors |
| 50-action Blender project | File size, open time |
| Map import | Time, peak MB, output size |
| Repeated imports | Object/data-block growth |

## 9. Findings added by this pass

| ID | Severity | Finding |
|---|---|---|
| F-28 | High | Blender delivery is UDP fire-and-forget; the UI reports “Sent” without a received/imported result. |
| F-31 | Medium | Local UDP messages have no authentication/token and accept arbitrary `MessageFile` paths. |
| F-32 | Medium | Update checksum verification is conditional on the release providing a digest. |
| F-33 | Medium | Temp message files are not cleaned after import. |
| F-34 | Low | Export manifests describe output but are not validated against files on disk. |
| F-39 | High | A single gun armature cannot serve FP and TP; the TP reload action lacks gun/magazine/sight motion. |

## 10. Acceptance for the reliability workstream

- Every send has a message ID and a terminal state.
- The UI distinguishes sent/received/imported/failed.
- No temp message file remains after a terminal state.
- The local socket requires a session token and rejects out-of-root paths.
- Update assets require a checksum.
- A malformed asset fails one item, not the process.
- Cache corruption is quarantined, not silently trusted.
- Blender tests run on a schedule and block release on failure.

## 11. Evidence index

| Evidence | Artifact / source |
|---|---|
| UDP send | `ValorantPorting/Services/Export/BlenderService.cs:126-153` |
| Ping exists but unused | `SocketServiceBase.cs:26-41`; no `PingServer` call in `BlenderService` |
| Add-on receive loop | `ValorantPortingBlender/__init__.py:64-101` |
| “Sent” logs | `MainViewModel.cs:337/445/1224`, `MainViewModel.Scene.cs:554` |
| Updater digest | `UpdateService.cs:71-105` |
| Cache atomic writes | `AssetIndex.cs:443-445`, `AnimationIndex.cs:155-157` |
| Scan failures | `classscan-*.json`, `census.log`, `charload` output |
