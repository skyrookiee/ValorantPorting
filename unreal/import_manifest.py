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
import sys

import unreal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import native_materials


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


def match_source_sequences(source, sequences):
    """Find the imported clips that belong to a source animation step (step name, source name, slot segments)."""
    keys = []
    for value in (source.get("StepName"), source.get("Name")):
        if value:
            keys.append(safe_name(value).lower())
    for slot in source.get("Slots") or []:
        for segment in slot.get("Segments") or []:
            name = segment.get("Animation") or ""
            if name:
                keys.append(safe_name(name).lower())
    for key in keys:
        exact = [asset for asset in sequences
                 if asset.get_name().lower() == key or asset.get_name().lower().startswith(key + "_")]
        if exact:
            return exact
    return []


def load_notify_class(notify):
    """The source notify class only exists when the user's project has the game's notify assets."""
    path = notify.get("ClassPath") or ""
    if not path:
        return None, ""
    try:
        notify_class = unreal.load_class(None, path)
    except Exception:
        notify_class = None
    return notify_class, path


def add_animation_notifies(target, source):
    """Recreate the source notify events on the imported montage/sequence."""
    notifies = source.get("Notifies") or []
    if not notifies:
        return 0, 0
    track = "VP_Notifies"
    try:
        unreal.AnimationLibrary.add_animation_notify_track(target, track)
    except Exception as error:
        unreal.log_warning("VP_NOTIFY_TRACK_FAILED " + target.get_name() + " " + str(error))
        return 0, 0

    added = 0
    approximated = 0
    for data in notifies:
        name = safe_name(data.get("Name") or "Notify")
        time = float(data.get("Time") or 0)
        duration = float(data.get("Duration") or 0)
        notify_class, class_path = load_notify_class(data)
        event = None
        try:
            if notify_class is not None and duration > 0 and issubclass(notify_class, unreal.AnimNotifyState):
                event = unreal.AnimationLibrary.add_animation_notify_state_event(
                    target, track, time, duration, notify_class)
            elif notify_class is not None and issubclass(notify_class, unreal.AnimNotify):
                event = unreal.AnimationLibrary.add_animation_notify_event(
                    target, track, time, notify_class)
            else:
                # The game notify class is not in this project. Keep the event name/timing with a native montage
                # notify so gameplay code can still listen for it; the class itself is metadata-only.
                event = unreal.AnimationLibrary.add_animation_notify_event(
                    target, track, time, unreal.AnimNotify_PlayMontageNotify)
                if event is not None:
                    try:
                        event.set_editor_property("notify_name", name)
                    except Exception:
                        pass
                approximated += 1
        except Exception as error:
            unreal.log_warning("VP_NOTIFY_FAILED " + target.get_name() + " " + name + " " + str(error))
            continue
        if event is None:
            unreal.log_warning("VP_NOTIFY_NOT_CREATED " + target.get_name() + " " + name)
            continue
        added += 1
        unreal.log("VP_NOTIFY " + target.get_name() + " " + name + " time=" + str(round(time, 4)) +
                   " class=" + (class_path or "AnimNotify_PlayMontageNotify"))
    return added, approximated


def add_animation_curves(target, source):
    curves = source.get("Curves") or []
    added = 0
    for curve in curves:
        name = curve.get("Name") or ""
        keys = curve.get("Keys") or []
        if not name or not keys:
            continue
        try:
            unreal.AnimationLibrary.add_curve(target, name, unreal.RawCurveTrackTypes.RCT_FLOAT)
            times = [float(key.get("Time") or 0) for key in keys]
            values = [float(key.get("Value") or 0) for key in keys]
            unreal.AnimationLibrary.add_float_curve_keys(target, name, times, values)
            added += 1
            unreal.log("VP_CURVE " + target.get_name() + " " + name + " keys=" + str(len(keys)))
        except Exception as error:
            unreal.log_warning("VP_CURVE_FAILED " + target.get_name() + " " + name + " " + str(error))
    return added


def apply_root_motion(target, source):
    """Copy the source root-motion flags onto an imported AnimSequence."""
    if not isinstance(target, unreal.AnimSequence):
        return
    try:
        unreal.AnimationLibrary.set_root_motion_enabled(target, bool(source.get("RootMotion")))
    except Exception as error:
        unreal.log_warning("VP_ROOT_MOTION_FAILED " + target.get_name() + " " + str(error))
    lock = source.get("RootMotionRootLock") or ""
    lock_types = {
        "RefPose": "REF_POSE",
        "AnimFirstFrame": "ANIM_FIRST_FRAME",
        "Zero": "ZERO",
    }
    if lock in lock_types:
        try:
            enum_value = getattr(unreal.RootMotionRootLock, lock_types[lock])
            unreal.AnimationLibrary.set_root_motion_lock_type(target, enum_value)
        except Exception as error:
            unreal.log_warning("VP_ROOT_LOCK_FAILED " + target.get_name() + " " + str(error))
    if source.get("ForceRootLock"):
        try:
            unreal.AnimationLibrary.set_is_root_motion_lock_forced(target, True)
        except Exception as error:
            unreal.log_warning("VP_ROOT_LOCK_FORCE_FAILED " + target.get_name() + " " + str(error))


def create_montage(source, sequence, animation_root):
    name = safe_name(source.get("Name") or (sequence.get_name() + "_Montage"))
    path = animation_root + "/" + name
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        if not unreal.EditorAssetLibrary.delete_asset(path):
            unreal.log_warning("VP_MONTAGE_DELETE_FAILED " + path)
            return None
    factory = unreal.AnimMontageFactory()
    try:
        factory.set_editor_property("source_animation", sequence)
        skeleton = sequence.get_editor_property("Skeleton")
        if skeleton is not None:
            factory.set_editor_property("target_skeleton", skeleton)
        montage = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            name, animation_root, unreal.AnimMontage, factory)
    except Exception as error:
        unreal.log_warning("VP_MONTAGE_FAILED " + name + " " + str(error))
        return None
    if montage is None:
        return None
    try:
        montage.set_editor_property("rate_scale", float(source.get("RateScale") or 1.0))
    except Exception:
        pass
    montage.modify()
    if not unreal.EditorAssetLibrary.save_asset(montage.get_path_name(), only_if_is_dirty=False):
        unreal.log_warning("VP_MONTAGE_SAVE_FAILED " + montage.get_path_name())
    return montage


def apply_montage_layout(montage, source):
    """Recreate source montage sections and slot names through the editor plugin when it is loaded."""
    library = getattr(unreal, "ValorantPortingEditorLibrary", None)
    if library is None:
        return 0, 0
    sections = source.get("Sections") or []
    slots = source.get("Slots") or []
    applied_sections = 0
    applied_slots = 0
    if sections:
        names = [str(section.get("Name") or "Section") for section in sections]
        nexts = [str(section.get("NextSection") or "None") for section in sections]
        times = [float(section.get("Time") or 0.0) for section in sections]
        try:
            applied_sections = int(library.apply_montage_sections(montage, names, nexts, times) or 0)
        except Exception as error:
            unreal.log_warning("VP_MONTAGE_SECTIONS_FAILED " + montage.get_name() + " " + str(error))
    if slots:
        names = [str(slot.get("Name") or "DefaultSlot") for slot in slots]
        try:
            applied_slots = int(library.apply_montage_slots(montage, names) or 0)
        except Exception as error:
            unreal.log_warning("VP_MONTAGE_SLOTS_FAILED " + montage.get_name() + " " + str(error))
    return applied_sections, applied_slots


def rebuild_animation_metadata(manifest, animations, root):
    """Rebuild native notifies/curves/montages from AnimationSources.

    The montage is created from the composed clip that Blender wrote for the same step. When the editor plugin is
    loaded, source section names/times/next links and slot names are applied to it; otherwise they stay metadata.
    """
    sources = manifest.get("AnimationSources") or []
    if not sources:
        return {}
    sequences = []
    for path in animations:
        asset = unreal.EditorAssetLibrary.load_asset(path)
        if isinstance(asset, unreal.AnimSequence):
            sequences.append(asset)
    if not sequences:
        unreal.log_warning("VP_METADATA_NO_SEQUENCES")
        return {"sources": len(sources), "unmatched": len(sources)}

    animation_root = manifest.get("AnimationDestination") or (root + "/Animations")
    montages = []
    notifies = 0
    curves = 0
    approximated = 0
    sections = 0
    sections_applied = 0
    slots_applied = 0
    unmatched = []
    for source in sources:
        matches = match_source_sequences(source, sequences)
        if not matches and len(sequences) == 1:
            matches = sequences
        if not matches:
            unmatched.append(source.get("Name") or source.get("ObjectPath") or "?")
            unreal.log_warning("VP_METADATA_UNMATCHED " + str(source.get("Name")))
            continue
        target = matches[0]
        if (source.get("Type") or "") == "AnimMontage":
            montage = create_montage(source, target, animation_root)
            if montage is not None:
                target = montage
                montages.append(montage.get_path_name())
                applied_sections, applied_slots = apply_montage_layout(montage, source)
                sections_applied += applied_sections
                slots_applied += applied_slots
                if applied_sections or applied_slots:
                    unreal.log("VP_MONTAGE_LAYOUT " + montage.get_name() +
                               " sections=" + str(applied_sections) + " slots=" + str(applied_slots))
        else:
            apply_root_motion(target, source)
        added, approx = add_animation_notifies(target, source)
        notifies += added
        approximated += approx
        curves += add_animation_curves(target, source)
        sections += len(source.get("Sections") or [])
        if source.get("Sections"):
            names = ", ".join(str(section.get("Name") or "") for section in source.get("Sections"))
            unreal.log("VP_SECTIONS_METADATA " + target.get_name() + " count=" +
                       str(len(source.get("Sections"))) + " names=" + names)
        target.modify()
        if not unreal.EditorAssetLibrary.save_asset(target.get_path_name(), only_if_is_dirty=False):
            unreal.log_warning("VP_METADATA_SAVE_FAILED " + target.get_path_name())
        unreal.log("VP_METADATA " + str(source.get("Name")) + " type=" + str(source.get("Type")) +
                   " target=" + target.get_name() + " notifies=" + str(added) +
                   " sections=" + str(len(source.get("Sections") or [])))
    return {
        "sources": len(sources),
        "montages": montages,
        "notifies": notifies,
        "notify_classes_approximated": approximated,
        "curves": curves,
        "sections_applied": sections_applied,
        "sections_metadata_only": max(0, sections - sections_applied),
        "slots_applied": slots_applied,
        "unmatched": unmatched,
    }


def create_attenuation(radius, destination):
    """A shared native SoundAttenuation asset for one source Wwise attenuation radius (cm)."""
    name = "VP_Attenuation_" + str(int(round(radius)))
    path = destination + "/Attenuation/" + name
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        existing = unreal.EditorAssetLibrary.load_asset(path)
        if existing is not None:
            return existing
    factory = unreal.SoundAttenuationFactory()
    try:
        attenuation = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            name, destination + "/Attenuation", unreal.SoundAttenuation, factory)
        settings = attenuation.get_editor_property("Attenuation")
        settings.set_editor_property("falloff_distance", float(radius))
        settings.set_editor_property("distance_algorithm", unreal.AttenuationDistanceModel.LINEAR)
        attenuation.set_editor_property("Attenuation", settings)
        attenuation.modify()
        unreal.EditorAssetLibrary.save_asset(attenuation.get_path_name(), only_if_is_dirty=False)
        unreal.log("VP_ATTENUATION_ASSET " + attenuation.get_path_name() + " radius=" + str(radius))
        return attenuation
    except Exception as error:
        unreal.log_warning("VP_ATTENUATION_FAILED " + name + " " + str(error))
        return None


def log_effects(manifest):
    """Record source VFX spawns. Unreal has no Niagara/Cascade adapter yet, so this is metadata, not a rebuild."""
    effects = manifest.get("Effects") or []
    for effect in effects:
        system = effect.get("System") or ""
        socket = effect.get("Socket") or ""
        emitters = len(effect.get("Emitters") or [])
        unreal.log("VP_EFFECT_METADATA " + str(effect.get("Effect") or "") + " system=" + system +
                   " socket=" + socket + " emitters=" + str(emitters) +
                   " firstPerson=" + str(bool(effect.get("FirstPerson"))) +
                   " held=" + str(bool(effect.get("Held"))) +
                   " timed=" + str(bool(effect.get("Timed"))))
    if effects:
        unreal.log_warning("VP_EFFECTS_UNSUPPORTED count=" + str(len(effects)) +
                           " (source spawn/module data kept in the manifest; no Niagara adapter yet)")
    return len(effects)


def import_audio(manifest, root):
    """Import the scene's WAV cues as native SoundWave assets (Blender places the same files in its sequencer)."""
    files = manifest.get("Files", {}).get("audio", [])
    if not files:
        return 0
    destination = manifest.get("AudioDestination") or (root + "/Audio")
    radii = {}
    for sound in manifest.get("Sounds") or []:
        radius = float(sound.get("MaxAttenuationRadius") or 0)
        if radius <= 0 or not sound.get("Path"):
            continue
        radii[os.path.normcase(os.path.abspath(sound["Path"]))] = radius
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
        radius = radii.get(os.path.normcase(os.path.abspath(wav)))
        for path in [str(p) for p in task.imported_object_paths]:
            imported += 1
            asset = unreal.EditorAssetLibrary.load_asset(path)
            if radius and isinstance(asset, unreal.SoundWave):
                attenuation = create_attenuation(radius, destination)
                if attenuation is not None:
                    try:
                        asset.set_editor_property("AttenuationSettings", attenuation)
                        asset.modify()
                        unreal.EditorAssetLibrary.save_asset(asset.get_path_name(), only_if_is_dirty=False)
                        unreal.log("VP_ATTENUATION " + asset.get_name() + " radius=" + str(radius))
                    except Exception as error:
                        unreal.log_warning("VP_ATTENUATION_ASSIGN_FAILED " + path + " " + str(error))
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
                # The UE 5.8 Python API only persists a custom LOD across a process restart when each LOD is
                # reimported and saved in the same step that adds it. Doing this once at the end of the loop
                # (or in a later session) leaves only LOD0 on a fresh load.
                if isinstance(mesh, unreal.SkeletalMesh):
                    result = unreal.SkeletalMeshEditorSubsystem.import_lod(mesh, index, glb)
                    persisted = unreal.SkeletalMeshEditorSubsystem.reimport_all_custom_lods(mesh)
                    actual = unreal.SkeletalMeshEditorSubsystem.get_lod_count(mesh)
                else:
                    result = unreal.EditorStaticMeshLibrary.import_lod(mesh, index, glb)
                    persisted = unreal.EditorStaticMeshLibrary.reimport_all_custom_lods(mesh)
                    actual = unreal.EditorStaticMeshLibrary.get_lod_count(mesh)
                mesh.modify()
                saved = unreal.EditorAssetLibrary.save_asset(mesh.get_path_name(), only_if_is_dirty=False)
                assembled += 1
                unreal.log("VP_LOD " + hint + " index=" + str(index) + " result=" + str(result) +
                           " persist=" + str(persisted) + " count=" + str(actual) + " saved=" + str(saved))
            except Exception as error:
                unreal.log_warning("VP_LOD_FAILED " + hint + " LOD" + str(index) + " " + str(error))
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


def import_gltf_meshes(manifest, root):
    """Import every .glb in Files.gltf into its GltfDestinations folder."""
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
    return imported


def main():
    manifest_path = command_line_value("Manifest")
    if not manifest_path or not os.path.exists(manifest_path):
        raise RuntimeError("Pass -Manifest=<path to .manifest.json>")

    with open(manifest_path, encoding="utf-8") as file:
        manifest = json.load(file)

    root = "/Game/ValorantPorting/" + safe_name(manifest.get("Name"))
    imported = import_gltf_meshes(manifest, root)
    lods = assemble_lods(manifest, root)
    sockets = create_sockets(manifest, root)
    audio = import_audio(manifest, root)
    animations, failures = import_animations(manifest, root)
    for path in animations:
        asset = unreal.EditorAssetLibrary.load_asset(path)
        skeleton = asset.get_editor_property("Skeleton") if isinstance(asset, unreal.AnimSequence) else None
        unreal.log("VP_ANIMATION " + path + " length=" + str(round(asset.get_play_length(), 4)) +
                   " skeleton=" + (skeleton.get_name() if skeleton else "null"))
    for failure in failures:
        unreal.log_error("VP_ANIMATION_FAILED " + failure)
    metadata = rebuild_animation_metadata(manifest, animations, root)
    effects = log_effects(manifest)
    material_roots = list(dict.fromkeys(list(manifest.get("GltfDestinations", {}).values()) + [root]))
    native = native_materials.rebuild(manifest, material_roots)
    materials = log_materials(material_roots)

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
        "animation_metadata": metadata,
        "effects": effects,
        "native_materials": native,
        "missing": manifest.get("Missing", []),
        "unsupported": manifest.get("Unsupported", []),
    }))


if __name__ == "__main__":
    main()
