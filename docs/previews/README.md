# ValorantPorting preview set (2026-12-11)

`contact_sheet.png` is the labeled overview of the current preview set; `agent_matrix_contact_sheet.png` is the
120-image all-agent matrix (FP/TP idle + reload for every registered agent). The full-resolution PNGs and
`manifest.json` are in `F:\tests\ValorantPorting_Previews_20261211\`.

The set covers 17 rendered cases:

- default Vandal (Tejo FP idle/reload);
- Hellfire Gold v3, Hellfire v1/Level 2 (Jett FP);
- Phantom Hellfire v3 (Raze FP);
- Spectre Acrylic v3, Ares Alien Level 1, Judge Cyberknight v3 (Tejo FP);
- Sheriff Antares v3 (KAY/O FP);
- Operator Dragon (Tejo FP);
- Jett Vandal Gold TP idle and Tejo default Vandal TP reload;
- Jett Vandal Gold FP walk, FP crouch-in and TP crouch-walk;
- Tejo Judge TP jump.

FP images use the Kingdom Archives reference-viewer camera (`Reference viewer (1P)`, 43.383° vertical on the
`Camera` bone). TP images use a separate three-quarter bot camera. The scenes are the headless app exports under
`%TEMP%\opencode\gold-export\matrix` and the default-Vandal fixture.

Phase evidence beside the images: `phase2-trigger-mesh-pass.json` (surface contact 11.77–29.79 mm) and the
Phase 3 material-slot JSONs (`default`, `gold_v3`, `v1_level2`, `phantom_v3`, `acrylic_v3`, `ares_l1`).
