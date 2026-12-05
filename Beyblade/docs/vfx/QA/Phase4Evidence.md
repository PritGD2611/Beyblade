# Phase 4 verification — collision and impact effects

Date: 2026-12-03 (local). Branch: `feature/visual-vfx-upgrade`.

## Verified candidate

- `Builds/WindowsVfxPhase4/BeybladeCombatSimulator.exe`
- Build GUID `ad8128621a724e05982475bc03dd944d`; 128,717,935 bytes; duration 20.9229458 seconds; zero errors and warnings.
- EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`
- Assembly-CSharp.dll SHA-256 `A50006F02E2C949A9BDB2B3A85D8535892BEEEE77FFCD005B453482F0CD47482`

## Actual verification

| Gate | Result |
|---|---|
| EditMode | 227/227; no failures, skips or inconclusive; 11.993 s |
| PlayMode | 56/56; no failures, skips or inconclusive; 12.977 s |
| Standalone visual regression, 1920×1080 | 913 assertions passed; exit 0; 43 PNGs |
| Runtime log scan | No matching shader errors or scanned exception signatures |
| Impact tests | Three tiers, exact thresholds, audio event routing, invalid contacts, coalescing, fixed pool bounds, floor bounces, wall scatter, expiry and lifecycle cleanup |
| Camera and post | Capped punch, decay, cooldown, cancellation, reduced motion, replay and restored state |

Native status/XML: `QA/Native-20261203-010710/`; build report: `QA/Build-20261203-010824/status.txt`; standalone status/log: `QA/Phase4Visual1920/`. Terminal marker: `VISUAL_QA SUCCESS assertions=913 phase=visual capture file verification All assertions passed`.

Initial native run `Native-20261203-010527` passed 226 EditMode tests, failed one cleanup assertion, and passed all 56 PlayMode tests. The failed test expected Unity to invoke OnDestroy on a component that never entered PlayMode. Added explicit idempotent release shared by OnDestroy and authoring cleanup and a PlayMode assertion for actual destruction of pooled children. The corrected EditMode suite passed; the final runtime assembly and PlayMode suite compiled after the chromatic refinement. Initial chromatic separation was too conspicuous in heavy-hit review; target reduced from .28 to .12. No existing test was disabled. Initial controlled captures preserved separately under `QA/Phase4ImpactCaptures-Initial/`.

## Match telemetry

| Match | Outcome | Simulated seconds | Mean frame ms | p95 frame ms | Mean substep µs |
|---|---|---:|---:|---:|---:|
| Career Easy | Player, SpinOut | 3.04 | 1.603 | 2.727 | 23.617 |
| Career Easy | Player, SpinOut | 22.70 | 1.593 | 2.766 | 6.230 |
| Career Normal | Player, SpinOut | 22.51 | 1.413 | 2.137 | 5.827 |
| Practice Normal | Player, SpinOut | 9.07 | 1.404 | 2.091 | 6.500 |

Actual D3D12 frame/solver timing on RTX 5060 Laptop GPU, not isolated GPU costs or a hardware-wide guarantee. Real captured impact: t=0.2791667 s, impulse .0725337 N·s, capture age .03750002 s, slots 0/1. This is a medium-tier contact; the controlled heavy/wall captures deliberately use presentation test events and are not recorded real collisions. Match durations and outcomes match earlier equivalent regression scenarios.

## Visual captures and scope

`screenshots/phase4-before/` contains corresponding Phase 3 standalone frames; `screenshots/phase4-after/` contains the actual Phase 4 battle, impact, lab, inspection/replay and controlled tier variants. Four controlled 1280×720 captures use fixed test poses and injected light/medium/heavy/wall contacts; real match screenshots are full HD. Directly inspected heavy and wall captures after refinement and actual medium contact screenshot. The camera remains wide and HUD unchanged pending later phases. Floor shockwaves use additive shader rather than refraction. Existing synthesized audio uses original collision path; optional tier events are provided but not double-wired. Hit-stop is disabled to avoid simulation/input/network desync. No new gameplay stats, physics, rules, AI, profile format, catalog or network changes. No new packages. Mobile/low-end/ultrawide compatibility, isolated GPU profiling, full offline release and independent-client online smoke remain outstanding. Next: Phase 5 Power Surge cinematic.
