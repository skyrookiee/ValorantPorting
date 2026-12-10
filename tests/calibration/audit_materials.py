r"""Check the materials the Blender add-on actually assigns to a gun scene.

Usage:
  blender -b --factory-startup --python tests/calibration/audit_materials.py -- \
      --scene <scene.json> --expect Name1,Name2 --forbid Name3 [--out result.json]

The names are exact Blender material names. The script checks the material slots of every imported GN_* mesh, so a
base or Standard material left on a Gold/v1 scene fails even if the JSON listed a StyleMaterial.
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
    parser.add_argument("--expect", default="")
    parser.add_argument("--forbid", default="")
    parser.add_argument("--out")
    return parser.parse_args(argv)


def main():
    args = parse_args()
    vp = load_repo_addon()
    with open(args.scene, encoding="utf-8") as file:
        scene_data = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)

    actual = set()
    for obj in bpy.data.objects:
        if obj.type == "MESH" and obj.name.startswith("GN_"):
            for slot in obj.material_slots:
                if slot.material is not None:
                    actual.add(slot.material.name)
    expected = {name.strip() for name in args.expect.split(",") if name.strip()}
    forbidden = {name.strip() for name in args.forbid.split(",") if name.strip()}
    missing = sorted(expected - actual)
    leaked = sorted(forbidden & actual)
    result = {
        "scene": args.scene,
        "materials": sorted(actual),
        "expected": sorted(expected),
        "forbidden": sorted(forbidden),
        "missing": missing,
        "leaked": leaked,
        "passed": not missing and not leaked,
    }
    print("MATERIAL_RESULT", json.dumps(result, indent=2))
    if args.out:
        with open(args.out, "w", encoding="utf-8") as file:
            json.dump(result, file, indent=2)
    print("MATERIAL", "PASS" if result["passed"] else "FAIL")
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
