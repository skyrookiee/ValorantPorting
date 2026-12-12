"""Headless structural fidelity check for the Wushu LOD0 PSK (FID-01).

Run:
  blender.exe -b --factory-startup --python tests/blender/test_fidelity_mesh.py -- `
    --psk "<...TP_Wushu_S0_Skelmesh_LOD0.psk>"
"""
import argparse
import importlib.util
import os
import sys

import bpy


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--psk", required=True)
    parser.add_argument("--addon", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "ValorantPortingBlender")))
    return parser.parse_args(argv)


def load_addon(package):
    init = os.path.join(package, "__init__.py")
    spec = importlib.util.spec_from_file_location("vp_repo", init, submodule_search_locations=[package])
    module = importlib.util.module_from_spec(spec)
    sys.modules["vp_repo"] = module
    spec.loader.exec_module(module)
    return module


def main():
    args = parse_args()
    vp = load_addon(args.addon)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    marker = os.sep + "Assets" + os.sep
    if marker not in args.psk:
        raise RuntimeError("PSK path is not under an Assets folder")
    root = args.psk.split(marker)[0] + os.sep + "Assets"
    relative = args.psk[len(root) + 1:]
    if relative.endswith("_LOD0.psk"):
        relative = relative[:-len("_LOD0.psk")]
    vp.import_assets_root = root
    vp.import_settings = {"ReorientBones": True}
    obj = vp.import_mesh(relative)
    mesh = next((child for child in obj.children_recursive if child.type == 'MESH'), obj if obj.type == 'MESH' else None)
    if mesh is None:
        raise RuntimeError("import_mesh returned no mesh")
    vertices = len(mesh.data.vertices)
    loops = len(mesh.data.loops)
    polygons = len(mesh.data.polygons)
    materials = len(mesh.data.materials)
    uv_layers = len(mesh.data.uv_layers)
    bones = len(obj.data.bones) if obj.type == 'ARMATURE' else 0
    groups = len(mesh.vertex_groups)
    print("VP_FIDELITY_MESH", {
        "vertices": vertices, "loops": loops, "polygons": polygons,
        "materials": materials, "uv_layers": uv_layers, "bones": bones, "groups": groups,
    })
    # Source LOD0: 14,627 vertices / 64,551 indices / 4 sections / 2 UV sets. The PSK skeleton keeps the weighted
    # deform bones used by this LOD (124 here), not the full 294-bone source skeleton.
    if vertices < 14627 or loops < 64551 or materials < 4 or uv_layers < 2 or bones < 1:
        raise RuntimeError("Wushu LOD0 structural counts are below the source fixture")
    print("VP_FIDELITY_MESH_OK", vertices, loops, materials, uv_layers, bones)


if __name__ == "__main__":
    main()
