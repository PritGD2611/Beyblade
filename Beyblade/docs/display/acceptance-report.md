# Display release acceptance — evidence ledger

**Status: IN PROGRESS / NOT ACCEPTED.** Read-only review of production and test source, existing baseline artifact, and report directories on 2026-12-03. This ledger is deliberately provisional until final build identity, completed tests, and native observations are available. No Editor, build or commit was performed by the reviewer. Source paths and line numbers describe the inspected working tree and may change during integration. The original symptom is described by `docs/PROMPT.md:11–19`; the supplied reference directory is absent. Do not equate source implementation with verified behavior.

## Baseline and root causes

`reports/baseline.md` identifies immutable `Builds/WindowsDisplayBaseline/BeybladeCombatSimulator.exe`, Unity 6000.3.8f1, build `build_bb64dc6220dd`, zero build errors/warnings, EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`, Assembly-CSharp SHA-256 `62A57319C454587656419774FE58B4167F90B8926B6A8A2485B00FFC96096D4F`. Evidence folders `reports/baseline-priority/` and `reports/baseline-remaining/` contain identity JSON, matrix CSV, per-cell result/TSV, logs and captures. See `PROJECT_NOTES.md` and `ROOT_CAUSES.md` for exact source references, including partial rejections of several original hypotheses.

| Requested size | Actual baseline size | Captures | Findings | Final exact-size evidence |
|---|---|---:|---:|---|
| 1280×720 | exact | 39 | 257 | Candidate 2: 47 captures, 79 findings (50 comparable + 29 supplemental), exit 1; final pending |
| 1366×768 | exact | 39 | 222 | Candidate 2: 47 captures, 64 findings (36 comparable + 28 supplemental), exit 1; final pending |
| 1600×900 | exact | 39 | 8 | Candidate 2: 47 captures, 2 findings (2 comparable + 0 supplemental), exit 1; final pending |
| 1680×1050 | exact | 39 | 8 | Candidate 2: 47 captures, 7 findings (6 comparable + 1 supplemental), exit 1; final pending |
| 1920×1080 | exact | 39 | 12 | Candidate 2: 47 captures, 11 findings (10 comparable + 1 supplemental), exit 1; final pending |
| 1920×1200 | exact | 39 | 14 | Candidate 2: 47 captures, 15 findings (13 comparable + 2 supplemental), exit 1; final pending |
| 1280×1024 | exact | 39 | 24 | Candidate 2: 47 captures, 0 findings, exit 0; final revision pending |
| 1440×1080 | exact | 39 | 0 | Candidate 2: 47 captures, 3 findings (2 comparable + 1 supplemental), exit 1; final pending |
| 2560×1080 | exact | 39 | 20 | Candidate 2: 47 captures, 20 findings (19 comparable + 1 supplemental), exit 1; final pending |
| 2560×1440 | 2560×1207 | 0 | UNVERIFIED | Candidate 2: same actual clamp, no captures, exit 1; final unverified |
| 3440×1440 | 3440×1207 | 0 | UNVERIFIED | Candidate 2: same actual clamp, no captures, exit 1; final unverified |
| 3840×2160 | 3840×1207 | 0 | UNVERIFIED | Candidate 2: same actual clamp, no captures, exit 1; final unverified |
| 1024×768 | exact | 39 | 545 | Candidate 2: 47 captures, 88 findings (55 comparable + 33 supplemental), exit 1; final pending |
| 800×600 | exact | 39 | 766 | Candidate 2: 47 captures, 128 findings (82 comparable + 46 supplemental), exit 1; final pending |
| 900×1200 | exact | 39 | 131 | Candidate 2: 47 captures, 69 findings (41 comparable + 28 supplemental), exit 1; final pending |
| 3840×1080 | exact | 39 | 215 | Candidate 2: 47 captures, 48 findings (33 comparable + 15 supplemental), exit 1; final pending |
| 1024×576 | exact | 39 | 678 | Candidate 2: 47 captures, 96 findings (57 comparable + 39 supplemental), exit 1; final pending |
| Total exact | 14 cells | 546 | 2900 | Candidate 2: 658 captures, 630 findings (406 comparable + 224 supplemental), 1/14 pass; final pending |

Baseline 1280×1024 at 100% HUD scale did not reproduce the reported cut-off Settings controls; actual failures include text size/overflow and 125% layout. The recorded persistent Windowed symptom is not established by CLI windowed baseline runs. Each complete baseline cell also explicitly marks connected roster and independent live pause as unverified. The post-fix harness adds the actual Display settings screen, so raw capture and finding counts may have different denominators; compare common screens/checks and separately report new coverage. Never count clamped native sizes as successful layouts.

## PROMPT.md acceptance criteria (lines 129–138)

| # | Requirement | Current evidence / release disposition |
|---|---|---|
| 1 | Fresh native borderless launch; correct UI at 1920×1080 | **Candidate 2 fresh startup and native bounds verified in focused rerun; final UI pending.** Initial external focus attempt failed; `Native-Candidate2Focus/01-fresh-borderless.json` and `Fresh.log:36–40` now establish actual native borderless startup 1920×1080 at 179999/1000 Hz, primary MSI monitor coverage and no caption/resize frame. Candidate 2 exact-size 1920×1080 matrix still has 11 findings; fresh step alone is not overall acceptance. |
| 2 | Three real modes, actual readback in Settings | **Partially verified on Candidate 2.** Real state QA verifies Windowed 1280×720 and FullScreenWindow 1920×1080, UI actual readback and safe restoration after an exclusive request rejected by DXGI. Exclusive mode success remains unverified. State scenario exited 1 at monitor-stepper assertion; terminal rerun required. |
| 3 | Supported modes, native mark, refresh and valid filtering | **Pure tests passed; Candidate 2 startup recovered, full enumeration evidence pending.** `DisplayOptions` groups/deduplicates modes and preserves rational rates, filters minimum with lower fallback, identifies native, supports nearest mode. Candidate 1 Windows player threw `NotSupportedException` accessing `DisplayInfo.resolutions`; Candidate 2 reaches verified engine startup without that recorded exception. No synthetic exclusive options; UI disables resolution/refresh in borderless. Need actual monitor list and all exposed rates verified where feasible. Genuine 4:3/5:4 modes should remain if supported. |
| 4 | Window drag/maximize/size and position persistence | **Candidate 2 drag and resizable styles verified; actual maximize FAILED.** Focused external scenario shows Windowed 1280×720 with caption/resize/maximize box and real mouse drag to 1096×694. Native maximize instead becomes borderless 1920×1080, no caption/resize/maximize box, IsZoomed false; manager logs external system mode change and requests FullScreenWindow. Corrected maximize/restore and restart persistence remain pending. |
| 5 | F11/Alt+Enter, 15s auto-revert, reset | **Partially verified on Candidate 2.** State QA logs synthetic Input System F11 delivery, actual native engine transitions, Keep, explicit Revert, real unscaled timeout and prior isolated record retained. Focused external scenario also verifies OS-level F11/Keep. Alt+Enter, reset, relaunch and remaining state steps not established by these failed scenarios; terminal rerun remains pending. |
| 6 | All screens, aspect ratios and 2/4/8 HUD, no clip/overlap | **Pending corrected final matrix.** Candidate 2 all 17 requested rows recorded: 14 exact cells (658 captures), one PASS (1280×1024), 13 cells with 630 findings, three high-resolution cells clamped/unverified. New harness audits real coordinator routes, physical font floor 10px, scroll reveal/raycast, siblings and text bounds. Connected eight-slot roster and separate live pause remain unverified; Editor virtual layout can verify rendered geometry only. |
| 7 | Arena, previews and VFX adapt without crop/stretch/blur | **Implemented in source; pending evidence.** `ArenaPresentation`, `ArenaCinematics`, indexed presentation, `ModelPreview` and cinematic changes use aspect/pixel-rect handling, optional lock, bounded RT resizing. Need final captures across aspects, native tests for projection and real preview RT, runtime resize/VFX quality check; pure projection tests alone cannot establish visual fidelity. |
| 8 | Existing and new tests, clean build, full report/diff/unverified list | **Pending; Candidate 2 clean build, targeted test passed, native/state/matrix failed.** Initial EditMode XML records 387/387 passed; initial PlayMode records 77/83 passed, six failed. Second integrated XML records EditMode 389/389 and PlayMode 83/83 passed. Candidate 1 built cleanly but failed native startup. Candidate 2 built cleanly, targeted Gamepad 1/1 passed; focused native rerun passed three steps but failed maximize; state run failed at 86 PASS markers; 13 exact matrix cells retain findings. Earlier full suite totals are not final Candidate 2 totals. |

## Additional specification traceability (PROMPT.md 3.1–3.6 and Phase 8)

- Startup preference migration: `DisplayPersistence` separates `display.v2.confirmed` from checksummed profile schema 3, imports legacy mode/size without changing unrelated profile data and normalizes unsupported values. Manager isolates valid `-display-native-qa-id` GUID via `display.v2.qa.*` (`CombatGame.cs:66–75`), existing offline/online CLI paths preserve launch geometry and avoid ordinary writes. Need evidence of actual migration/restart and preserved profile/input keys. Editor is intentionally session-only.
- Monitor selection, focus changes and desktop changes: manager polls cached display layout, follows native desktop and recovers when a confirmed monitor disappears. Effective DPI is sourced through the Windows helper, unknown if unavailable. Native multi-monitor switch/unplug, DPI 100–200%, alt-tab, minimize/restore and sleep/wake need actual observation; do not claim pure monitor fallback tests exercise hardware.
- Pacing: manager is sole setter of targetFrameRate and vSyncCount; quality change is routed through manager to preserve pacing. UI exposes VSync and 30/60/120/144/unlimited, indicates VSync priority. Need actual runtime values after setting and quality changes. Render-scale editing intentionally omitted; URP quality assets use their existing scale, UI reports observed scale. This is permitted optional scope under 3.2 if documented; render-resolution readout is not claimed.
- Keyboard/mouse/gamepad: stepper controls and modal are source-present. `CombatGame.cs:258,289` suppresses normal keyboard/steering while confirmation is visible; HUD dispatch blocks underlying actions. Need pointer/keyboard/gamepad navigation, including scrolling and rebind conflicts, to establish user-facing behavior. Hardware gamepad proof remains separate from synthetic keyboard.
- Build settings: Windows-only prebuild guard and `WINDOWS_DISPLAY.md` cover defaults, flags and Win32 observer. Require actual successful build guard callback. CLI preservation and normal startup are separate tests; CLI Windowed is not native-default evidence.

## Surgical PlayerSettings diff (observed working tree)

```diff
- defaultScreenWidth: 1024
- defaultScreenHeight: 768
+ defaultScreenWidth: 1280
+ defaultScreenHeight: 720
- resizableWindow: 0
+ resizableWindow: 1
```

`fullscreenMode: 1`, `defaultIsNativeResolution: 1`, `allowFullscreenSwitch: 1`, `runInBackground: 1`, `visibleInBackground: 1`, `useFlipModelSwapchain: 1`, `forceSingleInstance: 0`, `usePlayerLog: 1` retained. No other YAML changes observed in diff. Native DPI awareness is measured; no invented serialized field.

## Independent integration and native test scope audit

- A source-wide search for Screen.SetResolution, fullscreen mode writes, targetFrameRate and vSyncCount finds production setters only in `Scripts/Display/DisplaySettingsManager.cs` (other matches are reads/comparisons). `CombatGame.ApplySettings` routes graphics quality to manager; old repeated display application on audio/accessibility removed. Startup waits for manager before first menu, and QA remains explicit. `CombatGame` uses safe frame progression while the modal is active; no physics changes required for layout.
- `DisplaySettingsManager.Initialize`, `Attempt`, `Transition`, `Keep`, `Revert`, `Commit`, `Update` separate actual, chosen, confirmed; commit only after verified attempt/Keep, restores prior or falls back native on failure, polls monitor/focus and uses unscaled timeout. Native Alt+Enter is detected as external mode change; actual behavior and window position require real player evidence.
- `Tests/EditMode/DisplayOptionsTests.cs`: resolution/rational refresh deduplication, minimum/fallback, 10 aspect classifications, nearest resolution/rate, stable monitor IDs and fallback, window/work area and safe-area math. `DisplayPersistenceTests.cs`: 13 pure cases for first-launch defaults, six migration cases, normalization of corrupt values, five supported caps with rational refresh. Pure migration does not establish actual PlayerPrefs round-trip, timed rollback, or real restart; native evidence required. `DisplayArenaAspectTests.cs` covers narrow/wide/extreme projection and lock rect. `Tests/PlayMode/DisplayBoundPreviewTests.cs` exercises real preview resize and texture retention. These are authored tests, not pass counts until result XML is inspected.
- `Tests/PlayMode/DisplayVirtualLayoutTests.cs` has three explicit graphical Editor tests (2560×1440, 3440×1440, 3840×2160). Explicit tests are skipped by ordinary suite; only individually executed graphical GameView results establish virtual layout and none establish native window state. `Scripts/QA/DisplayLayoutRegression.cs` rejects actual/requested mismatch and records disconnected lobby and missing live Pause as UNVERIFIED. It uses actual 2/4/8 matches and result/replays, accelerating simulation between captures; it is not a real-time performance benchmark.

## Initial integrated native tests — retained evidence, not final acceptance

Read and parsed the actual NUnit XML in `reports/Native-Integrated1/` (both files present, 353129 and 93137 bytes respectively). Results are from the initial integrated source, not a final standalone build.

| Suite / evidence | Total | Passed | Failed | Skipped | Inconclusive | Duration | Result |
|---|---:|---:|---:|---:|---:|---:|---:|---|
| `EditMode.xml` | 387 | 387 | 0 | 0 | 0 | 139.096 s | Passed |
| `PlayMode.xml` | 83 | 77 | 6 | 0 | 0 | 65.716 s | Failed(Child) |

The EditMode XML includes 15 passing `DisplayArenaAspectTests`, 21 passing `DisplayOptionsTests`, and 25 passing `DisplayPersistenceTests`; these supersede the earlier authored-scope snapshot above for executed test counts. The PlayMode XML includes the passing `DisplayBoundPreviewTests` case. The explicit graphical `DisplayVirtualLayoutTests` cases do not appear in either XML; zero reported skipped cases does not mean those explicit cases were executed.

All six initial failures are retained below; each subsequently passed in the second integrated PlayMode run. Assertions identify observed failures, not independently established root causes.

| Test (namespace `BeybladeCombat.Tests`) | Actual failure |
|---|---|
| `EighthPassHudNavigationTests.LongResultAndComparisonTextCanBePagedWithPinnedActionsAndInspectionRestoresScroll` | Expected less than 1.0f; actual 1.0f. |
| `HudAccessibilityRuntimeTests.ReservedKeyboardChordNeverUsesGameplaySubmitOrMovementKeys` | Expected True; actual False. |
| `TenthPassInputIsolationTests.ExceptionalSetupRestoresDisabledDeviceAndUnsubscribes` | Expected TargetInvocationException; actual null. |
| `TenthPassInputIsolationTests.ExternalEscapeCanBecomeCurrentWithoutIsolationButNotWithIt` | Expected True; actual False. |
| `TenthPassInputIsolationTests.HotPlugAndReenableRemainIsolatedUntilCleanup` | Setup unhandled log: InvalidOperationException: probe. |
| `TenthPassInputIsolationTests.IsolatesEligibleDevicesAndRestoresOnlyThoseItDisabled` | Setup unhandled log: InvalidOperationException: probe. |

The initial EditMode run supports pure logic and the included integration fixtures at that revision, but cannot close the final regression gate after further fixes. The initial PlayMode run is a failed suite, not a passing regression with exclusions. Preserve both original XML files. No final build, native window observation, final matrix, hardware-specific scenario, or post-fix offline/Photon acceptance is inferred from these results.

## Second integrated PlayMode run — verified rerun

Parsed the archived NUnit XML `reports/Native-Integrated2/PlayMode.xml` (83625 bytes).

| Suite / evidence | Total | Passed | Failed | Skipped | Inconclusive | Duration | Result |
|---|---:|---:|---:|---:|---:|---:|---|
| `Native-Integrated2/PlayMode.xml` | 83 | 83 | 0 | 0 | 0 | 67.466 s | Passed |

All six named failures from `Native-Integrated1/PlayMode.xml` were individually located in the second XML and have result `Passed`. The real bound-preview resize test also passed. The three explicit graphical virtual-layout cases remain absent from this XML and unverified. This resolves the observed initial PlayMode failures in the second integrated run; it does not change the historical failed first run or establish final-release revision identity. The initial 387/387 EditMode evidence is retained separately.

## Final integrated EditMode rerun (pre-Candidate 1)

Parsed `reports/Native-Integrated2/EditMode.xml` (354721 bytes): 389 total, 389 passed, zero failed/skipped/inconclusive, result `Passed`, duration 149.477 s. Includes 15 passing arena aspect, 21 options and 25 persistence cases. Together with second PlayMode, the integrated test count is 472/472 at this stage; this does not establish the result of any subsequent runtime fix or release build.

## Candidate 1 build identity and native startup failure

`reports/Build-Candidate1/build-status.txt`, `hashes.json` and `source-commit.txt` record:

| Field | Recorded value |
|---|---|
| Build ID | `build_0a3499524210` |
| Source commit | `dd149e2c9bf06eadbcddd2a28ea8bd270d6b89d6` |
| Output | `Builds/WindowsDisplayCandidate1/BeybladeCombatSimulator.exe` |
| Platform | StandaloneWindows64 |
| Build status | completed / Succeeded |
| Size | 129011715 bytes |
| Duration | 43270 ms |
| Warnings / errors | 0 / 0 |
| Recorded build start/end UTC | 2026-12-03T04:10:47.6469162Z / 2026-12-03T04:11:30.9174187Z |
| EXE SHA-256 | `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889` |
| Assembly-CSharp SHA-256 | `970DA42CEF5244ACE1755DDA2C89132C49AAC244F85A6CD0B69C6B0CB06A8CCF` |

**Native acceptance FAILED for Candidate 1.** `reports/Native-Candidate1/Status.json` records `Failed`, same two hashes as the build identity, isolated QA ID `dd738febb48646fdb7c6f87d3257c88b`, zero completed steps, and absent production/isolated fingerprints before launch. Native scenario start/end UTC: 2026-12-03T09:42:02.2220919Z / 2026-12-03T09:42:49.8365620Z. Error: `Timed out waiting for new engine log marker: ^DISPLAY Display settings verified\.`. No post-launch preference fingerprint is recorded; do not infer that isolation was verified end-to-end.

`reports/Native-Candidate1/Fresh.log:36–44` records the isolated QA preference key followed by the exact exception `NotSupportedException: DisplayInfo.resolutions is currently not supported on this platform.` Stack: `DisplayOptions.EnumerateMonitorResolutions` → `DisplaySettingsManager.BuildOptions` → `RefreshOptions` → `RefreshMonitors` → `Initialize` → `CombatGame.Start` coroutine. The log identifies Unity 6000.3.8f1 and D3D12. This establishes a real Windows runtime capability failure, despite successful compilation and pure tests. No successful fresh native initialization, window mode transition, layout, or remaining native steps are established by this run. Preserve the failed candidate and both native evidence files. Correct the unsupported enumeration path and verify actual native fallback in the next candidate; terminal release remains pending.

## Candidate 2 build identity, targeted gamepad test and partial native startup evidence

`reports/Build-Candidate2/build-status.txt`, `hashes.json`, `source-commit.txt` and `build-guid.txt` record:

| Field | Recorded value |
|---|---|
| Build ID | `build_500e9c26fce5` |
| Build GUID | `685717bf4ab14502a27c83c48e5f6390` |
| Source commit | `fb2826ebac83c865af4d4e1998dce0c0f603d806` |
| Output | `Builds/WindowsDisplayCandidate2/BeybladeCombatSimulator.exe` |
| Platform | StandaloneWindows64 |
| Build status | completed / Succeeded |
| Size | 129034243 bytes |
| Duration | 23712 ms |
| Warnings / errors | 0 / 0 |
| Recorded build start/end UTC | 2026-12-03T04:18:13.9938003Z / 2026-12-03T04:18:37.7065218Z |
| EXE SHA-256 | `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889` |
| Assembly-CSharp SHA-256 | `4B2946022A841043E19E059FC310FB48B2B36D0D81B30B3218657A6C71E0797F` |

`reports/Native-Candidate2-Tests/Gamepad.xml` (3533 bytes) records targeted PlayMode 1/1 passed, zero failed/skipped/inconclusive, 0.5850878 s. Exact test: `BeybladeCombat.Tests.DisplayGamepadNavigationTests.GamepadMovesSkipsDisabledRowsScrollsAndSubmitsRealDisplayButtons`. This is a filtered fixture (assembly testcasecount 87, test-run total 1), not a full 87-case run or physical gamepad certification. Do not add it to a final full-suite total across revisions.

**Engine startup verified, external native scenario FAILED / incomplete.** `reports/Native-Candidate2/Fresh.log:36–40` records isolated QA key `display.v2.qa.0434d5032ab3434cb1b1bd554432207b`, then `DISPLAY Applying saved display settings.`, `DISPLAY request FullScreenWindow 1920x1080 @ 179999/1000 monitor=12:MSI G244F E2:0`, `DISPLAY verified FullScreenWindow 1920x1080 @ 179999/1000 monitor=12:MSI G244F E2:0`, and `DISPLAY Display settings verified.` This is settled engine readback from the actual Windows player (Unity 6000.3.8f1, D3D12), not merely requested settings. Candidate 1's startup exception did not recur in this log. It establishes engine mode/size/refresh at startup, not native client bounds, caption styles, full desktop coverage, input focus, or screenshot/UI correctness.

`reports/Native-Candidate2/Status.json` records `Failed`, matching EXE/assembly hashes, zero completed steps, absent production and isolated fingerprints before launch, and error `Cannot focus player. Run on unlocked interactive Windows desktop.` Scenario UTC start/end 2026-12-03T09:48:55.2923079Z / 2026-12-03T09:49:11.7739883Z. Cleanup PID 47804, closeRequested true, exited true, exitCode 0, error null. A clean player exit is not scenario success. No native bounds measured, no post-launch fingerprints recorded, no completed transitions/confirmation/persistence steps. Focus failure is external harness evidence, not evidence that a display-mode transition failed. Preserve both files; retry on an interactive desktop or establish equivalent properly labelled evidence. All native acceptance gates remain open.

## Candidate 2 state scenario — real partial assertions, failed overall

`reports/State-Candidate2/player.log` contains exactly 86 `DISPLAY_STATE_QA PASS` markers; `exit.txt` is 1. `qa-id.txt` identifies `02b7881f2ec64d25a968814b7b2bc384`, distinct from external fresh QA; log line 39 gives isolated DisplayStateQA root `cb45f70886914c33b71193f43d4d1520`. The actual player began with explicit Windowed 1280×720, desktop 1920×1080, 180 Hz. Lines 40–58 confirm isolated profile/replay/input, fresh preferences and preserved launch geometry. Lines 59–97 establish draft-only selection, native resolution disable, actual borderless apply with confirmation, pending candidate not persisted, explicit Revert and restored 1280×720 Windowed state; lines 98–145 establish virtual F11, actual full/native and remembered window dimensions, Keep and isolated committed record, real unscaled timeout (not premature) and restored 1920×1080 borderless record. The manager logs native outer 1296×759 within work area 1920×1032 for the Windowed transition; external drag/maximize/restore not proved.

Lines 147–168 establish actual enumerated exclusive choice and alternative rational refresh selection, then request ExclusiveFullScreen 1920×1080 @ 50/1. Exact native error: `dxgi: swapchain SetFullscreenState failed (887a0022).` followed by `Failed to change display to ExclusiveFullscreen...reverting to FullscreenWindow`. Actual mode remains FullScreenWindow 1920×1080 @ 179999/1000; manager reports failure and restores previous confirmed state, including pacing and isolated saved record. Log explicitly records `UNVERIFIED exclusive fullscreen`. Successful exclusive mode is not claimed. Line 169 terminates the scenario: `DISPLAY_STATE_QA FAILURE assertions=86 phase=actual monitor selection System.InvalidOperationException: monitor stepper enabled on multiple connected monitors`. Current QA source `DisplayStateRegression.cs:163–176` documents the same-frame stale interactability check and adds a wait for the UI refresh; this is an authored correction, not proof of rerun success. Monitor switching and subsequent scenario steps remain unverified. Preserve the failed scenario; do not treat 86 PASS markers as a state gate pass.

### Separate live native observation

`reports/State-Candidate2/observer-live.json` records UTC 2026-12-03T09:50:07.8094019Z, PID 17448, HWND 0x5D0740, expected `Observe`. Outer, client and primary monitor bounds all (0,0)-(1920,1080), work area (0,0)-(1920,1032); style 0x94000000; caption/resizable/maximizeBox false, visible true, minimized/maximized false, clientCoversMonitor true, clientWithinWorkArea false (expected for full monitor coverage). Window DPI 96, scale 1, monitor scaling 100%, awareness 2, no observer errors. These raw fields independently demonstrate a visible borderless-sized window covering the actual primary monitor at 100% scaling. `assertionsPassed: true` is in Observe mode, not a dedicated expected-Borderless assertion. Pair with the real state engine log; this is one observation, not proof of fresh-launch bounds, actual exclusive mode, Windowed resize/maximize or other DPI/monitor cases. It does not retroactively change the failed external Native-Candidate2 scenario.

## Candidate 2 priority layout matrix — seven completed cells, not release acceptance

`reports/Matrix-Candidate2-Priority/identity.json` names the actual Candidate 2 executable and matching EXE hash; `Stage: Final` is a harness label, not release approval. At the final inspection of this priority batch the matrix CSV contains seven completed exact-size rows, each 47 captures (39 baseline-comparable, eight supplemental), two explicitly unverified checks (connected roster/live pause). Raw TSV checks reconcile findings as follows:

| Exact size | Status / exit | Captures | Baseline comparable findings → Candidate 2 | Supplemental findings | Total findings | Unverified |
|---|---|---:|---:|---:|---:|---:|
| 1280×1024 | PASS / 0 | 47 | 24 → 0 | 0 | 0 | 2 |
| 1440×1080 | LAYOUT_FINDINGS / 1 | 47 | 0 → 2 | 1 | 3 | 2 |
| 1920×1080 | LAYOUT_FINDINGS / 1 | 47 | 12 → 10 | 1 | 11 | 2 |
| 1280×720 | LAYOUT_FINDINGS / 1 | 47 | 257 → 50 | 29 | 79 | 2 |
| 1024×576 | LAYOUT_FINDINGS / 1 | 47 | 678 → 57 | 39 | 96 | 2 |
| 900×1200 | LAYOUT_FINDINGS / 1 | 47 | 131 → 41 | 28 | 69 | 2 |
| 3840×1080 | LAYOUT_FINDINGS / 1 | 47 | 215 → 33 | 15 | 48 | 2 |

The 1440×1080 three findings are Settings 125% captions (Change difficulty, Display settings) and Display settings 125% refresh stepper text overflow. The 1920×1080 eleven findings are Settings 125%, refresh stepper and home 125% text overflow. The 1280×720 79 findings are all `text-small` below the 10px minimum, including unavailable reasons, cinematic announcement details, battle/replay HUD labels and keyboard hints, and power-surge skip text. Raw TSV grouping confirms all 96 findings at 1024×576 and all 69 at 900×1200 are `text-small`; all 48 at 3840×1080 are `text-overflow`. These are observed findings, not visual acceptance. The seven-cell priority batch totals 329 captures, 306 findings (193 comparable, 113 supplemental), 14 unverified markers. One cell passes; six report layout findings. All other post-fix cells and corrected final matrix are pending at inspection. Preserve these candidate findings for comparison, not as terminal matrix results.

## Candidate 2 focused external native rerun — three steps passed, maximize failed

`reports/Native-Candidate2Focus/Status.json` identifies the same Candidate 2 EXE/assembly SHA-256 as above, isolated QA ID `f99671281c154d6bb2335bf684125c1b`, UTC start 2026-12-03T09:54:39.4551936Z and finish 2026-12-03T09:54:52.9719696Z. Production and isolated fingerprints were absent before launch; post-launch fingerprint evidence is not recorded in this failed scenario. Unlike the initial external attempt, the four recorded focus attempts succeeded (same player/caller session 6, Default caller and input desktops; first attached-foreground, subsequent already-foreground). Exactly three completed steps are marked passed: `Fresh isolated native borderless startup`, `F11 enters windowed and Keep commits`, `Native mouse drag changes client geometry`. Cleanup PID 23408 exited 0; scenario status remains `Failed`.

| Raw native observation | Expected | Actual client | Actual outer window / position | Result |
|---|---|---|---|---|
| `01-fresh-borderless.json` | Borderless | 1920×1080 | 1920×1080 at (0,0) | PASS; full primary monitor coverage, no caption or resize frame |
| `02-f11-windowed-candidate.json` | Windowed | 1280×720 | 1296×759 at (305,136) | PASS; caption, resize frame and maximize box present, inside work area |
| `03-kept-windowed.json` | Windowed | 1280×720 | 1296×759 at (305,136) | PASS; Keep commits |
| `04-drag-resized.json` | Windowed | 1096×694 | 1112×733 at (305,136) | PASS; real mouse drag changes client geometry, still inside work area |
| `05-maximized.json` | Maximized | 1920×1080 | 1920×1080 at (0,0) | **FAIL**; caption/resize/maximize box false, IsZoomed false, outside 1920×1032 work area |

At 2026-12-03T09:54:51.7021374Z, `05-maximized.json` reports style `0x94000000`, visible true, primary monitor coverage true, DPI 96 (100% scaling), awareness 2, `assertionsPassed: false`; exact errors: `Expected caption, resizable frame and maximize box.`, `Expected client within monitor work area.`, `Expected IsZoomed true.` `Fresh.log:36–46` independently verifies actual startup FullScreenWindow 1920×1080 @ 179999/1000 on MSI G244F E2, F11 request/verification of Windowed 1280×720, native outer geometry and Keep. Lines 47–50 then show `DISPLAY System display mode changed.`, request and verification of FullScreenWindow 1920×1080, and a new 15-second confirmation. Thus the OS maximize operation became borderless fullscreen, not a maximized resizable window. This is an observed functional defect (not merely a failed focus attempt or observer assertion); the manager's external-mode handling is implicated by the actual log, but the precise corrected implementation requires rerun. No restore, Alt+Enter, subsequent timeout, reset or relaunch steps completed in this external run. Preserve the original failed focus attempt, this focused partial failure, and the separate state scenario as distinct evidence.

## Candidate 2 remaining layout matrix — all requested rows reconciled

`reports/Matrix-Candidate2-Remaining/identity.json` records the same Candidate 2 player and EXE hash, stage label Final and ten requested sizes. Both priority and remaining `matrix.csv` files now contain all 17 unique requested rows; the final 800×600 row was present at recheck. Raw TSV grouping corroborates the findings. The remaining batch has seven exact-size rows, each 47 captures and two unverified markers; three height-clamped rows have zero captures and one unverified marker each. No replacement size is counted as a pass.

| Requested | Actual | Status / exit | Captures | Comparable findings | Supplemental findings | Total findings | Unverified |
|---|---|---|---:|---:|---:|---:|---:|
| 1366×768 | exact | LAYOUT_FINDINGS / 1 | 47 | 36 | 28 | 64 | 2 |
| 1600×900 | exact | LAYOUT_FINDINGS / 1 | 47 | 2 | 0 | 2 | 2 |
| 1680×1050 | exact | LAYOUT_FINDINGS / 1 | 47 | 6 | 1 | 7 | 2 |
| 1920×1200 | exact | LAYOUT_FINDINGS / 1 | 47 | 13 | 2 | 15 | 2 |
| 2560×1080 | exact | LAYOUT_FINDINGS / 1 | 47 | 19 | 1 | 20 | 2 |
| 2560×1440 | 2560×1207 | ENGINE_SIZE_UNVERIFIED / 1 | 0 | — | — | — | 1 |
| 3440×1440 | 3440×1207 | ENGINE_SIZE_UNVERIFIED / 1 | 0 | — | — | — | 1 |
| 3840×2160 | 3840×1207 | ENGINE_SIZE_UNVERIFIED / 1 | 0 | — | — | — | 1 |
| 1024×768 | exact | LAYOUT_FINDINGS / 1 | 47 | 55 | 33 | 88 | 2 |
| 800×600 | exact | LAYOUT_FINDINGS / 1 | 47 | 82 | 46 | 128 | 2 |

Remaining TSV findings by category: 1366×768 64 text-small; 1600×900 2 text-overflow; 1680×1050 7 text-overflow; 1920×1200 15 text-overflow; 2560×1080 20 text-overflow; 1024×768 88 text-small; 800×600 124 text-small and 4 text-overflow. Across both batches, 14 exact-size cells yielded 658 captures, 630 findings (406 baseline-comparable + 224 supplemental), one passing cell, 13 cells with layout findings, and 31 unverified markers (28 from exact cells and three engine-size mismatches). Compared with 2900 baseline findings over the same 14 exact sizes and 39 common screens, the 406 comparable findings are reduced but nonzero; supplemental findings are reported separately. Candidate 2 matrix execution is complete, not accepted; corrected final matrix and virtual high-resolution evidence remain pending.

## Release evidence outstanding

Initial and second integrated XML results are recorded above. Candidate 1 built cleanly but failed actual native startup. Candidate 2 built cleanly; engine startup, focused native fresh bounds, F11/Keep and mouse drag were verified, but focused native maximize failed. Separate state scenario failed at 86 PASS markers; exclusive success remains unverified. All Candidate 2 matrix rows are reconciled, with one exact-size pass, 13 finding cells and three engine-size mismatches. Terminal release status is NOT ACCEPTED. Final revision regression, corrected native and layout verification, complete standalone evidence and remaining release gates remain pending. Populate this ledger from final evidence when present, with build GUID/hash/size, native test result XML and skipped/explicit counts, exact matrix results (including virtual evidence separately), Win32 observation JSON plus matching engine logs and screenshots, real offline and Photon regression and the final file list. Preserve failed candidates and explain their status. Any unexecuted hardware/feature case stays UNVERIFIED and maps to the manual checklist (Phase 8, `PROMPT.md:109–118`).
