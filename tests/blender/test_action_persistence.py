"""Headless check that imported animation actions survive a save/reopen.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_action_persistence.py -- `
    --scene "<scene.json>" --out "<temp>/actions.blend"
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
    # models only: the test applies its own three clips
    scene["Data"]["Steps"] = [step for step in scene["Data"]["Steps"]
                              if (step.get("Data") or {}).get("Type") != "Animation"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene)
    agent = next(obj for obj in bpy.data.objects
                 if obj.type == "ARMATURE" and obj.name.upper().startswith("FP_") and not obj.hide_render)
    root = scene["AssetsRoot"].replace("/", "\\")
    folder = os.path.join(root, "ShooterGame", "Content", "Equippables", "Guns", "Rifles", "AK", "S0", "1P", "Anims")
    for name in ("FP_Core_AK_S0_IdlePose", "FP_Core_AK_S0_Reload", "FP_Core_AK_S0_Fire"):
        if not vp.import_animation({"Name": name, "Type": "Animation", "AnimationPath": os.path.join(folder, name + ".psa"),
                                    "Repeat": 1, "Mode": "Replace"}, armature=agent, update_timeline=False):
            raise RuntimeError("animation import failed: " + name)

    before = [(action.name, bool(action.use_fake_user)) for action in bpy.data.actions]
    bpy.ops.wm.save_as_mainfile(filepath=args.out)
    bpy.ops.wm.open_mainfile(filepath=args.out)
    after = [(action.name, bool(action.use_fake_user)) for action in bpy.data.actions]
    print("VP_ACTIONS_BEFORE", len(before), before)
    print("VP_ACTIONS_AFTER", len(after), after)
    if len(after) < 3 or not all(fake for _, fake in after):
        raise RuntimeError(f"actions did not survive save/reopen: before={len(before)} after={len(after)}")
    print("VP_ACTION_PERSISTENCE_OK", len(after))


if __name__ == "__main__":
    main()
