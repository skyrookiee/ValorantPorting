"""Headless check for BL-02/REL-06: synchronized Action sets switch and persist.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_action_sets.py -- `
    --scene "<scene-with-Sets.json>" --out "<temp>/action-sets.blend"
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


def register_operators(vp):
    for cls in vp.ACTION_SET_CLASSES:
        try:
            bpy.utils.register_class(cls)
        except ValueError:
            pass


def current_actions(vp, set_name):
    sets = json.loads(bpy.context.scene.get(vp.ACTION_SET_PROPERTY) or "[]")
    selected = next((item for item in sets if item["Name"] == set_name), None)
    result = {}
    if selected is None:
        return result
    for entry in selected["Entries"]:
        obj = bpy.data.objects.get(entry["Object"])
        result[entry["Target"]] = obj.animation_data.action.name if obj and obj.animation_data and obj.animation_data.action else None
    return result


def main():
    args = parse_args()
    vp = load_addon(args.addon)
    with open(args.scene, encoding="utf-8") as file:
        scene = json.load(file)
    if not scene["Data"].get("Sets"):
        raise RuntimeError("scene has no Sets")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    register_operators(vp)
    vp.import_response(scene)
    sets = json.loads(bpy.context.scene.get(vp.ACTION_SET_PROPERTY) or "[]")
    actions = list(bpy.data.actions)
    print("VP_ACTION_SETS", [s["Name"] for s in sets])
    print("VP_ACTION_LIBRARY", len(actions), sorted(a.name for a in actions))
    if len(sets) < 3:
        raise RuntimeError(f"only {len(sets)} sets registered")
    source_actions = [a for a in actions if a.get("vp_source_name")]
    tagged = [a for a in actions if a.get("vp_sets")]
    print("VP_ACTION_SOURCE_META", len(source_actions), "of", len(actions))
    print("VP_ACTION_SET_META", len(tagged), "of", len(actions))
    if len(source_actions) != len(actions):
        raise RuntimeError("an Action has no vp_source_name")
    if len(tagged) == 0:
        raise RuntimeError("no Action is tagged with a set")

    bpy.ops.vp.switch_action_set(set_name="Equip")
    equip = current_actions(vp, "Equip")
    print("VP_ACTION_SET_EQUIP", equip)
    if not any(name and "Equip" in name for name in equip.values()):
        raise RuntimeError(f"Equip switch did not assign an Equip Action: {equip}")
    if not any(target.startswith("gun") and name and "Equip" in name for target, name in equip.items()):
        raise RuntimeError(f"Equip switch did not assign the gun Action: {equip}")

    bpy.ops.wm.save_as_mainfile(filepath=args.out)
    bpy.ops.wm.open_mainfile(filepath=args.out)
    register_operators(vp)
    before = len(bpy.data.actions)
    bpy.ops.vp.switch_action_set(set_name="Reload")
    reload = current_actions(vp, "Reload")
    print("VP_ACTION_SET_RELOAD", reload)
    print("VP_ACTION_SETS_AFTER", before, len(bpy.data.actions))
    if not any(name and "Reload" in name for name in reload.values()):
        raise RuntimeError(f"Reload switch did not assign a Reload Action: {reload}")
    if not any(target.startswith("gun") and name and "Reload" in name for target, name in reload.items()):
        raise RuntimeError(f"Reload switch did not assign the gun Action: {reload}")
    if len(bpy.data.actions) < before:
        raise RuntimeError("Actions did not survive save/reopen")
    print("VP_ACTION_SETS_OK", len(sets), len(bpy.data.actions))


if __name__ == "__main__":
    main()
