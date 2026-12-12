# Ascent sublevel tree measurement

This document records the exact Ascent level hierarchy and per-sublevel component counts from the existing
`worldprobe` diagnostic. It is the reference fixture for the map inspector (R-10/R-27).

Documentation-only; no source code was changed.

## Persistent world

```text
Ascent
  path:      /Game/Maps/Ascent/Ascent.Ascent
  actors:    68
  sublevels: 43
```

The persistent world has 68 actors and 43 sublevels. The 43 sublevels include art, gameplay, audio, lighting,
navmesh, volumes, cameras, mode variants and one shared `AuxiliaryZones` level.

## Per-sublevel counts

Columns: actors, static mesh components, instanced-static-mesh components, instances, skeletal mesh components,
lights.

| Sublevel | Actors | Static | ISM comps | Instances | Skeletal | Lights |
|---|---:|---:|---:|---:|---:|---:|
| Ascent_Greybox | 387 | 383 | 0 | 0 | 0 | 0 |
| Ascent_Gameplay | 144 | 48 | 0 | 0 | 0 | 0 |
| Ascent_Gameplay_Dynamic | 11 | 2 | 0 | 0 | 2 | 0 |
| Ascent_Volumes | 9 | 0 | 0 | 0 | 0 | 0 |
| Ascent_NavMesh | 191 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Art_Env_VFX | 297 | 203 | 0 | 0 | 0 | 0 |
| Ascent_Lighting | 212 | 39 | 1 | 4 | 0 | 147 |
| Ascent_LightingBlockers | 6 | 4 | 0 | 0 | 0 | 0 |
| Ascent_Audio | 2 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Art_A | 260 | 122 | 85 | 298 | 0 | 0 |
| Ascent_Art_B | 358 | 155 | 105 | 404 | 0 | 0 |
| Ascent_Art_Atk | 669 | 287 | 259 | 1095 | 0 | 0 |
| Ascent_Art_AtkPathA | 436 | 249 | 158 | 612 | 0 | 1 |
| Ascent_Art_AtkPathB | 571 | 313 | 163 | 539 | 0 | 0 |
| Ascent_Art_Def | 101 | 28 | 43 | 177 | 0 | 0 |
| Ascent_Art_DefPathA | 372 | 164 | 193 | 714 | 0 | 0 |
| Ascent_Art_Mid | 448 | 213 | 146 | 555 | 0 | 0 |
| Ascent_Art_APathMid | 114 | 34 | 57 | 269 | 0 | 0 |
| Ascent_Art_VistaDef | 207 | 107 | 86 | 314 | 0 | 0 |
| Ascent_Art_VistaB | 92 | 63 | 25 | 80 | 0 | 0 |
| Ascent_Profiling | 117 | 0 | 0 | 0 | 9 | 0 |
| Ascent_Art_VistaAtk | 323 | 152 | 158 | 591 | 0 | 0 |
| Ascent_GreyboxChanges | 2 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Art_Vista | 53 | 33 | 15 | 54 | 0 | 0 |
| Ascent_Art_VistaA | 46 | 25 | 19 | 127 | 0 | 0 |
| Ascent_Art_DefPathB | 301 | 162 | 100 | 303 | 0 | 0 |
| Ascent_Audio_Spatial | 191 | 0 | 0 | 0 | 0 | 0 |
| Ascent_BVPawn | 616 | 39 | 0 | 0 | 0 | 0 |
| Ascent_BVProjectile | 80 | 1 | 0 | 0 | 0 | 0 |
| Ascent_Callout_Volumes | 24 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Mode_BombMode | 8 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Mode_SiteRush | 49 | 0 | 0 | 0 | 0 | 0 |
| Ascent_KillVolumes | 31 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Mode_QuickSpike | 10 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Mode_FFA | 68 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Camera | 5 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Mode_Alt8 | 18 | 0 | 0 | 0 | 0 | 0 |
| Ascent_TeamSpawnPoints | 11 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Art_Birthday | 1 | 0 | 0 | 0 | 0 | 0 |
| AuxiliaryZones | 9 | 0 | 0 | 0 | 0 | 0 |
| Ascent_Art_Activations | 4 | 3 | 0 | 0 | 0 | 0 |
| Ascent_Lanes | 4 | 0 | 0 | 0 | 0 | 0 |
| Ascent_FortCollins | 7 | 0 | 0 | 0 | 0 | 0 |

## Totals and reconciliation

| Metric | Sum of sublevel rows | Deduped full-map run (prior) |
|---|---:|---:|
| Actor entries | **6,933** | 3,965 unique actors |
| Static mesh components | 2,829 | 2,203 |
| ISM components | 1,613 | 1,612 |
| Instances | **6,136** | **6,136** |
| Skeletal mesh components | 11 | 2 |
| Lights | **148** | **148** |

The instance and light counts match the prior full-map run exactly. Actor/static/skeletal sums are higher because the
sublevel rows include shared/duplicate actor entries and the `AuxiliaryZones` shared level; the deduped full-map run
is the authoritative unique-actor count.

## What this proves

- The 43-sublevel claim is exact and now enumerated by name.
- Ascent_Lighting alone has **147 of the 148 lights**; the remaining light is in `Ascent_Art_AtkPathA`.
- **Ascent_Art_Atk** is the heaviest art sublevel: 669 actors, 287 static components, 259 ISM components and 1,095
  instances.
- **Ascent_BVPawn** (616 actors) and **Ascent_NavMesh** (191 actors) are gameplay/navigation levels, not visible art;
  a map exporter must classify rather than blindly render them.
- 8 mode/volume/team-spawn levels have 0 renderable components; they are metadata/structure, not geometry.
- `Ascent_Profiling` has 9 skeletal components but no static/ISM; this is a test/profiling level and should be
  excluded from normal user export.
- `Ascent_Art_Birthday` has 1 actor; it is an event variant, not part of the base map.

## UI requirements from this fixture

The map inspector should show:

- persistent world: 68 actors, 43 sublevels;
- per-sublevel: actor/static/ISM/instance/skeletal/light counts;
- classification: art / gameplay / audio / lighting / navmesh / volumes / camera / mode / shared / test;
- a checkbox to include/exclude each sublevel;
- a warning for mode/variant/event/test levels;
- a total estimate (actors, static meshes, instances, lights, files, GB) before export;
- the deduped unique count separately from the sum of sublevel entries.

Acceptance:

- Ascent shows 43 sublevels and the counts above.
- `Ascent_Lighting` shows 147 lights, `Ascent_Art_Atk` shows 1,095 instances.
- Excluding `Ascent_BVPawn`/`Ascent_NavMesh`/`Ascent_Profiling`/mode levels does not remove art geometry.
- The inspector explains the 6,933 vs 3,965 actor difference (shared/duplicate entries).

## Reproduction

```powershell
GoldExport.exe worldprobe "/Game/Maps/Ascent/Ascent"
```

Output: `%TEMP%\opencode\gold-export\worldprobe-ascent.txt`.

## Caveats

- `worldprobe` counts component entries, not rendered triangles/materials.
- The deduped full-map run is prior evidence, not re-run on the latest HEAD.
- Mode/event levels are source content; excluding them is a UI/export policy, not a source deletion.
