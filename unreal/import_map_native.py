"""Build a native UE 5.8 level from a ValorantPorting native map manifest.

Run after (or instead of) the USD stage importer:
  UnrealEditor-Cmd.exe <project>.uproject -run=pythonscript `
    -script="<repo>\\unreal\\import_map_native.py" `
    -Manifest="<...>\\Native\\<Map>.manifest.json" -unattended -nop4 -nosplash

The manifest's `Map` block carries the source level/actor/component tree. Meshes are imported from the same
manifest with import_manifest.import_gltf_meshes; the importer then spawns native StaticMeshActors, ISM components,
SkeletalMeshActors and light actors, applies material overrides and saves the level. Collision is approximated with
box simple collision because the UE 5.8 Python API cannot assign source convex hulls.
"""
import hashlib
import json
import os
import re
import sys

import unreal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import import_manifest as im
import native_materials


def to_transform(data):
    data = data or {}
    location = unreal.Vector(data.get("X", 0), data.get("Y", 0), data.get("Z", 0))
    rotation = unreal.Quat(data.get("QX", 0), data.get("QY", 0), data.get("QZ", 0), data.get("QW", 1)).rotator()
    scale = unreal.Vector(data.get("SX", 1), data.get("SY", 1), data.get("SZ", 1))
    return unreal.Transform(location=location, rotation=rotation, scale=scale)


def set_transform(component, data):
    transform = to_transform(data)
    try:
        component.set_world_transform(transform)
    except Exception as error:
        unreal.log_warning("VP_MAP_TRANSFORM_FAILED " + component.get_name() + " " + str(error))
    return transform


def set_actor_common(actor, label, folder, transform, visible):
    if actor is None:
        return
    try:
        actor.set_actor_label(label)
    except Exception:
        pass
    try:
        actor.set_folder_path(folder)
    except Exception:
        pass
    try:
        actor.set_actor_transform(transform, False, False)
    except Exception:
        pass
    if not visible:
        try:
            actor.set_actor_hidden_in_game(True)
        except Exception:
            pass


_ASSET_CACHE = {}
_MATERIAL_CACHE = {}
_OVERRIDE_ASSETS = {}
_TEXTURE_CACHE = {}
_MATERIAL_INDEX = {}


def find_asset(destination, name, cls):
    target = im.safe_name(name)
    if not destination:
        return None
    key = (destination, cls.__name__)
    if key in _ASSET_CACHE:
        return _ASSET_CACHE[key]
    fallback = None
    for path in unreal.EditorAssetLibrary.list_assets(destination, recursive=True):
        asset = unreal.EditorAssetLibrary.load_asset(path)
        if not isinstance(asset, cls):
            continue
        if asset.get_name() == target:
            _ASSET_CACHE[key] = asset
            return asset
        # Interchange shortens long object names (CourtyardGarden_1_PlanterMetalCageSmall ->
        # CourtyardGarden_erMetalCageSmall). Each mesh destination folder holds exactly one asset of this class.
        fallback = fallback or asset
    _ASSET_CACHE[key] = fallback
    return fallback


def material_for(override_path, root):
    if not override_path:
        return None
    if override_path in _OVERRIDE_ASSETS:
        return _OVERRIDE_ASSETS[override_path]
    key = (root, override_path)
    if key in _MATERIAL_CACHE:
        return _MATERIAL_CACHE[key]
    index = _MATERIAL_INDEX.get(root)
    if index is None:
        index = {}
        for path in unreal.EditorAssetLibrary.list_assets(root, recursive=True):
            asset = unreal.EditorAssetLibrary.load_asset(path)
            if isinstance(asset, unreal.MaterialInstanceConstant):
                index.setdefault(asset.get_name(), asset)
        _MATERIAL_INDEX[root] = index
    name = override_path.rsplit(".", 1)[-1]
    if name in index:
        _MATERIAL_CACHE[key] = index[name]
        return index[name]
    # Match the shortened name Interchange writes for long source names: same head and tail.
    for candidate, asset in index.items():
        head = min(12, len(name), len(candidate))
        tail = min(8, len(name), len(candidate))
        if candidate[:head] == name[:head] and candidate[-tail:] == name[-tail:]:
            _MATERIAL_CACHE[key] = asset
            return asset
    _MATERIAL_CACHE[key] = None
    return None


def apply_materials(component, component_data, root):
    overrides = component_data.get("OverrideMaterials") or []
    if not overrides:
        return 0, len(overrides)
    try:
        count = component.get_num_materials()
    except Exception:
        count = len(overrides)
    try:
        materials = [component.get_material(index) for index in range(count)]
    except Exception:
        materials = [None] * count
    unreal.log("VP_MAP_MATERIAL_SLOTS " + component.get_name() + " count=" + str(count) +
               " overrides=" + str(len(overrides)))
    applied = 0
    missing = 0
    for slot, path in enumerate(overrides):
        if slot >= count or not path:
            continue
        material = material_for(path, root)
        if material is None:
            missing += 1
            unreal.log_warning("VP_MAP_MATERIAL_MISSING " + component.get_name() + " slot=" + str(slot) +
                               " path=" + str(path))
            continue
        materials[slot] = material
        applied += 1
    if applied:
        try:
            component.set_editor_property("override_materials", materials)
        except Exception as error:
            unreal.log_warning("VP_MAP_MATERIAL_FAILED " + component.get_name() + " " + str(error))
            return 0, len(overrides)
    return applied, missing


def parse_vector(value):
    numbers = [float(item) for item in re.findall(r"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?", value)]
    while len(numbers) < 4:
        numbers.append(1.0)
    return unreal.LinearColor(numbers[0], numbers[1], numbers[2], numbers[3])


def import_texture(disk_path, folder):
    if not disk_path or not os.path.exists(disk_path):
        return None
    if disk_path in _TEXTURE_CACHE:
        return _TEXTURE_CACHE[disk_path]
    task = unreal.AssetImportTask()
    task.filename = disk_path
    task.destination_path = folder + "/Textures"
    task.automated = True
    task.replace_existing = True
    task.save = True
    unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    for path in [str(item) for item in task.imported_object_paths]:
        asset = unreal.EditorAssetLibrary.load_asset(path)
        if isinstance(asset, unreal.Texture2D):
            _TEXTURE_CACHE[disk_path] = asset
            return asset
    _TEXTURE_CACHE[disk_path] = None
    return None


def create_override_instances(manifest, root):
    """Create native instances for per-component override materials that the mesh glTFs did not import."""
    records = (manifest.get("Map") or {}).get("OverrideMaterials") or []
    if not records:
        return 0
    folder = root + "/Materials"
    created = 0
    for index, record in enumerate(records):
        source = record.get("SourceMaterialPath") or record.get("Name") or ""
        if source in _OVERRIDE_ASSETS:
            continue
        existing = material_for(source, root)
        if existing is not None:
            _OVERRIDE_ASSETS[source] = existing
            continue
        blend = native_materials.blend_family(record.get("BlendMode") or "Opaque")
        agnostic = "M_VP_Opaque"
        two_sided = "_DS" in (record.get("Parent") or "")
        master_name = "M_VP_" + blend + ("_DS" if two_sided else "")
        master_path = "/Game/ValorantPorting/Materials/" + master_name
        master = (unreal.EditorAssetLibrary.load_asset(master_path)
                  if unreal.EditorAssetLibrary.does_asset_exist(master_path) else None)
        if master is None:
            fallback_path = "/Game/ValorantPorting/Materials/" + agnostic
            master = (unreal.EditorAssetLibrary.load_asset(fallback_path)
                      if unreal.EditorAssetLibrary.does_asset_exist(fallback_path) else None)
        if master is None:
            continue
        digest = hashlib.sha1(source.encode("utf-8")).hexdigest()[:8]
        candidate = im.safe_name(record.get("Name") or "Override")[:20] + "_" + digest
        existing_path = folder + "/" + candidate
        existing_instance = (unreal.EditorAssetLibrary.load_asset(existing_path)
                             if unreal.EditorAssetLibrary.does_asset_exist(existing_path) else None)
        if isinstance(existing_instance, unreal.MaterialInstanceConstant):
            _OVERRIDE_ASSETS[source] = existing_instance
            continue
        factory = unreal.MaterialInstanceConstantFactoryNew()
        instance = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            candidate, folder, unreal.MaterialInstanceConstant, factory)
        if instance is None:
            continue
        try:
            unreal.MaterialEditingLibrary.set_material_instance_parent(instance, master)
        except Exception as error:
            unreal.log_warning("VP_MAP_OVERRIDE_PARENT_FAILED " + source + " " + str(error))
            continue
        scalars = {}
        for value in record.get("Scalars") or []:
            key, _, raw = value.partition("=")
            try:
                scalars[key] = float(raw)
            except ValueError:
                pass
        vectors = {}
        for value in record.get("Vectors") or []:
            key, _, raw = value.partition("=")
            vectors[key] = parse_vector(raw)
        switches = {}
        for value in record.get("Switches") or []:
            key, _, raw = value.partition("=")
            switches[key] = raw.strip().lower() == "true"
        textures = {}
        for texture in record.get("Textures") or []:
            asset = import_texture(texture.get("DiskPath"), folder)
            if asset is not None:
                textures[texture.get("Parameter")] = asset
        missing = native_materials._apply(instance, textures, scalars, vectors, switches)
        unreal.MaterialEditingLibrary.update_material_instance(instance)
        instance.modify()
        unreal.EditorAssetLibrary.save_asset(instance.get_path_name(), only_if_is_dirty=False)
        _OVERRIDE_ASSETS[source] = instance
        created += 1
        unreal.log("VP_MAP_OVERRIDE " + instance.get_name() + " source=" + source +
                   " blend=" + blend + " textures=" + str(len(textures)) + " missing=" + str(missing))
    return created


def set_collision(component):
    try:
        component.set_collision_profile_name("BlockAll")
        component.set_collision_enabled(unreal.CollisionEnabled.QUERY_AND_PHYSICS)
    except Exception:
        pass


def spawn_static(component_data, root, meshes, counters, folder, actor_name):
    mesh = find_asset(component_data.get("MeshDestination"), component_data.get("MeshName"), unreal.StaticMesh)
    if mesh is None:
        mesh = im.find_mesh(root, component_data.get("MeshName") or "", unreal.StaticMesh)
    if mesh is None:
        counters["missing"] += 1
        unreal.log_warning("VP_MAP_MESH_MISSING " + str(component_data.get("MeshPath")))
        return None
    actor = unreal.EditorLevelLibrary.spawn_actor_from_class(
        unreal.StaticMeshActor, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    if actor is None:
        counters["failed"] += 1
        return None
    transform = set_transform(actor.root_component, component_data.get("Transform"))
    label = "SM " + actor_name
    component_name = component_data.get("Name") or ""
    if component_name and component_name != actor_name and component_name not in (
            "StaticMeshComponent0", "StaticMeshComponent", "InstancedStaticMesh"):
        label += " / " + component_name
    set_actor_common(actor, label, folder, transform, component_data.get("Visible", True))
    smc = actor.static_mesh_component
    smc.set_static_mesh(mesh)
    set_collision(smc)
    applied, missing = apply_materials(smc, component_data, root)
    counters["materials"] += applied
    counters["material_missing"] += missing
    counters["static"] += 1
    meshes.add(mesh.get_path_name())
    return actor


def spawn_instanced(component_data, root, meshes, counters, folder, actor_name):
    mesh = find_asset(component_data.get("MeshDestination"), component_data.get("MeshName"), unreal.StaticMesh)
    if mesh is None:
        mesh = im.find_mesh(root, component_data.get("MeshName") or "", unreal.StaticMesh)
    if mesh is None:
        counters["missing"] += 1
        unreal.log_warning("VP_MAP_MESH_MISSING " + str(component_data.get("MeshPath")))
        return None
    instances = component_data.get("InstanceWorldTransforms") or []
    if not instances:
        # An empty ISM component draws nothing; do not invent a placement at the component transform.
        counters["instanced"] += 1
        return None
    # UE 5.8's Python API can create an InstancedStaticMeshComponent on an actor, but the component is not
    # serialized into the saved level (a reload leaves the container actor with no ISM). Spawn one StaticMeshActor
    # per source instance instead: every source transform is preserved, only the runtime instancing is dropped.
    label = "ISM " + actor_name
    if component_data.get("Name") and component_data.get("Name") != actor_name:
        label += " / " + component_data.get("Name")
    for index, transform in enumerate(instances):
        data = dict(component_data)
        data["Transform"] = transform
        data["Name"] = label + " [" + str(index) + "]"
        spawn_static(data, root, meshes, counters, folder, actor_name)
    counters["instanced"] += 1
    counters["instances"] += len(instances)
    counters["flattened"] += len(instances)
    meshes.add(mesh.get_path_name())
    return None


def spawn_skeletal(component_data, root, meshes, counters, folder, actor_name):
    mesh = find_asset(component_data.get("MeshDestination"), component_data.get("MeshName"), unreal.SkeletalMesh)
    if mesh is None:
        mesh = im.find_mesh(root, component_data.get("MeshName") or "", unreal.SkeletalMesh)
    if mesh is None:
        counters["missing"] += 1
        unreal.log_warning("VP_MAP_SKELETAL_MISSING " + str(component_data.get("MeshPath")))
        return None
    actor = unreal.EditorLevelLibrary.spawn_actor_from_class(
        unreal.SkeletalMeshActor, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    if actor is None:
        counters["failed"] += 1
        return None
    transform = set_transform(actor.root_component, component_data.get("Transform"))
    label = "SK " + actor_name
    component_name = component_data.get("Name") or ""
    if component_name and component_name != actor_name and not component_name.startswith("SkeletalMeshComponent"):
        label += " / " + component_name
    set_actor_common(actor, label, folder, transform, component_data.get("Visible", True))
    actor.skeletal_mesh_component.set_skeletal_mesh(mesh)
    try:
        actor.skeletal_mesh_component.set_collision_profile_name("BlockAll")
    except Exception:
        pass
    applied, missing = apply_materials(actor.skeletal_mesh_component, component_data, root)
    counters["materials"] += applied
    counters["material_missing"] += missing
    counters["skeletal"] += 1
    meshes.add(mesh.get_path_name())
    return actor


def light_component(actor, kind):
    names = {
        "PointLight": "point_light_component",
        "SpotLight": "spot_light_component",
        "RectLight": "rect_light_component",
        "DirectionalLight": "directional_light_component",
        "SkyLight": "sky_light_component",
    }
    return getattr(actor, names.get(kind, ""), None)


def spawn_light(component_data, counters, folder, actor_name):
    light = component_data.get("Light") or {}
    kind = light.get("Kind") or component_data.get("Type") or "PointLight"
    cls = getattr(unreal, kind, None)
    if cls is None:
        counters["failed"] += 1
        unreal.log_warning("VP_MAP_LIGHT_CLASS_MISSING " + kind)
        return None
    actor = unreal.EditorLevelLibrary.spawn_actor_from_class(
        cls, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    if actor is None:
        counters["failed"] += 1
        return None
    transform = to_transform(component_data.get("Transform"))
    component_name = component_data.get("Name") or ""
    label = kind + " " + actor_name
    if component_name and not component_name.startswith("LightComponent"):
        label += " / " + component_name
    set_actor_common(actor, label, folder, transform, component_data.get("Visible", True))
    component = light_component(actor, kind)
    if component is None:
        for component_class in (unreal.PointLightComponent, unreal.SpotLightComponent,
                                unreal.RectLightComponent, unreal.DirectionalLightComponent,
                                unreal.SkyLightComponent):
            component = actor.get_component_by_class(component_class)
            if component is not None:
                break
    if component is None:
        counters["failed"] += 1
        unreal.log_warning("VP_MAP_LIGHT_COMPONENT_MISSING " + kind + " " + str(actor.get_actor_label()))
        return actor
    set_transform(component, component_data.get("Transform"))
    units = light.get("IntensityUnits")
    if units:
        try:
            component.set_intensity_units(getattr(unreal.LightUnits, str(units).upper()))
        except Exception:
            pass
    for name, value in (
        ("intensity", light.get("Intensity")),
        ("temperature", light.get("Temperature")),
        ("attenuation_radius", light.get("AttenuationRadius")),
        ("source_radius", light.get("SourceRadius")),
        ("inner_cone_angle", light.get("InnerConeAngle")),
        ("outer_cone_angle", light.get("OuterConeAngle")),
        ("source_width", light.get("SourceWidth")),
        ("source_height", light.get("SourceHeight")),
        ("light_source_angle", light.get("LightSourceAngle")),
    ):
        if value:
            try:
                component.set_editor_property(name, float(value))
            except Exception:
                pass
    if light.get("UseTemperature"):
        try:
            component.set_use_temperature(True)
        except Exception:
            pass
    if light.get("UseInverseSquaredFalloff") is False:
        try:
            component.set_editor_property("use_inverse_squared_falloff", False)
        except Exception:
            pass
    color = unreal.LinearColor(float(light.get("Red", 1)), float(light.get("Green", 1)),
                               float(light.get("Blue", 1)), float(light.get("Alpha", 1)))
    try:
        component.set_light_color(color)
    except Exception:
        try:
            component.set_editor_property("light_color", color)
        except Exception:
            pass
    try:
        component.set_cast_shadows(bool(component_data.get("CastShadow", True)))
    except Exception:
        pass
    counters["lights"] += 1
    return actor


def import_lods(manifest, root):
    files = manifest.get("Files", {}).get("lod_gltf", [])
    if not files:
        return 0
    imported = 0
    for part in manifest.get("Parts", []):
        count = int(part.get("LodCount") or 1)
        if count <= 1:
            continue
        hint = im.mesh_hint(part.get("MeshName", ""))
        mesh = im.find_mesh(root, hint, unreal.StaticMesh) or im.find_mesh(root, hint, unreal.SkeletalMesh)
        if mesh is None:
            unreal.log_warning("VP_MAP_LOD_NO_MESH " + hint)
            continue
        for index in range(1, count):
            glb = next((file for file in files
                        if re.match(r"^" + re.escape(hint) + r"_LOD" + str(index) + r"$",
                                    os.path.splitext(os.path.basename(file))[0], re.IGNORECASE)), None)
            if not glb or not os.path.exists(glb):
                unreal.log_warning("VP_MAP_LOD_NO_FILE " + hint + " LOD" + str(index))
                continue
            try:
                if isinstance(mesh, unreal.SkeletalMesh):
                    unreal.SkeletalMeshEditorSubsystem.import_lod(mesh, index, glb)
                    unreal.SkeletalMeshEditorSubsystem.reimport_all_custom_lods(mesh)
                else:
                    unreal.EditorStaticMeshLibrary.import_lod(mesh, index, glb)
                    unreal.EditorStaticMeshLibrary.reimport_all_custom_lods(mesh)
                mesh.modify()
                unreal.EditorAssetLibrary.save_asset(mesh.get_path_name(), only_if_is_dirty=False)
                imported += 1
                unreal.log("VP_MAP_LOD " + hint + " index=" + str(index))
            except Exception as error:
                unreal.log_warning("VP_MAP_LOD_FAILED " + hint + " LOD" + str(index) + " " + str(error))
    return imported


def add_box_collision(root):
    count = 0
    for path in unreal.EditorAssetLibrary.list_assets(root, recursive=True):
        asset = unreal.EditorAssetLibrary.load_asset(path)
        if not isinstance(asset, unreal.StaticMesh):
            continue
        try:
            if unreal.EditorStaticMeshLibrary.get_simple_collision_count(asset) > 0:
                continue
            unreal.EditorStaticMeshLibrary.add_simple_collisions(asset, unreal.ScriptCollisionShapeType.BOX)
            asset.modify()
            unreal.EditorAssetLibrary.save_asset(asset.get_path_name(), only_if_is_dirty=False)
            count += 1
        except Exception as error:
            unreal.log_warning("VP_MAP_COLLISION_FAILED " + asset.get_name() + " " + str(error))
    return count


def clear_level(level_editor):
    actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem).get_all_level_actors()
    for actor in actors:
        try:
            actor.destroy_actor()
        except Exception:
            pass
    return len(actors)


def main():
    manifest_path = im.command_line_value("Manifest")
    if not manifest_path or not os.path.exists(manifest_path):
        raise RuntimeError("Pass -Manifest=<path to .manifest.json>")
    with open(manifest_path, encoding="utf-8") as file:
        manifest = json.load(file)
    map_data = manifest.get("Map") or {}
    if not map_data.get("Actors"):
        raise RuntimeError("The manifest has no Map.Actors block (export with mapnative)")

    name = im.safe_name(manifest.get("Name"))
    root = "/Game/ValorantPorting/" + name
    mesh_root = root + "/Meshes"
    imported = im.import_gltf_meshes(manifest, root)
    lods = import_lods(manifest, root)
    mesh_roots = list(dict.fromkeys(manifest.get("GltfDestinations", {}).values())) or [root]
    if len(mesh_roots) > 50:
        # One recursive scan of the map root is cheaper than 1,000+ per-destination scans on a full map.
        mesh_roots = [root]
    materials = native_materials.rebuild(manifest, mesh_roots)
    override_instances = create_override_instances(manifest, root)

    level_editor = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
    level_path = map_data.get("LevelPath") or ("/Game/ValorantPorting/Maps/" + name + "_Native")
    if unreal.EditorAssetLibrary.does_asset_exist(level_path):
        unreal.log("VP_MAP_NATIVE_REUSE " + level_path)
        if not level_editor.load_level(level_path):
            raise RuntimeError("Could not load " + level_path)
        cleared = clear_level(level_editor)
    else:
        unreal.log("VP_MAP_NATIVE_NEW " + level_path)
        if not level_editor.new_level(level_path):
            raise RuntimeError("Could not create " + level_path)
        cleared = 0

    counters = {"static": 0, "instanced": 0, "instances": 0, "flattened": 0, "skeletal": 0, "lights": 0,
                "materials": 0, "material_missing": 0, "missing": 0, "failed": 0}
    meshes = set()
    for actor_data in map_data.get("Actors") or []:
        components = actor_data.get("Components") or []
        actor_name = actor_data.get("Label") or actor_data.get("Name") or "Actor"
        folder = "Valorant/" + im.safe_name(actor_data.get("Level") or "Map")
        for component in components:
            kind = component.get("Type") or ""
            if kind == "StaticMesh":
                spawn_static(component, root, meshes, counters, folder, actor_name)
            elif kind == "InstancedStaticMesh":
                spawn_instanced(component, root, meshes, counters, folder, actor_name)
            elif kind == "SkeletalMesh":
                spawn_skeletal(component, root, meshes, counters, folder, actor_name)
            elif component.get("Light") is not None:
                spawn_light(component, counters, folder, actor_name)
            else:
                unreal.log("VP_MAP_COMPONENT_UNSUPPORTED " + kind + " " +
                           str(actor_data.get("Name")) + "/" + str(component.get("Name")))

    collision = add_box_collision(mesh_root)
    saved = level_editor.save_current_level()
    unreal.log("VP_MAP_NATIVE_SUMMARY " + json.dumps({
        "manifest": manifest_path,
        "level": level_path,
        "actors": len(map_data.get("Actors") or []),
        "cleared": cleared,
        "importedMeshes": len(imported),
        "lodMeshes": lods,
        "materials": materials,
        "overrideInstances": override_instances,
        "static": counters["static"],
        "instanced": counters["instanced"],
        "instances": counters["instances"],
        "flattenedInstances": counters["flattened"],
        "skeletal": counters["skeletal"],
        "lights": counters["lights"],
        "materialOverrides": counters["materials"],
        "materialOverridesMissing": counters["material_missing"],
        "missing": counters["missing"],
        "failed": counters["failed"],
        "collisionMeshes": collision,
        "saved": saved,
        "unsupported": manifest.get("Unsupported", []),
    }))


if __name__ == "__main__":
    main()
