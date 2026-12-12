"""Headless check that source static switches reach the Blender material graph.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_material_switches.py -- `
    --scene "<scene.json>" --addon "F:/ValorantPorting/ValorantPortingBlender"

The scene must contain at least one material with a non-empty `Switches` list. The add-on writes each source value as
`material["vp_switch:<name>"]` and sets a matching numeric group input when the shader group exposes one.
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

    found = []
    for material in bpy.data.materials:
        for key in material.keys():
            if key.startswith("vp_switch:"):
                found.append((material.name, key, bool(material[key])))
    for material, key, value in found:
        print("VP_SWITCH", material, key, value)
    print("VP_SWITCH_COUNT", len(found))
    if not found:
        raise RuntimeError("no material received a source static switch")


if __name__ == "__main__":
    main()
