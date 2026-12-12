"""Headless check for BL-03 incremental imports: stable keys reuse unchanged objects and duplicate modified ones.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_incremental.py -- `
    --scene "<flex-scene.json>" --out "<temp>/incremental.blend"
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


def counts():
    return (len([o for o in bpy.data.objects if o.type == 'ARMATURE']),
            len([o for o in bpy.data.objects if o.type == 'MESH']),
            len(bpy.data.actions))


def enable_reuse(scene):
    for step in scene["Data"].get("Steps") or []:
        settings = step.setdefault("Settings", {})
        if settings.get("SceneRole") == "gun":
            settings["ReuseExistingArmatures"] = True


def main():
    args = parse_args()
    vp = load_addon(args.addon)
    with open(args.scene, encoding="utf-8") as file:
        scene = json.load(file)
    enable_reuse(scene)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene)
    first = counts()
    keyed = [o for o in bpy.data.objects if o.get("vp_asset_key")]
    print("VP_INCREMENTAL_FIRST", first, "keyed", len(keyed))
    if not keyed:
        raise RuntimeError("no object received vp_asset_key")

    vp.import_response(scene)
    second = counts()
    print("VP_INCREMENTAL_SECOND", second)
    if second[0] != first[0] or second[1] != first[1]:
        raise RuntimeError(f"unchanged reimport duplicated objects: {first} -> {second}")
    if second[2] != first[2]:
        raise RuntimeError(f"unchanged reimport duplicated Actions: {first} -> {second}")

    # A user edit that changes the material signature must not be overwritten: the importer creates a duplicate.
    mesh = next((o for o in bpy.data.objects if o.type == 'MESH' and o.get("vp_asset_key")), None)
    if mesh is None:
        raise RuntimeError("no keyed mesh")
    mesh.data.materials.clear()
    vp.import_response(scene)
    third = counts()
    print("VP_INCREMENTAL_MODIFIED", third)
    if third[0] <= second[0] or third[1] <= second[1]:
        raise RuntimeError(f"modified object was not duplicated: {second} -> {third}")

    bpy.ops.wm.save_as_mainfile(filepath=args.out)
    bpy.ops.wm.open_mainfile(filepath=args.out)
    after = counts()
    print("VP_INCREMENTAL_AFTER_OPEN", after)
    if after[0] < third[0] or after[1] < third[1]:
        raise RuntimeError("incremental objects did not survive reopen")
    keys = {o.get("vp_asset_key") for o in bpy.data.objects if o.get("vp_asset_key")}
    print("VP_INCREMENTAL_OK", len(keys), after)
    if len(keys) < 1:
        raise RuntimeError(f"expected a stable asset key, got {keys}")


if __name__ == "__main__":
    main()
