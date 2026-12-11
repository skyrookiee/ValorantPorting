"""Import a ValorantPorting map manifest as a native UE level that references the exported USD stage.

Run with UnrealEditor-Cmd:
  UnrealEditor-Cmd.exe <project>.uproject -run=pythonscript `
    -script="<repo>\\unreal\\import_map.py" `
    -Manifest="<...>.manifest.json" -unattended -nop4 -nosplash

Requires the USDImporter plugin (the level uses a UsdStageActor). The map USD scene keeps sub-levels, transforms,
instanced meshes, lights and USD materials; UE loads it through its native USD stage. This is not a static-mesh bake.
"""
import json
import os
import re

import unreal


def command_line_value(name):
    command_line = unreal.SystemLibrary.get_command_line()
    match = re.search(r"[-/]" + re.escape(name) + r"=(?:\"([^\"]+)\"|(\S+))", command_line, re.IGNORECASE)
    if not match:
        return None
    return match.group(1) or match.group(2)


def safe_name(value):
    return re.sub(r"[^A-Za-z0-9_]+", "_", value or "Map")


def find_existing_stage_actors():
    try:
        actors = unreal.EditorLevelLibrary.get_all_level_actors()
    except Exception:
        return []
    return [actor for actor in actors if isinstance(actor, unreal.UsdStageActor)]


def main():
    manifest_path = command_line_value("Manifest")
    if not manifest_path or not os.path.exists(manifest_path):
        raise RuntimeError("Pass -Manifest=<path to .manifest.json>")

    with open(manifest_path, encoding="utf-8") as file:
        manifest = json.load(file)

    scenes = manifest.get("Files", {}).get("scene") or []
    if not scenes:
        raise RuntimeError("The manifest has no USD scene (Files.scene)")
    scene = scenes[0]
    if not os.path.exists(scene):
        raise RuntimeError("The USD scene does not exist: " + scene)

    if not hasattr(unreal, "UsdStageActor"):
        raise RuntimeError("The USDImporter plugin is not enabled; enable it and restart Unreal")

    name = safe_name(manifest.get("Name"))
    level_path = "/Game/ValorantPorting/Maps/" + name
    level_editor = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
    if level_editor is None:
        raise RuntimeError("LevelEditorSubsystem is not available")

    if unreal.EditorAssetLibrary.does_asset_exist(level_path):
        unreal.log("VP_MAP_LEVEL_REUSE " + level_path)
        if not level_editor.load_level(level_path):
            raise RuntimeError("Could not load the existing level " + level_path)
        for actor in find_existing_stage_actors():
            actor.destroy_actor()
    else:
        unreal.log("VP_MAP_LEVEL_NEW " + level_path)
        if not level_editor.new_level(level_path):
            raise RuntimeError("Could not create the level " + level_path)

    actor = unreal.EditorLevelLibrary.spawn_actor_from_class(
        unreal.UsdStageActor, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    if actor is None:
        raise RuntimeError("Could not spawn the USD stage actor")
    actor.set_actor_label("VP USD Stage - " + name)
    actor.set_root_layer(os.path.abspath(scene).replace("\\", "/"))
    actor.set_initial_load_set(unreal.UsdInitialLoadSet.LOAD_ALL)
    actor.set_stage_state(unreal.UsdStageState.OPENED_AND_LOADED)
    saved = level_editor.save_current_level()

    materials = manifest.get("Files", {}).get("materials") or []
    unreal.log("VP_MAP " + name + " level=" + level_path + " usd=" + actor.get_editor_property("root_layer").file_path +
               " state=" + str(actor.get_editor_property("stage_state")) +
               " materials=" + (materials[0] if materials else "none") + " saved=" + str(saved))
    unreal.log("VP_MAP_SUMMARY " + json.dumps({
        "manifest": manifest_path,
        "name": manifest.get("Name"),
        "level": level_path,
        "usd": scene,
        "materials": materials[0] if materials else None,
        "stageState": str(actor.get_editor_property("stage_state")),
        "saved": saved,
        "unsupported": manifest.get("Unsupported", []),
    }))


if __name__ == "__main__":
    main()
