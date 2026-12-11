r"""Import a ValorantPorting scene, attach several actions to one armature, and export FBX for Unreal."""
import argparse
import importlib.util
import json
import math
import os
import sys

import bpy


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
    parser.add_argument("--out", required=True, help="base path; agent/gun FBX files are written beside it")
    parser.add_argument("--agent-anims", required=True, help="comma-separated PSA paths")
    parser.add_argument("--gun-anims", default="", help="comma-separated PSA paths")
    return parser.parse_args(argv)


def integer_action(vp, armature, action):
    """Resample to whole frames so Unreal's 24 fps FBX importer accepts every clip."""
    baked = bpy.data.actions.new(action.name + "_baked")
    baked.use_fake_user = True
    end = max(1, math.ceil(action.frame_range[1]))
    for source in vp._action_fcurves(action):
        target = vp._fcurve_new_on(baked, armature, source.data_path, source.array_index)
        for frame in range(0, end + 1):
            target.keyframe_points.insert(frame, source.evaluate(frame))
    return baked


def apply_and_stash(vp, armature, path):
    if not vp.import_animation({"Name": os.path.basename(path), "Type": "Animation",
                                "AnimationPath": path, "Repeat": 1, "Mode": "Replace"},
                               armature=armature, update_timeline=False):
        raise RuntimeError("animation import failed: " + path)
    action = armature.animation_data.action
    if action is None:
        raise RuntimeError("no action for " + path)
    baked = integer_action(vp, armature, action)
    armature.animation_data.action = baked
    start = int(baked.frame_range[0])
    track = armature.animation_data.nla_tracks.new()
    track.name = baked.name
    track.strips.new(baked.name, start, baked)
    armature.animation_data.action = None
    bpy.data.actions.remove(action)
    print("STASHED", armature.name, baked.name, baked.frame_range[:])


def main():
    args = parse_args()
    vp = load_repo_addon()
    with open(args.scene, encoding="utf-8") as file:
        scene_data = json.load(file)
    # remove the scene's own animation step; this exporter applies its own list
    scene_data["Data"]["Steps"] = [s for s in scene_data["Data"]["Steps"]
                                   if (s.get("Data") or {}).get("Type") != "Animation"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)

    agents = [o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.upper().startswith("FP_") and not o.hide_render]
    if not agents:
        raise RuntimeError("no visible FP armature")
    agent = agents[0]
    gun = next((o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith("GN_")
                and o.pose.bones.get("Muzzle")), None)
    if gun is None:
        raise RuntimeError("no main gun armature")

    for path in [p for p in args.agent_anims.split(",") if p]:
        apply_and_stash(vp, agent, path)
    for path in [p for p in args.gun_anims.split(",") if p]:
        apply_and_stash(vp, gun, path)

    base, extension = os.path.splitext(args.out)
    os.makedirs(os.path.dirname(args.out), exist_ok=True)

    def export_armature(armature, path):
        bpy.ops.object.select_all(action="DESELECT")
        armature.select_set(True)
        for child in armature.children_recursive:
            child.select_set(True)
        bpy.context.view_layer.objects.active = armature
        bpy.ops.export_scene.fbx(
            filepath=path,
            use_selection=True,
            object_types={"ARMATURE", "MESH"},
            bake_anim=True,
            bake_anim_use_all_actions=False,
            bake_anim_use_nla_strips=True,
            bake_anim_use_all_bones=True,
            add_leaf_bones=False,
            primary_bone_axis="Y",
            secondary_bone_axis="X",
        )
        print("FBX_WROTE", path, os.path.getsize(path), "actions", len(bpy.data.actions))

    export_armature(agent, base + "_agent" + extension)
    export_armature(gun, base + "_gun" + extension)


if __name__ == "__main__":
    main()
