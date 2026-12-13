"""Print mesh/armature relationships in an animset scene."""
import argparse
import importlib.util
import json
import os
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--addon", required=True)
    parser.add_argument("--scene", required=True)
    return parser.parse_args(argv)


def load_addon(package):
    package = os.path.abspath(package)
    init = os.path.join(package, "__init__.py")
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


args = parse_args()
vp = load_addon(args.addon)
with open(args.scene, encoding="utf-8") as file:
    scene = json.load(file)
vp.import_response(scene)

for obj in bpy.data.objects:
    if obj.type not in ("MESH", "ARMATURE"):
        continue
    modifiers = []
    for modifier in obj.modifiers:
        target = getattr(modifier, "object", None)
        modifiers.append((modifier.type, target.name if target else "-"))
    print("VP_ANIMSET_OBJ %s type=%s parent=%s mods=%s verts=%s" % (
        obj.name, obj.type, obj.parent.name if obj.parent else "-", modifiers,
        len(obj.data.vertices) if obj.type == "MESH" else "-"))
print("VP_ANIMSET_OBJ_DONE")
