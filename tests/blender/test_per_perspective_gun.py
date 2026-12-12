"""Headless check for R-29: FP and TP gun objects share mesh/armature data but animate independently.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_per_perspective_gun.py -- `
    --scene "<FP+TP scene.json>" --out "<temp>/fp-tp-guns.blend"
"""
import argparse
import importlib.util
import json
import os
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--scene", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--addon", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "ValorantPortingBlender")))
    return parser.parse_args(argv)


def load_addon(package):
    init = os.path.join(package, "__init__.py")
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def gun_roots():
    return [obj for obj in bpy.data.objects
            if obj.type == 'ARMATURE' and obj.name.upper().startswith("GN_AK_S0_SKELMESH")]


def report(label):
    roots = sorted(gun_roots(), key=lambda obj: obj.name)
    print(label, [(obj.name, obj.data.name, obj.animation_data.action.name if obj.animation_data and obj.animation_data.action else None)
                  for obj in roots])
    return roots


def main():
    args = parse_args()
    vp = load_addon(args.addon)
    with open(args.scene, encoding="utf-8") as file:
        scene = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene)
    roots = report("VP_FPTP_GUNS")
    if len(roots) < 2:
        raise RuntimeError(f"expected two gun armatures, found {len(roots)}")
    fp = next((obj for obj in roots if obj.name.endswith(".ao")), roots[0])
    tp = next((obj for obj in roots if obj is not fp), roots[1])
    if fp.data is not tp.data:
        raise RuntimeError(f"gun armatures do not share data: {fp.data.name} vs {tp.data.name}")
    fp_meshes = {child.data.name for child in fp.children_recursive if child.type == 'MESH' and child.data}
    tp_meshes = {child.data.name for child in tp.children_recursive if child.type == 'MESH' and child.data}
    print("VP_FPTP_MESH_DATA", sorted(fp_meshes), sorted(tp_meshes))
    if not fp_meshes or fp_meshes != tp_meshes:
        raise RuntimeError(f"gun meshes do not share data: {fp_meshes} vs {tp_meshes}")
    reload_action = bpy.data.actions.get("GNTP_Core_AK_S0_Reload")
    if reload_action is None:
        raise RuntimeError("TP reload Action missing")
    if not reload_action.use_fake_user:
        raise RuntimeError("TP reload Action has no fake user")
    print("VP_FPTP_TP_ACTION", reload_action.name, reload_action.use_fake_user)
    attached = [obj.name for obj in bpy.data.objects
                if obj.type == 'ARMATURE' and any(c.type == 'CHILD_OF' and c.target == tp for c in obj.constraints)]
    print("VP_FPTP_TP_ATTACHMENTS", sorted(attached))
    if not any("Magazine" in name or "RedDot" in name for name in attached):
        raise RuntimeError(f"TP gun has no magazine/sight attachment: {attached}")

    bpy.ops.wm.save_as_mainfile(filepath=args.out)
    bpy.ops.wm.open_mainfile(filepath=args.out)
    roots = report("VP_FPTP_GUNS_AFTER")
    if len(roots) < 2 or bpy.data.actions.get("GNTP_Core_AK_S0_Reload") is None:
        raise RuntimeError("FP/TP guns or TP reload Action did not survive save/reopen")
    if roots[0].data is not roots[1].data:
        raise RuntimeError("shared gun data was lost after reopen")
    print("VP_FPTP_OK", len(roots), len(bpy.data.actions))


if __name__ == "__main__":
    main()
