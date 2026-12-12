# Abilities, effects and audio research

## Abilities

Source inventory:

- 356 raw `AbilityDataAsset` entries (178 normalized), **169 `AbilityPrimaryAsset_*` objects** on disk.
- 100 ability model files matching the UI rule
  (`Characters/<Agent>/S0/Ability_*/.../(Skelmesh|Staticmesh).uasset`).
- **121 ability folders; 61 have a UI-eligible model, 60 do not.**
- **8,767 ability animations** (7,343 `AnimSequence` + 1,424 `AnimMontage`), plus **174 tuning DataTables**, **123
  `UIData`**, **678 particle systems** and **85 skeletal meshes**.
- Ability animations use `AB_` (1P), `ABTP_` (3P), `ABCS_` (character select) prefixes **and** `FP_`/`TP_` folder
  clips. The current ability filter accepts only the first three.
- `AbilityResolver` builds an IoStore import graph to map a model to the ability folder/UIData that uses it, including
  multi-part placement and bone attachments.
- Effect-only abilities (smokes, walls, fire) have no conventional model and are hidden rather than metadata-only.

What is preserved today:

- Model parts, placements, skeleton attachments (e.g. Jett knives on bones).
- Ability animations in the animation catalog.
- Effects/audio metadata in scene manifests where linked.

What is recoverable but unused:

- **Ability Blueprints expose `CharacterAnims*` maps** (e.g. `Ability_Wushu_E_Dash_C` has
  `CharacterAnimsUpperBody3P`), plus `EquippableSlot`, `WarningFXC`, `AlwaysMovementRatio` and 1P/3P mesh components.
- **Agent UIData exposes an `Abilities` map** (Q/E/C/X/passive → ability UIData) and `StartingEquippableClasses`
  lists the executable ability classes.
- **Ability UIData exposes `Description` and `DisplayIcon`**; the app currently reads only `DisplayName` and key.

Gaps:

- No `AbilityDataAsset` browser with name/key/owner/type/cooldown/cost/tags.
- Effect-only abilities are invisible rather than metadata-only.
- No complete ability → model → animation → effect → audio dependency report.
- Ability configuration/Blueprint properties are not surfaced.
- Ability animation slots/state machines are not deeply audited.

Recommended UI:

- Ability tab/list with source name, key, owner agent, source path, model/effect status.
- Details: models/parts, skeleton, attachments, animation list, effects, audio, configuration.
- “Metadata-only” badge for effect-only abilities.

## Visual effects

Source inventory:

- 18,092 `ParticleSystem` assets.
- `ParticleSystem` examples under agents, weapons, finishers, maps.
- Manifest `Effects` preserves spawn/module data for animations (emitters, offsets, sockets, timing, first-person/held).
- Blender uses particle proxies where implemented; Unreal keeps metadata until a Niagara adapter exists.

Gaps:

- No Niagara/Cascade graph reconstruction.
- No VFX browser: users cannot discover particle systems, emitters, materials, textures, meshes, audio links.
- Effect-only abilities/finishers are hidden.
- No classification of reconstructable vs metadata-only effects.

Recommended UI:

- Metadata-only VFX browser with source path, class, emitter count, materials/textures, linked animation/audio.
- “Reconstruction unavailable/metadata-only” label.
- Avoid fake visual parity; no automatic manual recreation.

## Audio

Source inventory:

- 22,154 sound events (`GameSounds.List`).
- Wwise `AkAudioEvent`/`AkAudioEvent` assets; `SoundWave` raw assets are rare in the accessible content.
- vgmstream converts Wwise audio to WAV; the app plays/saves and sends to Blender’s Video Sequencer.
- `AnimationSounds` maps animation notifies/slots to sound cues and places them at timing.
- Manifest `Sounds` preserves name/path/time/loop/voice/attenuation/duration/infinite.
- Unreal path creates SoundAttenuation assets; native SoundCue/MetaSound graphs are not rebuilt.

### AK reload timing (measured)

`FP_Core_AK_S0_Reload_Montage` has **8 sound cues** (2.933 s montage):

| Time (s) | Event |
|---:|---|
| 0.033 | `Play_Wp_AK47_Reload_Mvt_A_FP` |
| 0.353 | `Play_Wp_AK47_MagOut_FP` |
| 1.178 | `Play_Wp_AK47_MagIn_Start_FP` |
| 1.335 | `Play_Wp_AK47_MagIn_End_FP` |
| 1.673 | `Play_Wp_AK47_Chg_Hndl_Grab_FP` |
| 1.755 | `Play_Wp_AK47_Chg_Hndl_Back_FP` |
| 2.023 | `Play_Wp_AK47_Chg_Hndl_Fwd_FP` |
| 2.487 | `Play_Wp_AK47_Grab_FP` |

Each event resolves to 1–3 variants. The research probe could not produce WAVs because it references the app DLL
from a separate assembly and the embedded `vgmstream.zip` resource lives in the app assembly; this is a probe
limitation, not an app bug. The app's own `GameSounds.Wav` path should be used for a conversion test.

The cues are precise animation-timing evidence: the UI can show the reload’s magazine-out, magazine-in, charging
handle and grab sounds at these times, and an export can place them on the Blender timeline.

Gaps:

- No complete event → animation/ability/weapon relationship view.
- No timing revalidation when rate/length/loops change.
- Native sound cue/attenuation graphs are metadata/approximation.
- No full inventory of missing/unsupported event types.

Recommended UI:

- Sound details: event path, variants, duration, language, attenuation, linked animations/abilities.
- Animation details: “sounds in this clip” with timing.
- Export warnings when an audio variant is missing or timing is altered.

## Fidelity classification

| Area | Current class |
|---|---|
| Ability models/parts/sockets | Structurally equivalent |
| Ability animations | Source clips; montage layout metadata-only |
| Ability configuration | Recoverable metadata, not surfaced |
| Effect-only abilities | Metadata/unsupported |
| Particle systems | Metadata-only |
| Audio encoded/decoded | Converted WAV; timing preserved |
| Native sound graphs | Not rebuilt |

## Experiments

- Ability inventory: compare 356 primary assets vs 100 model files vs UI list; explain every omission.
- Effect-only inventory: list abilities/finishers with no model, link their particle/texture/audio assets.
- Audio timing: apply a reload with repeat/rate changes and verify sequencer alignment.
- VFX metadata: parse one particle system’s emitters/materials and record what is recoverable.

## Roadmap

1. Ability/effect metadata browser (P1).
2. Effect-only metadata-only entries (P1).
3. Audio relationship inspector (P1).
4. Particle proxy/export experiments (P2).
5. Native sound/VFX reconstruction only if a later destination milestone requires it (P2/deferred).
