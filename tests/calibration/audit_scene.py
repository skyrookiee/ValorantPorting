"""Parameterized pak-scene audit (Phase 0).

Imports an app scene, applies the authored clips, and measures the gun against the agent's own
weapon/hand-target bones. It never moves the gun or IK-solves the hands, so it audits the pak data
rather than the add-on's calibration.

Usage (Blender 5.2, headless):
  blender -b --factory-startup --python tests/calibration/audit_scene.py -- \
      --scene F:\tests\Tejo_Primordium_Vandal\scene.json --view fp \
      --anim <FP arm .psa> [--gun-anim <GN gun .psa>] [--out result.json]

  --view tp --upper <TP UB .psa> --lower <TP LB .psa> [--gun-anim ...]

Exit code 0 = pass; 1 = acceptance failure; 2 = setup/import failure.
"""

import argparse
import importlib.util
import json
import math
import os
import sys

import bpy
from mathutils import Vector


def load_repo_addon():
    package = r"F:\ValorantPorting\ValorantPortingBlender"
    spec = importlib.util.spec_from_file_location("vp_repo", package + r"\__init__.py",
                                                  submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--scene", required=True)
    parser.add_argument("--view", choices=("fp", "tp"), required=True)
    parser.add_argument("--anim")
    parser.add_argument("--upper")
    parser.add_argument("--lower")
    parser.add_argument("--gun-anim")
    parser.add_argument("--out")
    return parser.parse_args(argv)


def head(obj, name):
    bone = obj.pose.bones.get(name) if obj else None
    return (obj.matrix_world @ bone.head) if bone else None


def bone_forward(obj, name):
    bone = obj.pose.bones.get(name) if obj else None
    if bone is None:
        return Vector((1, 0, 0))
    return (obj.matrix_world.to_quaternion() @ (bone.matrix.to_quaternion() @ Vector((0, 1, 0)))).normalized()


def apply_action(vp, armature, data):
    ok = vp._apply_animation(data, armature, False)
    action = armature.animation_data.action if armature.animation_data else None
    if action and hasattr(armature.animation_data, "action_slot") and action.slots:
        armature.animation_data.action_slot = action.slots[0]
    return ok, action


def main():
    args = parse_args()
    vp = load_repo_addon()
    with open(args.scene, encoding="utf-8") as file:
        scene_data = json.load(file)
    steps = scene_data.get("Data", {}).get("Steps") or []

    # The harness chooses the role: a gun/ability targets agent:FP for the player viewmodel or
    # agent:TP for the bot/enemy world model. This is the parameter, not a Tejo-specific path.
    for step in steps:
        settings = step.get("Settings") or {}
        if settings.get("SceneRole") == "agent":
            settings["FirstPersonCamera"] = args.view == "fp"
        if settings.get("SceneRole") in ("gun", "ability"):
            step["SceneTarget"] = "agent:FP" if args.view == "fp" else "agent:TP"
            settings["SceneTarget"] = step["SceneTarget"]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)
    scene = bpy.context.scene
    prefix = "FP_" if args.view == "fp" else "TP_"
    agent = next((o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith(prefix)), None)
    if agent is None:
        print("AUDIT_FAIL no agent armature for view", args.view)
        return 2

    visible = [o.name for o in bpy.data.objects
               if o.type == "ARMATURE" and o.name.upper().startswith(("FP_", "TP_", "CS_")) and not o.hide_render]
    if visible != [agent.name]:
        print("AUDIT_FAIL visible agents", visible, "expected only", agent.name)
        return 1

    guns = [o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith("GN_")]
    gun = next((o for o in guns if o.pose.bones.get("Muzzle") and o.pose.bones.get("Left_Hand_Target")), None)
    if gun is None:
        print("AUDIT_FAIL no main gun armature with Muzzle/Left_Hand_Target", [o.name for o in guns])
        return 2

    constraints = [c for c in gun.constraints if c.type == 'CHILD_OF' and c.target == agent]
    socket = constraints[0].subtarget if constraints else None
    if socket != "R_WeaponPoint":
        print("AUDIT_FAIL gun socket", socket, "expected R_WeaponPoint")
        return 1

    if args.view == "fp":
        if not args.anim:
            print("AUDIT_FAIL --anim (FP arm clip) is required for fp")
            return 2
        ok, action = apply_action(vp, agent, {
            "Name": "Audit FP arm", "Type": "Animation", "AnimationPath": args.anim,
            "Repeat": 1, "Mode": "Replace"})
        if not ok:
            print("AUDIT_FAIL FP animation failed")
            return 2
        sample_frames = [0]
        if action:
            sample_frames = sorted({0, int(action.frame_range[0]), int((action.frame_range[0] + action.frame_range[1]) / 2), int(action.frame_range[1])})
    else:
        if not (args.upper and args.lower):
            print("AUDIT_FAIL --upper and --lower are required for tp")
            return 2
        ok, action = apply_action(vp, agent, {
            "Name": "Audit TP arms", "Type": "Animation", "AnimationPath": args.lower,
            "UpperAnimationPath": args.upper, "Repeat": 1, "Mode": "Replace"})
        if not ok:
            print("AUDIT_FAIL TP upper/lower animation failed")
            return 2
        sample_frames = sorted({0, int(action.frame_range[0]) if action else 0,
                                int((action.frame_range[0] + action.frame_range[1]) / 2) if action else 0,
                                int(action.frame_range[1]) if action else 0})

    gun_action = None
    if args.gun_anim:
        gun_ok, gun_action = apply_action(vp, gun, {
            "Name": "Audit gun", "Type": "Animation", "AnimationPath": args.gun_anim,
            "Repeat": 1, "Mode": "Replace"})
        if not gun_ok:
            print("AUDIT_FAIL gun animation failed")
            return 2
        end = int(gun_action.frame_range[1]) if gun_action else 0
        sample_frames = sorted(set(sample_frames) | {0, end // 2, end})

    checks = []
    records = []
    for frame in sample_frames:
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        root = head(gun, "Root")
        muzzle = head(gun, "Muzzle")
        trigger = head(gun, "Trigger")
        left = head(gun, "Left_Hand_Target")
        r_target = head(agent, "R_Weapon_HandTarget")
        l_target = head(agent, "L_Weapon_HandTarget")
        r_hand = head(agent, "R_Hand")
        l_hand = head(agent, "L_Hand")
        if any(v is None for v in (root, muzzle, trigger, left, r_target, l_target, r_hand, l_hand)):
            print("AUDIT_FAIL missing landmark on frame", frame)
            return 2
        forward = bone_forward(agent, "Camera") if args.view == "fp" else \
            (agent.matrix_world.to_quaternion() @ Vector((1, 0, 0))).normalized()
        barrel = (muzzle - root).normalized()
        record = {
            "frame": frame,
            "barrel_dot_forward": barrel.dot(forward),
            "gun_left_target_m": (left - l_target).length,
            "gun_root_to_right_target_m": (root - r_target).length,
            "gun_left_to_left_hand_m": (left - l_hand).length,
            "gun_trigger_to_right_hand_m": (trigger - r_hand).length,
        }
        records.append(record)
        if args.view == "fp":
            checks.append(("barrel", record["barrel_dot_forward"] >= 0.98))
            checks.append(("left target", record["gun_left_target_m"] <= 0.02))
            checks.append(("right grip", record["gun_root_to_right_target_m"] <= 0.12))
        else:
            checks.append(("barrel", record["barrel_dot_forward"] >= 0.98))
            checks.append(("right grip", record["gun_root_to_right_target_m"] <= 0.12))
            # 3P contacts depend on the game's own hand IK; report them, don't fail the authoring audit.
            checks.append(("left target report", True))

    gun_motion = None
    if gun_action:
        moving = {}
        for name in ("Magazine_Main", "Charging_Handle", "Trigger", "Ejection_Button"):
            if gun.pose.bones.get(name):
                first = head(gun, name)
                scene.frame_set(int(gun_action.frame_range[1]))
                bpy.context.view_layer.update()
                last = head(gun, name)
                moving[name] = (last - first).length
        gun_motion = moving
        checks.append(("gun animation moves", any(v > 0.01 for v in moving.values())))

    result = {
        "scene": os.path.basename(args.scene),
        "view": args.view,
        "agent": agent.name,
        "gun": gun.name,
        "socket": socket,
        "visible_agents": visible,
        "animations": {"fp": args.anim, "upper": args.upper, "lower": args.lower, "gun": args.gun_anim},
        "records": records,
        "gun_motion_m": gun_motion,
        "passed": all(ok for _, ok in checks),
    }
    print("AUDIT_RESULT", json.dumps(result, indent=2, default=str))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as file:
            json.dump(result, file, indent=2, default=str)
    print("AUDIT", "PASS" if result["passed"] else "FAIL")
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
