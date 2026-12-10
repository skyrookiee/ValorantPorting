r"""Regression for a montage played as a sequence (several clips joined into one action).

Usage:
  blender -b --factory-startup --python tests/calibration/audit_sequence_scene.py -- \
      --scene ".../Sequence_Wushu_CharSelect_tp.json" [--out result.json]
"""

import argparse
import importlib.util
import json
import os
import sys

import bpy


def load_repo_addon():
    package = r"F:\ValorantPorting\ValorantPortingBlender"
    spec = importlib.util.spec_from_file_location("vp_repo", package + r"\__init__.py",
                                                  submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--scene", required=True)
    parser.add_argument("--out")
    return parser.parse_args(argv)


def missing_images():
    missing = set()
    for material in bpy.data.materials:
        if not material.use_nodes:
            continue
        for node in material.node_tree.nodes:
            if node.type != "TEX_IMAGE" or node.image is None:
                continue
            image = node.image
            if image.packed_file is not None:
                continue
            path = bpy.path.abspath(image.filepath)
            if image.source == "FILE" and (not path or not os.path.exists(path)):
                missing.add(image.name)
    return sorted(missing)


def apply_clip(vp, agent, path):
    if not vp.import_animation({"Name": os.path.basename(path), "Type": "Animation",
                                "AnimationPath": path, "Repeat": 1, "Mode": "Replace"},
                               armature=agent, update_timeline=False):
        raise RuntimeError("clip import failed: " + path)
    action = agent.animation_data.action if agent.animation_data else None
    if action is None:
        raise RuntimeError("clip import left no action: " + path)
    return action


def main():
    args = parse_args()
    vp = load_repo_addon()
    with open(args.scene, encoding="utf-8") as file:
        scene_data = json.load(file)
    clip_paths = next((step["Data"].get("SequencePaths") for step in scene_data["Data"]["Steps"]
                       if step.get("Data", {}).get("Type") == "Animation"
                       and step["Data"].get("SequencePaths")), None)
    if not clip_paths or len(clip_paths) < 2:
        print("SEQUENCE_FAIL scene has fewer than 2 SequencePaths")
        return 1

    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)
    agents = [o for o in bpy.data.objects
              if o.type == "ARMATURE" and o.name.upper().startswith(("FP_", "TP_", "CS_")) and not o.hide_render]
    if len(agents) != 1:
        print("SEQUENCE_FAIL visible agents", [o.name for o in agents])
        return 2
    agent = agents[0]
    data = agent.animation_data
    action = data.action if data else None
    slot = getattr(data, "action_slot", None) if data else None
    if action is None:
        print("SEQUENCE_FAIL no joined action")
        return 3
    joined_start, joined_end = action.frame_range
    joined_curves = len(vp._action_fcurves(action))
    joined_keys = max((len(fc.keyframe_points) for fc in vp._action_fcurves(action)), default=0)

    # Measure each source clip on the same armature after recording the joined action.
    clip_ranges = []
    for path in clip_paths:
        clip_action = apply_clip(vp, agent, path)
        start, end = clip_action.frame_range
        clip_ranges.append({"clip": os.path.basename(path), "start": start, "end": end,
                            "curves": len(vp._action_fcurves(clip_action))})
    total = sum(max(1.0, r["end"] - r["start"]) for r in clip_ranges)
    longest = max(max(1.0, r["end"] - r["start"]) for r in clip_ranges)
    missing = missing_images()
    result = {
        "scene": os.path.basename(args.scene),
        "agent": agent.name,
        "action": action.name,
        "action_slot": slot.identifier if slot is not None else None,
        "joined_range": [joined_start, joined_end],
        "joined_curves": joined_curves,
        "max_keys_per_curve": joined_keys,
        "source_ranges": clip_ranges,
        "source_total": total,
        "source_longest": longest,
        "missing_images": missing,
        # joined action must be longer than the longest clip and about the sum of all clips
        "passed": (slot is not None and joined_curves > 0 and not missing and
                   joined_end - joined_start > longest and
                   abs((joined_end - joined_start) - total) <= max(2.0, total * 0.1)),
    }
    print("SEQUENCE_RESULT", json.dumps(result, indent=2))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as file:
            json.dump(result, file, indent=2)
    print("SEQUENCE", "PASS" if result["passed"] else "FAIL")
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
