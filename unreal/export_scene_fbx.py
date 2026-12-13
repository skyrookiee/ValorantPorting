"""Rebuild a ValorantPorting scene in Blender and write Unreal-ready FBX files.

The app writes the same scene message it sends to a running Blender to a .json file. This script imports it with
the repository add-on (or the installed add-on), resamples each armature's final action to whole frames, and writes
one FBX per armature: agent, gun and ability. Unreal imports them as AnimSequences; the matching skeleton is the one
the glTF mesh import created.

Run:
  blender.exe -b --factory-startup --python export_scene_fbx.py -- `
    --addon "<...>\\ValorantPortingBlender" `
    --scene "<...>\\scene.json" --out "<...>\\scene" --report "<...>\\scene.fbx.json" --fps 60
"""
import argparse
import importlib.util
import json
import math
import os
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--addon", required=True, help="ValorantPortingBlender package folder")
    parser.add_argument("--scene", required=True)
    parser.add_argument("--out", required=True, help="output base path; _agent/_gun/_ability.fbx are written beside it")
    parser.add_argument("--report", required=True)
    parser.add_argument("--fps", type=int, default=60)
    parser.add_argument("--mesh-out", default=None, help="optional skinned mesh+armature FBX output")
    return parser.parse_args(argv)


def load_addon(package):
    package = os.path.abspath(package)
    init = os.path.join(package, "__init__.py")
    if not os.path.isfile(init):
        raise RuntimeError("add-on package not found: " + init)
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def is_agent(obj):
    return obj.type == "ARMATURE" and obj.name.upper().startswith(("FP_", "TP_", "CS_"))


def is_main_gun(obj):
    if obj.type != "ARMATURE" or not obj.name.upper().startswith("GN_"):
        return False
    bones = obj.pose.bones
    return bones.get("Muzzle") is not None and (
        bones.get("Left_Hand_Target") is not None or bones.get("Left_Hand_TargetSocket") is not None)


def bake_to_integer_frames(vp, armature, action):
    """Every FBX time is a whole frame; resampling keeps the action's real-time length."""
    baked = bpy.data.actions.new(action.name + "_baked")
    baked.use_fake_user = True
    # keep the add-on's markers/custom properties (loop flag, preset steps) on the baked action
    for key in action.keys():
        try:
            baked[key] = action[key]
        except Exception:
            pass
    start = int(math.floor(action.frame_range[0]))
    end = max(start + 1, math.ceil(action.frame_range[1]))
    for source in vp._action_fcurves(action):
        target = vp._fcurve_new_on(baked, armature, source.data_path, source.array_index)
        for frame in range(start, end + 1):
            target.keyframe_points.insert(frame, source.evaluate(frame))
    return baked, start, end


def stash(armature, baked):
    armature.animation_data_create()
    armature.animation_data.action = baked
    track = armature.animation_data.nla_tracks.new()
    track.name = baked.name
    track.strips.new(baked.name, int(baked.frame_range[0]), baked)
    armature.animation_data.action = None


def export_armature(armature, path):
    # Armature-only FBX: UE's FBXIT_ANIMATION pipeline imports the NLA take as an AnimSequence on the existing
    # skeleton. Mesh data is not needed for the animation and would make Interchange build a duplicate skeletal mesh.
    bpy.ops.object.select_all(action="DESELECT")
    armature.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"ARMATURE"},
        bake_anim=True,
        bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_bones=True,
        bake_anim_force_startend_keying=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        mesh_smooth_type="FACE",
    )


def export_skinned_mesh(armature, path):
    """Export the armature plus every mesh skinned to it as one FBX (bind pose, no action)."""
    bpy.ops.object.select_all(action="DESELECT")
    armature.select_set(True)
    selected = [armature]
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        if any(mod.type == "ARMATURE" and mod.object == armature for mod in obj.modifiers):
            obj.select_set(True)
            selected.append(obj)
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
    return len(selected) - 1


def main():
    args = parse_args()
    report = {
        "schema": "valorantporting.fbx/1",
        "scene": args.scene,
        "fps": args.fps,
        "blender": bpy.app.version_string,
        "rigs": [],
        "errors": [],
    }
    try:
        vp = load_addon(args.addon)
        with open(args.scene, encoding="utf-8") as file:
            scene = json.load(file)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.render.fps = args.fps
        bpy.context.scene.render.fps_base = 1.0
        # The scene carries the model steps and the animation steps; importing it applies every layer/chain and the
        # paired gun clips exactly as the Blender destination does. Actions are then baked and exported per armature.
        vp.import_response(scene)

        armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        agents = [o for o in armatures if is_agent(o) and not o.hide_render]
        guns = [o for o in armatures if is_main_gun(o) and not o.hide_render]
        chosen = set(agents) | set(guns)
        abilities = [o for o in armatures if o not in chosen and not o.hide_render
                     and o.animation_data is not None and o.animation_data.action is not None]

        base, extension = os.path.splitext(args.out)
        if not extension:
            extension = ".fbx"
        os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)

        if args.mesh_out:
            mesh_rigs = agents + guns
            for index, rig in enumerate(mesh_rigs):
                mesh_path = args.mesh_out
                if len(mesh_rigs) > 1:
                    mesh_base, mesh_ext = os.path.splitext(args.mesh_out)
                    mesh_path = mesh_base + "_" + str(index) + (mesh_ext or ".fbx")
                meshes = export_skinned_mesh(rig, mesh_path)
                report.setdefault("mesh_fbx", []).append(
                    {"armature": rig.name, "fbx": mesh_path, "meshes": meshes})

        def write(kind, rig):
            action = rig.animation_data.action if rig.animation_data else None
            entry = {"role": kind, "armature": rig.name, "action": None, "fbx": None, "bones": len(rig.data.bones)}
            report["rigs"].append(entry)
            if action is None:
                entry["skipped"] = "no action"
                return
            if not any(True for _ in vp._action_fcurves(action)):
                entry["skipped"] = "empty action"
                return
            baked, start, end = bake_to_integer_frames(vp, rig, action)
            stash(rig, baked)
            path = base + "_" + kind + extension
            export_armature(rig, path)
            entry.update({
                "action": baked.name,
                "fbx": path,
                "frame_start": start,
                "frame_end": end,
                "length_seconds": round((end - start) / args.fps, 6),
                "loop": bool(baked.get("vp_loops", False)),
            })

        for rig in agents:
            write("agent", rig)
        for rig in guns:
            write("gun", rig)
        for rig in abilities:
            write("ability", rig)
        if not report["rigs"]:
            report["errors"].append("no agent or gun armature was imported")
    except Exception as error:
        report["errors"].append(str(error))
        import traceback
        traceback.print_exc()
    finally:
        os.makedirs(os.path.dirname(os.path.abspath(args.report)), exist_ok=True)
        with open(args.report, "w", encoding="utf-8") as file:
            json.dump(report, file, indent=2)
        print("VP_FBX_REPORT", json.dumps({"rigs": len(report["rigs"]), "errors": len(report["errors"])}))
    if report["errors"]:
        sys.exit(1)


if __name__ == "__main__":
    main()
