"""Inspect the actions and armatures created by a ValorantPorting animset scene."""
import argparse
import importlib.util
import json
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--addon", required=True)
    parser.add_argument("--scene", required=True)
    return parser.parse_args(argv)


def load_addon(package):
    import os
    package = os.path.abspath(package)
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
    vp.import_response(scene)

    for armature in [o for o in bpy.data.objects if o.type == "ARMATURE"]:
        data = armature.animation_data
        print("VP_ANIMSET_ARM %s bones=%d action=%s" % (
            armature.name, len(armature.data.bones),
            data.action.name if data and data.action else "none"))
        if data:
            print("VP_ANIMSET_NLA %s tracks=%s" % (
                armature.name, [track.name for track in data.nla_tracks]))

    for action in bpy.data.actions:
        curves = list(vp._action_fcurves(action))
        print("VP_ANIMSET_ACTION %s frames=%s curves=%d" % (
            action.name, tuple(round(v, 2) for v in action.frame_range), len(curves)))
    print("VP_ANIMSET_DONE")


if __name__ == "__main__":
    main()
