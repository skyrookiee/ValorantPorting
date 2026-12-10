r"""Audit the non-gun prop scenes: melee and gun buddies.

Usage:
  blender -b --factory-startup --python tests/calibration/audit_prop_scene.py -- \
      --scene <scene.json> --kind melee|buddy [--out result.json]
"""

import argparse
import importlib.util
import json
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
    parser.add_argument("--kind", choices=("melee", "buddy"), required=True)
    parser.add_argument("--out")
    return parser.parse_args(argv)


def attached_to(obj, target):
    return next((c for c in obj.constraints if c.type == "CHILD_OF" and c.target == target), None)


def main():
    args = parse_args()
    vp = load_repo_addon()
    with open(args.scene, encoding="utf-8") as file:
        scene_data = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)

    agents = [o for o in bpy.data.objects
              if o.type == "ARMATURE" and o.name.upper().startswith(("FP_", "TP_", "CS_")) and not o.hide_render]
    if len(agents) != 1:
        print("PROP_FAIL visible agents", [o.name for o in agents])
        return 1
    agent = agents[0]

    if args.kind == "melee":
        prop = next((o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith("EQ_")), None)
        if prop is None:
            print("PROP_FAIL no EQ_ melee armature")
            return 2
        constraint = attached_to(prop, agent)
        socket = constraint.subtarget if constraint else None
        expected = "R_WeaponPoint"
        meshes = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("EQ_")]
        result = {"kind": "melee", "agent": agent.name, "prop": prop.name, "socket": socket,
                  "expected_socket": expected, "meshes": [m.name for m in meshes],
                  "faces": sum(len(m.data.polygons) for m in meshes),
                  "passed": socket == expected and bool(meshes)}
    else:
        gun = next((o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith("GN_")
                    and o.pose.bones.get("Muzzle")), None)
        if gun is None:
            print("PROP_FAIL no main gun")
            return 2
        buddy = next((o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith("GN_Buddies")), None)
        if buddy is None:
            print("PROP_FAIL no GN_Buddies armature")
            return 2
        gun_attach = attached_to(gun, agent)
        buddy_attach = attached_to(buddy, gun)
        result = {"kind": "buddy", "agent": agent.name, "gun": gun.name, "buddy": buddy.name,
                  "gun_socket": gun_attach.subtarget if gun_attach else None,
                  "buddy_socket": buddy_attach.subtarget if buddy_attach else None,
                  "expected_gun_socket": "R_WeaponPoint", "expected_buddy_socket": "Gun_Buddy",
                  "passed": bool(gun_attach and buddy_attach and gun_attach.subtarget == "R_WeaponPoint" and
                                 buddy_attach.subtarget == "Gun_Buddy")}

    print("PROP_RESULT", json.dumps(result, indent=2))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as file:
            json.dump(result, file, indent=2)
    print("PROP", "PASS" if result["passed"] else "FAIL")
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
