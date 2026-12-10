r"""Render one FP and one TP preview for every Agent30_* idle scene."""
import argparse
import importlib.util
import json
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
    parser.add_argument("--folder", required=True)
    parser.add_argument("--out", required=True)
    return parser.parse_args(argv)


def studio(scene):
    world = bpy.data.worlds.new("Agent matrix studio")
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


def tp_camera(scene):
    data = bpy.data.cameras.new("Agent matrix TP")
    data.lens = 52
    camera = bpy.data.objects.new("Agent matrix TP", data)
    scene.collection.objects.link(camera)
    camera.location = (2.4, -2.0, 1.55)
    target = bpy.data.objects.new("Agent matrix target", None)
    scene.collection.objects.link(target)
    target.location = (0.42, 0.0, 1.18)
    track = camera.constraints.new("TRACK_TO")
    track.target = target
    track.track_axis = "TRACK_NEGATIVE_Z"
    track.up_axis = "UP_Y"
    data.clip_start = 0.01
    return camera


def main():
    args = parse_args()
    os.makedirs(args.out, exist_ok=True)
    vp = load_repo_addon()
    manifest = []
    for name in sorted(os.listdir(args.folder)):
        if not name.startswith("Agent30_") or not name.endswith(("_fp.json", "_tp.json")):
            continue
        view = "fp" if name.endswith("_fp.json") else "tp"
        label = name[len("Agent30_"):-len("_" + view + ".json")]
        with open(os.path.join(args.folder, name), encoding="utf-8") as file:
            scene_data = json.load(file)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        vp.import_response(scene_data)
        scene = bpy.context.scene
        if view == "fp":
            camera = bpy.data.objects.get("Reference viewer (1P)")
            if camera is None:
                print("AGENT_PREVIEW_FAIL no reference camera", label, flush=True)
                continue
        else:
            camera = tp_camera(scene)
        studio(scene)
        scene.camera = camera
        scene.render.engine = "BLENDER_EEVEE"
        scene.render.resolution_x = 1600
        scene.render.resolution_y = 900
        scene.view_settings.view_transform = "AgX"
        scene.frame_set(0)
        bpy.context.view_layer.update()
        path = os.path.join(args.out, label + "_" + view + ".png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        print("AGENT_PREVIEW_RENDERED", path, flush=True)
        manifest.append({"label": label + " " + view.upper(), "path": path, "view": view})
    with open(os.path.join(args.out, "manifest.json"), "w", encoding="utf-8") as file:
        json.dump(manifest, file, indent=2)
    print("AGENT_PREVIEW_COUNT", len(manifest), flush=True)


if __name__ == "__main__":
    main()
