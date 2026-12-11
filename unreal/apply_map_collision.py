"""Apply preserved source collision hulls to an already imported native map.

This is the retrofit path for a level imported before the collision plugin existed. It updates the mesh assets in
place (the level references them), so there is no need to respawn actors.

Run:
  UnrealEditor-Cmd.exe <project>.uproject -run=pythonscript `
    -script="<repo>\\unreal\\apply_map_collision.py" `
    -Manifest="<...>\\<Map>.manifest.json" -unattended -nop4 -nosplash
"""
import json
import os
import sys

import unreal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import import_map_native as native_map


def main():
    manifest_path = native_map.im.command_line_value("Manifest")
    if not manifest_path or not os.path.exists(manifest_path):
        raise RuntimeError("Pass -Manifest=<path to .manifest.json>")
    with open(manifest_path, encoding="utf-8") as file:
        manifest = json.load(file)
    name = native_map.im.safe_name(manifest.get("Name"))
    mesh_root = native_map.im.command_line_value("MeshRoot") or ("/Game/ValorantPorting/" + name + "/Meshes")
    result = native_map.apply_source_collision(manifest, mesh_root)
    print("VP_MAP_COLLISION_APPLY " + json.dumps(result))


if __name__ == "__main__":
    main()
