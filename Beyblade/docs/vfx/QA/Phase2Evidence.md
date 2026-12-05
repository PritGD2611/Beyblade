# Phase 2 verification — arena materials and themes

Date: 2026-12-03 (local). Branch: `feature/visual-vfx-upgrade`.

## Accepted candidate

- `Builds/WindowsVfxPhase2/BeybladeCombatSimulator.exe`
- Build GUID: `c78eb29eadf44cb98bda41a96f8947b0`; total size 128,631,391 bytes; duration 26.0206919 seconds; errors 0; warnings 0.
- EXE SHA-256: `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`
- Assembly-CSharp.dll SHA-256: `97289CE1BAF89052571768669118E66C218CE30AE96C9E4F901D051418C0DDC4`

## Current verification results

| Gate | Result |
|---|---|
| Native EditMode | 206 passed; 0 failed/skipped/inconclusive (7.181s) |
| Native PlayMode | 48 passed; 0 failed/skipped/inconclusive (12.280s) |
| Standalone visual QA, 1920×1080 | Exit 0; 913 assertions; 43 screenshot files |
| Runtime shader/error scan | No shader error or scanned exception signatures |
| Stadium mesh identity and venue | Existing tests pass; four venue mesh batches; no added colliders |
| Theme/ripple lifecycle | Three real stadiums, distinct palettes, source mesh/material isolation, four-slot cap, invalid input rejection, expiry, reduced-motion/replay/hide cleanup |

Native results: `QA/Native-20261203-003824/`; build report: `QA/Build-20261203-003907/status.txt`; standalone status and log: `QA/Phase2Visual1920/`. The local evidence is excluded from git except selected screenshots and this report. Terminal marker: `VISUAL_QA SUCCESS assertions=913 phase=visual capture file verification All assertions passed`.

Initial attempts were not counted as final passes: new shader metadata had a malformed 31-character GUID, corrected before import; the earlier imported-prop shader check required the stock URP name, updated to explicitly accept the actual supported Resources URP shader with its pipeline tag. Existing mesh, pivot, scale, bounds and identity checks remain unchanged. Initial theme captures showed overly solid emissive wall surfaces; the final shader has distinct dark-metal sections and narrower luminous channels. No existing asset GUID changed.

## Standalone match telemetry

| Match | Outcome | Simulated seconds | Mean frame ms | p95 frame ms | Mean substep µs |
|---|---|---:|---:|---:|---:|
| Career Easy | Player, SpinOut | 3.04 | 1.402 | 2.122 | 16.780 |
| Career Easy | Player, SpinOut | 22.70 | 1.490 | 2.192 | 5.645 |
| Career Normal | Player, SpinOut | 22.51 | 1.389 | 2.029 | 5.880 |
| Practice Normal | Player, SpinOut | 9.07 | 1.370 | 1.997 | 5.909 |

These are actual game-reported frame and simulation timings on this machine, not isolated GPU cost or a general hardware FPS guarantee. An authoritative impact at simulation time 0.2791667 s (impulse 0.07256331) was captured in the standalone suite. The three controlled theme captures use a 960×540 render target, fixed test poses and test-driven surface impact input; they are not claimed as recorded real collisions.

## Captures

- `screenshots/phase2-before/`: corresponding Phase 1 standalone battle and impact images.
- `screenshots/phase2-after/`: Phase 2 standalone battle, impact, inspection/replay and lab; three controlled theme captures (`theme-standard.png`, `theme-attack.png`, `theme-bank.png`).
- Normal battle screenshot inspected at full HD: new hex/radial pattern, lit rim and metallic environment visible, with existing HUD and markers retained. All three controlled themes inspected after refinement. The still-small top framing and large HUD are intentionally unchanged for later phases.

## Scope and remaining verification

No physics/AI/rules/stats/controls/progression/save/network protocol changes. No package additions. Existing phase 1 lighting/post remains. New shader animation uses stage-owned materials and four bounded ripples, no per-hit objects; shader is opaque with no added transparent passes. Four venue batches verified, not an isolated Frame Debugger draw-call measurement. Replay surface effects are static by design, while the prior replay behavior remains intact. Mobile/low-end/ultrawide tests, GPU profiling, independent-client online smoke and final dual-resolution acceptance are still outstanding; do not represent this phase as the complete visual release.
