"""Headless animation fidelity checks for FID-02: Action frame ranges, notify markers and sampled transforms.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_animation_fidelity.py -- `
    --scene "<fid02-scene.json>" --out "<temp>/fid02.blend"
"""
import argparse
import importlib.util
import json
import math
import os
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--scene", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--addon", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "ValorantPortingBlender")))
    return parser.parse_args(argv)


def load_addon(package):
    init = os.path.join(package, "__init__.py")
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


# Source semantics recorded by fidelityanim.
EXPECTED = {
    "Reload": {"seconds": 2.9333, "markers": 0},
    "Attack1": {"seconds": 2.3333, "markers": 6},
    "Additive": {"seconds": 3.0, "markers": 0},
}


def find_action(fragment):
    return next((action for action in bpy.data.actions if fragment.lower() in action.name.lower()), None)


def sample(action, vp):
    start, end = action.frame_range
    for curve in vp._action_fcurves(action):
        if len(curve.keyframe_points) < 2:
            continue
        values = [curve.evaluate(start), curve.evaluate((start + end) / 2), curve.evaluate(end)]
        if max(values) - min(values) > 1e-6:
            return curve.data_path, curve.array_index, values
    return None


def main():
    args = parse_args()
    vp = load_addon(args.addon)
    with open(args.scene, encoding="utf-8") as file:
        scene = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene)
    fps = bpy.context.scene.render.fps / bpy.context.scene.render.fps_base
    failed = 0
    for fragment, expected in EXPECTED.items():
        action = find_action(fragment)
        if action is None:
            print("VP_ANIM_FIDELITY_MISSING", fragment)
            failed += 1
            continue
        start, end = action.frame_range
        seconds = (end - start) / fps
        markers = len([marker for marker in action.pose_markers if marker.name.startswith("VP ")])
        sampled = sample(action, vp)
        values_ok = bool(sampled) and all(math.isfinite(value) for value in sampled[2]) and \
                    max(sampled[2]) - min(sampled[2]) > 1e-6
        seconds_ok = abs(seconds - expected["seconds"]) <= max(0.2, 2.0 / fps)
        markers_ok = markers >= expected["markers"]
        print("VP_ANIM_FIDELITY", {
            "action": action.name, "frames": [start, end], "fps": fps, "seconds": round(seconds, 4),
            "expectedSeconds": expected["seconds"], "markers": markers, "expectedMarkers": expected["markers"],
            "sampled": sampled, "secondsOk": seconds_ok, "markersOk": markers_ok, "sampledOk": values_ok,
        })
        if not seconds_ok or not markers_ok or not values_ok:
            failed += 1
    before = {action.name: tuple(action.frame_range) for action in bpy.data.actions}
    bpy.ops.wm.save_as_mainfile(filepath=args.out)
    bpy.ops.wm.open_mainfile(filepath=args.out)
    after = {action.name: tuple(action.frame_range) for action in bpy.data.actions}
    restored = all(name in after and abs(after[name][0] - value[0]) < 1e-4 and abs(after[name][1] - value[1]) < 1e-4
                   for name, value in before.items())
    print("VP_ANIM_FIDELITY_AFTER", len(after), restored)
    if failed or not restored:
        raise RuntimeError(f"animation fidelity failed: cases={len(EXPECTED)} failed={failed} restored={restored}")
    print("VP_ANIM_FIDELITY_OK", len(EXPECTED), len(after))


if __name__ == "__main__":
    main()
