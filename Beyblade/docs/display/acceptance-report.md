# Display release acceptance — evidence ledger

**Status: IN PROGRESS / NOT ACCEPTED.** Read-only review of production and test source, existing baseline artifact, and report directories on 2026-12-03. This ledger is deliberately provisional until final build identity, completed tests, and native observations are available. No Editor, build or commit was performed by the reviewer. Source paths and line numbers describe the inspected working tree and may change during integration. The original symptom is described by `docs/PROMPT.md:11–19`; the supplied reference directory is absent. Do not equate source implementation with verified behavior.

## Baseline and root causes

`reports/baseline.md` identifies immutable `Builds/WindowsDisplayBaseline/BeybladeCombatSimulator.exe`, Unity 6000.3.8f1, build `build_bb64dc6220dd`, zero build errors/warnings, EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`, Assembly-CSharp SHA-256 `62A57319C454587656419774FE58B4167F90B8926B6A8A2485B00FFC96096D4F`. Evidence folders `reports/baseline-priority/` and `reports/baseline-remaining/` contain identity JSON, matrix CSV, per-cell result/TSV, logs and captures. See `PROJECT_NOTES.md` and `ROOT_CAUSES.md` for exact source references, including partial rejections of several original hypotheses.

| Requested size | Actual baseline size | Captures | Findings | Final exact-size evidence |
|---|---|---:|---:|---|
| 1280×720 | exact | 39 | 257 | Pending |
| 1366×768 | exact | 39 | 222 | Pending |
| 1600×900 | exact | 39 | 8 | Pending |
| 1680×1050 | exact | 39 | 8 | Pending |
| 1920×1080 | exact | 39 | 12 | Pending |
| 1920×1200 | exact | 39 | 14 | Pending |
| 1280×1024 | exact | 39 | 24 | Pending |
| 1440×1080 | exact | 39 | 0 | Pending |
| 2560×1080 | exact | 39 | 20 | Pending |
| 2560×1440 | 2560×1207 | 0 | UNVERIFIED | Pending / hardware clamp |
| 3440×1440 | 3440×1207 | 0 | UNVERIFIED | Pending / hardware clamp |
| 3840×2160 | 3840×1207 | 0 | UNVERIFIED | Pending / hardware clamp |
| 1024×768 | exact | 39 | 545 | Pending |
| 800×600 | exact | 39 | 766 | Pending |
| 900×1200 | exact | 39 | 131 | Pending |
| 3840×1080 | exact | 39 | 215 | Pending |
| 1024×576 | exact | 39 | 678 | Pending |
| Total exact | 14 cells | 546 | 2900 | Pending |

Baseline 1280×1024 at 100% HUD scale did not reproduce the reported cut-off Settings controls; actual failures include text size/overflow and 125% layout. The recorded persistent Windowed symptom is not established by CLI windowed baseline runs. Each complete baseline cell also explicitly marks connected roster and independent live pause as unverified. The post-fix harness adds the actual Display settings screen, so raw capture and finding counts may have different denominators; compare common screens/checks and separately report new coverage. Never count clamped native sizes as successful layouts.

## PROMPT.md acceptance criteria (lines 129–138)

| # | Requirement | Current evidence / release disposition |
|---|---|---|
| 1 | Fresh native borderless launch; correct UI at 1920×1080 | **Candidate 1 failed startup; pending corrected standalone.** PlayerSettings already default to FullScreenWindow/native. `CombatGame.cs:61–76` initializes manager before creating HUD and waits while applying, then creates menu. `DisplayPersistence.Defaults()` yields borderless. Actual Candidate 1 `Fresh.log` records a platform `NotSupportedException` before successful display initialization; see evidence below. Host historical desktop is 1920×1200; do not call 1920×1200 native test a 1920×1080 desktop test. Need exact native/actual and matching window evidence, plus layout screenshot. |
| 2 | Three real modes, actual readback in Settings | **Implemented; pending standalone.** `CombatGame.Display.cs` steps all three modes and renders actual snapshot separately from chosen draft. `DisplaySettingsManager.Attempt` sends explicit mode and rational refresh, waits two frames plus bounded settle; `Observe` reads Screen. Need engine logs, native observation, user controls, and unsupported-request fallback evidence. |
| 3 | Supported modes, native mark, refresh and valid filtering | **Pure tests passed; Candidate 1 native enumeration failed.** `DisplayOptions` groups/deduplicates modes and preserves rational rates, filters minimum with lower fallback, identifies native, supports nearest mode. Candidate 1 Windows player throws `NotSupportedException` accessing `DisplayInfo.resolutions`; correction and actual native fallback verification required. No synthetic exclusive options; UI disables resolution/refresh in borderless. Need actual monitor list and all exposed rates verified where feasible. Genuine 4:3/5:4 modes should remain if supported. |
| 4 | Window drag/maximize/size and position persistence | **Implemented in source/configuration; pending native.** YAML allows resizableWindow; manager captures/restores geometry and excludes minimized/maximized rectangles, clamps to monitor work area. Require real Win32 resize/maximize style, actual drag/restore and relaunch using same isolated persisted record. Observer script can validate native styles only when run against real player. |
| 5 | F11/Alt+Enter, 15s auto-revert, reset | **Implemented; pending standalone.** `CombatGame.Display.cs:307–347` routes F11 and avoids native Alt+Enter double trigger, handles Keep/Revert, Escape and countdown. Manager waits for readback before confirmation, uses real-time deadline, restores confirmed state, supports `-reset-display` and safe reset. Need actual key presses, candidate verification, timeout, unchanged confirmed record and next launch, recovery. |
| 6 | All screens, aspect ratios and 2/4/8 HUD, no clip/overlap | **Pending final matrix.** `GameHud.cs` derives safe area and centered max aspect, recalculates virtual scale, keeps backgrounds full. New layout harness audits real coordinator routes, physical font floor 10px, scroll reveal/raycast, siblings and text bounds. Connected eight-slot roster and separate live pause are not covered by disconnected capacity selection/replay pause. Three high-resolution native cells clamped in baseline; Editor virtual layout can separately verify rendered geometry only. |
| 7 | Arena, previews and VFX adapt without crop/stretch/blur | **Implemented in source; pending evidence.** `ArenaPresentation`, `ArenaCinematics`, indexed presentation, `ModelPreview` and cinematic changes use aspect/pixel-rect handling, optional lock, bounded RT resizing. Need final captures across aspects, native tests for projection and real preview RT, runtime resize/VFX quality check; pure projection tests alone cannot establish visual fidelity. |
| 8 | Existing and new tests, clean build, full report/diff/unverified list | **Pending; integrated suites passed, Candidate 1 runtime failed.** Initial EditMode XML records 387/387 passed; initial PlayMode records 77/83 passed, six failed. Second integrated XML records EditMode 389/389 and PlayMode 83/83 passed, including all six former failures. Candidate 1 build succeeded with zero warnings/errors, but native fresh startup failed. Terminal release verification remains pending. Do not reuse historical multi-bey totals as final. Document final identity, all native test counts, compile warnings, standalone layout results, online and offline regression, and manual limitations. |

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

## Release evidence outstanding

Initial and second integrated XML results are recorded above. Candidate 1 built cleanly but failed actual native startup; terminal release status is NOT ACCEPTED. Final revision regression, corrected build and standalone evidence remain pending. Populate this ledger from final evidence when present, with build GUID/hash/size, native test result XML and skipped/explicit counts, exact matrix results (including virtual evidence separately), Win32 observation JSON plus matching engine logs and screenshots, real offline and Photon regression and the final file list. Preserve failed candidates and explain their status. Any unexecuted hardware/feature case stays UNVERIFIED and maps to the manual checklist (Phase 8, `PROMPT.md:109–118`).
