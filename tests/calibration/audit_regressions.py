r"""Phase 6 regression checks for the final scene set.

For each scene: import it, verify exactly one visible agent role, the agent/gun action and action slot, the
action curve count (full-body/merged actions), and that every material image is present (external file exists or
is packed). Optionally save one scene with packed files and reopen it.

Usage:
  blender -b --factory-startup --python tests/calibration/audit_regressions.py -- \
      --folder <matrix folder> [--pattern "*_anim_*.json"] [--out result.json] [--pack-scene <scene.json>]
"""

import argparse
import glob
import importlib.util
import json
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
    parser.add_argument("--folder", required=True)
    parser.add_argument("--pattern", default="*_anim_*.json")
    parser.add_argument("--out")
    parser.add_argument("--pack-scene")
    parser.add_argument("--motion", action="store_true", help="require the action to move body/hand bones")
    return parser.parse_args(argv)


def missing_images():
    missing = set()
    for material in bpy.data.materials:
        if not material.use_nodes:
            continue
        for node in material.node_tree.nodes:
            if node.type != "TEX_IMAGE" or node.image is None:
                continue
            image = node.image
            if image.packed_file is not None:
                continue
            path = bpy.path.abspath(image.filepath)
            if image.source == "FILE" and (not path or not os.path.exists(path)):
                missing.add(image.name)
    return sorted(missing)


def motion_report(agent, action):
    if agent is None or action is None:
        return {"motion_m": 0.0, "moved_bones": []}
    frames = sorted({int(action.frame_range[0]), int((action.frame_range[0] + action.frame_range[1]) / 2),
                     int(action.frame_range[1])})
    names = [name for name in ("Head", "Pelvis", "R_Hand", "L_Hand", "R_Foot", "L_Foot")
             if agent.pose.bones.get(name)]
    samples = []
    for frame in frames:
        bpy.context.scene.frame_set(frame)
        bpy.context.view_layer.update()
        samples.append({name: (agent.matrix_world @ agent.pose.bones[name].head).copy() for name in names})
    moved = []
    travelled = 0.0
    for name in names:
        distance = max((sample[name] - samples[0][name]).length for sample in samples)
        if distance > 0.002:
            moved.append(name)
        travelled = max(travelled, distance)
    return {"motion_m": travelled, "moved_bones": moved}


def audit_scene(vp, path, require_motion=False):
    with open(path, encoding="utf-8") as file:
        scene_data = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)
    agents = [o for o in bpy.data.objects
              if o.type == "ARMATURE" and o.name.upper().startswith(("FP_", "TP_", "CS_")) and not o.hide_render]
    agent = agents[0] if len(agents) == 1 else None
    data = agent.animation_data if agent is not None else None
    action = data.action if data is not None else None
    slot = getattr(data, "action_slot", None) if data is not None else None
    curves = len(vp._action_fcurves(action)) if action is not None else 0
    gun = next((o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith("GN_")
                and o.pose.bones.get("Muzzle")), None)
    gdata = gun.animation_data if gun is not None else None
    gaction = gdata.action if gdata is not None else None
    gslot = getattr(gdata, "action_slot", None) if gdata is not None else None
    gcurves = len(vp._action_fcurves(gaction)) if gaction is not None else 0
    missing = missing_images()
    motion = motion_report(agent, action)
    passed = bool(agent is not None and action is not None and slot is not None and curves > 0 and not missing and
                  (not require_motion or motion["motion_m"] > 0.002))
    return {
        "scene": os.path.basename(path),
        "visible_agents": [o.name for o in agents],
        "agent": agent.name if agent else None,
        "action": action.name if action else None,
        "action_slot": slot.identifier if slot is not None else None,
        "action_curves": curves,
        "gun": gun.name if gun else None,
        "gun_action": gaction.name if gaction else None,
        "gun_action_slot": gslot.identifier if gslot is not None else None,
        "gun_curves": gcurves,
        "missing_images": missing,
        **motion,
        "passed": passed,
    }


def pack_check(vp, path, temp_dir):
    with open(path, encoding="utf-8") as file:
        scene_data = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)
    def used_materials():
        return {slot.material.name for obj in bpy.data.objects if obj.type == "MESH"
                for slot in obj.material_slots if slot.material is not None}

    actions = len(bpy.data.actions)
    used_before = used_materials()
    bpy.ops.file.pack_all()
    blend = os.path.join(temp_dir, "portable-regression.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=False)
    bpy.ops.wm.open_mainfile(filepath=blend)
    unpacked = []
    for image in bpy.data.images:
        if image.source == "FILE" and image.packed_file is None:
            unpacked.append(image.name)
    result = {
        "pack_scene": path,
        "blend": blend,
        "actions_before": actions,
        "actions_after": len(bpy.data.actions),
        "materials_before": sorted(used_before),
        "materials_after": sorted(used_materials()),
        "materials_missing": sorted(used_before - used_materials()),
        "unpacked_images": unpacked,
        "passed": len(bpy.data.actions) == actions and not (used_before - used_materials()) and not unpacked,
    }
    print("PACK_RESULT", json.dumps(result, indent=2))
    return result


def main():
    args = parse_args()
    vp = load_repo_addon()
    rows = []
    for path in sorted(glob.glob(os.path.join(args.folder, args.pattern))):
        try:
            row = audit_scene(vp, path, require_motion=args.motion)
        except Exception as error:
            row = {"scene": os.path.basename(path), "error": str(error), "passed": False}
        rows.append(row)
        print("REGRESSION", json.dumps(row, default=str))
    result = {"scenes": rows, "passed": all(row.get("passed") for row in rows)}
    if args.pack_scene:
        result["pack"] = pack_check(vp, args.pack_scene, args.folder)
        result["passed"] = result["passed"] and result["pack"]["passed"]
    print("REGRESSION_RESULT", json.dumps(result, indent=2, default=str))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as file:
            json.dump(result, file, indent=2, default=str)
    print("REGRESSION", "PASS" if result["passed"] else "FAIL")
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
