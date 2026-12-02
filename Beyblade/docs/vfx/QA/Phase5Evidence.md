# Phase 5 verification — Power Surge cosmetic cinematic

Date: 2026-12-03 (local). Branch: `feature/visual-vfx-upgrade`.

## Verified candidate

- `Builds/WindowsVfxPhase5Refined/BeybladeCombatSimulator.exe`
- Build GUID `14d3bc61096a4186a60d684fd991226b`; 128,750,079 bytes; duration 15.7246466 seconds; zero errors and warnings.
- EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`
- Assembly-CSharp.dll SHA-256 `2B2D5B854B6739E79B5374C47BFA20680E3D26EC14366D484ABFC4AA1B5EABE2`

## Actual verification

| Gate | Result |
|---|---|
| EditMode | 235/235; no failures, skips or inconclusive; 7.205 s |
| PlayMode | 57/57; no failures, skips or inconclusive; 13.124 s |
| Standalone visual regression, 1920×1080 | 941 assertions passed; exit 0; 47 PNGs |
| Runtime log scan | No matching shader errors or scanned exception signatures |
| Cinematic | Controlled actual player-rendered spotlight, pillar, Phoenix and Dragon; private camera, reused render target and return to live view verified |
| Native lifecycle | Original mesh identity, no colliders or rigidbodies, noninteractive overlay, pause/replay/hide/reduced-motion cancellation |

Final native status/XML: `QA/Native-20261203-013312/`; build status: `QA/Build-20261203-013348/status.txt`; standalone status/log: `QA/Phase5RefinedVisual1920/`. Terminal marker: `VISUAL_QA SUCCESS assertions=941 phase=visual capture file verification All assertions passed`.

Initial native run `Native-20261203-012324` passed 235 EditMode, failed two PlayMode cases because Unity prohibits constructing a MaterialPropertyBlock in a MonoBehaviour field initializer. Moved creation to explicit initialization; `Native-20261203-012427` then passed all 235/57. Visual inspection prompted column collapse before reveal, larger silhouettes, then reduced scale/wider framing and additional elemental orbit ribbons to avoid clipped wing tips. `Native-20261203-012653` and `Native-20261203-012901` passed 235/57. Initial Windows candidate `WindowsVfxPhase5` (GUID `4d8abbe4b11c45dabc45b8f405ea6b55`, assembly SHA-256 `7D3E89D08E905B34F20E163EA2D639F8301277C918A705CBE015A147CD5670FA`) passed 941 standalone assertions, but the 125% HUD screenshot showed overlay overlap. Reduced inset height, reserved status/control bands, and clipped speed lines to the viewport; final native and standalone gates passed. Initial/refinement captures and prior candidate remain preserved separately. No existing tests disabled.

## Actual match telemetry

| Match | Outcome | Simulated seconds | Mean frame ms | p95 frame ms | Mean substep µs |
|---|---|---:|---:|---:|---:|
| Career Easy | Player, SpinOut | 3.04 | 1.421 | 2.094 | 21.325 |
| Career Easy | Player, SpinOut | 22.70 | 1.432 | 2.115 | 5.571 |
| Career Normal | Player, SpinOut | 22.51 | 1.400 | 2.045 | 5.771 |
| Practice Normal | Player, SpinOut | 9.07 | 1.440 | 2.064 | 5.833 |

Actual D3D12 frame/solver timing on RTX 5060 Laptop GPU; not isolated cinematic GPU cost or a general hardware FPS guarantee. Real Practice impact at 0.2791667 s, impulse .07255097 N·s, capture age .03750002 s. The four standalone cinematic captures are explicitly controlled visual previews after that real collision, not automatic threshold-trigger evidence or fabricated special-attack outcomes. The QA clock advances only the cinematic for repeatable screenshots; the actual simulation continues at its existing time scale. Match outcomes and durations match previous equivalent visual regressions.

## Capture and implementation scope

`screenshots/phase5-before/` retains the Phase 4 normal battle baseline. `screenshots/phase5-after/` contains final full-HD controlled cinematic screenshots and actual normal match captures, plus seven native captures (private 960×540 target and Editor overlay). Directly inspected the final standalone Phoenix at 125% high contrast: no overlap with the critical status or steering bands; central live arena is temporarily covered by the noninteractive, skippable inset. The spirit art is original procedural layered geometry, not a copied character or production-quality animated creature model. Audio hooks are exposed but no special audio assets attached. Low detail reduces active ribbons and post weight, suppresses flash/speed lines, retains the same target resolution. No full-screen white-out, radial blur, actual slowdown or reconstruction of Surge in replay. No gameplay, solver, balance, AI, controls, save format, progression or protocol changes. Full-duration natural strong-impact standalone trigger frequency, compact/mobile/ultrawide layout, isolated GPU/GC profiling, full offline release and independent-client online smoke remain outstanding. The worker-transfer service rejected wake requests during handoff; implementation was done directly by the lead. Next: Phase 6 camera/composition.
