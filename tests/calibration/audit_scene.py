r"""Parameterized pak-scene audit (Phase 0).

Imports an app scene, applies the authored clips, and measures the gun against the agent's own
weapon/hand-target bones. It never moves the gun or IK-solves the hands, so it audits the pak data
rather than the add-on's calibration.

Usage (Blender 5.2, headless):
  blender -b --factory-startup --python tests/calibration/audit_scene.py -- \
      --scene F:\tests\Tejo_Primordium_Vandal\scene.json --view fp \
      --anim <FP arm .psa> [--gun-anim <GN gun .psa>] [--out result.json]

  --view tp --upper <TP UB .psa> --lower <TP LB .psa> [--gun-anim ...]

  Phase 2 pairs: apply each FP arm clip with its GN gun clip exactly as the app sends them
  (--pairs tests/calibration/phase2-actions.json, --assets <root of the .psa files>). The clip paths
  in the JSON are resolved against --assets (or the scene's AssetsRoot).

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
    parser.add_argument("--view", choices=("fp", "tp"), default="fp")
    parser.add_argument("--anim")
    parser.add_argument("--upper")
    parser.add_argument("--lower")
    parser.add_argument("--gun-anim")
    parser.add_argument("--scene-anim", action="store_true", help="use the animation already in the scene")
    parser.add_argument("--min-barrel", type=float, default=0.98)
    parser.add_argument("--max-left", type=float, default=0.02)
    parser.add_argument("--left-report", action="store_true")
    parser.add_argument("--right-report", action="store_true")
    parser.add_argument("--barrel-report", action="store_true")
    parser.add_argument("--pairs")
    parser.add_argument("--assets")
    parser.add_argument("--out")
    return parser.parse_args(argv)


def clip_path(path, assets):
    if not path or not assets or os.path.isabs(path):
        return path
    return os.path.join(assets, path.replace("/", os.sep))


def nearest_right_finger(agent, point):
    """Distance to the nearest right finger/palm bone segment. The trigger is a pivot inside the trigger guard,
    so its distance to a bone head is not the contact distance; measure the segment the finger runs along."""
    best = (float("inf"), None)
    for bone in agent.pose.bones:
        name = bone.name
        if not name.startswith("R_") or not any(
                part in name for part in ("Index", "Middle", "Ring", "Pinky", "Thumb", "Hand", "Palm", "Callus")):
            continue
        head = agent.matrix_world @ bone.head
        tail = agent.matrix_world @ bone.tail
        segment = tail - head
        length_squared = segment.length_squared
        t = max(0.0, min(1.0, (point - head).dot(segment) / length_squared)) if length_squared > 1e-12 else 0.0
        distance = (head + segment * t - point).length
        if distance < best[0]:
            best = (distance, name)
    return best


def local_motion(gun, bone, frames):
    """How far a gun bone's own animation moves it, independent of the whole gun's root/hand motion."""
    positions, rotations = [], []
    for frame in frames:
        bpy.context.scene.frame_set(frame)
        bpy.context.view_layer.update()
        basis = gun.pose.bones[bone].matrix_basis
        positions.append(basis.to_translation())
        rotations.append(basis.to_quaternion())
    move = max((a - b).length for a in positions for b in positions) if positions else 0.0
    turn = max(a.rotation_difference(b).angle for a in rotations for b in rotations) if rotations else 0.0
    return {"move_m": move, "rotate_deg": math.degrees(turn)}


def integer_frames(action):
    start, end = action.frame_range
    return range(int(math.floor(start)), int(math.ceil(end)) + 1)


def camera_report():
    """The two 1P cameras: the gameplay view and the Kingdom model-viewer view, both on the Camera bone."""
    gameplay = bpy.data.objects.get("1st person camera")
    reference = bpy.data.objects.get("Reference viewer (1P)")

    def spec(camera):
        if camera is None:
            return None
        parent = next((c for c in camera.constraints if c.type == 'CHILD_OF'), None)
        return {
            "name": camera.name,
            "sensor_fit": camera.data.sensor_fit,
            "angle_deg": math.degrees(camera.data.angle),
            "parent": parent.subtarget if parent is not None else None,
        }

    return {"gameplay": spec(gameplay), "reference": spec(reference)}


def camera_checks(cameras):
    gameplay, reference = cameras.get("gameplay"), cameras.get("reference")
    checks = [
        ("gameplay camera", gameplay is not None and gameplay["sensor_fit"] == "HORIZONTAL" and
         abs(gameplay["angle_deg"] - 103.0) < 0.05 and gameplay["parent"] == "Camera"),
        ("reference viewer camera", reference is not None and reference["sensor_fit"] == "VERTICAL" and
         abs(reference["angle_deg"] - 43.383) < 0.05 and reference["parent"] == "Camera"),
    ]
    return checks


def hidden_outline_faces():
    """Faces still drawn from Cashew-style HiddenOutline stencil shells (must be 0 in a normal preview)."""
    mesh = next((o for o in bpy.data.objects
                 if o.type == "MESH" and o.name.startswith("FP_")), None)
    if mesh is None:
        return None, None
    outline = {i for i, slot in enumerate(mesh.material_slots)
               if slot.material is not None and "hiddenoutline" in slot.material.name.lower()}
    faces = sum(1 for poly in mesh.data.polygons if poly.material_index in outline)
    return len(mesh.data.polygons), faces


def _skinned_mesh(armature):
    if armature is None:
        return None
    return next((o for o in bpy.data.objects if o.type == "MESH" and any(
        m.type == "ARMATURE" and m.object == armature for m in o.modifiers)), None)


def _dominant_group(mesh_object, vertex):
    groups = {g.index: g.name for g in mesh_object.vertex_groups}
    best = (-1.0, None)
    for group in vertex.groups:
        if group.weight > best[0]:
            best = (group.weight, groups.get(group.group))
    return best[1]


def trigger_mesh_distance(agent, gun):
    """Closest deformed finger/palm surface vertex to the gun's trigger surface. Bone centers are not contact
    points: the index joint center can be 4+ cm from the trigger bone while the glove touches the trigger."""
    finger_mesh = _skinned_mesh(agent)
    gun_mesh = _skinned_mesh(gun)
    if finger_mesh is None or gun_mesh is None:
        return None
    finger_groups = ("R_Index", "R_Middle", "R_Ring", "R_Pinky", "R_Thumb", "R_Hand", "R_Palm", "R_Callus")
    finger_ids = [v.index for v in finger_mesh.data.vertices
                  if (_dominant_group(finger_mesh, v) or "").startswith(finger_groups)]
    trigger_ids = [v.index for v in gun_mesh.data.vertices
                   if (_dominant_group(gun_mesh, v) or "") == "Trigger"]
    if not finger_ids or not trigger_ids:
        return None
    depsgraph = bpy.context.evaluated_depsgraph_get()
    finger_eval = finger_mesh.evaluated_get(depsgraph)
    gun_eval = gun_mesh.evaluated_get(depsgraph)
    finger_eval_mesh = finger_eval.to_mesh()
    gun_eval_mesh = gun_eval.to_mesh()
    finger_points = [finger_eval.matrix_world @ finger_eval_mesh.vertices[i].co for i in finger_ids]
    gun_points = [gun_eval.matrix_world @ gun_eval_mesh.vertices[i].co for i in trigger_ids]
    from mathutils.kdtree import KDTree
    tree = KDTree(len(gun_points))
    for index, point in enumerate(gun_points):
        tree.insert(point, index)
    tree.balance()
    distance = min(tree.find(point)[2] for point in finger_points)
    finger_eval.to_mesh_clear()
    gun_eval.to_mesh_clear()
    return distance


def audit_pairs(args, vp, scene_data):
    """Apply each FP arm clip and its matching GN gun clip through the app's own message path, then sample every
    frame: the authored hand targets, the barrel while firing, and the gun parts' own local motion."""
    with open(args.pairs, encoding="utf-8") as file:
        manifest = json.load(file)
    view = str(manifest.get("view", "fp")).lower()
    assets = args.assets or scene_data.get("AssetsRoot")

    # A TP audit is a bot/enemy scene: the gun is on the TP hand and the FP gameplay camera is not needed.
    for step in scene_data.get("Data", {}).get("Steps") or []:
        settings = step.get("Settings") or {}
        if settings.get("SceneRole") == "agent":
            settings["FirstPersonCamera"] = view == "fp"
        if settings.get("SceneRole") in ("gun", "ability"):
            step["SceneTarget"] = f"agent:{view.upper()}"
            settings["SceneTarget"] = step["SceneTarget"]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)
    scene = bpy.context.scene
    agent_prefix = "FP_" if view == "fp" else "TP_"
    agent = next((o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith(agent_prefix)), None)
    if agent is None:
        print("AUDIT_FAIL no", view.upper(), "agent armature")
        return 2
    visible = [o.name for o in bpy.data.objects
               if o.type == "ARMATURE" and o.name.upper().startswith(("FP_", "TP_", "CS_")) and not o.hide_render]
    if visible != [agent.name]:
        print("AUDIT_FAIL visible agents", visible, "expected only", agent.name)
        return 1
    gun = next((o for o in bpy.data.objects
                if o.type == "ARMATURE" and o.name.startswith("GN_")
                and o.pose.bones.get("Muzzle") and o.pose.bones.get("Left_Hand_Target")), None)
    if gun is None:
        print("AUDIT_FAIL no main gun armature")
        return 2
    constraints = [c for c in gun.constraints if c.type == 'CHILD_OF' and c.target == agent]
    socket = constraints[0].subtarget if constraints else None
    if socket != "R_WeaponPoint":
        print("AUDIT_FAIL gun socket", socket, "expected R_WeaponPoint")
        return 1

    cameras = camera_report() if view == "fp" else None
    preview_checks = camera_checks(cameras or {}) if view == "fp" else []
    fp_faces, hidden_faces = hidden_outline_faces()
    preview_checks.append(("hidden outline removed", hidden_faces == 0))
    results, passed = [], all(ok for _, ok in preview_checks)
    for spec in manifest.get("actions") or []:
        name = spec["name"]
        upper_path = clip_path(spec.get("upper"), assets)
        lower_path = clip_path(spec.get("lower"), assets)
        arm_path = clip_path(spec.get("fp"), assets) or lower_path
        gun_path = clip_path(spec["gun"], assets)
        if not (arm_path and gun_path and os.path.exists(arm_path) and os.path.exists(gun_path)):
            print("AUDIT_FAIL missing clip for", name, arm_path, gun_path)
            return 2
        if bool(upper_path) != bool(lower_path):
            print("AUDIT_FAIL", name, "needs both upper and lower")
            return 2
        data = {"Name": name, "Type": "Animation", "AnimationPath": arm_path, "GunAnimationPath": gun_path,
                "Repeat": 1, "Mode": "Replace"}
        if upper_path:
            data["UpperAnimationPath"] = upper_path
        ok = vp.import_animation(data, armature=agent, update_timeline=False)
        arm_action = agent.animation_data.action if agent.animation_data else None
        gun_action = gun.animation_data.action if gun.animation_data else None
        expected_gun_action = os.path.splitext(os.path.basename(gun_path))[0]
        action_ok = bool(ok and arm_action and gun_action and gun_action.name.split(".")[0] == expected_gun_action)
        if not action_ok:
            print("AUDIT_FAIL", name, "did not apply both clips (arm", bool(arm_action), "gun",
                  gun_action.name if gun_action else None, "expected", expected_gun_action, ")")
            return 2

        # composition: the authored left hand target and the right palm/trigger, every frame of the arm clip
        max_left, max_trigger, max_trigger_mesh, left_bone, trigger_bone = 0.0, 0.0, 0.0, None, None
        min_barrel, max_root, first_barrel, last_barrel = 1.0, 0.0, None, None
        frames = list(integer_frames(arm_action))
        for frame in frames:
            scene.frame_set(frame)
            bpy.context.view_layer.update()
            root = head(gun, "Root")
            muzzle = head(gun, "Muzzle")
            trigger = head(gun, "Trigger")
            left = head(gun, "Left_Hand_Target")
            l_target = head(agent, "L_Weapon_HandTarget")
            r_target = head(agent, "R_Weapon_HandTarget")
            if any(v is None for v in (root, muzzle, trigger, left, l_target, r_target)):
                print("AUDIT_FAIL missing landmark on", name, "frame", frame)
                return 2
            if view == "fp":
                camera = agent.pose.bones.get("Camera")
                forward = (agent.matrix_world.to_quaternion() @ (camera.matrix.to_quaternion() @ Vector((0, 1, 0)))).normalized() \
                    if camera else Vector((1, 0, 0))
            else:
                forward = (agent.matrix_world.to_quaternion() @ Vector((1, 0, 0))).normalized()
            barrel_dot = (muzzle - root).normalized().dot(forward)
            if first_barrel is None:
                first_barrel = barrel_dot
            last_barrel = barrel_dot
            min_barrel = min(min_barrel, barrel_dot)
            max_root = max(max_root, (root - r_target).length)
            left_distance = (left - l_target).length
            if left_distance > max_left:
                max_left = left_distance
            trigger_distance, trigger_name = nearest_right_finger(agent, trigger)
            if trigger_distance > max_trigger:
                max_trigger, trigger_bone = trigger_distance, trigger_name
            mesh_distance = trigger_mesh_distance(agent, gun)
            if mesh_distance is not None:
                max_trigger_mesh = max(max_trigger_mesh, mesh_distance)

        # local motion: the magazine/charging handle/trigger channels themselves, not the whole gun's root motion
        gun_frames = list(integer_frames(gun_action))
        required = spec.get("expect") or {}
        motion = {bone: local_motion(gun, bone, gun_frames) for bone in required if gun.pose.bones.get(bone)}
        checks = []
        if spec.get("max_left_target_m") is not None:
            checks.append((f"{name} left hand target", max_left <= float(spec["max_left_target_m"])))
        if spec.get("max_trigger_finger_m") is not None:
            checks.append((f"{name} right trigger finger", max_trigger <= float(spec["max_trigger_finger_m"])))
        if spec.get("max_trigger_mesh_m") is not None:
            checks.append((f"{name} trigger mesh contact", max_trigger_mesh <= float(spec["max_trigger_mesh_m"])))
        if spec.get("max_root_right_target_m") is not None:
            checks.append((f"{name} gun on socket", max_root <= float(spec["max_root_right_target_m"])))
        if spec.get("min_barrel_dot") is not None:
            checks.append((f"{name} barrel", min_barrel >= float(spec["min_barrel_dot"])))
        for bone, rule in required.items():
            if bone not in motion:
                checks.append((f"{name} {bone} present", False))
                continue
            if "move_m" in rule:
                checks.append((f"{name} {bone} moves", motion[bone]["move_m"] >= float(rule["move_m"])))
            if "rotate_deg" in rule:
                checks.append((f"{name} {bone} rotates", motion[bone]["rotate_deg"] >= float(rule["rotate_deg"])))
        passed = passed and all(ok for _, ok in checks)
        results.append({
            "action": name,
            "arm_frames": [frames[0], frames[-1]] if frames else None,
            "gun_frames": [int(gun_action.frame_range[0]), int(gun_action.frame_range[1])],
            "gun_action": gun_action.name,
            "max_left_target_m": max_left,
            "max_trigger_finger_m": max_trigger,
            "max_trigger_mesh_m": max_trigger_mesh,
            "trigger_bone": trigger_bone,
            "min_barrel_dot": min_barrel,
            "first_barrel_dot": first_barrel,
            "last_barrel_dot": last_barrel,
            "max_root_right_target_m": max_root,
            "motion": motion,
            "checks": [{"name": n, "passed": c} for n, c in checks],
        })

    result = {
        "scene": os.path.basename(args.scene),
        "view": view,
        "agent": agent.name,
        "gun": gun.name,
        "socket": socket,
        "visible_agents": visible,
        "pairs": args.pairs,
        "cameras": cameras,
        "fp_mesh_faces": fp_faces,
        "hidden_outline_faces": hidden_faces,
        "preview_checks": [{"name": n, "passed": c} for n, c in preview_checks],
        "actions": results,
        "passed": passed,
    }
    print("AUDIT_RESULT", json.dumps(result, indent=2, default=str))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as file:
            json.dump(result, file, indent=2, default=str)
    print("AUDIT", "PASS" if passed else "FAIL")
    return 0 if passed else 1


def head(obj, name):
    bone = obj.pose.bones.get(name) if obj else None
    return (obj.matrix_world @ bone.head) if bone else None


def barrel_direction(gun):
    """The authored barrel axis. Root->Muzzle is not the barrel: a revolver's muzzle sits 9 cm above the root.
    The gun's Muzzle bone local +X is the bore direction (checked against the Kingdom Sheriff/Vandal GLBs)."""
    bone = gun.pose.bones.get("Muzzle") if gun is not None else None
    if bone is not None:
        return ((gun.matrix_world @ bone.matrix).to_quaternion() @ Vector((1, 0, 0))).normalized()
    muzzle = head(gun, "Muzzle") or head(gun, "MuzzlePoint")
    base = head(gun, "Barrel") or head(gun, "Root") or head(gun, "Skeleton")
    return (muzzle - base).normalized() if muzzle is not None and base is not None else Vector((1, 0, 0))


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
    if args.pairs:
        return audit_pairs(args, vp, scene_data)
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

    cameras = camera_report() if args.view == "fp" else None
    fp_faces, hidden_faces = hidden_outline_faces() if args.view == "fp" else (None, None)
    preview_checks = camera_checks(cameras or {}) if args.view == "fp" else []
    if args.view == "fp":
        preview_checks.append(("hidden outline removed", hidden_faces == 0))

    if args.scene_anim:
        action = agent.animation_data.action if agent.animation_data else None
        gun_action = gun.animation_data.action if gun.animation_data else None
        if action is None:
            print("AUDIT_FAIL the scene has no agent animation")
            return 2
        sample_frames = sorted({0, int(action.frame_range[0]),
                                int((action.frame_range[0] + action.frame_range[1]) / 2),
                                int(action.frame_range[1])})
    elif args.view == "fp":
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

    if not args.scene_anim:
        gun_action = None
    if args.gun_anim and not args.scene_anim:
        gun_ok, gun_action = apply_action(vp, gun, {
            "Name": "Audit gun", "Type": "Animation", "AnimationPath": args.gun_anim,
            "Repeat": 1, "Mode": "Replace"})
        if not gun_ok:
            print("AUDIT_FAIL gun animation failed")
            return 2
        end = int(gun_action.frame_range[1]) if gun_action else 0
        sample_frames = sorted(set(sample_frames) | {0, end // 2, end})

    checks = list(preview_checks)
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
        barrel = barrel_direction(gun)
        finger_distance, finger_bone = nearest_right_finger(agent, trigger)
        record = {
            "frame": frame,
            "barrel_dot_forward": barrel.dot(forward),
            "gun_left_target_m": (left - l_target).length,
            "gun_root_to_right_target_m": (root - r_target).length,
            "gun_left_to_left_hand_m": (left - l_hand).length,
            "gun_trigger_to_right_hand_m": (trigger - r_hand).length,
            "gun_trigger_to_finger_m": finger_distance,
            "finger_bone": finger_bone,
        }
        records.append(record)
        if not args.barrel_report:
            checks.append(("barrel", record["barrel_dot_forward"] >= args.min_barrel))
        else:
            checks.append(("barrel report", True))
        if not args.left_report:
            checks.append(("left target", record["gun_left_target_m"] <= args.max_left))
        else:
            checks.append(("left target report", True))
        if not args.right_report:
            checks.append(("right grip", record["gun_root_to_right_target_m"] <= 0.12))
        else:
            checks.append(("right grip report", True))

    gun_motion = None
    if gun_action:
        gun_frames = list(integer_frames(gun_action))
        moving = {name: local_motion(gun, name, gun_frames)["move_m"]
                  for name in ("Magazine_Main", "Magazine_Extra", "Charging_Handle", "Trigger", "Ejection_Button",
                               "Bolt", "BoltHead", "Slide", "Pump", "DustCover", "Mag_Rotator", "Bullet")
                  if gun.pose.bones.get(name)}
        gun_motion = moving
        checks.append(("gun animation moves", any(v > 0.01 for v in moving.values())))

    result = {
        "scene": os.path.basename(args.scene),
        "view": args.view,
        "agent": agent.name,
        "gun": gun.name,
        "socket": socket,
        "visible_agents": visible,
        "cameras": cameras,
        "fp_mesh_faces": fp_faces,
        "hidden_outline_faces": hidden_faces,
        "preview_checks": [{"name": n, "passed": c} for n, c in preview_checks],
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
