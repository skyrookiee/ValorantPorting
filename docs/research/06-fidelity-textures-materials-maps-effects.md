# Fidelity: geometry, textures, materials, maps, effects and audio

## Geometry and skeletons

The Blender path imports PSK/PSA through the add-on's native importer. Validated evidence:

- 30/30 agents export FP/TP parts; 37 FP parts, 93 TP parts, 0 failures (`agentaudit`).
- 3 LOD armatures and 3 LOD meshes import (`VP_LODS_OK 3`).
- Sockets become bone-following empties (`VP_SOCKET_EMPTY_OK`).
- Weapon scene reuse keeps 5 armatures and does not duplicate them.
- Source simple collision is preserved in manifests and applied in Unreal; the Blender path does not use collision
  for visual reconstruction.
- Morph targets are exported by the Unreal glTF options; the Blender PSK path's morph-target coverage is not
  validated by the current tests.

Potential losses to investigate:

- PSK vertex welding/normal splitting.
- Bone filtering (the PSA importer reports missing "Ndl" bones; these are helper bones with no PSA data).
- Multiple UV channels and vertex color channels in PSK.
- Negative scale/mirrored transforms.
- LOD material differences.

## Textures

`ExportManifest.TextureInfo` records width, height, mip count, first mip, format, sRGB and compression. The
`SaveTextureMips` path writes the top mip and, where requested, additional mips. Prior audits confirmed source mip
preservation; `texprobe` can inspect a sample's mip files and sizes.

Second-pass sample: `TP_Wushu_S0_DF` reports **12 mips** and writes the top PNG at **3,085,066 bytes** plus 11 mip
PNGs (MIP1 929,228 bytes down to MIP11 86 bytes) on a clean probe folder. The Wushu full portrait has **1 mip** and
writes a 749,092-byte PNG. This confirms full-mip preservation for a normal character texture, not just the top mip.

Remaining research:

- channel-packed textures (masks, ORM-style inputs);
- normal-map convention and green-channel orientation;
- cubemaps/volume textures (110 TextureCube, 6 VolumeTexture in the class scan);
- sRGB/linear handling across Blender node graphs;
- texture arrays and animated textures;
- preserving encoded source data alongside decoded PNGs.

No full pixel comparison has been run in this pass. The fidelity report and `texprobe` are the current evidence
tools; a numerical image comparison is recommended.

## Materials

The app reconstructs portable PBR materials from parent chains, parameters, textures and static switches. The
manifest preserves scalar/vector/texture/switch values. The Blender add-on writes switch values as
`material["vp_switch:<name>"]` and sets matching group inputs when present.

Known approximations:

- Valorant master material graphs are not reconstructed; portable PBR masters are used.
- Static-switch values are preserved but the portable graph does not branch on every switch.
- Animated/holographic/dissolve/liquid material behavior is not fully reproduced.
- Material parameter collections are not evaluated.
- Shader graph logic and compiled shader behavior are unavailable.

The Wushu FP scene had no material switches (`VP_SWITCH_COUNT 0`), so switch behavior was not validated in this
pass. A complex skin with switches should be selected for a dedicated test.

Second-pass sample: `AK_Hellfire_MI` reports **8 textures / 8 scalars / 1 vector / 0 switches** (`matdump`). Its
parent is `1P_Hellfire_MI`, so the chain continues. This is a useful complex-skin fixture, but no parameter-by-parameter
or render comparison was performed.

Second-pass risk: per-level skin fields `BulletMeshOverride`, `Shell Casing`, `BuddyMount` and
`EffectContainerOverrides` are not read by the C# exporter. The source stores them; the current fidelity report cannot
claim they were reconstructed.

## Maps

Current native map evidence (prior full run):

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

Ascent world probe: 68 persistent actors, 43 sublevels; the largest sublevels contain hundreds of actors and
hundreds of instances.

Second-pass map evidence:

- Ascent has **43 `.umap`**, **40 `_BuiltData`** and **25 `.ubulk`** files. The baked-lighting data exists.
- `Ascent_UIData_C` has localized display name, tactical description, coordinates, icons/backgrounds and a minimap
  transform (`XScalarToAdd`, `XMultiplier`, `YScalarToAdd`, `YMultiplier`).
- `Ascent_PrimaryAsset_C` has `MapID`, `MapURL`, `MapToTags = {BombMode, AROS, FortCollins}` and a UUID.
- No C#/Python map exporter references `BuiltData`, `LightMap`, `PrecomputedLighting` or `MapBuildDataRegistry`.
- The global `LevelSequence` count is **1** (a fish VFX), so map animation discovery should not assume LevelSequence
  is the main mechanism.

Known map gaps:

- baked lightmaps/`_BuiltData` are not reconstructed; lighting is dynamic;
- map UIData name/description/coordinates/minimap transform are unused;
- no native level streaming;
- landscape/shape/gameplay actors are not reconstructed;
- map UI does not expose sublevels/actors/props;
- environmental animations (e.g. `SwitchRoom_0_SwitchBox_Anim`) are indexed but not exported;
- material blends/decals/vertex paint are approximated by the USD/PBR path.

## Effects and audio

- 18,092 `ParticleSystem` assets are present.
- Ability/finisher effects are preserved as manifest metadata; Blender uses particle proxies where implemented.
- No Niagara/Cascade graph reconstruction exists.
- 22,154 sound events are listed; WAV extraction uses vgmstream.
- Animation-triggered sounds are placed in Blender's sequencer with timing.
- Native SoundCue/MetaSound graphs are not rebuilt.

## Fidelity classification

Use these classes in future reports:

| Class | Meaning |
|---|---|
| Exact source | Raw source data preserved without loss |
| Numerically equivalent | Converted values reproduce source numerically |
| Structurally equivalent | Same structure/relationships, different representation |
| Visually validated approximation | Controlled render comparison passes |
| Partial | Some channels/parts/relationships preserved |
| Metadata-only | Source data recorded, no reconstruction |
| Unsupported | Known present but not recoverable |
| Not recoverable | Cooked/runtime-only |

Current classification by area:

| Area | Class |
|---|---|
| Mesh positions/topology | Structurally equivalent (PSK) |
| Skeleton hierarchy | Structurally equivalent |
| Skin weights | Structurally equivalent, pending numeric validation |
| UVs | Structurally equivalent, multiple channels need audit |
| Normals/tangents | Converted; tangent basis may differ |
| Textures/mips | Partial to structurally equivalent |
| Materials | Partial approximation |
| Animations | Structurally equivalent for clips; montage layout metadata-only |
| Maps | Partial/visually validated for Ascent |
| VFX | Metadata-only |
| Audio | WAV conversion, timing preserved; native graphs absent |
