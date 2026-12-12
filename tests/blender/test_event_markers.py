"""Headless check that source notifies/sections become action pose markers.

Run:
  blender.exe -b --factory-startup --python tests/blender/test_event_markers.py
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
    bpy.context.scene.render.fps = 24
    bpy.context.scene.render.fps_base = 1.0
    owner = bpy.data.objects.new("Owner", None)
    bpy.context.collection.objects.link(owner)
    owner.animation_data_create()
    action = bpy.data.actions.new("Clip")
    action.use_fake_user = True
    curve = vp._fcurve_new_on(action, owner, "location", 0)
    curve.keyframe_points.insert(0, 0.0)
    curve.keyframe_points.insert(120, 0.0)

    data = {"Metadata": [{
        "Name": "Montage",
        "Notifies": [
            {"Name": "Aud_C", "Class": "Aud_AnimNotify_C_0", "Time": 0.0},
            {"Name": "Aud_C", "Class": "Aud_AnimNotify_C_1", "Time": 2.0},
        ],
        "Sections": [
            {"Name": "Default", "Time": 0.0},
            {"Name": "Loop", "Time": 3.0},
        ],
        "Slots": [
            {"Name": "DefaultSlot", "Segments": [
                {"Animation": "Intro", "StartPos": 1.5},
                {"Animation": "Idle", "StartPos": 4.0},
            ]},
        ],
    }]}
    vp.add_event_markers(action, data)
    vp.add_event_markers(action, data)  # idempotent
    markers = sorted((marker.name, marker.frame) for marker in action.pose_markers)
    print("VP_EVENT_MARKERS", markers)
    expected = [
        ("VP Aud_C", 0),
        ("VP Aud_C", 48),
        ("VP Section: Default", 0),
        ("VP Section: Loop", 72),
        ("VP Segment: DefaultSlot / Intro", 36),
        ("VP Segment: DefaultSlot / Idle", 96),
    ]
    if markers != sorted(expected):
        raise RuntimeError(f"event markers do not match: {markers}")
    print("VP_EVENT_MARKERS_OK", len(markers))


if __name__ == "__main__":
    main()
