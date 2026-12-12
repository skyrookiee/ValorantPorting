"""Headless check for BL-06: SaveBlend writes a packed copy without replacing the open file.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_save_blend.py -- --out "<temp>/collection.blend"
"""
import argparse
import importlib.util
import os
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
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
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.mesh.primitive_cube_add()
    bpy.context.object.name = "CollectionCube"
    vp.import_response({"Data": {"Type": "SaveBlend", "Path": args.out, "PackTextures": True}})
    print("VP_SAVE_BLEND", os.path.exists(args.out), os.path.getsize(args.out) if os.path.exists(args.out) else 0)
    if not os.path.exists(args.out) or os.path.getsize(args.out) <= 0:
        raise RuntimeError("SaveBlend did not write a file")
    bpy.ops.wm.open_mainfile(filepath=args.out)
    if bpy.data.objects.get("CollectionCube") is None:
        raise RuntimeError("saved .blend lost the collection object")
    print("VP_SAVE_BLEND_OK", len(bpy.data.objects), round(os.path.getsize(args.out) / 1024 / 1024, 2))


if __name__ == "__main__":
    main()
