"""Import a ValorantPorting Unreal export manifest into the current UE project.

Run with UnrealEditor-Cmd:
  UnrealEditor-Cmd.exe <project>.uproject -run=pythonscript `
    -script="<repo>\\unreal\\import_manifest.py" `
    -Manifest="<...>\\<asset>.manifest.json" -unattended -nop4 -nosplash

Each glTF file in the manifest is imported under /Game/ValorantPorting/<asset>/<mesh>.
"""
import json
import os
import re

import unreal


def command_line_value(name):
    command_line = unreal.SystemLibrary.get_command_line()
    match = re.search(r"-" + re.escape(name) + r"=\"?([^\"]+)\"?", command_line, re.IGNORECASE)
    return match.group(1) if match else None


def safe_name(value):
    return re.sub(r"[^A-Za-z0-9_]+", "_", value or "Export")


def main():
    manifest_path = command_line_value("Manifest")
    if not manifest_path or not os.path.exists(manifest_path):
        raise RuntimeError("Pass -Manifest=<path to .manifest.json>")

    with open(manifest_path, encoding="utf-8") as file:
        manifest = json.load(file)

    root = "/Game/ValorantPorting/" + safe_name(manifest.get("Name"))
    imported = []
    for glb in manifest.get("Files", {}).get("gltf", []):
        if not os.path.exists(glb):
            unreal.log_error("VP_MISSING_GLTF " + glb)
            continue
        mesh_name = safe_name(os.path.splitext(os.path.basename(glb))[0])
        task = unreal.AssetImportTask()
        task.filename = glb
        task.destination_path = root + "/" + mesh_name
        task.automated = True
        task.replace_existing = True
        task.save = True
        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
        paths = [str(path) for path in task.imported_object_paths]
        imported.extend(paths)
        unreal.log("VP_IMPORTED " + glb + " -> " + ", ".join(paths))

    unreal.log("VP_IMPORT_SUMMARY " + json.dumps({
        "manifest": manifest_path,
        "name": manifest.get("Name"),
        "destination": root,
        "assets": imported,
        "missing": manifest.get("Missing", []),
    }))


main()
