"""Import a Blender-exported ValorantPorting FBX into the current UE project.

Run:
  UnrealEditor-Cmd.exe <project>.uproject -run=pythonscript `
    -script="<repo>\\unreal\\import_fbx.py" `
    -Fbx="<...>.fbx" -Destination="/Game/ValorantPorting/AnimTest" `
    -unattended -nop4 -nosplash

The FBX must contain whole-frame actions (tests/calibration/export_unreal_fbx.py bakes them) because the UE FBX
importer rejects sub-frame animation lengths.
"""
import re

import unreal


def command_line_value(name, default=None):
    command_line = unreal.SystemLibrary.get_command_line()
    match = re.search(r"[-/]" + re.escape(name) + r"=(?:\"([^\"]+)\"|(\S+))", command_line, re.IGNORECASE)
    if not match:
        return default
    return match.group(1) or match.group(2) or default


def main():
    fbx = command_line_value("Fbx")
    destination = command_line_value("Destination", "/Game/ValorantPorting/Imported")
    if not fbx:
        raise RuntimeError("Pass -Fbx=<path to .fbx>")

    task = unreal.AssetImportTask()
    task.filename = fbx
    task.destination_path = destination
    task.automated = True
    task.replace_existing = True
    task.save = True

    options = unreal.FbxImportUI()
    options.import_mesh = True
    options.import_animations = True
    options.import_materials = True
    options.import_textures = True
    options.mesh_type_to_import = unreal.FBXImportType.FBXIT_SKELETAL_MESH
    task.options = options

    unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    paths = [str(path) for path in task.imported_object_paths]
    animations = []
    for path in paths:
        asset = unreal.EditorAssetLibrary.load_asset(path)
        if isinstance(asset, unreal.AnimSequence):
            animations.append({"path": path, "length": asset.get_play_length()})
    unreal.log("VP_FBX_IMPORTED " + ", ".join(paths))
    unreal.log("VP_FBX_ANIMATIONS " + str(animations))


main()
