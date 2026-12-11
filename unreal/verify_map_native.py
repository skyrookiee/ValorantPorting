"""Read a native map level back and report actors, meshes, instances and lights.

Run:
  UnrealEditor-Cmd.exe <project>.uproject -run=pythonscript `
    -script="<repo>\\unreal\\verify_map_native.py" `
    -Level="/Game/ValorantPorting/Maps/Ascent_Native" -unattended -nop4 -nosplash
"""
import json
import re

import unreal


def command_line_value(name):
    command_line = unreal.SystemLibrary.get_command_line()
    match = re.search(r"[-/]" + re.escape(name) + r"=(?:\"([^\"]+)\"|(\S+))", command_line, re.IGNORECASE)
    return (match.group(1) or match.group(2)) if match else None


def simple_collision_count(mesh):
    """EditorStaticMeshLibrary returns -1 after reload even when AggGeom exists; the plugin reads it directly."""
    library = getattr(unreal, "ValorantPortingEditorLibrary", None)
    if library is not None:
        try:
            return int(library.get_simple_collision_count(mesh))
        except Exception:
            pass
    try:
        return int(unreal.EditorStaticMeshLibrary.get_simple_collision_count(mesh))
    except Exception:
        return 0


def is_complex_as_simple(mesh):
    library = getattr(unreal, "ValorantPortingEditorLibrary", None)
    if library is not None:
        try:
            return bool(library.is_using_complex_as_simple(mesh))
        except Exception:
            pass
    try:
        return unreal.EditorStaticMeshLibrary.get_collision_complexity(mesh) == \
            unreal.CollisionTraceFlag.CTF_USE_COMPLEX_AS_SIMPLE
    except Exception:
        return False


def main():
    level_path = command_line_value("Level") or "/Game/ValorantPorting/Maps/Ascent_Native"
    summary_only = (command_line_value("SummaryOnly") or "").lower() in ("1", "true", "yes")
    if not unreal.EditorAssetLibrary.does_asset_exist(level_path):
        raise RuntimeError("Level does not exist: " + level_path)
    if not unreal.get_editor_subsystem(unreal.LevelEditorSubsystem).load_level(level_path):
        raise RuntimeError("Could not load level: " + level_path)

    actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem).get_all_level_actors()
    counts = {}
    static_meshes = {}
    mesh_assets = {}
    instanced = []
    lights = []
    for actor in actors:
        name = type(actor).__name__
        counts[name] = counts.get(name, 0) + 1
        if isinstance(actor, unreal.StaticMeshActor):
            component = actor.static_mesh_component
            mesh = component.static_mesh
            if mesh is not None:
                static_meshes[mesh.get_name()] = static_meshes.get(mesh.get_name(), 0) + 1
                mesh_assets[mesh.get_path_name()] = mesh
            if mesh is not None and not summary_only:
                materials = [m.get_name() if m else None for m in component.get_materials()]
                transform = actor.get_actor_transform()
                print("VP_MAP_ACTOR " + actor.get_actor_label() + " mesh=" + mesh.get_name() +
                      " loc=" + str(round(transform.translation.x, 3)) + "," +
                      str(round(transform.translation.y, 3)) + "," +
                      str(round(transform.translation.z, 3)) +
                      " materials=" + ",".join(str(m) for m in materials) +
                      " collision=" + str(component.get_collision_profile_name()))
        elif isinstance(actor, unreal.Light):
            component = actor.get_component_by_class(unreal.LightComponent)
            if component is not None:
                lights.append((type(actor).__name__, component.intensity, component.attenuation_radius
                               if hasattr(component, "attenuation_radius") else 0))
                if not summary_only:
                    print("VP_MAP_LIGHT " + actor.get_actor_label() + " class=" + type(actor).__name__ +
                          " intensity=" + str(round(component.intensity, 2)) +
                          " color=" + str(component.light_color))
        for ism in actor.get_components_by_class(unreal.InstancedStaticMeshComponent):
            mesh = ism.static_mesh
            instanced.append((actor.get_actor_label(), ism.get_instance_count(),
                              mesh.get_name() if mesh else None))
            if mesh is not None:
                mesh_assets[mesh.get_path_name()] = mesh

    collision_meshes = 0
    collision_shapes = 0
    collision_missing = 0
    complex_collision_meshes = 0
    collision_examples = {}
    for path, mesh in mesh_assets.items():
        shape_count = simple_collision_count(mesh)
        if shape_count > 0:
            collision_meshes += 1
            collision_shapes += shape_count
            if len(collision_examples) < 12:
                collision_examples[mesh.get_name()] = shape_count
        elif is_complex_as_simple(mesh):
            collision_meshes += 1
            complex_collision_meshes += 1
        else:
            collision_missing += 1

    print("VP_MAP_VERIFY_SUMMARY " + json.dumps({
        "level": level_path,
        "actors": len(actors),
        "classes": counts,
        "staticMeshes": static_meshes,
        "instancedComponents": len(instanced),
        "instances": sum(item[1] for item in instanced),
        "lights": lights,
        "collisionMeshes": collision_meshes,
        "collisionShapes": collision_shapes,
        "complexCollisionMeshes": complex_collision_meshes,
        "collisionMissing": collision_missing,
        "collisionExamples": collision_examples,
    }))


if __name__ == "__main__":
    main()
