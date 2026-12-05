# Phase 3 verification — top materials and spin effects

Date: 2026-12-03 (local). Branch: `feature/visual-vfx-upgrade`.

## Candidate identity

- `Builds/WindowsVfxPhase3/BeybladeCombatSimulator.exe`
- Build GUID: `dae40676d8564be297c99f43f81c98fc`; 128,686,111 bytes; 55.1634599 seconds; zero errors/warnings.
- EXE SHA-256: `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`
- Assembly-CSharp.dll SHA-256: `480C9275E36C3604478DD4556D2770B10B073208645AE2F1DF1A0F84070DF0F8`

## Verification

| Gate | Actual result |
|---|---|
| EditMode | 214/214, zero fail/skip/inconclusive, 12.687 s |
| PlayMode | 52/52, zero fail/skip/inconclusive, 12.693 s |
| Windows standalone visual QA, 1920×1080 | 913/913, exit 0, 43 PNG captures |
| Error scan | No matching runtime exception or shader error signatures |
| Stage material cleanup | Source colors/material slots preserved, stage copies released |
| Motion | Signed rotation, actual sampled paths, bounded trace lengths, expiry and seek cleanup |
| Contact/identity | Grounded scrape counter, no repeated snapshot emission, capped particles, role-specific chevrons, accessibility lifecycle |

Final native XML/status: `QA/Native-20261203-005046/`. Build status: `QA/Build-20261203-005135/status.txt`. Standalone status/log: `QA/Phase3Visual1920/`. Terminal marker: `VISUAL_QA SUCCESS assertions=913 phase=visual capture file verification All assertions passed`.

Initial native run `Native-20261203-004801` had one color-equality failure and five existing keyboard-related failures; none are counted as final passes. A float tolerance of 0.00001 accounts for the material color round trip without permitting a meaningful color change. The second run `Native-20261203-004914` passed all 52 PlayMode tests after refocusing Unity, but the EditMode cleanup test failed because Unity does not guarantee OnDestroy for a never-played component. Added explicit idempotent cleanup shared by authoring and runtime destruction and a PlayMode test verifying actual material release/restoration. Final full suite passed. No existing keyboard tests were weakened or modified. The exact cause of the first keyboard failures was not established beyond the successful focused rerun.

## Match telemetry (actual standalone)

| Match | Outcome | Simulation seconds | Mean frame ms | p95 frame ms | Mean substep µs |
|---|---|---:|---:|---:|---:|
| Career Easy | Player, SpinOut | 3.04 | 1.548 | 2.323 | 17.126 |
| Career Easy | Player, SpinOut | 22.70 | 1.400 | 1.992 | 5.071 |
| Career Normal | Player, SpinOut | 22.51 | 1.464 | 2.173 | 5.661 |
| Practice Normal | Player, SpinOut | 9.07 | 1.841 | 3.740 | 6.299 |

RTX 5060 Laptop GPU, D3D12, 1920×1080. Frame timing is game-reported, not isolated GPU cost or a hardware-wide FPS guarantee. An authoritative impact at 0.2791667 s with impulse 0.07256304 N·s was captured. Match durations and outcomes match the Phase 2 QA scenarios; launch timing has normal small variation. No game outcomes fabricated.

## Visual evidence and limitations

`screenshots/phase3-before/` contains corresponding Phase 2 captures. `screenshots/phase3-after/` contains actual standalone battle, contact, lab and inspection/replay frames, and `spin-and-fatigue.png` is a controlled PlayMode capture (1280×720, test-supplied poses, not a recorded match). Directly inspected battle/impact frames show colored inlays, team chevrons, and spin/path ribbons. Replay retains static material/marker presentation, without reconstructing historical trails or scrape sparks. At close overlap, a floating chevron may visually approach the other top; original ground rings remain distinct. Camera framing and HUD are unchanged for later phases.

No new packages, copyrighted art, physics/rules/stats/AI/save/network protocol modifications. Five new presentation-only direction calls copy existing directions in offline, lab, online and replay paths. Material fallback retains unsupported source shaders. Fixed pool sizes: 40 transient ribbons + 12 spin ribbons, 25 samples per history, 24 total scrape particles, two marker meshes. Full quality selector, debug controls, mid-range hardware profiling, compact resolution and independent-client live online verification remain outstanding. No isolated GPU/draw-call/GC benchmark was run. Next: Phase 4 impact effects.
