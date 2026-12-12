"""Headless check that all exported LODs import into Blender as separate objects.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_lods.py -- `
    --scene "<...>\\TP_Wushu_LODs.json"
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


def main():
    args = parse_args()
    vp = load_addon(args.addon)
    with open(args.scene, encoding="utf-8") as file:
        scene = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene)
    armatures = sorted(obj.name for obj in bpy.data.objects if obj.type == "ARMATURE")
    meshes = sorted(obj.name for obj in bpy.data.objects if obj.type == "MESH")
    lods = [name for name in armatures if "TP_Wushu_S0_Skelmesh_LOD" in name]
    print("VP_LODS_ARMATURES", armatures)
    print("VP_LODS_MESHES", meshes)
    print("VP_LODS_FOUND", len(lods), lods)
    if len(lods) < 3:
        raise RuntimeError(f"expected 3 LOD armatures, found {len(lods)}")
    print("VP_LODS_OK", len(lods))


if __name__ == "__main__":
    main()
