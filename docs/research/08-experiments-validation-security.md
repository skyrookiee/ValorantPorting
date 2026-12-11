# Experiments, validation and security

## Experiment results

| ID | Question | Method | Result | Limitation |
|---|---|---|---|---|
| A | Is the class inventory complete? | `classscan 0` on 293,283 packages | 368,434 assets, 74,724 class names, 0 failures, 34.55 s | Header-only; payload parsing not validated |
| B | Are animations outside `/anim`? | `animindex` vs path catalog | 104 missing from path scan; union 22,927 | App uses cache only after background build |
| C | Are explicit agent animation links covered? | `animstateaudit` | 30 agents, 211 refs, 0 missing | Face/lower maps only; AnimBlueprint state machines not parsed |
| D | Are explicit weapon slots covered? | `weaponaudit` | 20 families, 561 refs, 2 null, 0 real missing | Base weapon CDO only; skin-specific overrides not fully audited |
| E | Do Blender Actions persist? | `test_action_persistence.py` FP scene | 3 Actions before/after, OK | One scene/perspective |
| E2 | Can one scene hold multiple reusable Actions? | `test_animset_scene.py` synchronized scene | 5 Actions on 5 armatures before/after, OK | One agent/weapon pair |
| F | Do LODs import? | `test_lods.py` | 3 LOD armatures/meshes, OK | Wushu only |
| G | Do notifies/sections become markers? | `test_event_markers.py` | 4 markers, OK | Fixture scene |
| H | Do sockets follow bones? | `test_sockets.py` | `SOCKET_CS_WeaponPoint` -> `R_WeaponPoint`, OK | One socket |
| I | Does scene reuse avoid duplicates? | `test_scene_reuse.py` FP scene | 5 armatures before/after, OK | TP test selector bug |
| J | Is the gun aligned? | `VP_WEAPON_CONTACT` | 1.1 m before animation, 0.07–0.20 m after | Gun-only preview issue |
| K | Are manifest files present? | `coverage` over 20 manifests | 3,111 files, 0 unresolved, 20 parsed | Sample, not all 7,186 exports |
| L | Does the live endpoint work? | `manifestprobe` | DNS failure for `fmodel.fortnite-api.com` | Local mode unaffected |

## Fidelity validation framework

### Geometry

- vertex/triangle counts, topology hash, material slot count;
- position/UV/normal deviation with tolerances;
- bone hierarchy and reference-pose comparison;
- skin weight sums and influence counts;
- LOD counts and per-LOD mesh counts;
- socket names/bones/transforms.

### Textures

- dimensions, mip count, format, sRGB, compression;
- channel presence and alpha;
- pixel comparison after decode;
- normal-map orientation;
- packed-channel reconstruction.

### Materials

- parent chain;
- texture bindings;
- scalar/vector/switch values;
- blend mode/two-sided;
- controlled reference renders with fixed lighting/exposure/color management.

### Animations

- duration/frame count/rate;
- bone translation/rotation/scale deviation;
- root motion;
- curves/notifies/sections;
- montage slot/segment layout;
- attachment/grip alignment;
- loop behavior and audio timing.

### Maps

- level/actor/component/instance counts;
- transform comparison;
- missing/unsupported component list;
- material/light coverage;
- animated prop discovery.

### Blender projects

- reopen and verify Actions;
- verify attachments and constraints;
- verify shared data block counts;
- verify independent scene animation state;
- verify texture availability and relative paths.

Tolerances should be stated per comparison (e.g. 1e-4 for transforms, exact for counts). Do not report a single
"fidelity percentage" without a defined metric.

## Security and reliability

### Dependency advisories

After the audit changes:

- DotNetZip removed (replaced with `System.IO.Compression`).
- RestSharp upgraded from 108.0.3-alpha.0.5 to 114.1.0; `MaxTimeout` changed to `Timeout`; manifest error handling
  improved.
- Only transitive `SixLabors.ImageSharp 3.1.12` remains. CUE4Parse-Conversion pins `[3.1.12]`; 3.2.x requires a
  Six Labors license, so a local upgrade is blocked.

### Update channel

The updater now reads `UpdateRepository` from assembly metadata (`skyrvkh/ValorantPorting`) with a fallback to the
historical upstream repository. Release assets are checked against GitHub's SHA-256 digest when present; requiring
a digest is still recommended.

### Live endpoint

`manifestprobe` failed with DNS resolution for `fmodel.fortnite-api.com`; the app now throws a clear
`Valorant manifest download failed: ...` error instead of a null-reference. Local install mode is validated; live
mode needs a network test and a fallback.

### Socket/import success semantics

The app sends JSON over a local socket. A successful send is not proof that Blender imported or saved the asset.
Validation must inspect Blender state. The Blender tests are the current validation layer; they are manual.

### Other observations

- `SafeName` is used for export folder/file names; game paths are trusted inputs.
- `CustomFileProvider` now uses `System.IO.Compression`; malformed ZIP handling is still a reliability surface.
- The metadata index caches headers, not payloads; cache corruption is handled by rescanning.
- Full map export is resource-heavy (0.94 GB output, thousands of actors); disk/memory budgets are not yet exposed.

## CI recommendations

- Keep the current build + selftest + Python syntax job.
- Add a Blender job on a self-hosted or scheduled runner: action persistence, multi-action animset scene, LODs,
  markers, sockets, FP scene reuse.
- Add a package-header smoke test for a tiny fixture or a synthetic provider.
- Add an advisory check that fails on new high-severity direct dependencies (ImageSharp exception documented).
- Add a cache invalidation test using a synthetic stamp change.
