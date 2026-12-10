r"""Render a labeled preview set across agents, guns, skins, levels and views.

Usage:
  blender -b --factory-startup --python tests/calibration/render_preview_set.py -- --out <folder>

The scenes are the headless app exports under %TEMP%\opencode\gold-export\matrix and the default-Vandal fixture.
FP renders use the Kingdom reference-viewer camera; TP renders use a separate three-quarter bot camera.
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


CASES = [
    # label, scene, view, animation step (None = keep the scene's animation), frame
    ("tejo_default_vandal_fp", r"F:\tests\Tejo_Default_Vandal\scene.json", "fp", "fp_idle", 0),
    ("tejo_default_vandal_fp_reload", r"F:\tests\Tejo_Default_Vandal\phase2-scene-reload.json", "fp", None, 35),
    ("jett_vandal_gold_v3_fp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Jett_VandalGold_fp.json", "fp", None, 0),
    ("jett_vandal_v1_level2_fp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Jett_VandalV1L2_fp.json", "fp", None, 0),
    ("raze_phantom_hellfire_v3_fp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Raze_PhantomHellfire_fp.json", "fp", None, 0),
    ("tejo_spectre_acrylic_v3_fp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Tejo_SpectreAcrylic_fp.json", "fp", None, 0),
    ("tejo_ares_alien_l1_fp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Tejo_AresAlienL1_fp.json", "fp", None, 0),
    ("kayo_sheriff_antares_v3_fp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Kayo_SheriffAntares_fp.json", "fp", None, 0),
    ("tejo_operator_dragon_fp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Tejo_OperatorDragon_fp.json", "fp", None, 0),
    ("tejo_judge_cyberknight_fp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Tejo_JudgeCyberknight_fp.json", "fp", None, 0),
    ("jett_vandal_gold_v3_tp_idle", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Jett_VandalGold_tp.json", "tp", None, 0),
    ("tejo_default_vandal_tp_reload", r"F:\tests\Tejo_Default_Vandal\phase4-scene-tp.json", "tp", None, 35),
    ("tejo_ares_alien_l1_tp", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Tejo_AresAlienL1_tp.json", "tp", None, 0),
    ("jett_vandal_gold_fp_walk", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Jett_VandalGold_loco_walk_fp.json", "fp", None, 14),
    ("jett_vandal_gold_fp_crouch_in", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Jett_VandalGold_loco_crouchin_fp.json", "fp", None, 14),
    ("jett_vandal_gold_tp_crouch_walk", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Jett_VandalGold_loco_crouchwalk_tp.json", "tp", None, 15),
    ("tejo_judge_tp_jump", r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\matrix\Tejo_JudgeCyberknight_loco_jump_tp.json", "tp", None, 15),
]


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", default=r"C:\Users\WH04M1\AppData\Local\Temp\opencode\preview-set")
    parser.add_argument("--only", default="")
    return parser.parse_args(argv)


def studio(scene):
    world = bpy.data.worlds.new("Preview studio")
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


ANIM_ASSETS = r"C:\Users\WH04M1\AppData\Local\Temp\opencode\gold-export\Assets"


def fp_idle_step(scene_data, assets):
    return {
        "AssetsRoot": assets,
        "SceneTarget": "agent:FP",
        "Data": {
            "Name": "FP idle preview", "Type": "Animation",
            "AnimationPath": os.path.join(ANIM_ASSETS, r"ShooterGame\Content\Equippables\Guns\Rifles\AK\S0\1P\Anims\FP_Core_AK_S0_IdlePose.psa"),
            "Repeat": 1, "Mode": "Replace",
        },
    }


def tp_three_quarter_camera(scene):
    data = bpy.data.cameras.new("Third-person preview")
    data.lens = 52
    camera = bpy.data.objects.new("Third-person preview", data)
    scene.collection.objects.link(camera)
    camera.location = (2.4, -2.0, 1.55)
    target = bpy.data.objects.new("Third-person target", None)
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
    only = {part.strip() for part in args.only.split(",") if part.strip()}
    vp = load_repo_addon()
    manifest = []
    for label, scene_path, view, animation, frame in CASES:
        if only and label not in only:
            continue
        with open(scene_path, encoding="utf-8") as file:
            scene_data = json.load(file)
        if animation == "fp_idle":
            scene_data["Data"].setdefault("Steps", []).append(fp_idle_step(scene_data, scene_data["AssetsRoot"]))
        bpy.ops.wm.read_factory_settings(use_empty=True)
        vp.import_response(scene_data)
        scene = bpy.context.scene
        if view == "fp":
            camera = bpy.data.objects.get("Reference viewer (1P)")
            if camera is None:
                print("PREVIEW_FAIL no reference camera", label)
                continue
        else:
            camera = tp_three_quarter_camera(scene)
        studio(scene)
        scene.camera = camera
        scene.render.engine = "BLENDER_EEVEE"
        scene.render.resolution_x = 1600
        scene.render.resolution_y = 900
        scene.view_settings.view_transform = "AgX"
        scene.view_settings.exposure = 0.0
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        path = os.path.join(args.out, label + ".png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        print("PREVIEW_RENDERED", path)
        manifest.append({"label": label, "scene": scene_path, "view": view, "frame": frame, "path": path})
    manifest_path = os.path.join(args.out, "manifest.json")
    if only and os.path.exists(manifest_path):
        with open(manifest_path, encoding="utf-8") as file:
            merged = {row["label"]: row for row in json.load(file)}
        for row in manifest:
            merged[row["label"]] = row
        manifest = [merged[label] for label in merged]
    with open(manifest_path, "w", encoding="utf-8") as file:
        json.dump(manifest, file, indent=2)
    print("PREVIEW_MANIFEST", manifest_path)


if __name__ == "__main__":
    main()
