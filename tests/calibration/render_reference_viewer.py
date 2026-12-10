r"""Render a Phase 1 like-for-like preview pair.

Imports an app scene, applies the authored FP arm clip (and optionally its GN gun clip), then renders
the same frame from both Phase 1 cameras:
  - "Reference viewer (1P)": Kingdom Archives model-viewer camera, vertical FOV 43.383
  - "1st person camera": gameplay camera, horizontal FOV 103

The lighting is a dark studio (not three huge area lights), so the metallic FP arm does not blow out.
Usage:
  blender -b --factory-startup --python tests/calibration/render_reference_viewer.py -- \
      --scene F:\tests\Tejo_Default_Vandal\scene.json --anim <FP .psa> [--gun-anim <GN .psa>] \
      [--frame 0] [--out <folder>]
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
    parser.add_argument("--anim", required=True, help="FP arm clip .psa")
    parser.add_argument("--gun-anim", help="paired GN gun clip .psa")
    parser.add_argument("--frame", type=int, default=0)
    parser.add_argument("--out", default=r"C:\Users\WH04M1\AppData\Local\Temp\opencode\phase1-render")
    return parser.parse_args(argv)


def studio(scene):
    world = bpy.data.worlds.new("Phase 1 dark studio")
    scene.world = world
    world.use_nodes = True
    nodes = world.node_tree.nodes
    nodes.clear()
    background = nodes.new("ShaderNodeBackground")
    background.inputs["Color"].default_value = (0.015, 0.017, 0.02, 1)
    output = nodes.new("ShaderNodeOutputWorld")
    world.node_tree.links.new(background.outputs[0], output.inputs[0])

    def area(location, energy, size):
        bpy.ops.object.light_add(type="AREA", location=location)
        light = bpy.context.object
        light.data.energy = energy
        light.data.shape = "DISK"
        light.data.size = size
        light.rotation_euler = (Vector((0.4, 0, 1.4)) - light.location).to_track_quat("-Z", "Y").to_euler()

    area((-2.2, -2.4, 2.6), 450, 3.0)
    area((2.4, -1.2, 2.0), 120, 4.0)
    area((0.5, 2.0, 2.2), 200, 3.0)


def main():
    args = parse_args()
    os.makedirs(args.out, exist_ok=True)
    vp = load_repo_addon()
    with open(args.scene, encoding="utf-8") as file:
        scene_data = json.load(file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vp.import_response(scene_data)
    scene = bpy.context.scene
    agent = next((o for o in bpy.data.objects if o.type == "ARMATURE" and o.name.startswith("FP_")), None)
    if agent is None:
        print("RENDER_FAIL no FP agent")
        return 2

    data = {"Name": "Phase 1 preview", "Type": "Animation", "AnimationPath": args.anim,
            "Repeat": 1, "Mode": "Replace"}
    if args.gun_anim:
        data["GunAnimationPath"] = args.gun_anim
    if not vp.import_animation(data, armature=agent, update_timeline=False):
        print("RENDER_FAIL animation failed")
        return 2
    scene.frame_set(args.frame)
    bpy.context.view_layer.update()
    studio(scene)

    mesh = next((o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("FP_")), None)
    outline = 0
    if mesh is not None:
        slots = {i for i, slot in enumerate(mesh.material_slots)
                 if slot.material is not None and "hiddenoutline" in slot.material.name.lower()}
        outline = sum(1 for poly in mesh.data.polygons if poly.material_index in slots)
    cameras = {}
    for name in ("Reference viewer (1P)", "1st person camera"):
        camera = bpy.data.objects.get(name)
        if camera is None:
            print("RENDER_FAIL missing camera", name)
            return 2
        cameras[name] = {"sensor_fit": camera.data.sensor_fit,
                         "angle_deg": math.degrees(camera.data.angle),
                         "parent": next((c.subtarget for c in camera.constraints if c.type == "CHILD_OF"), None)}
    print("RENDER_CAMERAS", json.dumps(cameras))
    print("RENDER_HIDDEN_OUTLINE_FACES", outline)
    if outline:
        print("RENDER_FAIL HiddenOutline faces still drawn")
        return 1

    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
    scene.view_settings.exposure = 0.0
    scene.view_settings.view_transform = "AgX"
    for name in ("Reference viewer (1P)", "1st person camera"):
        scene.camera = bpy.data.objects[name]
        scene.render.filepath = os.path.join(args.out, name.replace(" ", "_").replace("(", "").replace(")", "") + ".png")
        bpy.ops.render.render(write_still=True)
        print("RENDERED", scene.render.filepath)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
