"""Headless check that sending the same scene twice reuses the agent/gun armatures.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_scene_reuse.py -- `
    --scene "<scene.json>"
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
    parser.add_argument("--addon", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "ValorantPortingBlender")))
    return parser.parse_args(argv)


def load_addon(package):
    init = os.path.join(package, "__init__.py")
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def rigs():
    return sorted(obj.name for obj in bpy.data.objects if obj.type == "ARMATURE")


def main():
    args = parse_args()
    vp = load_addon(args.addon)
    with open(args.scene, encoding="utf-8") as file:
        scene = json.load(file)
    scene["Data"]["Steps"] = [step for step in scene["Data"]["Steps"]
                              if (step.get("Data") or {}).get("Type") != "Animation"]
    for step in scene["Data"]["Steps"]:
        step.setdefault("Settings", {})["ReuseExistingArmatures"] = True

    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene)
    first = rigs()
    agent = next(obj for obj in bpy.data.objects if obj.type == "ARMATURE" and obj.name.upper().startswith("FP_"))
    gun = next((obj for obj in bpy.data.objects if obj.type == "ARMATURE" and obj.name.upper().startswith("GN_")
                and obj.pose.bones.get("Muzzle")), None)
    if gun is None:
        raise RuntimeError("no gun armature after the first scene")
    if not any(c.type == "CHILD_OF" and c.target == agent for c in gun.constraints):
        raise RuntimeError("the gun is not attached to the agent after the first scene")

    # a second animation applied to the reused agent must work like any other
    root = scene["AssetsRoot"].replace("/", "\\")
    folder = os.path.join(root, "ShooterGame", "Content", "Equippables", "Guns", "Rifles", "AK", "S0", "1P", "Anims")
    vp.import_animation({"Name": "FP_Core_AK_S0_Reload", "Type": "Animation",
                         "AnimationPath": os.path.join(folder, "FP_Core_AK_S0_Reload.psa"),
                         "Repeat": 1, "Mode": "Replace"}, armature=agent, update_timeline=False)
    if agent.animation_data is None or agent.animation_data.action is None:
        raise RuntimeError("the reused agent did not receive the reload action")

    vp.import_response(scene)
    second = rigs()
    print("VP_SCENE_REUSE_FIRST", len(first), first)
    print("VP_SCENE_REUSE_SECOND", len(second), second)
    if first != second:
        raise RuntimeError(f"the second scene changed the armatures: {len(first)} -> {len(second)}")
    if not any(c.type == "CHILD_OF" and c.target == agent for c in gun.constraints):
        raise RuntimeError("the gun lost its attachment after the second scene")
    if agent.animation_data is None or agent.animation_data.action is None:
        raise RuntimeError("the reload action disappeared after the second scene")
    print("VP_SCENE_REUSE_OK", len(second))


if __name__ == "__main__":
    main()
