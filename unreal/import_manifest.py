"""Import a ValorantPorting Unreal export manifest into the current UE project.

Run with UnrealEditor-Cmd:
  UnrealEditor-Cmd.exe <project>.uproject -run=pythonscript `
    -script="<repo>\\unreal\\import_manifest.py" `
    -Manifest="<...>\\<asset>.manifest.json" -unattended -nop4 -nosplash

Each glTF file in the manifest is imported under /Game/ValorantPorting/<asset>/<mesh>. Animation FBX files are then
imported onto the skeletons those glTF imports created, using the manifest's SkeletonHint and FPS.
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
    return re.sub(r"[^A-Za-z0-9_]+", "_", value or "Export")


def find_skeleton(root, hint, armature, destination=None):
    """The glTF importer names its skeleton <mesh>_Skeleton; the FBX armature is the same mesh plus a LOD suffix."""
    search_roots = []
    if destination:
        search_roots.append(destination)
        parent = destination.rsplit("/", 1)[0]
        if parent not in search_roots:
            search_roots.append(parent)
    for candidate in (root, "/Game/ValorantPorting/Shared"):
        if candidate and candidate not in search_roots:
            search_roots.append(candidate)

    best = None
    seen = set()
    for search in search_roots:
        for path in unreal.EditorAssetLibrary.list_assets(search, recursive=True):
            if path in seen:
                continue
            seen.add(path)
            asset = unreal.EditorAssetLibrary.load_asset(path)
            if not isinstance(asset, unreal.Skeleton):
                continue
            name = asset.get_name()
            score = 0
            if hint and name == hint + "_Skeleton":
                score = 3
            elif hint and (name.startswith(hint) or hint.startswith(name.replace("_Skeleton", ""))):
                score = 2
            elif armature and name.replace("_Skeleton", "") in armature:
                score = 1
            if score and (best is None or score > best[0]):
                best = (score, asset)
    return best[1] if best else None


def import_animations(manifest, root):
    animations = []
    failures = []
    animation_root = manifest.get("AnimationDestination") or (root + "/Animations")
    clips_by_fbx = {}
    for clip in manifest.get("AnimationClips", []):
        fbx = clip.get("Fbx")
        if fbx:
            clips_by_fbx.setdefault(fbx, []).append(clip)
    for fbx, clips in clips_by_fbx.items():
        if not os.path.exists(fbx):
            failures.append("missing FBX: " + fbx)
            continue
        skeleton = find_skeleton(root, clips[0].get("SkeletonHint", ""), clips[0].get("Armature", ""),
                                 clips[0].get("DestinationPath"))
        if skeleton is None:
            failures.append("no skeleton under " + root + " for " + str(clips[0].get("SkeletonHint")))
            continue
        task = unreal.AssetImportTask()
        task.filename = fbx
        task.destination_path = animation_root
        task.automated = True
        task.replace_existing = True
        task.save = True
        options = unreal.FbxImportUI()
        options.import_mesh = False
        options.import_animations = True
        options.import_materials = False
        options.import_textures = False
        options.skeleton = skeleton
        options.mesh_type_to_import = unreal.FBXImportType.FBXIT_ANIMATION
        data = options.get_editor_property("anim_sequence_import_data")
        data.set_editor_property("use_default_sample_rate", False)
        data.set_editor_property("custom_sample_rate", float(clips[0].get("Fps") or 60))
        task.options = options

        # Re-importing the same scene must replace the clips, not leave the previous renamed assets behind. The new
        # FBX lands under its file name first, so the old target path has to be free for the rename.
        prefix = os.path.splitext(os.path.basename(fbx))[0]
        targets = []
        for clip in clips:
            name = clip.get("Name") or prefix
            targets.append(animation_root + "/" + safe_name(name))
        for target in targets:
            if unreal.EditorAssetLibrary.does_asset_exist(target):
                if not unreal.EditorAssetLibrary.delete_asset(target):
                    unreal.log_warning("VP_ANIMATION_DELETE_FAILED " + target)

        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])

        imported = []
        for path in [str(p) for p in task.imported_object_paths]:
            asset = unreal.EditorAssetLibrary.load_asset(path)
            if not isinstance(asset, unreal.AnimSequence):
                continue
            imported.append((path, asset))
        for index, (path, asset) in enumerate(imported):
            if len(imported) == 1 and clips:
                name = clips[0].get("Name") or asset.get_name()
            else:
                name = asset.get_name()
                if name.startswith(prefix):
                    name = name[len(prefix):]
            target_name = safe_name(name or asset.get_name())
            target = animation_root + "/" + target_name
            if not path.rsplit(".", 1)[0].endswith("/" + target_name):
                try:
                    if unreal.EditorAssetLibrary.rename_asset(path, target):
                        path = target + "." + target_name
                except Exception as error:
                    unreal.log_warning("VP_ANIMATION_RENAME " + str(error))
            animations.append(path)
    return animations, failures


def log_materials(roots):
    """Report the native material instances under the imported roots: parent and parameter names."""
    materials = []
    seen = set()
    for root in roots:
        for path in unreal.EditorAssetLibrary.list_assets(root, recursive=True):
            if path in seen:
                continue
            seen.add(path)
            asset = unreal.EditorAssetLibrary.load_asset(path)
            if not isinstance(asset, unreal.MaterialInterface):
                continue
            parent = None
            try:
                parent = asset.get_editor_property("Parent")
            except Exception:
                pass
            textures = [str(name) for name in unreal.MaterialEditingLibrary.get_texture_parameter_names(asset)]
            scalars = [str(name) for name in unreal.MaterialEditingLibrary.get_scalar_parameter_names(asset)]
            materials.append({
                "path": path,
                "parent": parent.get_name() if parent else "",
                "textures": textures,
                "scalars": scalars,
            })
            unreal.log("VP_MATERIAL " + path + " parent=" + (parent.get_name() if parent else "null") +
                       " textures=" + ",".join(textures) + " scalars=" + ",".join(scalars))
    return materials


def mesh_hint(value):
    name = (value or "").split(".")[0]
    return re.sub(r"_LOD\d+$", "", name, flags=re.IGNORECASE)


def find_skeletal_mesh(root, hint):
    if not hint:
        return None
    fallback = None
    for search in (root, "/Game/ValorantPorting/Shared/" + safe_name(hint), "/Game/ValorantPorting/Shared"):
        for path in unreal.EditorAssetLibrary.list_assets(search, recursive=True):
            asset = unreal.EditorAssetLibrary.load_asset(path)
            if not isinstance(asset, unreal.SkeletalMesh):
                continue
            if asset.get_name() == hint:
                return asset
            if fallback is None and asset.get_name().startswith(hint):
                fallback = asset
    return fallback


def import_audio(manifest, root):
    """Import the scene's WAV cues as native SoundWave assets (Blender places the same files in its sequencer)."""
    files = manifest.get("Files", {}).get("audio", [])
    if not files:
        return 0
    destination = manifest.get("AudioDestination") or (root + "/Audio")
    imported = 0
    for wav in files:
        if not os.path.exists(wav):
            unreal.log_error("VP_AUDIO_MISSING " + wav)
            continue
        task = unreal.AssetImportTask()
        task.filename = wav
        task.destination_path = destination
        task.automated = True
        task.replace_existing = True
        task.save = True
        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
        for path in [str(p) for p in task.imported_object_paths]:
            imported += 1
            unreal.log("VP_AUDIO " + path)
    return imported


def assemble_lods(manifest, root):
    """Add the exported LOD glTFs to the LOD0 mesh as one native LOD chain."""
    files = manifest.get("Files", {}).get("gltf", [])
    lod_files = {}
    for glb in files:
        stem = os.path.splitext(os.path.basename(glb))[0]
        match = re.match(r"^(.*?)(?:_LOD(\d+))?$", stem, re.IGNORECASE)
        if match:
            lod_files[(match.group(1), int(match.group(2) or 0))] = glb
    groups = {}
    for part in manifest.get("Parts", []):
        count = int(part.get("LodCount") or 1)
        if count > 1:
            hint = mesh_hint(part.get("MeshName", ""))
            groups[hint] = max(groups.get(hint, 0), count)

    assembled = 0
    for hint, count in groups.items():
        mesh = find_mesh(root, hint, unreal.SkeletalMesh) or find_mesh(root, hint, unreal.StaticMesh)
        if mesh is None:
            unreal.log_warning("VP_LOD_NO_MESH " + hint)
            continue
        for index in range(1, count):
            glb = lod_files.get((hint, index))
            if not glb or not os.path.exists(glb):
                unreal.log_warning("VP_LOD_NO_FILE " + hint + " LOD" + str(index))
                continue
            try:
                if isinstance(mesh, unreal.SkeletalMesh):
                    result = unreal.SkeletalMeshEditorSubsystem.import_lod(mesh, index, glb)
                    actual = unreal.SkeletalMeshEditorSubsystem.get_lod_count(mesh)
                else:
                    result = unreal.EditorStaticMeshLibrary.import_lod(mesh, index, glb)
                    actual = unreal.EditorStaticMeshLibrary.get_lod_count(mesh)
                assembled += 1
                unreal.log("VP_LOD " + hint + " index=" + str(index) + " result=" + str(result) +
                           " count=" + str(actual))
            except Exception as error:
                unreal.log_warning("VP_LOD_FAILED " + hint + " LOD" + str(index) + " " + str(error))
        try:
            if isinstance(mesh, unreal.SkeletalMesh):
                persisted = unreal.SkeletalMeshEditorSubsystem.reimport_all_custom_lods(mesh)
                actual = unreal.SkeletalMeshEditorSubsystem.get_lod_count(mesh)
            else:
                persisted = unreal.EditorStaticMeshLibrary.reimport_all_custom_lods(mesh)
                actual = unreal.EditorStaticMeshLibrary.get_lod_count(mesh)
            unreal.log("VP_LOD_PERSIST " + hint + " result=" + str(persisted) + " count=" + str(actual))
        except Exception as error:
            unreal.log_warning("VP_LOD_PERSIST_FAILED " + hint + " " + str(error))
        mesh.modify()
        unreal.EditorAssetLibrary.save_asset(mesh.get_path_name(), only_if_is_dirty=False)
    return assembled


def find_mesh(root, hint, mesh_class):
    if not hint:
        return None
    for search in (root, "/Game/ValorantPorting/Shared/" + safe_name(hint), "/Game/ValorantPorting/Shared"):
        for path in unreal.EditorAssetLibrary.list_assets(search, recursive=True):
            asset = unreal.EditorAssetLibrary.load_asset(path)
            if isinstance(asset, mesh_class) and asset.get_name() == hint:
                return asset
    return None


def create_sockets(manifest, root):
    """Recreate the source skeleton sockets on the imported SkeletalMesh (mesh-level sockets)."""
    created = 0
    for part in manifest.get("Parts", []):
        sockets = part.get("Sockets") or []
        if not sockets:
            continue
        hint = mesh_hint(part.get("MeshName", ""))
        mesh = find_skeletal_mesh(root, hint)
        if mesh is None:
            unreal.log_warning("VP_SOCKET_NO_MESH " + hint)
            continue
        existing = {str(mesh.get_socket_by_index(i).socket_name) for i in range(mesh.num_sockets())}
        skeleton = mesh.get_editor_property("Skeleton")
        mesh.modify()
        unreal.log("VP_SOCKET_SCAN " + mesh.get_name() + " count=" + str(mesh.num_sockets()) +
                   " existing=" + ",".join(sorted(existing)))
        for data in sockets:
            name = safe_name(data.get("Name") or "Socket")
            if name in existing:
                unreal.log("VP_SOCKET_SKIP " + name + " (already present)")
                continue
            socket = unreal.new_object(unreal.SkeletalMeshSocket, mesh)
            # Unique object name: renaming onto an existing mesh object name is a fatal UE error. The socket's
            # user-facing SocketName is set below after it is added.
            socket.rename(f"VP_Socket_{name}_{created}")
            socket.set_socket_parent(mesh, data.get("Bone") or "None")
            socket.set_socket_local_transform(unreal.Transform(
                location=unreal.Vector(data.get("LocationX", 0), data.get("LocationY", 0), data.get("LocationZ", 0)),
                rotation=unreal.Rotator(pitch=data.get("RotationPitch", 0), yaw=data.get("RotationYaw", 0),
                                        roll=data.get("RotationRoll", 0)),
                scale=unreal.Vector(data.get("ScaleX", 1), data.get("ScaleY", 1), data.get("ScaleZ", 1))))
            # True adds it to the skeleton too; the skeleton copy is the persistent, game-like socket.
            mesh.add_socket(socket, True)
            actual = str(mesh.get_socket_by_index(mesh.num_sockets() - 1).socket_name)
            if actual != name:
                mesh.rename_socket(actual, name)
            existing.add(name)
            created += 1
            unreal.log("VP_SOCKET " + mesh.get_name() + " " + name + " bone=" + str(data.get("Bone") or ""))
        mesh.modify()
        unreal.EditorAssetLibrary.save_asset(mesh.get_path_name(), only_if_is_dirty=False)
        skeleton = mesh.get_editor_property("Skeleton")
        if skeleton:
            skeleton.modify()
            unreal.EditorAssetLibrary.save_asset(skeleton.get_path_name(), only_if_is_dirty=False)
    return created


def main():
    manifest_path = command_line_value("Manifest")
    if not manifest_path or not os.path.exists(manifest_path):
        raise RuntimeError("Pass -Manifest=<path to .manifest.json>")

    with open(manifest_path, encoding="utf-8") as file:
        manifest = json.load(file)

    root = "/Game/ValorantPorting/" + safe_name(manifest.get("Name"))
    destinations = manifest.get("GltfDestinations", {})
    imported = []
    for glb in manifest.get("Files", {}).get("gltf", []):
        if not os.path.exists(glb):
            unreal.log_error("VP_MISSING_GLTF " + glb)
            continue
        mesh_name = safe_name(os.path.splitext(os.path.basename(glb))[0])
        destination = destinations.get(glb) or (root + "/" + mesh_name)
        task = unreal.AssetImportTask()
        task.filename = glb
        task.destination_path = destination
        task.automated = True
        task.replace_existing = True
        task.save = True
        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
        paths = [str(path) for path in task.imported_object_paths]
        imported.extend(paths)
        unreal.log("VP_IMPORTED " + glb + " -> " + ", ".join(paths))

    lods = assemble_lods(manifest, root)
    sockets = create_sockets(manifest, root)
    audio = import_audio(manifest, root)
    materials = log_materials(list(dict.fromkeys(list(destinations.values()) + [root])))
    animations, failures = import_animations(manifest, root)
    for path in animations:
        asset = unreal.EditorAssetLibrary.load_asset(path)
        skeleton = asset.get_editor_property("Skeleton") if isinstance(asset, unreal.AnimSequence) else None
        unreal.log("VP_ANIMATION " + path + " length=" + str(round(asset.get_play_length(), 4)) +
                   " skeleton=" + (skeleton.get_name() if skeleton else "null"))
    for failure in failures:
        unreal.log_error("VP_ANIMATION_FAILED " + failure)

    unreal.log("VP_IMPORT_SUMMARY " + json.dumps({
        "manifest": manifest_path,
        "name": manifest.get("Name"),
        "destination": root,
        "assets": imported,
        "materials": materials,
        "sockets": sockets,
        "lods": lods,
        "audio": audio,
        "animations": animations,
        "animation_failures": failures,
        "missing": manifest.get("Missing", []),
        "unsupported": manifest.get("Unsupported", []),
    }))


main()
