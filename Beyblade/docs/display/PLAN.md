# Display release plan

Baseline: b3889a2, branch feature/display-fullscreen-fix. Preserve pre-existing tracked deletions, untracked recovery assets and prior QA evidence. The input specification is docs/AGENTS.md and docs/PROMPT.md. Reference frames are absent from docs/reference/display; use observed player output and source evidence, not invented captures.

1. Recon: inspect runtime display callers, legacy profile settings, PlayerSettings, uGUI layout and camera/RT paths; publish root-cause findings and contracts before production edits.
2. Baseline: agent 8 owns a reusable layout harness with actual screen routes, 15 specified sizes plus 32:9 and minimum 1024x576, and recorded measurements/captures; prime runs the Editor/build. Capture before production changes and retain failures.
3. Manager and resolution logic: agents 2/3 implement versioned persistence, native borderless startup, explicit refresh and monitor choices, verified asynchronous changes, rollback, CLI/QA isolation, window bounds and migration. Prime integrates startup and removes old callers.
4. UI and camera: agents 4/5 own adaptive screen geometry, safe area, preview textures and camera framing; agent 6 owns display controls and hotkeys. Coordinate Settings partial ownership and test existing actions.
5. Player Settings: agent 7 owns build checks and platform notes; prime applies surgical YAML edits. No shared scene, prefab or asmdef edits by workers.
6. QA: agent 8 leads actual matrix, pure tests, existing native suites and standalone evidence; prime runs Unity and standalone, preserves baseline and records every unverified external monitor/DPI case. Fix failures before claiming acceptance.

All eight agents invited. Shared worktree with explicit file ownership avoids duplicating the large Unity Library; prime commits only task-owned paths after each phase. No reset/clean or restoration of unrelated user changes. Report each completed phase with evidence and blockers.

## Current verification state — Candidate 5, not accepted

Recon, baseline, production implementation and surgical Windows settings changes are complete for the candidate. Exact YAML diff against `8d052f4` is limited to default width/height and resizableWindow. Candidate 5 clean build, 402/402 EditMode, corrected 84/84 ordinary PlayMode, 135/135 state and 14/14 exact standalone matrix cells (658 captures, zero findings) are archived. Indexed Photon 2/4/8 and 4-departure terminal exit 0 with four verified host replays. Preserve earlier failed candidates and tests.

Remaining: external native sequence after bounded reader correction; virtual rerun reached exact sizes but reported 659 overflow findings, so investigate scale-space measurement without discarding raw failures; review residual GO/Astral Wings visual findings; complete active offline regression and separate recovery evidence; document hardware-only limitations (exclusive refusal, three clamped native resolutions, DPI/hot-plug/sleep/wake, connected graphical roster). Prime alone determines terminal acceptance. See `acceptance-report.md` for evidence, not this plan as a substitute for results.

## Integrated successor source (verification in progress)

Commits `9f62cc4`, `34ff324`, `4643e54`, `ad8ba4b`, `6977f62` implement the identity/fingerprint, calibrated text measurement, independent exclusive trial, compact GO/testbed clear and opt-in graphical connected-lobby changes. Prime reports clean integrated recompile; successor EditMode XML passed 402/402. Candidate 6 clean Windows standalone build `build_ebf469a88729` at `6977f62`, GUID `264cb88ca20f4c9b91ac207ac917a487`, actual EXE/DLL hashes and boot GUID verified against archived identity. Candidate 6 headless continuous recovery/replay terminal exit 0 with prestige, six isolated roles, host departure/recovery and three authoritative replay IDs played. Candidate 6 indexed 2/4/8, departure and partial-only terminal exit 0, five host recordings verified; partial capacity 8/count 2/empty 6, both peers passed, matching outcome and round 3 reset. Graphical connected full/partial roster capture is still unverified despite headless success. Candidate 5 offline remains active, 2577 PASS markers at inspection: worker 2 reports genuine Masters Cup attempt 1 elimination, corroborated by archived round/no-title/no-championship-reward log and actual legal attempt 2 Rift/Vortex launches. No title or terminal pass claimed. Its terminal indexed matrix remains separate prior-artifact evidence. Worker 7's standalone `Invoke-DisplayStateObserved.ps1` is committed `f811f0f` but runtime pending; correlate actual exclusive markers and bounded Win32 snapshots without conflating engine and custom preference isolation.

## Final acceptance evidence structure (PROMPT §6, lines 131–138)

The ledger now quotes all eight criteria exactly and separates verified evidence by artifact from outstanding gates. Do not mark a criterion complete merely because source compiles or an earlier candidate passed. Close or explicitly document the remaining gates in criterion order:

1. Fresh Candidate 6 borderless startup and clean 1920×1080 layout.
2. All supported actual modes/readback, independent focused native-nearest/lower-rate trials and rollback (successful exclusive remains unverified).
3. Real supported catalog, native selected/marked and rational refresh choices; retain genuinely supported non-native aspects.
4. Actual drag, maximize/restore, position/size persistence and graceful restart.
5. External Alt+Enter/F11, real timeout and reset/startup recovery, app-key isolation plus separate engine preference observations.
6. Corrected native and virtual matrices, focused measurement tests, actual full/partial connected roster; preserve clamped sizes and absent independent live Pause as explicit gaps.
7. Candidate 6 focused/full PlayMode, real preview/camera and residual GO/Astral Wings captures across supported aspects.
8. Terminal offline and outstanding suites, final artifact/file-change evidence, exact PlayerSettings diff, before/after results, manual hardware checklist and unverified limitations. Candidate 6 headless online gates passed; Candidate 5 offline remains running. Prime alone accepts release.

Separate `reports/baseline-comparison.md` provides actual 546-vs-546 comparable results and 658 expanded Candidate 5 coverage, with Candidate 6 result placeholders pending. `RELEASE_CHECKLIST.md` tracks evidence already delivered and outstanding final gates. Candidate 5 offline recheck: 2648 PASS markers, Running, actual Masters final launched in attempt 2 after genuine attempt 1 elimination. No terminal outcome yet.
