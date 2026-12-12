"""Headless check that skeleton sockets become bone-following empties in Blender.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_sockets.py
"""
import importlib.util
import os
import sys

import bpy


def load_addon():
    package = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "ValorantPortingBlender"))
    init = os.path.join(package, "__init__.py")
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def main():
    vp = load_addon()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    armature = bpy.data.armatures.new("Arm")
    obj = bpy.data.objects.new("Arm", armature)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bone = armature.edit_bones.new("R_WeaponPoint")
    bone.head = (0, 0, 0)
    bone.tail = (0, 0, 10)
    bpy.ops.object.mode_set(mode='OBJECT')

    socket = {
        "Name": "CS_WeaponPoint", "Bone": "R_WeaponPoint",
        "LocationX": 0, "LocationY": 0, "LocationZ": 0,
        "RotationPitch": 90, "RotationYaw": 0, "RotationRoll": -90,
        "ScaleX": 1, "ScaleY": 1, "ScaleZ": 1,
    }
    vp.add_socket_empties(obj, [socket], bpy.context.scene.collection)
    vp.add_socket_empties(obj, [socket], bpy.context.scene.collection)  # idempotent
    empty = bpy.data.objects.get("SOCKET_CS_WeaponPoint")
    print("VP_SOCKET_EMPTY", empty, empty.constraints[:] if empty else None)
    if empty is None:
        raise RuntimeError("socket empty not created")
    constraint = empty.constraints[0] if len(empty.constraints) else None
    if constraint is None or constraint.type != 'CHILD_OF' or constraint.target != obj or \
            constraint.subtarget != "R_WeaponPoint":
        raise RuntimeError("socket empty is not constrained to its bone")
    if "CS_WeaponPoint" not in empty.get("vp_socket", ""):
        raise RuntimeError("socket source data was not kept")
    if sum(1 for o in bpy.data.objects if o.name.startswith("SOCKET_CS_WeaponPoint")) != 1:
        raise RuntimeError("socket empty was duplicated")
    print("VP_SOCKET_EMPTY_OK", empty.name, constraint.target.name, constraint.subtarget)


if __name__ == "__main__":
    main()
