# Mesh, skeleton, texture and material fidelity

This document records what the Blender path preserves, what it converts, and what it currently cannot claim. It
separates structural fidelity (counts/topology/relationships) from numerical and visual fidelity (pixel/parameter/
render comparison). The latter is largely **unmeasured** and is marked as such.

Documentation-only; no source code was changed.

## 1. Geometry and skeleton pipeline

The Blender path uses CUE4Parse's ActorX exporter:

```text
USkeletalMesh / UStaticMesh
  -> CUE4Parse-Conversion SkinnedAssetExporter / StaticMeshExporter
  -> PSK/PSKX per LOD (ExportHelpers.cs:43-80)
  -> Blender add-on PSK importer (valorant_psk_psa_b5.py)
  -> mesh objects + armature + materials + textures
```

The Unreal path uses glTF with `exportMorphTargets: true`; the Blender path passes `exportMorphTargets: false`
(`ExportHelpers.cs:43`). That is a deliberate difference, not an accidental one, but its practical impact depends on
whether a given source mesh has non-empty morph targets. This pass did not find a non-empty morph target on the
sampled meshes, so the loss is unmeasured.

### Measured mesh examples

`dumpmesh` on Wushu TP:

```text
LODModels=3  LODInfo=3  MeshSockets=0
LOD0 sections=4 vertices=14627 indices=64551 texcoords=2 skip=False
LOD1 sections=3 vertices=9667  indices=38598 texcoords=2 skip=False
LOD2 sections=3 vertices=4398  indices=15567 texcoords=2 skip=False
Skeleton ... sockets=1 bones=294
  SOCKET CS_WeaponPoint bone=R_WeaponPoint rot=P=90 Y=0 R=-90
bHasVertexColors=True
```

`dumpmesh` on AK Hellfire:

```text
LODModels=1  LODInfo=1  MeshSockets=0
LOD0 sections=1 vertices=8854 indices=39090 texcoords=1 skip=False
Skeleton GN_Core_Skeleton sockets=7 bones=34
  MuzzlePoint, Ejection_Shell, Magazine, Left_Hand_TargetSocket, Stat_TrackSocket, BarrelSocket, Bullet1
```

These numbers are structural evidence: the exporter sees the LOD chain, section count, UV set count, vertex colors
and skeleton sockets. The Blender tests confirm that 3 LODs are reconstructed and that the `CS_WeaponPoint` socket
follows `R_WeaponPoint`.

### What is preserved

| Data | Status | Evidence |
|---|---|---|
| LOD chain | Preserved as separate PSK files/objects | `VP_LODS_OK 3`; `ExportHelpers.cs:45-80` |
| Mesh sections | Preserved as material slots | `AddSectionMaterials`; `ExportPart.SectionMaterialSlots` |
| Material slot mapping | Preserved | `ExportHelpers.cs:744-770` |
| Vertex colors | PSK `VERTEXCOLOR` chunk; source `bHasVertexColors=True` | `ActorXMesh.cs:95-101`; add-on reads vertex colors |
| Multiple UV sets | PSK `EXTRAUVS` chunks; add-on creates `EXTRAUVS*` layers | `ActorXMesh.cs:99/263`; `valorant_psk_psa_b5.py:613/1077` |
| Skin weights | PSK vertex influences | ActorX exporter |
| Bone hierarchy | Skeleton/ref skeleton | `dumpskel`, `dumpmesh` |
| Sockets | Skeleton/mesh sockets | `test_sockets.py`; AK 7 sockets |
| LOD visibility | Per-LOD objects; section disabling recorded | `DisabledSections` |
| Collision | Simple collision AggGeom and hull GLBs | Prior collision tests; map manifest |
| Morph targets | **Disabled in the Blender PSK path** | `ExportHelpers.cs:43` |
| Nanite/strand/virtual geometry | Not preserved | No path in Blender exporter |

### Coordinate systems

The UE source is centimeters, left-handed, Z-up. The PSK importer uses `bScaleDown=True` (meters) and
`bReorientBones` from the export settings. Attachment uses Blender constraints with an inverse matrix derived from
the UE bone frame (`attach_to_bone`, `unreal_bone_frame`). The first-person camera and weapon socket logic have
explicit comments about the pak mesh's authored hold versus the viewer's rotation.

What is validated:

- Agent/gun scale and attachment look correct after an authored idle pose.
- `SOCKET_CS_WeaponPoint` follows `R_WeaponPoint`.
- LOD objects appear at the expected scale.
- Map transforms are reconstructed in the native path (prior Ascent run).

What is not validated:

- Numerical position/rotation error per bone or vertex.
- Negative-scale/mirrored meshes.
- Pivot/origin equivalence for every static mesh.
- Root-motion sign/axis equivalence across all clips.
- Morph target preservation (because it is disabled).

## 2. Texture fidelity

### Measured example

`texprobe` on `TP_Wushu_S0_DF`:

```text
mips=12 first=0 files=12 (on a clean probe folder)
top PNG 3,085,066 bytes
MIP1 929,228 bytes ... MIP11 86 bytes
```

`texprobe` on `TX_Character_FullPortrait_Wushu2`:

```text
mips=1 first=0 files=1
PNG 749,092 bytes
```

The exporter preserves the full mip chain when the texture has one, and writes the top mip when it does not. It does
not silently downsample the Wushu DF texture.

### What is preserved

| Data | Status | Notes |
|---|---|---|
| Top mip resolution | Preserved for decoded textures | Wushu DF top PNG is 3 MB |
| Mip chain | Preserved per mip (`_MIPn.png`) | 12 mips measured |
| Alpha | Decoded PNG alpha; not numerically compared | `TextureEncoder` path |
| sRGB/linear | Export options/encoder handle color space; per-texture correctness unmeasured | No pixel comparison |
| Channel packing | PNG channels preserved; material interpretation is separate | M/R/A channel semantics depend on material |
| Normal maps | Decoded as PNG; orientation/convention not numerically validated | No normal-map probe |
| Cubemaps/arrays/volume | Not covered by the same path | `TextureCube` exists (110) |
| Source compression format | Not preserved in the PNG | Cooked format remains in the pak |
| Original artist source | Not available | Cooked assets only |

### What this does not prove

- It does not prove that every texture decodes. The class scan has 61,385 `Texture2D`; only samples were probed.
- It does not prove sRGB correctness. A visual match under one lighting setup is not numerical color fidelity.
- It does not prove channel-packed masks are interpreted correctly by the material template.
- It does not preserve the original compressed GPU format or mip-tail data beyond the decoded mips.

## 3. Material and shader fidelity

### What is recoverable

The cooked material instance chain exposes:

- parent material(s);
- scalar parameter values;
- vector/color parameter values;
- texture parameter values;
- static switch values;
- blend/shading overrides where serialized;
- material functions and parameter collections referenced by the chain.

`matdump` on `AK_Hellfire_MI`:

```text
textures=8 scalars=8 vectors=1 switches=0
```

`dumpasset` on the same material:

```text
Parent = 1P_Hellfire_MI
ScalarParameterValues[6]
VectorParameterValues[1]
TextureParameterValues[8]
BasePropertyOverrides
```

The parent `1P_Hellfire_MI` is another instance; the chain continues until a master material. The exporter's
`DescribeMaterial` walks the chain and builds a portable PBR description. Static switches are preserved as values,
but the Blender path does not evaluate every branch of the cooked master material.

### What is not recoverable

- The original material graph (node network) is cooked; the editor graph is not in the pak.
- Compiled shader source/bytecode is not a portable Blender representation.
- Engine-specific shading models (subsurface, anisotropy, clear coat, thin transparency, decals, post-process)
  may have no exact Principled BSDF equivalent.
- Vertex-color-driven blends and UV animation are reconstructed only where the template implements them.
- Material parameter collections (115 in the full scan) are not a Blender-native concept; values must be baked or
  mapped.

### Fidelity classification (proposed)

| Class | Meaning | Example |
|---|---|---|
| **Exact** | Same source data represented without conversion | Source path, UUID, parameter names/values in manifest |
| **Numerically equivalent** | Converted but values compare within tolerance | Scalar/vector parameters copied to Blender inputs |
| **Structurally equivalent** | Same graph structure/relationships, different node names | Parent chain + texture bindings + switches |
| **Visually validated approximation** | Controlled render comparison passed | A skin under a fixed light/camera |
| **Partial** | Some parameters/textures missing or branched incorrectly | Complex layered/animated skin |
| **Metadata-only** | Source data preserved but no visual reconstruction | Particle systems, decals |
| **Unsupported** | Cannot represent | Cooked shader graph, some post-process |

No material in this pass has a numerical or controlled-render validation result. The table is a classification
scheme, not a claim that any asset has reached “exact” or “visually validated.”

## 4. Map geometry, lighting and materials

Prior full Ascent run (before the latest UI/index changes):

| Metric | Value |
|---|---:|
| Actors | 3,965 |
| Static mesh actors/components | 2,203 |
| Native ISM components | 1,612 |
| Instances | 6,136 |
| Skeletal mesh components | 2 |
| Lights | 148 |
| Collision meshes / simple shapes | 1,188 / 563 |
| Complex-as-simple meshes | 663 |
| Missing collision | 0 |
| Materials / overrides | 1,598 / 1,228 |
| Output | 10,805 files / 0.94 GB |

The native path reconstructs static meshes, ISM instances, skeletal meshes, lights and materials. It does not
reconstruct:

- baked lightmaps/`_BuiltData` (40 Ascent assets, 25 `.ubulk`);
- reflection captures/fog/post-process;
- landscape/terrain;
- gameplay actors/volumes;
- animated prop playback;
- Niagara/particle effects.

The 40 `_BuiltData` assets are the clearest map-fidelity gap: the data exists, but no exporter references
`BuiltData`, `LightMap`, `PrecomputedLighting` or `MapBuildDataRegistry`. Lighting is dynamic reconstruction, not a
baked-source reproduction.

## 5. Validation framework

### Geometry

| Check | Method | Tolerance |
|---|---|---|
| Vertex/triangle count | Source DTO vs Blender mesh | Exact for LOD0; LODs may be split by section |
| Position deviation | Sample vertices, transform to a common space | ≤1e-4 m for unscaled meshes (proposed) |
| UV deviation | Compare UV layers | ≤1e-5 (proposed) |
| Normal deviation | Dot product per vertex | ≥0.999 (proposed) |
| Material slot mapping | Source section → Blender slot | Exact |
| Bone hierarchy | Name/parent list | Exact for source skeleton |
| Skin weights | Compare top-N influences | ≤1e-4 weight delta (proposed) |
| Sockets | World-space socket transform | ≤1e-4 m / ≤0.01° (proposed) |
| Morph targets | Count/name match | Exact when enabled |

These tolerances are proposals, not measured results. They must be justified on a fixture set before being used as
pass/fail gates.

### Texture

| Check | Method |
|---|---|
| Resolution/mips | Compare `PlatformData.Mips` count/size with exported files |
| Pixel accuracy | Decode source mip and PNG, compare RGBA per pixel |
| Alpha | Compare alpha channel separately |
| Color space | Compare sRGB flag and decoded values |
| Channel packing | Compare each channel against the material binding |
| Compression | Record source format; do not claim original compression |

### Material

| Check | Method |
|---|---|
| Parameter completeness | Source parameter names/count vs Blender inputs |
| Texture bindings | Source texture path vs Blender image node |
| Scalar/vector values | Numeric compare with tolerance |
| Switches | Source switch values vs template branch selection |
| Blend/transparency | Controlled render; alpha/mask comparison |
| Emission | Controlled render with emission-only pass |

### Animation

| Check | Method |
|---|---|
| Duration/frames/rate | Source `SequenceLength`/`NumFrames` vs Action frame range |
| Bone transforms | Sample frames, compare quaternions/positions |
| Root motion | Compare root bone delta |
| Additive base | Compare base pose/fraction |
| Montage timing | Compare section/segment boundaries |
| Attachment alignment | `VP_WEAPON_CONTACT`-style distance |
| Loop behavior | Compare first/last frame and repeat count |
| Audio timing | Compare notify time vs sequencer strip |

### Map

| Check | Method |
|---|---|
| Level/actor/component/instance counts | Manifest vs Blender scene |
| Transform accuracy | Sample actor/component transforms |
| Material coverage | Source material slots vs reconstructed |
| Animated props | Source `AnimClass`/skeletal component vs exported Action |
| Lighting | Source light components vs reconstructed lights; baked data separately |
| Missing/unsupported | Explicit list, not silent |

### Blender project

| Check | Method |
|---|---|
| File opens/reopens | Headless open + save |
| Action persistence | Count Actions with fake users before/after |
| Independent scene state | Change one scene's Action; verify another scene |
| Texture availability | Resolve every image path |
| Shared data blocks | Count meshes/armatures/materials/images |
| Duplication | Compare object/data-block counts across repeated imports |

## 6. Experiments to run next

| ID | Experiment | Acceptance |
|---|---|---|
| E-FID-1 | Wushu TP vertex/UV/normal/weight comparison | LOD0 counts exact; sampled deltas within proposed tolerance |
| E-FID-2 | AK Hellfire texture/mip/pixel comparison | 8 textures resolve; mip counts match; alpha/sRGB recorded |
| E-FID-3 | AK Hellfire material parameter comparison | 8 textures, 8 scalars, 1 vector match source; switches documented |
| E-FID-4 | Ascent sublevel actor/count comparison | 43 levels; counts match manifest; unsupported list |
| E-FID-5 | Ascent baked lighting feasibility | At least one `_BuiltData` lightmap identified and classified |
| E-FID-6 | Animated prop (SwitchBox) export | Action persists on the prop |
| E-FID-7 | Morph target inventory | Count meshes with non-empty `MorphTargets`; decide whether to enable |
| E-FID-8 | Repeated import dedup | No duplicate mesh/material/image data blocks |

## 7. What can be claimed today

- Structure is preserved for the sampled meshes: LODs, sections, UV sets, vertex colors, sockets, skeleton.
- The exporter does not silently reduce Wushu's 12-mip texture to one mip.
- Material parameter values and texture bindings are recoverable and exported in the manifest.
- Map structure is reconstructed at scale (3,965 actors / 6,136 instances) with collision and material coverage.
- Baked lighting, morph targets, shader-graph parity and numerical pixel/parameter fidelity are **not** validated.
- No 1:1 fidelity claim is justified for any material, texture or map.

## 8. Evidence index

| Evidence | Artifact |
|---|---|
| Mesh structure | `dumpmesh-wushu-cmd.txt`, `dumpmesh-wushu.txt` |
| Texture mips | `texprobe-wushu.txt`, `texprobe/` |
| Material parameters | `matdump-ak-hellfire.txt`, `dump-mi-ak-hellfire.txt` |
| Blender tests | `tests/blender/test_lods.py`, `test_sockets.py`, `test_action_persistence.py` |
| Map native run | Prior Ascent manifest/fidelity report (docs/06, docs/17) |
| Source code | `ExportHelpers.cs`, `ActorXMesh.cs`, `valorant_psk_psa_b5.py` |
