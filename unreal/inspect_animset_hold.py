"""Inspect FP weapon attachment and hand constraints in an animset scene."""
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
bpy.context.scene.render.fps = 60
bpy.context.scene.render.fps_base = 1.0
vp.import_response(scene)

armatures = {o.name: o for o in bpy.data.objects if o.type == "ARMATURE"}
fp = next((o for n, o in armatures.items() if n.startswith("FP_")), None)
gun = next((o for n, o in armatures.items() if n.startswith("GN_AK_S0")), None)

for arm in armatures.values():
    print("VP_HOLD_ARM %s parent=%s constraints=%s" % (
        arm.name, arm.parent.name if arm.parent else "-",
        [(c.type, getattr(c, "target", None).name if getattr(c, "target", None) else "-",
          getattr(c, "subtarget", "")) for c in arm.constraints]))
    if arm.animation_data:
        print("VP_HOLD_ACTION %s %s" % (
            arm.name, arm.animation_data.action.name if arm.animation_data.action else "none"))

if fp and gun:
    bpy.context.scene.frame_set(0)
    print("VP_HOLD_FP_WORLD %s" % (list(fp.matrix_world),))
    print("VP_HOLD_GUN_WORLD %s" % (list(gun.matrix_world),))
    for name in ("R_WeaponPoint", "R_Hand", "L_Hand"):
        bone = fp.pose.bones.get(name)
        if bone:
            world = fp.matrix_world @ bone.matrix
            print("VP_HOLD_BONE %s loc=%s quat=%s constraints=%s" % (
                name, list(world.translation), list(world.to_quaternion()),
                [(c.type, getattr(c, "target", None).name if getattr(c, "target", None) else "-",
                  getattr(c, "subtarget", "")) for c in bone.constraints]))
    weapon = fp.pose.bones.get("R_WeaponPoint")
    if weapon:
        relative = (fp.matrix_world @ weapon.matrix).inverted() @ gun.matrix_world
        print("VP_HOLD_RELATIVE %s" % (list(relative),))
    for name in ("Left_Hand_Target", "Left_Hand_TargetSocket"):
        bone = gun.pose.bones.get(name)
        if bone:
            print("VP_HOLD_GUNBONE %s world=%s" % (name, list((gun.matrix_world @ bone.matrix).translation)))
print("VP_HOLD_DONE")
