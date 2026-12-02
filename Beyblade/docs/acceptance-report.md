# Multi-Bey acceptance report

Status: **native verification passed; standalone release gates pending**. Baseline commit `27766a8` (WindowsVfxPhase8). A test written or a feature implemented does not mark a criterion passed. Record the candidate identity, native test XML, standalone logs/captures, and independent online results before checking any box.

| PROMPT.md criterion | Status | Required evidence |
|---|---|---|
| [x] Configurable 6,000–8,000 launch RPM for all types | Native + standalone launch passed | Type-specific modular mapping tests and actual 2/4/8 player/AI launch snapshots; readable HUD captures |
| [x] Average 1v1 duration 90–180 s; calm Attack 120–180 s, Stamina 180–300 s | Native passed | Four trials mean 124.13 s; isolated Attack 154.50 s and Stamina 254.00 s; Integrated2 measurements and Integrated3 passing suite |
| [x] Attack knockback and clean-hit RPM advantage | Native passed | `BattleContactSolverTests` and `MultiBeyImpactRuntimeTests.AttackKnocksStaminaFartherThanReverseAndLosesLessRpmOnCleanHit` passed; subjective feel remains manual |
| [x] Defense/Stamina/Balance roles | Native passed | Type-specific launch and endurance fixtures, defense absorption/reflection and matched contact tests passed |
| [ ] Normal 2–8, default 4 | Pending | Count selector 2–8, actual match completion at 2/4/8, rematch and next arena |
| [ ] Career 4+ with placement rewards and preserved saves | Pending | Actual 4-player and later 8-player stages; placement/reward idempotency, old save fixture and archive audit |
| [ ] Online configurable 2–8; host start, join/leave and authority | Pending | Actual independent 2/4/8 clients, partial lobby start, mid-round departure, match completion and per-client replicated states; if unavailable retain explicit manual gap |
| [ ] Eight-top stable frame rate before/after | Pending | Same candidate/hardware/quality/resolution 2/4/8 samples, mean FPS, p95 frame time, substep time and allocation evidence if available |
| [ ] HUD, camera and elimination feedback for N=2–8 | Pending | Live captures at 1000×600 and 1920×1080; local highlight, spectator view, all alive within frame and eliminated panels |
| [ ] No regressions, tests pass, changelog | Pending | Full EditMode/PlayMode XML, zero new build warnings/errors, full offline and online regression, disk/replay audit, changelog |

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
- Per-trial duration, type matchups, placement/finish reasons: native results retained above; standalone pending.
- Standalone offline/visual logs, independent profile audit: pending.
- Independent online 2/4/8-player logs and authority comparisons: pending.
- Comparable 2/4/8 live presentation performance and hardware: pending.
- Release blockers and deviations: pending integration.

Manual steps: `Documentation/QA/MultiBeyManualChecklist.md`.
