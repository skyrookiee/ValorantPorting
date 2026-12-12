"""Headless check that a synchronized multi-action scene imports every animation as a reusable Action.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_animset_scene.py -- `
    --scene "<animset-scene.json>" --out "<temp>/animset.blend"
"""
import argparse
import importlib.util
import json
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


def main():
    args = parse_args()
    vp = load_addon(args.addon)
    with open(args.scene, encoding="utf-8") as file:
        scene = json.load(file)
    animation_steps = [step for step in scene["Data"]["Steps"]
                       if (step.get("Data") or {}).get("Type") == "Animation"]
    if not animation_steps:
        raise RuntimeError("scene has no animation steps")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene)
    armatures = [obj.name for obj in bpy.data.objects if obj.type == "ARMATURE"]
    before = [(action.name, bool(action.use_fake_user)) for action in bpy.data.actions]
    print("VP_ANIMSET_STEPS", len(animation_steps))
    print("VP_ANIMSET_ARMATURES", len(armatures), armatures)
    print("VP_ANIMSET_ACTIONS_BEFORE", len(before), before)
    if len(before) < len(animation_steps):
        raise RuntimeError(f"only {len(before)} actions for {len(animation_steps)} animation steps")
    if not all(fake for _, fake in before):
        raise RuntimeError("an imported action has no fake user and would be lost")

    bpy.ops.wm.save_as_mainfile(filepath=args.out)
    bpy.ops.wm.open_mainfile(filepath=args.out)
    after = [(action.name, bool(action.use_fake_user)) for action in bpy.data.actions]
    print("VP_ANIMSET_ACTIONS_AFTER", len(after), after)
    if len(after) < len(before) or not all(fake for _, fake in after):
        raise RuntimeError(f"actions did not survive save/reopen: before={len(before)} after={len(after)}")
    print("VP_ANIMSET_OK", len(after))


if __name__ == "__main__":
    main()
