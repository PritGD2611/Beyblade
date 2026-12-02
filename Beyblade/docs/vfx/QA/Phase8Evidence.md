# Phase 8 verification — scalable VFX and developer testbed

Date: 2026-12-03 (local). Branch: `feature/visual-vfx-upgrade`.

## Candidate identity

- `Builds/WindowsVfxPhase8/BeybladeCombatSimulator.exe`
- Build GUID `80c84796e1384971b24f925ad1acf5c7`; 128,842,739 bytes; 21.3133126 seconds; zero build errors/warnings.
- EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`
- Assembly-CSharp.dll SHA-256 `710063FE1742FC3B98BD06580BD9E021F973DF98762979468252D792CE5B1492`

## Release gates

| Gate | Actual result |
|---|---|
| EditMode | 262/262 passed; zero fail, skip or inconclusive; 13.606s |
| PlayMode | 74/74 passed; zero fail, skip or inconclusive; 13.662s |
| Build | Success; zero errors/warnings |
| Visual 1920×1080 | 1,117 assertions; 66 screenshots; exit 0 |
| Visual 1000×600 | 1,117 assertions; 66 screenshots; exit 0 |
| Runtime visual log scans | No matching shader errors or scanned exception signatures |
| Full offline regression | 3,145 assertions, 30 actual matches, 25 screenshots, exit 0 |
| Independent disk integrity | Passed both visual archives and offline archive |
| Independent-client online | Fresh-room retry passed, exit 0; independent six-role validator PASS. Initial reconnect failure retained. |

Raw local evidence: `QA/Native-20261203-024626/`, `QA/Build-20261203-024717/status.txt`, `QA/Phase8Visual1920/`, `QA/Phase8Visual1000/`. Both visual suites emitted `VISUAL_QA SUCCESS assertions=1117 phase=visual capture file verification All assertions passed`. First native run `Native-20261203-024436` had 262 EditMode passes and 73 PlayMode passes/one failure: the new testbed fixture sampled a generic menu before its canvas settled. Corrected the fixture to measure settled layout and added explicit close cleanup; final native rerun passed all tests. No pre-existing test disabled.

## Actual testbed profiling

RTX 5060 Laptop GPU, D3D12, same testbed scene at each quality tier. Short whole-frame samples, not GPU-only timing. GC allocation recorder unavailable; no zero-allocation claim.

| Resolution | Tier | Frames | Mean ms | p95 ms | Mean draw calls | Mean SetPass calls |
|---|---|---:|---:|---:|---:|---:|
| 1920×1080 | Low | 1033 | .969 | 1.545 | 125.8 | 23.1 |
| 1920×1080 | Medium | 892 | 1.122 | 1.664 | 148.5 | 42.9 |
| 1920×1080 | High | 865 | 1.157 | 1.686 | 150.6 | 42.8 |
| 1920×1080 | Ultra | 864 | 1.158 | 1.695 | 150.5 | 42.8 |
| 1000×600 | Low | 1126 | .889 | 1.409 | 128.0 | 23.1 |
| 1000×600 | Medium | 970 | 1.031 | 1.534 | 150.6 | 42.9 |
| 1000×600 | High | 936 | 1.069 | 1.551 | 152.6 | 42.8 |
| 1000×600 | Ultra | 924 | 1.083 | 1.509 | 152.8 | 42.8 |

At 1080p Low reduced mean whole-frame time by 16.2%, draw calls by 16.5% and SetPass calls by 46.0% against High in this controlled sample. High retains the Phase 7 baseline budgets; Ultra raises selected sampling/particle caps rather than all capacities. The original planning table was provisional; the actual implemented per-effect budgets in `VFX_GUIDE.md` supersede it. Incremental GPU budget targets were not measured. No universal 60 FPS or weak-GPU guarantee.

## Actual match telemetry

| Scenario | Simulation seconds | Mean frame ms (1920 / 1000) | p95 frame ms (1920 / 1000) |
|---|---:|---:|---:|
| Career Easy | 3.04 | 1.425 / 1.108 | 2.086 / 1.667 |
| Career Easy | 22.70 | 1.358 / .994 | 2.002 / 1.470 |
| Career Normal | 22.51 | 1.344 / 1.099 | 1.990 / 1.622 |
| Practice Normal | 9.07 | 1.393 / 1.116 | 1.987 / 1.646 |

All eight actual matches ended with player SpinOut wins, matching earlier equivalent visual scenarios. Actual Practice impact at t=.2791667s, impulse .07254773/.07254924 N·s, age .03750002s. These are actual match outcomes; the separate developer testbed uses labelled presentation samples and never grants rewards or records matches.

## Full offline release regression

`QA/Phase8Offline/Status.json` records the identical executable/assembly hashes, exit 0, and `OFFLINE_QA SUCCESS assertions=3145 phase=eighth-pass encounters and lab persistence All assertions passed`. Actual coverage: 30 completed matches, 25 PNGs, six titles, migration, practice/rematch, real input/AI, Career and encounters, lab, purchases, accessibility, replay and reload. The existing read-only `Validate-CareerArchiveIntegrity.ps1` returned PASS for the final offline archive: 64 unique ledger transactions, 26 processed match IDs, six titles, five achievements and 20 retained replays with 3,428 frames. The same validator returned PASS for both independent visual roots (four replays and 580 frames each). Raw audit reports are retained locally as `ArchiveIntegrity.json` in `QA/Phase8Offline/` and `QA/Phase8Visual1920/`. A direct invocation was blocked by Windows script policy; the successful invocation used a per-process ExecutionPolicy Bypass as in the existing QA wrapper, without changing machine policy.

`Validate-PrestigeOfflineEvidence.ps1` independently returned PASS, reconciling 3,145 assertions and 30 matches against the disk archive. Retained as `QA/Phase8Offline/IndependentValidation.json`.

## Independent-client online attempt

`QA/Phase8Online/Status.json` records the same build hashes and FailedOrIncomplete. The initial attempt reached catalog and protocol refusal, compatible admission, third-peer refusal, launch timeout and leave recovery, two completed replicated matches, control expiry and the host clearing the abandoned round without a winner. The guest's subsequent ReconnectAsync failed with Photon GameNotFound (32758) in the connected Asia region. The wrapper exited 1; no successful terminal marker was produced. This failure is preserved, not classified as a successful release gate.

The unchanged binary passed the fresh-room rerun in `QA/Phase8OnlineRetry/` with actual wrapper exit 0 and `BCS_SMOKE ORCHESTRATOR PASSED`. Catalog/protocol refusal, capacity, timeout/leave/reset, replicated matches, bounded controls, disconnect/rejoin, host loss and replay playback completed. `Validate-PrestigeOnlineEvidence.ps1` independently returned PASS: six distinct role roots; no offline ownership grants or local rewards; two host replays (403 and 601 frames), two playback copies and zero guest/probe archives. The initial reconnect error did not reproduce on this retry; its root cause is unproven. No networking code or test was altered between attempts. Evidence: `QA/Phase8OnlineRetry/Status.json`, role logs and `IndependentValidation.json`. This verifies the executed independent-process Photon scenario, not cross-machine latency or universal reconnect reliability.

## Implementation and inspection

- `VfxQualitySettings` supplies independent session-local budgets and post preference; effects use bounded pools/meshes. No package or existing save schema changes. Preview RT backing storage is resized only when tier dimensions or MSAA change.
- `CombatGame.VfxTestbed` and `GameHud.VfxTestbed` provide a runtime testbed equivalent, not a duplicate Unity scene. Effect requests enter restricted presentation hooks, separate from the authoritative impact stream. Return restores camera, quality and post preference. Controlled preview requests do not create a simulation or result.
- `VisualPrestigeRegression` exercises the real settings and testbed menu actions at both resolutions; its build wrapper adds `-vfxTestbed` only for visual mode. Tests confirm no profile, replay or simulation-time writes from the testbed.
- Directly inspected full-HD testbed High, Phoenix reveal, compact Low and full-HD Career battle. The repaired HUD now displays both stability/stress labels in the previously affected launch capture. The Surge inset overlaps part of the testbed action panel while active; it can be dismissed and the pinned Return remains available. Low's displayed post preference may be On while effective private post-processing is forced off.
- Archived selected actual PNGs: `screenshots/phase8-after-1920/`, `screenshots/phase8-after-1000/`, and Phase 7 matching full-HD baseline `screenshots/phase8-before/`. Complete 132 original captures remain in local visual QA directories.

## Review commands

Normal game: run `Builds/WindowsVfxPhase8/BeybladeCombatSimulator.exe`; Settings → VFX quality selects the tier. To review every effect in the release candidate, launch from PowerShell in the project directory:

```powershell
& '.\Builds\WindowsVfxPhase8\BeybladeCombatSimulator.exe' -vfxTestbed
```

Then Settings → VFX quality → VFX testbed. Editor/development builds expose the same entry without the flag. Choose light/medium/heavy impact, wall hit, sparks, any of three spirits, burst, KO, victory, tier/post/camera controls. Escape or Return exits.

## Remaining limitations

No independent GPU timer, low-end GPU run, GC counter or verified SRP batching/instancing result. Actual 16:10, ultrawide and portrait pixel captures remain unverified (earlier native camera geometry tests are not pixel tests). Natural strong-contact cinematic trigger frequency was not measured; controlled previews are clearly identified. Reflections, spirits and blur-like lighting are original procedural approximations, not copied art or ray tracing; full-screen radial blur and hit-stop are deliberately absent. Presentation-only audio uses the existing path or optional hooks. Missing original local reference JPEGs are documented in PROJECT_NOTES. Final release gates are reported separately above and must not be inferred from earlier builds.
