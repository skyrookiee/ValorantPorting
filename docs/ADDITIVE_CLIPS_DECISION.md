# Additive clips: research and recommendation (2026-12-11)

## Findings

The audit in `additive-invalid.txt` contains exactly **18** animations that the current exporter refuses. Every one is
an `AAT_RotationOffsetMeshSpace` sequence with:

```text
AdditiveAnimType = AAT_RotationOffsetMeshSpace
RefPoseType      = ABPT_AnimFrame
RefPoseSeq       = the same sequence
RefFrameIndex    = 0
```

They are not "raw deltas with no base". The base pose is **frame 0 of the sequence itself**. `IsValidAdditive()` rejects
them only because it treats `RefPoseSeq == self` as invalid; the data still contains the base frame the animation was
measured from.

Samples (all 18 were verified with `GoldExport.exe additiveprobe`; every row reports `self=True`,
`refType=ABPT_AnimFrame`, `frame=0`):

```text
FP_BountyHunter_S0_4_Aim_S              frames=2    length=0.0333  self=True
FP_Breach_S0_Q_FlashBang_StandUp        frames=39   length=0.6333  self=True
FP_Core_Rifle_Idle_Additive             frames=91   length=3.0000  self=True
ABTP_Guide_S0_E_Hawk_Idle_AdditivePose  frames=2    length=0.0333  self=True
```

The set covers aim offsets, stand-ups, Cashew's ability 4 idle/jump/land/run/walk, Guide's hawk/wolf idle poses,
Iris's aim base, Smonk's jump land, Stealth's blind idle and invis equip, and the core rifle idle additive.

## Options

1. **Keep refusing (current).** No wrong animation is exported, but 18 recoverable clips are dropped. The manifest
   currently has no structured record of why.
2. **Export raw deltas.** Writes the additive tracks but does not declare the base. Consumers cannot tell whether the
   PSA is a delta or an absolute animation; CUE4Parse's ACL decode may use the skeleton reference pose rather than
   frame 0, so this can look plausible but be wrong.
3. **Compose against the self base frame (recommended).** Treat `ABPT_AnimFrame` + `RefPoseSeq == self` as a valid
   self-base additive: base = frame 0 of that sequence, delta = the rest. Blender uses it only with **Add on top**
   (`BasePath` = the same PSA, `BaseFraction=0`, `type=MeshRotation`). Unreal sets the imported sequence's
   `AdditiveAnimType`/`ABPT_AnimFrame`/self base and frame 0. This is faithful to the source semantics and avoids
   inventing a base pose.

## Recommendation

Use option 3, gated by a verification pass:

- Extend `AnimationExport` to accept self `ABPT_AnimFrame` clips and expose them as explicit self-base additives.
- Add a `SelfBase=true` flag to the manifest source and `Unsupported` entry only if frame 0 is unavailable/empty.
- Verify one short clip end to end before enabling the default UI path:
  - source frame 0 pose vs exported PSA frame 0;
  - Apply the PSA with `Add on top` on a known idle and compare bone matrices at several frames;
  - check an Unreal AnimSequence with self additive metadata after reload.
- If CUE4Parse's ACL decode composes against the skeleton reference instead of frame 0, add a dedicated compose pass
  (decode the raw tracks, subtract frame 0, re-add frame 0) rather than exporting an unlabelled delta.

## Implementation (experimental)

`AnimationExport.ExportPsa` now treats a self-base clip as `ABPT_LocalAnimFrame` for the converter. CUE4Parse's
`ABPT_LocalAnimFrame` path loads the sequence's own frame 0 as the reference and writes a **composed** animation; the
source `RefPoseType` is restored afterwards so the manifest keeps the original additive metadata. `ConfirmAdditive`
knows these clips are already composed and sends them as normal/Replace animations.

Validation so far:

```text
FP_Cashew_S0_4_Run (37 source frames, self-base)
  raw PSA      197,512 bytes  frame 0/10/30 all-bone hashes 4715b1e6 / 08d13dff / c454396d
  composed PSA 197,512 bytes  frame 0/10/30 all-bone hashes 89afa9da / cd2025e4 / f1be6f6c
  composed frame 0 R_Hand local X = 0.2743 (raw 0.0)

Blender: psaimport accepted the composed PSA; the action drives the 117-bone Cashew armature.
Unreal: scene FBX carried FP_Cashew_S0_4_Run_baked at 0.600 s / 0–36 frames; UE 5.8 imported it as a
        normal AnimSequence with 0 errors / 0 warnings (36 frames).
```

The composed clip has a real base offset and different motion samples, so the conversion is doing work. This is not yet
proven against an in-game reference: the next step is a side-by-side Blender render and an Unreal AnimSequence reload,
then either keep it as the default or fall back to the explicit `Unsupported` record. Until then the 18 clips are
marked **experimental** in the capability matrix.

The original 18 clips remain listed in `additive-invalid.txt`; they are now exportable through the composed path rather
than being refused. If the verification fails, revert to the refusal and add them to `Unsupported` with
`additive-self-base-not-yet-verified`.
