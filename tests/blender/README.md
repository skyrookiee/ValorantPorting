# Blender tests

These run inside Blender 5.2 (headless) and cover the agent + gun scene animation fixes:

- the scene timeline covers the longest animation instead of the last one,
- a refused PSA import is not applied or recorded in presets,
- a missing `SceneTarget` skips the step instead of importing an unattached gun,
- an animation without a target uses the user's current selection,
- imported actions keep fake users, so Idle/Reload/Fire all survive a save/reopen,
- source notifies and montage sections become per-action pose markers (`VP Aud_C`, `VP Section: Loop`),
- skeleton sockets become bone-following empties (`SOCKET_CS_WeaponPoint`),
- all exported LODs import as separate objects (TP Wushu 3/3: LOD0/1/2),
- sending the same scene twice reuses the existing agent/gun armatures (5 before, 5 after, gun still attached).

Run from the repository root:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup --python tests/blender/test_scene_animation.py
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup --python tests/blender/test_action_persistence.py -- --scene "C:\path\to\scene.json" --out "C:\path\to\actions.blend"
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup --python tests/blender/test_scene_reuse.py -- --scene "C:\path\to\scene.json"
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup --python tests/blender/test_event_markers.py
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup --python tests/blender/test_sockets.py
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup --python tests/blender/test_lods.py -- --scene "C:\path\to\TP_Wushu_LODs.json"
```

The script prints `ALL BLENDER SCENE TESTS PASSED` and exits non-zero on the first failed assertion.
