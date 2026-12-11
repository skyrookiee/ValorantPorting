# ValorantPortingEditor (UE 5.8)

Small editor-only C++ bridge for data the UE 5.8 Python API cannot write: **source simple-collision convex hulls**.

UE Python exposes `add_simple_collisions` (a box/sphere/capsule sized to the whole mesh) and convex decomposition
of the mesh itself, but no `add_convex_collision` / `BodySetup.AggGeom` access. This plugin exposes:

- `add_convex_collision(mesh, vertices, indices, clear_existing)` — append one `FKConvexElem` from mesh-local
  vertices and triangle indices.
- `apply_collision_from_hull_mesh(mesh, hull_mesh, clear_existing)` — copy a hull StaticMesh's render vertices.
- `get_simple_collision_count(mesh)` — current simple-collision shape count.
- `set_use_complex_as_simple(mesh)` / `is_using_complex_as_simple(mesh)` — switch a mesh whose source only has
  cooked collision to render-mesh complex-as-simple collision. The cooked PhysX trimesh is not decoded.
- `create_instanced_mesh_actor(world, mesh, transforms, label, folder, visible, cast_shadow)` — spawn an actor with
  a native `UInstancedStaticMeshComponent` registered through `AddInstanceComponent`, so the component survives a
  level save/reload. Python-created ISM components do not.
- `apply_montage_sections(montage, names, next_sections, times)` — replace the montage's composite sections with
  the source section names, next links and absolute times.
- `apply_montage_slots(montage, slot_names)` — rename/create the montage slot tracks from the source slot names.
  The slot segments still come from the composed clip; per-segment source layout remains metadata-only.

`unreal/import_map_native.py` detects the plugin and applies every `Parts[].Collision[]` entry from the manifest.
When the plugin is absent it logs `VP_MAP_COLLISION_PLUGIN_MISSING` and keeps the explicit box approximation.

The same module restores native instancing. A 3-instance test actor created with `create_instanced_mesh_actor`
reported `get_instance_count=3`, and after `save_current_level` + `load_level` the same actor/component still had
3 instances. The importer uses this path when the plugin is loaded and only flattens to `StaticMeshActor`s when it
is absent.

## Build

Copy this folder to `<YourProject>/Plugins/ValorantPortingEditor`, enable it in the project (project plugins are
enabled by default), then build the editor target:

```text
"C:\Program Files\Epic Games\UE_5.8\Engine\Build\BatchFiles\Build.bat" ^
  <YourProject>Editor Win64 Development -Project="<YourProject>.uproject" -WaitMutex
```

The plugin must be built with the same MSVC toolchain family as the installed editor. A complete "Desktop
development with C++" installation works. If UBT reports `Cannot open include file: 'type_traits'`, the selected
Visual Studio installation is missing the C++ standard library; install that workload or point UBT at a complete
Build Tools installation. The module must contain `IMPLEMENT_MODULE(FDefaultModuleImpl, ValorantPortingEditor);`
(it does) or UE loads the DLL but cannot initialize it.

The editor finds project modules through `<Project>/Binaries/Win64/UnrealEditor.modules`; a normal UBT build writes
that file. If you build the DLL by hand, add:

```json
{
  "BuildId": "<engine BuildId>",
  "Modules": { "ValorantPortingEditor": "UnrealEditor-ValorantPortingEditor.dll" }
}
```

and put the DLL next to it.

## What it does not do

It does not recover complex/cooked trimesh collision (the cooked `BodySetup` data is not decoded), and it does not
create collision for meshes whose source `AggGeom` is empty. Those meshes keep the box approximation.
