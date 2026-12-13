"""Export every action in a ValorantPorting animset scene as a modular FBX clip.

Usage:
  blender.exe -b --factory-startup --python export_animset_clips.py -- \
    --addon <ValorantPortingBlender> --scene <animset-scene.json> --out-dir <folder> --fps 60
"""
import argparse
import importlib.util
import json
import os
import re
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--addon", required=True)
    parser.add_argument("--scene", required=True)
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--fps", type=int, default=60)
    return parser.parse_args(argv)


def load_addon(package):
    package = os.path.abspath(package)
    init = os.path.join(package, "__init__.py")
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def safe(value):
    return re.sub(r"[^A-Za-z0-9_.-]+", "_", value).strip("_")


def role_of_armature(armature):
    name = armature.name.upper()
    if name.startswith("FP_"):
        return "FP"
    if name.startswith("TP_"):
        return "TP"
    if name.startswith("GN_"):
        return "GUN"
    return None


def role_of_action(action):
    name = action.name
    upper = name.upper()
    if upper.startswith("FP_") or " FP " in upper or upper.endswith(" FP"):
        return "FP"
    if upper.startswith("GNTP_"):
        return "TPGUN"
    if upper.startswith("GN_"):
        return "GUN"
    if upper.startswith("TP_") or " TP " in upper or upper.startswith("TP"):
        return "TP"
    return None


def bake_to_integer_frames(vp, armature, action):
    baked = bpy.data.actions.new(action.name + "_baked")
    baked.use_fake_user = True
    armature.animation_data_create()
    previous = armature.animation_data.action
    armature.animation_data.action = baked
    start = int(action.frame_range[0] // 1)
    end = max(start + 1, int(action.frame_range[1] + 0.999))
    for source in vp._action_fcurves(action):
        target = vp._fcurve_new_on(baked, armature, source.data_path, source.array_index)
        for frame in range(start, end + 1):
            target.keyframe_points.insert(frame, source.evaluate(frame))
    armature.animation_data.action = previous
    return baked, start, end


def export_mesh(armature, path):
    unhide_all()
    bpy.ops.object.select_all(action="DESELECT")
    armature.select_set(True)
    for obj in bpy.data.objects:
        if obj.type == "MESH" and any(
                mod.type == "ARMATURE" and mod.object == armature for mod in obj.modifiers):
            obj.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        bake_anim=False,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
    )


def unhide_all():
    for obj in bpy.data.objects:
        obj.hide_set(False)
        obj.hide_viewport = False
        obj.hide_render = False
        for collection in obj.users_collection:
            collection.hide_viewport = False
            collection.hide_render = False


def export_action(armature, action, path):
    unhide_all()
    bpy.ops.object.select_all(action="DESELECT")
    armature.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"ARMATURE"},
        bake_anim=True,
        bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_bones=True,
        bake_anim_force_startend_keying=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        mesh_smooth_type="FACE",
    )


def main():
    args = parse_args()
    os.makedirs(args.out_dir, exist_ok=True)
    vp = load_addon(args.addon)
    with open(args.scene, encoding="utf-8") as file:
        scene = json.load(file)
    bpy.context.scene.render.fps = args.fps
    bpy.context.scene.render.fps_base = 1.0
    vp.import_response(scene)

    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    actions = list(bpy.data.actions)
    report = {"meshes": [], "clips": [], "skipped": []}

    for armature in armatures:
        role = role_of_armature(armature)
        if role is None:
            continue
        mesh_path = os.path.join(args.out_dir, safe(armature.name) + "_mesh.fbx")
        export_mesh(armature, mesh_path)
        report["meshes"].append({"armature": armature.name, "role": role, "fbx": mesh_path})

        for action in actions:
            action_role = role_of_action(action)
            if action_role is None:
                continue
            if role == "FP" and action_role != "FP":
                continue
            if role == "TP" and action_role not in ("TP",):
                continue
            if role == "GUN" and action_role not in ("GUN",):
                continue
            if not any(True for _ in vp._action_fcurves(action)):
                continue
            baked, start, end = bake_to_integer_frames(vp, armature, action)
            print("VP_ANIMSET_BAKE %s %s start=%d end=%d curves=%d" % (
                armature.name, action.name, start, end, len(list(vp._action_fcurves(baked)))))
            previous = None
            if armature.animation_data and armature.animation_data.action:
                previous = armature.animation_data.action
            armature.animation_data_create()
            armature.animation_data.action = baked
            clip_path = os.path.join(
                args.out_dir, role + "__" + safe(action.name) + ".fbx")
            export_action(armature, baked, clip_path)
            if armature.animation_data:
                armature.animation_data.action = previous
            report["clips"].append({
                "role": role, "armature": armature.name, "action": action.name,
                "start": start, "end": end, "fbx": clip_path,
            })
            print("VP_ANIMSET_CLIP %s %s %s" % (role, armature.name, clip_path))

    with open(os.path.join(args.out_dir, "animset-clips.json"), "w", encoding="utf-8") as file:
        json.dump(report, file, indent=2)
    print("VP_ANIMSET_CLIPS_DONE meshes=%d clips=%d" % (len(report["meshes"]), len(report["clips"])))


if __name__ == "__main__":
    main()
