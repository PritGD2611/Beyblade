# Phase 6 verification — camera and match cinematics

Date: 2026-12-03 (local). Branch: `feature/visual-vfx-upgrade`.

## Verified candidate

- `Builds/WindowsVfxPhase6/BeybladeCombatSimulator.exe`
- Build GUID `c5885ecda3b84c26b56815f9866349ee`; 128,772,815 bytes; 28.8949742 seconds; zero errors and warnings.
- EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`
- Assembly-CSharp.dll SHA-256 `150379220CEADA40AD4309F4A90302E3FFA88538B1CE50803678FBF9CE7BFD83`

## Actual verification

| Gate | Result |
|---|---|
| EditMode | 252/252; no failures, skips or inconclusive; 7.140 s |
| PlayMode | 61/61; no failures, skips or inconclusive; 13.227 s |
| Standalone visual regression, 1920×1080 | 965 assertions passed; exit 0; 50 PNGs |
| Runtime log scan | No matching shader errors or scanned exception signatures |
| Camera | Both top/marker envelopes across 16:9, 16:10, 21:9, 9:16 analytic/native projection tests; real Classic/Dynamic live comparison |
| Settings | Actual coordinator/HUD keyboard dispatch, focus retained after rebuild, both profile files unchanged, session-only mode |
| Finish | Actual Practice terminal winner/reason, bounded pieces/rings, reduced-motion and destruction cleanup |

Final native XML/status: `QA/Native-20261203-015607/`; build status: `QA/Build-20261203-015643/status.txt`; standalone status/log: `QA/Phase6Visual1920/`. Terminal marker: `VISUAL_QA SUCCESS assertions=965 phase=visual capture file verification All assertions passed`.

Earlier native run `Native-20261203-014626`: 250 pass/2 fail EditMode (portrait projection precision and EditMode disable/destruction assumptions), 59 pass PlayMode. Added a .005 normalized projection guard band and explicit resource release. `Native-20261203-014925` passed 252/59; the separate new settings source was absent from Unity's compiler response file. Added a real PlayMode pool destruction test; `Native-20261203-015139` passed 252/60. Explicit folder import did not include the new settings source, so consolidated its fixture into the already imported `MatchCinematicBannerTests.cs` and preserved the original new source and meta in local `QA/Phase6TestSourceArchive/`. No pre-existing asset GUID changed. `Native-20261203-015420` passed 252/60 and failed the newly included settings fixture due to missing AudioListener. Added a conditional fixture-owned listener; final run passed 252/61, with the settings case explicitly confirmed in XML. No tests disabled. Explicit PlayMode folder refresh request is available for future validation, with no generated cache edits.

## Actual match telemetry

| Match | Outcome | Simulated seconds | Mean frame ms | p95 frame ms | Mean substep µs |
|---|---|---:|---:|---:|---:|
| Career Easy | Player, SpinOut | 3.04 | 1.563 | 2.330 | 21.567 |
| Career Easy | Player, SpinOut | 22.70 | 1.584 | 2.176 | 5.356 |
| Career Normal | Player, SpinOut | 22.51 | 1.632 | 2.267 | 5.528 |
| Practice Normal | Player, SpinOut | 9.07 | 1.715 | 2.329 | 5.660 |

Actual D3D12 game-reported frame/solver timing on RTX 5060 Laptop GPU; not isolated GPU cost or a general FPS guarantee. Actual Practice impact at .2791667 s, impulse .07253531 N·s, capture age .03750002 s. Outcomes and durations match prior equivalent visual regressions. Controlled Power Surge captures remain explicitly preview events. Camera comparison captures are different moments of the same real running Practice match, not identical simulation poses. Changing modes did not stop the match or change time scale.

## Capture and implementation scope

`screenshots/phase6-before/` preserves the previous normal battle frame; `screenshots/phase6-after/` includes actual Classic and Dynamic captures, settings selector, launch, collision, terminal results, lab burst and Career battle/debrief. Direct inspection of the Classic/Dynamic pair at 125% high contrast shows larger tops in the Dynamic view, both within the open arena band. The actual Practice result screenshot shows the winner and finish reason banner above the menu without obscuring actions. The existing opaque result shell hides the arena celebration behind it; the terminal VFX lifecycle and authoritative binding pass tests, but a fully exposed victory shot remains a visual limitation to address in the UI pass. The existing Intro/Ready/GO uses actual phase/launch timing rather than inventing a countdown. No artificial slow-motion or hit-stop, no solver/control/stat/save/network changes. Replay retains deterministic existing framing and does not reconstruct live banners or celebration. Full offline release regression, independent-client online smoke, compact/ultrawide/portrait actual-render layout and low-end GPU profiling remain outstanding. Next: Phase 7 HUD/menu polish, including exposing victory visuals without blocking result controls.
