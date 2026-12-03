# Multi-Bey acceptance report

Status: **PASS — all ten PROMPT.md acceptance criteria verified within the stated automated and measured scope; Final2 is the final Windows candidate**. Baseline commit `27766a8` (WindowsVfxPhase8). A test written or a feature implemented does not mark a criterion passed. Evidence below is tied to the named candidate; subsequent changes need a new build and affected regression gates.

| PROMPT.md criterion | Status | Required evidence |
|---|---|---|
| [x] Configurable 6,000–8,000 launch RPM for all types | Native + standalone launch passed | Type-specific modular mapping tests and actual 2/4/8 player/AI launch snapshots; readable HUD captures |
| [x] Average 1v1 duration 90–180 s; calm Attack 120–180 s, Stamina 180–300 s | Native passed | Four trials mean 124.13 s; isolated Attack 154.50 s and Stamina 254.00 s; Integrated2 measurements and Integrated3 passing suite |
| [x] Attack knockback and clean-hit RPM advantage | Native passed | `BattleContactSolverTests` and `MultiBeyImpactRuntimeTests.AttackKnocksStaminaFartherThanReverseAndLosesLessRpmOnCleanHit` passed; subjective feel remains manual |
| [x] Defense/Stamina/Balance roles | Native passed | Type-specific launch and endurance fixtures, defense absorption/reflection and matched contact tests passed |
| [x] Normal 2–8, default 4 | Native and Final1 standalone passed | 21 actual original/rematch/changed-arena matches across 2–8; Final1 1080p actual 2/4/8 and changed arena/rematch completed. |
| [x] Career 4+ with placement rewards and preserved saves | Native and Final1 standalone passed | Actual Rookie 4/4/4 and strict Masters 6/7/8 titles, ordinary tier-five 8-slot match, real controlled KO award, migration/backup/replay/duplicate rejection. |
| [x] Online configurable 2–8; host start, join/leave and authority | Indexed matrix, Final1 partial and Final2 continuous recovery passed | Real independent 2/4/8 completion, four-slot departure, partial eight-capacity room, complete Prestige rematch, recovery and all three replays. Fresh Final2 orchestrator exit 0; prior failed runs retained. |
| [x] Eight-top stable frame rate before/after | Measured on test hardware | Final1 1080p isolated 2/4/8 early live samples; eight-top 611.19 FPS / 2.764 ms p95 with all eight alive, plus 30s sample. Checkpoint 1000×600 and historical two-top reference retained separately. |
| [x] HUD, camera and elimination feedback for N=2–8 | Native + both graphical resolutions | Live 2/4/8 captures, per-slot telemetry, group/follow framing, real spectator transitions and 125% high-contrast/reduced-motion captures. Native tests cover all counts, scaled roster and bounded labels. |
| [x] No regressions, tests pass, changelog | Passed | Final2 408/408 native, zero build warnings/errors, both Final1 graphical runs 362/362 and disk audits, independent 2/4/8 plus partial online, fresh Final2 continuous recovery exit 0; tuning changelog and manual checklist complete. |

## Historical baseline (not a candidate gate)

Source: `docs/vfx/QA/Phase8Evidence.md`, build GUID `80c84796e1384971b24f925ad1acf5c7`, managed assembly SHA-256 `710063FE1742FC3B98BD06580BD9E021F973DF98762968252D792CE5B1492`. RTX 5060 Laptop GPU, D3D12. Native 262/262 EditMode and 74/74 PlayMode; 3,145 offline assertions, 30 matches, 25 screenshots; independent online fresh-room retry passed (initial reconnect failure retained).

| Actual two-top scenario | Sim seconds | Mean frame ms 1080p / 1000×600 | p95 frame ms 1080p / 1000×600 |
|---|---:|---:|---:|
| Career Easy | 3.04 | 1.425 / 1.108 | 2.086 / 1.667 |
| Career Easy | 22.70 | 1.358 / .994 | 2.002 / 1.470 |
| Career Normal | 22.51 | 1.344 / 1.099 | 1.990 / 1.622 |
| Practice Normal | 9.07 | 1.393 / 1.116 | 1.987 / 1.646 |

These imply roughly 702–744 FPS at 1080p and 896–1,006 FPS at 1000×600 for these uncapped whole-frame samples. The historical match conditions and durations differ from the candidate; there is no historical four- or eight-top test. A valid new comparison includes a within-candidate two-top run and reports its conditions, rather than inventing eight-top baseline FPS. GC recorder availability was unverified in Phase 8.

## Candidate evidence record (fill after execution)

### Intermediate native checkpoint (not release acceptance)

- Existing Unity Editor compiled the intermediate indexed offline implementation successfully; release-flavoured Roslyn runtime compile also exited 0. This checkpoint predates final contact and networking integration.
- EditMode: 281/295 passed, 14 failed, zero skipped/inconclusive, 59.18 seconds. Raw diagnostics: `docs/multi-bey/QA/Native-Intermediate/failures.txt`.
- Failures cover historical career outcome fixtures, one bot trial with no contacts, protocol-4 digest, archive array equality, and legacy VFX normalization expectations. Preserve these results and rerun after integrated corrections; none of the acceptance boxes above is promoted solely on this checkpoint.

### Integrated checkpoint 1 (before follow-up fixes)

- EditMode: 299/312 passed, 13 failed, zero skipped/inconclusive, 49.04 seconds. Raw diagnostics: `docs/multi-bey/QA/Native-Integrated1/failures.txt`.
- Fixed after this run: full collision response fields in replay events; finite/range validation of added state fields; active rebound energy extraction capped per rotor; predictive AI interception and threat-based avoidance; protocol-4 digest explicitly retains historical 60s timeout while protocol 5 hashes current tuning; HUD displays authoritative telemetry when available. Release-flavoured runtime compile exited 0 after these changes.
- A broad editor calibration search exceeded the 180-second command timeout and returned no results. Do not use it as outcome evidence. The subsequent native rerun must be evaluated separately; historical Career outcomes are not assumed to survive changes to AI and contact mechanics.

### Integrated checkpoint 2

- EditMode: 314/320 passed, six Career fixture failures, no skips, 76.035s. Native XML and diagnostics: `docs/multi-bey/QA/Native-Integrated2/`.
- Four predeclared bot duels: 116.24s / 63 contacts; 115.29s / 29; 138.85s / 29; 126.13s / 31. Mean 124.13s (target 90–180). Calm Attack 154.50s; Stamina 254.00s, no wall/top contacts. 30s steering leaves 5350.07 RPM and spent .665853 J. The 2/4/8-body 300s deterministic soak passes; actual 4-slot match 137.53s winner slot 2, 8-slot match 163.55s winner slot 6. These are native simulation measurements, not standalone frame timings.
- PlayMode: 76/78 passed in 14.983s, including the new impact displacement test. Two legacy audio fixtures still expect pitch 1 at 900 RPM; `docs/multi-bey/QA/Native-Play1/PlayMode.xml`.
- Measured Rift inputs reversed their outcomes: the old neutral Zephyr/needle loss actually wins in 210.496s with 2035.19 RPM and no bonus; old Ember/flat win actually loses in 156.475s. Swap only these fixed test inputs, preserving the genuine loss and low-quality nonqualification requirements. Calibration files retain all measurements.
- Subsequent scoped authored-content change: new Endurance Cup Long game and Vortex Reserve rival tip changed from needle to ball, retaining actual endurance blade/core, arena, difficulty, objectives and reward values. Long game 0/16 standard and 0/32 anchor sampled historical strategies, Vortex 16/32 anchor wins but no six-quality objective clear. These bounded searches do not prove all legal strategies impossible; the new authored mobile rivals preserve the endurance challenge while reducing the structural passive-reserve advantage. Existing tournament run snapshots are retained. Candidate needs full native and standalone confirmation.

### Integrated checkpoint 3

- Full native combined run: **398/398 passed (320 EditMode, 78 PlayMode)**, zero failed, skipped or inconclusive, 79.73s. Evidence: `docs/multi-bey/QA/Native-Integrated3/status.txt`, `all-results.txt`, `PlayMode.xml`. Integrated2 retains the earlier measured EditMode XML; the editor overwrites the raw XML with the last PlayMode run in combined mode.
- Fixed the two historical audio fixtures to use the new RPM scale, retaining their original pitch and variant assertions. The scoped Career rival changes and measured Rift fixture swap pass the full suite.
- Rebaked the Fusion network prefab for protocol 5. Added a focused standalone QA route for comparable 2/4/8 Normal frame samples, per-slot initial RPM, HUD, camera, replay/archive, Career placement, and disk reload checks. The release-flavoured runtime compiler and Editor script compilation both succeeded after adding that route.

- Source commits: `fa3bc0e` (implementation) and `5fd722f` (tests and standalone wrappers). Windows candidate `Builds/WindowsMultiBeyCandidate/BeybladeCombatSimulator.exe`; build `build_776ebc659761`, 128,908,451 bytes, 55.815 seconds, zero build warnings/errors. EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`; managed assembly SHA-256 `842C6F8DBA8FFE70CF49248BA7BC9B21BC4D5D2627051F31183FE0CE600F5768`. Full build report `docs/multi-bey/QA/BuildCandidate.txt`.
- Standalone candidate `Standalone1000`: actual Normal count cycle 2–8 and high-quality launch. Completed two-body (139.13s, winner slot 1, 70 contacts) and four-body (146.88s, winner slot 1, 476 contacts) matches, archive reload, indexed measured report, reward and replay seek checks. Eight-body match entered and all eight launch snapshots passed. Telemetry and follow/group camera actions verified at all three counts. Independent disk audit of the two completed matches passed (ledger, profile backup, ownership, archive checksums, terminal states and indexed placements). Eight-body and Career terminal results pending at this checkpoint.

| Comparable early live sample (first 10 simulation seconds, 1000×600, same arena/loadout/Normal difficulty) | 2 | 4 | 8 |
|---|---:|---:|---:|
| Mean FPS (uncapped, RTX 5060 Laptop GPU, D3D12) | 1051.77 | 1059.65 | 927.92 |
| Mean frame ms | .951 | .944 | 1.078 |
| p95 frame ms | 1.259 | 1.284 | 1.475 |

All three samples include 8,192 retained frame measurements and all entrants alive. Eight-body mean FPS is 11.8% below the same-candidate two-body sample; p95 is 17.2% higher. Historic 2-body evidence is shown above, not treated as a controlled eight-body baseline. 1080p and terminal match evidence remain separate gates.
### Completed checkpoint candidate standalone and online gates

`Standalone1000/Status.json`: exit 0, `MULTIBEY_QA SUCCESS assertions=222 phase=indexed Career All assertions passed`. Actual standalone results, all SpinOut, are recorded in `Standalone1000/Player-final.txt`; normalized text copies and screenshots committed as `d151f39`. Raw Player.log remains preserved.

| Mode | Entrants | Simulation seconds | Winner slot | Local placement | Contacts | Mean substep µs |
|---|---:|---:|---:|---:|---:|---:|
| Normal | 2 | 139.125 | 1 | 2 | 70 | 6.836 |
| Normal | 4 | 146.879 | 1 | 3 | 476 | 10.612 |
| Normal | 8 | 148.742 | 1 | 8 | 2025 | 17.410 |
| Career | 4 | 216.279 | 1 | 3 | 133 | 9.492 |

Independent `ArchiveAudit-final.json` PASS: four processed match IDs, six ledger transactions, 814 SUPI, 230 XP, valid primary/backup, four replay archives, 2223 frames, verified checksums and terminal indexed placements. All four real matches were losses and all credited KOs were zero. This is evidence of placement progression and replay, not championship victory or a nonzero knockout bonus. Historical v1–v3 migration and old replay reading are covered by native tests; the focused candidate run did not execute its migration route.

| Independent Photon scenario | Winner slot | Simulation seconds | Exit |
|---|---:|---:|---:|
| 2 complete | 1 | 141.521 | 0 |
| 4 complete | 3 | 127.092 | 0 |
| 8 complete | 4 | 107.450 | 0 |
| 4 with departure (slot 3) | 2 | 138.700 | 0 |

`IndexedOnline/summary.json` and 18 per-role logs: distinct independent process roots, actual launch/control, matching rounded terminal snapshot signatures across survivors, host-only archive, no local rewards, rematch reset and clean exits. The departure slot is credited a Disconnect elimination; three survivors complete. Full-capacity rooms were tested; partial capacity and completed second rematch were not established by this matrix. Protocol 5, catalog fingerprint `d3e627f18d20ea0160f549b89a202e2354f1019bcb5ff9f5fae9d094217ce6cf`.

### Historical recovery checkpoint failure and correction

`RecoveryCandidate/Exit.txt` is 1. Real incompatible-catalog, protocol-4 admission, missing room retry, full-room refusal, launch timeout and launch departure/rejoin markers passed. Both peers reached correct fresh Ready round 5 after round 3 departure and round 4 waiting. The old QA loop retained round 3 and incorrectly expected round 4, failing before the next match. Raw logs preserved; normalized evidence committed `ae53356`. The driver now checks the independently observed intermediate waiting revision before demanding the exact fresh Ready revision. No production authority rules relaxed. Subsequent live reruns and their outcomes are recorded below.

### Final candidate follow-up scope

Explicit offline Normal Next arena, actual rematch/next-arena launch coverage, partial-room smoke, real indexed Career and persistence integration, and presentation fixes require fresh native/build/standalone evidence. Do not promote the earlier candidate measurements to the later executable without noting the distinction. Subjective knockback feel and human audio listening remain manual. The previous 1000×600 screenshots show overlapping floating labels during clustering, addressed in the follow-up presentation lane; visually confirm the new labels at both resolutions.

### Final1 native and build results

- Strict existing-Editor recompile exit 0. Combined native **407/407** (325 EditMode, 82 PlayMode), no failures, skips or inconclusive, 204.49s. Separate `Native-Final1/XML-325.xml` and `XML-82.xml`, combined `status.json` retained.
- `MultiBeyFlowRuntimeTests.ActualRematchAndNextArenaCompleteAcrossEveryCount`: 21 actual coordinator-owned fixed-step matches; every count 2–8 completes original, same-venue rematch and different-venue match, fresh IDs, actual arena specification, unchanged profile during navigation and independent archive reload. This is native coordinator/HUD dispatch, not 21 standalone graphical matches.
- `IndexedCareerIntegrationTests`: actual Rookie Cup 4/4/4 rounds won (192.196, 234.063, 174.746 simulation seconds) and real title/reward persisted. Masters opening 6-slot win at 165.488s; Vortex 7-slot 16 predeclared legal neutral input trials all lost to slot 6 (15 second-place, one fourth), actual second-place elimination committed. No Masters final/title verified by this run. Ordinary tier-five 8-slot Career result (127.721s, local second place) committed/reloaded after legitimate measured encounter wins. Controlled custom four-slot physical burst yielded real credited KO=1 and exact 153 SUPI/115 XP award; it is not stock tournament play. Additional Masters strategy verification pending.
- `IndexedPersistenceRecoveryTests`: 4-slot checksum-corrupt and 8-slot semantically corrupt primary recovery passed with copied retained Windows9 profile/replay, actual contacts and measured rewards, valid backup, exact legacy data, duplicate rejection and old/new archive reading.
- `IndexedContactPresentationTests`: actual slots 6/7 collision delivered first post-contact pose, nominal 30–60 ms hold while physics continued, camera response, active impact effects where supported and proper audio cue. Heavy cue preempted light without more voices. `ClusteredIndexedLabelsStaySeparatedAndUseBoundedPixelSize`, survivor camera and scaled high-contrast roster tests passed. Frame-quantized hold can exceed nominal duration at very low FPS; label may be hidden when no safe candidate exists.
- Final1 player build `build_100ef9140e4d`, Windows x64, 128,922,275 bytes, 28.372s, zero build warnings/errors. Runtime commits `511428c`, `0fb8b60`. `Builds/WindowsMultiBeyFinal1/BeybladeCombatSimulator.exe`; EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`; managed assembly SHA-256 `C6EF501CFD60FC2920A88333BA8EDA50F3B0A750C1F0CD0E35FC81BE1F359111`. Full report `BuildFinal1.json`. Previous candidate executable preserved separately. Final1 standalone/online gates pending actual exit markers.

### Final1 strict Masters championship gate

After the 407-case full suite, the additional EditMode test `MastersChampionshipRequiresThreeActualIndexedVictories` compiled strictly and passed (1/1, 22.53s runner duration; 22.265s test). Raw result and runner JSON: `Native-MastersFinal1/EditMode.xml`, `status.json`. Only the test assembly changed; no production physics, progression, catalog or player-build changes were made. The real legal loadout purchases, match simulation, selected input rerun, archive and persistence checks proved the following outcomes:

| Round | Competitors | Actual winner / placement | Build / input | Winning quality-band samples |
|---|---:|---|---|---:|
| Opening | 6 | Slot 0 / 1st | Zephyr / Standard / Needle, Left, q=.99, tilt=8, aim=0 | 6/6 |
| Vortex | 7 | Slot 0 / 1st | Venom / Feather / Needle, Left, q=1, tilt=8, aim=-15 | 3/6 |
| Final | 8 | Slot 0 / 1st | Venom / Feather / Needle, Left, q=1, tilt=8, aim=-15 | 5/6 |

The first predeclared strategy in each round won; no forced result or modified physics was used. Real Champion status, exact ordered 6/7/8 history and one cup transaction survived reload. Historical neutral-strategy failures remain preserved. Venom is the owned cosmetic-stat equivalent of Zephyr, not a privileged physics upgrade. This is production-simulation/service integration evidence, not graphical tournament navigation. 407/407 combined plus 1/1 additional native case = 408 distinct passing tests across the two invocations.

### Final1 partial-capacity online gate

`Final1Partial/summary.json` and host/guest logs: exit 0, capacity eight, two real independent players, protocol 5, unchanged catalog fingerprint. Solo host had seven empty slots and could not start; both peers subsequently observed two ready players and six empty slots, then performed actual launch/control. Both terminal signatures agreed: winner slot 1, SpinOut, 141.513 simulation seconds, host replay 484 frames. Both peers observed rematch round 3 retaining capacity eight / count two / six empty slots and cleanly exited. The earlier full-capacity and mid-match departure matrix remains valid for unchanged production authority/physics; this follow-up verifies the new partial-room and presentation integration on Final1. The full recovery/rejoin gate is separate.

### Final1 graphical performance measurements

Actual 1920×1080 standalone, same initial arena/loadout/Normal difficulty, Windows 11, Intel i7-14650HX, RTX 5060 Laptop GPU, Direct3D 12, PC quality, no vsync/frame cap. All early 10s samples were collected before starting other test jobs during that match; the Masters test and partial-room run occurred during the intervening four-top changed-arena/rematch battles and finished before the eight-top early samples. The recovery suite started only after the eight-top 30s marker. Full-match measurements during concurrency must not be treated as controlled comparisons.

| Count | Alive at 10s | Retained frames | Mean FPS | Mean ms | p95 ms | 30s FPS / p95 ms / alive |
|---:|---:|---:|---:|---:|---:|---|
| 2 | 2 | 6,269 | 626.89 | 1.595 | 2.755 | 677.55 / 2.514 / 2 |
| 4 | 4 | 7,093 | 709.28 | 1.410 | 2.389 | 693.17 / 2.434 / 4 |
| 8 | 8 | 6,112 | 611.19 | 1.636 | 2.764 | 575.60 / 2.972 / 7 |

The 30s values use the last 8,192 retained frames rather than an unbounded whole-run average. Relative to the same-candidate two-top 10s sample, eight-top mean FPS is 2.50% lower and p95 is 0.33% higher; this is well below the local 16.67 ms p95 target. Historical Phase 8 comparisons are contextual, not identical scenarios. No claim of measured GC allocations from this frame meter. Inspected real `normal-4-telemetry.png`, `normal-4-spectating-*.png` and `normal-8-telemetry.png`: readable roster, all live tops visible, dimmed eliminated local roster and spectator banner, separated number labels with bounded omission under dense overlap. Full standalone terminal status and additional 1000×600 Final1 captures are distinct remaining gates.

### Final1 standalone 1920×1080 terminal gate

`Final1Standalone1920/Status.json`: Passed, exit 0, `MULTIBEY_QA SUCCESS assertions=362 phase=indexed accessibility All assertions passed`. Seven actual SpinOut results, including changed-arena and rematch completions, ordinary Career and the 125% high-contrast/reduced-motion eight-slot battle. Native tournament victory results are documented separately; the graphical matches were actual losses. `Player-final.txt` records actual launch RPM, input edges, placements/analytics, replay seeks, F3, spectator transitions, resolution, migration fixtures and preserved normal keyboard/display/quality. Screenshots were inspected for the four/eight-top telemetry, spectator, eight-top result and 125% accessibility views.

| Actual match | Count | Simulation seconds | Winner slot | Mean substep µs |
|---|---:|---:|---:|---:|
| Normal original | 2 | 139.27 | 1 | 6.920 |
| Normal original | 4 | 156.92 | 1 | 10.081 |
| Normal changed arena | 4 | 170.78 | 1 | 11.351 |
| Normal rematch | 4 | 182.68 | 1 | 10.671 |
| Normal original | 8 | 136.16 | 1 | 19.087 |
| Career ordinary | 4 | 212.06 | 1 | 9.891 |
| Normal accessibility | 8 | 140.14 | 1 | 19.334 |

Independent read-only `ArchiveAudit-final.json`: PASS, seven processed IDs, nine transactions, balance 1,001 SUPI, 395 XP, seven checked replays and 3,887 frames, valid primary and backup plus v1/v2/v3/future migration fixtures. The auditor validates checksum, ledger consistency, ownership, reward uniqueness, replay terminal state and indexed placements, not whether the player won. The fresh 1000×600 Final1 run is documented below, separately from the earlier checkpoint.


### Final complete native regression

`Native-FinalComplete/status.json` records a single combined native run: **408/408 passed**, 326 EditMode and 82 PlayMode, zero failures, skipped or inconclusive, 176.9s runner duration. Retained PlayMode XML and the individual earlier EditMode/strict Masters XML complement the combined per-test status. This run precedes the Final2 QA-driver-only change below. The final source tree was then independently rerun after that correction: `Native-Final2/status.json`, `EditMode.xml` and `PlayMode.xml` record 408/408 passed (326 EditMode, 82 PlayMode), zero failed/skipped/inconclusive, 203.42s runner duration.

### Live recovery and exact authoritative playback (combined evidence)

Final1 live recovery reached all network-stage markers: catalog/protocol refusal, missing-room retry, full-room refusal, launch timeout, launch leave/rejoin, completed first battle (148.475s, winner 0), changed-arena Prestige rematch (191.338s, winner 0), tactical input guards, guest departure (0.279s, winner 0), reconnect, abrupt host loss, guest fresh-host recovery and no online rewards. The original orchestrator exited **1** during the separate replay assertion. Preserve `Final1Recovery/Exit.txt` and original logs. The failure was independently reproduced as default value equality on `MatchSnapshot.ExtraStates` arrays, even for empty arrays with identical state, not corrupted recording data. All retained source/copy file hashes matched.

Final2 changes **only the QA driver** (`OnlineSmokeDriver.cs`) to compare recording contents structurally and verify every distinct recording ID, every frame, competitor state, collision event and measured report. It also verifies positive playback advance for short disconnect recordings and paused restart to exact initial rendered state. No production physics, authority, presentation, archive format or gameplay replay change. Build `build_62b15f86d96e`, Windows x64, 128,924,835 bytes, 33.192s, zero warnings/errors; `Builds/WindowsMultiBeyFinal2/BeybladeCombatSimulator.exe`; EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`; managed SHA-256 `EB204F7D6DB9061F240F53CC7A1C5D5B3605A8EDF45D586A1763EE3E34510414`. Build report `BuildFinal2.json`. The recompile command exited 0 but could not read Editor console; actual build diagnostics reported zero warnings/errors.

The Final2 actual separate playback process exited **0**, replaying the three retained authoritative recordings (507, 653 and 2 frames), including the guest-disconnect result, with exact state/content, advance, pause, restart, return and no reward checks. `Final2Replay/Status.json`, `Exit.txt`, `Player-final.txt`. The read-only `Validate-MultiBeyRecoveryEvidence.ps1` then checked both stages and returned **0** (`CombinedRecoveryValidation.txt`), including seven distinct isolated roots and three unique host recordings. This is successful combined stage evidence; it is **not** a retroactive passing exit code for the original failed orchestrator. Full-capacity matrix results are retained for unchanged production protocol and authority; Final1 directly verifies partial capacity and live recovery. Final1 graphical tests verify identical production gameplay code to Final2, not a new graphical invocation on Final2. A fresh full native invocation on the Final2 source also passed as recorded above.

### Final1 compact-resolution graphical sample (1000×600)

Same hardware, graphics API and quality as Final1 1080p. No competing test processes ran during the early 2/4/8 frame samples; Final2 build and replay-only test overlapped the changed-arena/rematch period, and continuous Final2 recovery plus a fresh native regression started only after the eight-top 30s sample. Full-match frame rates after those starts are not controlled comparisons.

| Count | Alive at 10s | Retained frames | Mean FPS | Mean ms | p95 ms | 30s FPS / p95 ms / alive |
|---:|---:|---:|---:|---:|---:|---|
| 2 | 2 | 8,192 | 1007.09 | .993 | 1.809 | 820.17 / 2.220 / 2 |
| 4 | 4 | 6,766 | 670.55 | 1.491 | 2.958 | 967.33 / 1.785 / 4 |
| 8 | 8 | 8,192 | 871.34 | 1.148 | 1.935 | 859.64 / 2.107 / 7 |

All alive at the 10-second sample. Eight-top FPS is 13.48% below the same-candidate two-top sample, with p95 6.97% higher and below the local 16.67ms target. Captures `normal-4-telemetry.png`, `normal-8-telemetry.png`, and `normal-8-spectating-*.png` were visually inspected: readable names/RPM/stability/stress, four-digit RPM, per-slot telemetry, bounded colored numbers/rings, all surviving tops framed, dimmed stopped local panel and 7/8 spectating status. These measurements establish frame timing on this hardware, not universal performance or measured GC allocation.

### Final1 standalone 1000×600 terminal gate

`Final1Standalone1000/Status.json`: Passed, exit 0, `MULTIBEY_QA SUCCESS assertions=362 phase=indexed accessibility All assertions passed`. Seven actual completed SpinOut matches: two/ four/ eight-player Normal originals, changed arena, rematch, ordinary four-player Career and accessible eight-player battle. Actual launch/input, camera, spectator, F3, results, replay, reward and migration checks passed; 28 screenshots retained and selected telemetry/spectator/125%-high-contrast images inspected. No claim of local graphical tournament victory (strict Rookie/Masters victories are actual native simulation/service tests).

| Match | Competitors | Simulation seconds | Winner slot | Mean substep µs |
|---|---:|---:|---:|---:|
| Normal original | 2 | 139.13 | 1 | 7.428 |
| Normal original | 4 | 153.98 | 1 | 12.251 |
| Normal changed arena | 4 | 174.57 | 1 | 11.129 |
| Normal rematch | 4 | 172.73 | 1 | 11.278 |
| Normal original | 8 | 144.93 | 1 | 18.466 |
| Career ordinary | 4 | 215.00 | 1 | 10.002 |
| Normal accessibility | 8 | 132.92 | 1 | 20.809 |

Independent `ArchiveAudit-final.json` PASS: primary revision 14, 1,023 SUPI, 410 XP, nine transactions, seven unique processed IDs, seven valid replay archives/3,870 frames, valid prior backup revision 13, legacy migration fixtures. No duplicate awards. Raw Player.log preserved; Player-final.txt line endings normalized for Git evidence.

### Final2 fresh continuous live recovery gate

`Final2Recovery/Identity.json` identifies the exact Final2 executable and managed assembly; fresh room `asia@BCS-effb673c56d8`, Prestige required. `Exit.txt` = 0 and `Orchestrator.txt` contains `BCS_SMOKE ORCHESTRATOR PASSED`. Six distinct independent process roots. Actual incompatible catalog and protocol-4 refusal, third peer refusal, missing-room retry, natural launch timeout, leave/rejoin round 5, identical peer results, expanded equal-access selections, changed stadium/rematch, malformed/stale/tactical-control guards, running guest disconnect, reconnect round 8, abrupt host loss and fresh-room recovery all passed. Marker-gated forced host exit -1 is intentional abandonment coverage, not an unplanned crash. Other roles exited cleanly. No surviving QA player processes after completion.

| Host recording | Actual duration | Winner | Frames |
|---|---:|---:|---:|
| `3ee46bb997e54aaf90ec3097dd16947f` | 148.475s | 0 (SpinOut) | 507 |
| `ea550dd87ace4237b57ca2195f580d4e` | 191.346s | 0 (SpinOut) | 653 |
| `f6d1ee2d29e44c759ad40b7ee1a1bb80` | 0.279s | 0 (Disconnect) | 2 |

Both completed battle results matched exactly between host and guest. Separate actual playback process within this same orchestrator structurally verified every recording, played all three and passed advance/pause/restart/return. Independent `DiskAudit.json` PASS verifies six unique roots, no offline reward/ownership changes, no unauthorized guest archives, all three authoritative host envelopes and byte-identical playback copies. Earlier original nonzero recovery attempts and combined-stage validation remain separate historical evidence; the final continuous run now independently closes that gate.

## Final disposition and limits

All ten PROMPT.md acceptance rows are checked against actual evidence above. Final2 is the newest built player; its production code is identical to Final1, with QA-driver-only replay assertion corrections. The latest full native run was executed on Final2 source; both graphical resolutions were executed on Final1, the fresh continuous recovery and replay-only checks on Final2, and the full 2/4/8 + departure matrix on the checkpoint with unchanged production authority/physics. The actual partial eight-capacity room used Final1. No claim that these distinct runs were one single invocation. Prior builds and original failed logs retained. No new paid dependencies; online uses the existing Fusion service and protocol-5 authoritative model. Subjective knockback feel/audio listening, physical independent machines under network impairment, and broader hardware benchmarking remain human/manual checks. Camera and hit-stop are presentation-only; displayed hold duration is frame-quantized and bounded labels may be omitted in dense clusters; legacy ring/spark color selection retains its original two-slot mapping while dedicated indexed impact and roster identity are correct. The measured FPS is specific to the test laptop and does not guarantee another device's performance. No unrecorded manual checks are marked complete.

Manual steps: `Documentation/QA/MultiBeyManualChecklist.md`.

### Read-only release reconciliation (2026-12-03)

`Documentation/QA/Validate-MultiBeyReleaseEvidence.ps1` independently rechecks both retained player/assembly identities, 326 EditMode and 82 PlayMode XML results, both 362-assertion graphical statuses and all 56 PNG dimensions, all indexed peer terminal signatures, partial-capacity markers, and the separate and continuous recovery evidence. It reruns the existing disk integrity audit against both isolated standalone roots (14 processed matches, 18 transactions, 14 archives, 7,757 frames) and verifies the actual hashes of all three Final2 host recordings and their playback copies. It verifies the ten checked rows and the absence of runtime/test drift from the accepted source. Original failed recovery exit 1 remains distinct from the corrected replay exit 0 and the fresh continuous recovery exit 0. The new output is retained under `docs/multi-bey/QA/ReleaseRecheck-20261203/`. This is a read-only reconciliation, not another Unity test, build, graphical or cloud invocation; all preceding candidate and manual limitations remain applicable.
