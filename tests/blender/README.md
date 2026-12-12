# Blender tests

These run inside Blender 5.2 (headless). `.github/workflows/blender.yml` downloads pinned Blender 5.2.5 and runs the
self-contained suite in CI and before a release; fixture-backed tests run locally against an exported game scene.

## Self-contained (CI, no game install)

```powershell
$blender = "$env:TEMP\blender-5.2.5\blender-5.2.5-windows-x64\blender.exe"
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_security.py
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_receipts.py
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_event_markers.py
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_sockets.py
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_scene_animation.py
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_save_blend.py -- --out "$env:TEMP\collection.blend"
```

## Fixture-backed (export a scene/PSK first)

```powershell
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_action_sets.py -- --scene "<actionsets-scene.json>" --out "$env:TEMP\sets.blend"
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_action_persistence.py -- --scene "<scene.json>" --out "$env:TEMP\actions.blend"
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_animset_scene.py -- --scene "<animset-scene.json>" --out "$env:TEMP\animset.blend"
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_per_perspective_gun.py -- --scene "<fptp-scene.json>" --out "$env:TEMP\fptp.blend"
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_animation_fidelity.py -- --scene "<fid02-scene.json>" --out "$env:TEMP\fid02.blend"
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_incremental.py -- --scene "<flex-scene.json>" --out "$env:TEMP\incremental.blend"
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_scene_reuse.py -- --scene "<scene.json>"
& $blender --background --factory-startup --python-exit-code 1 --python tests/blender/test_psk_import.py -- --psk "<.../mesh_LOD0.psk>"
```

`test_lods.py`, `test_material_switches.py` and the fidelity mesh threshold test need their specific LOD/material/PSK
fixtures.

Each script prints a `VP_*_OK` line and exits non-zero on a failed assertion; the CI workflow uses
`--python-exit-code 1` so Blender propagates Python failures.
