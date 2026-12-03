# Display release acceptance — evidence ledger

**Status: IN PROGRESS / NOT ACCEPTED.** Read-only review of production and test source, existing baseline artifact, and report directories on 2026-12-03. This ledger is deliberately provisional until final build identity, completed tests, and native observations are available. No Editor, build or commit was performed by the reviewer. Source paths and line numbers describe the inspected working tree and may change during integration. The original symptom is described by `docs/PROMPT.md:11–19`; the supplied reference directory is absent. Do not equate source implementation with verified behavior.

## Baseline and root causes

`reports/baseline.md` identifies immutable `Builds/WindowsDisplayBaseline/BeybladeCombatSimulator.exe`, Unity 6000.3.8f1, build `build_bb64dc6220dd`, zero build errors/warnings, EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`, Assembly-CSharp SHA-256 `62A57319C454587656419774FE58B4167F90B8926B6A8A2485B00FFC96096D4F`. Evidence folders `reports/baseline-priority/` and `reports/baseline-remaining/` contain identity JSON, matrix CSV, per-cell result/TSV, logs and captures. See `PROJECT_NOTES.md` and `ROOT_CAUSES.md` for exact source references, including partial rejections of several original hypotheses.

| Requested size | Actual baseline size | Captures | Findings | Historical Candidate 2 comparison (see later Candidate 5/6 sections) |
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

## Final eight-criterion evidence table — provisional, NOT ACCEPTED

The requirement column quotes `docs/PROMPT.md:131–138` verbatim (including its explicit platform/support qualification in criterion 3). The evidence column identifies the actual revision; the outstanding column lists incomplete gates. This is the final report structure, not a terminal verdict. Candidate 6 (`6977f62`, build `build_ebf469a88729`, managed SHA-256 `AEDEA898850BFF314C48DC8B3D7F5C05F65D62B841BCD2C7655F27B22940A16A`) is the current compiled artifact; Candidate 5 successes are prior-artifact evidence only. All eight criteria remain open for prime's final disposition.

| # | Exact PROMPT acceptance wording | Current verified evidence | Outstanding / disposition |
|---|---|---|---|
| 1 | On a 1920×1080 monitor, a fresh launch is **fullscreen (borderless) at 1920×1080**, with no clipped or misplaced UI. | Candidate 2 focused Win32 fresh snapshot: 1920×1080 client/outer covers primary MSI at 179999/1000 Hz, no caption/resize/maximize frame, DPI96. Candidate 5 fresh startup step passed; 1920×1080 exact matrix 47 captures, zero findings. | **PARTIAL.** Candidate 6 fresh no-override native startup and corrected graphical matrix pending. Candidate 5 READY/first step not a complete external run. |
| 2 | In Settings I can choose **Fullscreen Window / Exclusive Fullscreen / Windowed**, and the choice **actually applies**. The screen shows the **real** mode and resolution afterward. | Candidate 5 state exit 0, 135/135: actual Windowed 1280×720 and borderless 1920×1080, UI readback/confirmation, real secondary-monitor switch to 1920×1200 and rollback. Actual 50 Hz exclusive request rejected by DXGI 887a0022, prior mode/record restored. | **PARTIAL; successful exclusive UNVERIFIED.** Candidate 6 focused native-nearest/lower enumerated trials and actual readback/rollback pending. Observe Win32 geometry in applied interval when possible; native geometry alone cannot prove exclusive mode. Do not confuse safe refusal with successful exclusive operation. |
| 3 | The resolution list shows only modes my monitor supports, **native is marked and selected**, refresh rates are selectable, and 5:4/4:3 junk modes don't appear on a 16:9 monitor (unless the display truly supports them). | Candidate 6 EditMode 402/402; option tests cover actual list deduplication/rational variants, filtering/fallback and native marking. Windows `DisplayInfo.resolutions` unsupported exception observed on Candidate 1; source now falls back to current-monitor-only `Screen.resolutions` or verified Win32 catalog, no invented exclusive options. Candidate 5 actual alternate monitor and enumerated 50 Hz selection verified. | **PARTIAL.** Candidate 6 focused catalog and native-nearest/lower-rate UI trial logs pending; successful supported refresh apply unverified. Retain truly supported 4:3/5:4 modes, never exclude solely by monitor aspect. |
| 4 | In Windowed mode the window is **resizable and maximizable**; size/position persist. | Surgical `ProjectSettings` diff verified: width1024→1280, height768→720, resizableWindow0→1. Candidate 2 real F11 Windowed client1280×720, caption/resize/maximize box enabled, actual drag to1096×694; maximize instead incorrectly became borderless and IsZoomed false (raw failed snapshot retained). Later manager correction authored. | **INCOMPLETE; prior maximize FAILED.** Candidate 6 external actual maximize/restore/minimize/focus, remembered normal size/position and graceful restart verification pending; do not infer OS behavior from tests/source. |
| 5 | **Alt+Enter / F11** work. A bad setting **auto-reverts** in 15 s, and **Reset display settings** always recovers. | Candidate 5 state 135/135 proves synthetic F11, real transitions, Keep/Revert, unscaled timeout, reset and custom preference isolation; Candidate 2 external OS F11/Keep passed. Later attempts failed focus or aborted before F11. | **PARTIAL.** Candidate 6 external Alt+Enter/F11, restore and relaunch/reset-launch, timeout and failed-request safety pending. Bounded reader/focus and state observation runners authored; engine Screenmanager registry observations separate from app-key isolation. |
| 6 | **All screens** (including the Settings screen at 1280×1024, and the 2/4/8-player HUD) have **no clipping/overlap** at every size in the test matrix; ultrawide and 4:3/5:4 look intentional. | Baseline 14 exact cells, 546 comparable captures, 2900 findings. Candidate 5 14/14 exact native cells, 658 captures (546 comparable +112 supplemental), zero findings; three height-clamped requests at1207 and 31 unverified markers. Exact virtual rerun 0/3: 135 captures, 659 raw overflow findings, 9 unverified; independently measured scale mismatch suspected, calibrated audit committed. Candidate 6 headless indexed 2/4/8, departure and partial pass, not graphical roster. | **INCOMPLETE.** Candidate 6 corrected native/virtual matrix and positive/negative metric tests pending; preserve raw failures. Actual connected full/partial roster PNGs, visible bounds and dimensions pending; independent live Pause screen absent (scope gap). Three native high-resolution requests remain UNVERIFIED; virtual is not OS proof. |
| 7 | The battle camera and menu 3D previews are **not cropped, stretched, or blurry** at any supported aspect; VFX still look right. | Candidate 5 ordinary PlayMode 84/84 incl real bound preview, camera/HUD/geometry and cinematic tests; state and exact native captures include lock-16:9 and VFX/testbed coverage. Worker 5 observed transient GO occlusion at900×1200/3840×1080 and faint Astral Wings duplicate text at1024×576; `ad8ba4b` compact announcement and managed split clear committed, focused tests authored. | **PARTIAL.** Candidate 6 focused/full PlayMode, fresh visual captures of actual residual cases, all supported aspects, preview resize and camera restoration pending. Do not assert zero visual defects from old automated matrix or source alone. |
| 8 | All existing tests pass; new tests added; project compiles clean; the final report lists root causes with evidence, before/after harness results, files changed, the `ProjectSettings` diff, and **everything UNVERIFIED** with the manual checklist. | Candidate 6 clean build and verified EXE/DLL/GUID, EditMode 402/402; recovery/replay exit0 with prestige and three played authoritative archives; indexed 2/4/8, departure and partial-only exit0, five verified host replays. Candidate 5 ordinary 486/486 after corrected PlayMode, state135/135, exact matrix14/14; prior failures preserved. Root cause/project notes, baseline comparison, surgical diff, source changes and manual checklist present. | **INCOMPLETE.** Candidate 6 focused/full PlayMode and corrected virtual/native/state/graphical evidence pending; Candidate 5 offline Running 2648 markers, genuine Masters attempt1 elimination and attempt2 Masters final launched. Final artifact-specific file-change summary, all unverified cases (DPI125/150/200, unplug, desktop change, sleep/wake, physical gamepad, exclusive where supported, native clamped sizes, absent pause) and prime disposition remain open; no final pass claim. |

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

## Candidate 3 — build, completed state scenario, external readiness failure, priority matrix

`reports/Build-Candidate3/{build-status.txt,source-commit.txt,hashes.json,build-guid.txt}` record the immutable artifact:

| Field | Recorded value |
|---|---|
| Build ID / GUID | `build_3c91bf8edcaf` / `4693fb87c3fd493d990b903226b66441` |
| Source commit | `eb8c5307e461a42670f51a571ce03155bf70d8a0` |
| Output | `Builds/WindowsDisplayCandidate3/BeybladeCombatSimulator.exe` |
| Result / platform | Succeeded / StandaloneWindows64 |
| Size / duration | 129041923 bytes / 22852 ms |
| Warnings / errors | **1 / 0** |
| Recorded build start/end UTC | 2026-12-03T04:31:20.8609357Z / 2026-12-03T04:31:43.7132183Z |
| EXE SHA-256 | `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889` |
| Assembly SHA-256 | `6C1D9EF6723066DD342A3D8484657F2B012DECEC43FA9731559E0F95D713E353` |

The build status establishes exactly one warning. The exact diagnostic subsequently supplied by prime is: `You are building a player, but you have uncompiled code changes. This means that any post-processing or importing code you may have changed will not affect this player build.` The archived identity files contain the warning count, not the diagnostic text; its wording is retained from prime's handoff. Do not label Candidate 3 warning-free or infer which uncompiled changes were implicated without further evidence.

### State scenario: PASS with explicit exclusive limitation

`reports/State-Candidate3/player.log` contains 135 `DISPLAY_STATE_QA PASS` markers and the terminal `DISPLAY_STATE_QA SUCCESS assertions=135 phase=non-risky frame pacing and native reset All assertions passed`; `exit.txt` is 0. The isolated QA ID is `4737d3a8abef4a59b8934d828c6cc2be`, state root `21cc1723c6cf4c37a0faaab3eaa5c0a2`. Actual player starts Windowed 1280×720, desktop 1920×1080. This run completes the state route that Candidate 2 failed, including the settled monitor-stepper check, draft isolation, actual switch to `12:NE160WUM-NXA:0` FullScreenWindow 1920×1200 @ 165/1, verification of Unity's main window display, confirmation and explicit Revert to `12:MSI G244F E2:0` FullScreenWindow 1920×1080 @ 179999/1000 with committed record preserved. Actual VSync/FPS changes, timing-only commit without geometry confirmation, safe native reset, manager events and production display preference untouched are passing assertions. This is actual engine monitor transition evidence, not a Win32 drag/maximize observation.

Exclusive was again actually requested at 1920×1080 @ 50/1 on MSI, rejected by DXGI `swapchain SetFullscreenState failed (887a0022)`, and recovered to the prior borderless 1920×1080 @ 179999/1000 with the isolated record retained. The scenario explicitly logs `UNVERIFIED exclusive fullscreen`; the 135/135 passing state assertions do not certify successful exclusive mode. Unplug and other scaling levels remain unverified.

### External native scenario: FAILED after fresh startup

`reports/Native-Candidate3/Status.json` matches Candidate 3 hashes, isolated QA ID `9939c23284e14bb9ad89f4515137bcdf`, start/end 2026-12-03T10:02:12.9172629Z / 2026-12-03T10:02:43.6334477Z. One passed step (`Fresh isolated native borderless startup`); focus succeeded via attached-foreground (same session 6, Default desktops). `01-fresh-borderless.json` (PID 25736) establishes actual client, outer and primary monitor 1920×1080 at (0,0), work area 1920×1032, style 0x94000000, no caption/resize/maximize box, visible, 96 DPI, 100% scale, awareness 2, assertionsPassed true. `Fresh.log:36–40` independently verifies FullScreenWindow 1920×1080 @ 179999/1000 on MSI. The next F11 step times out: `Timed out waiting for new engine log marker: ^DISPLAY Keep these settings\? Reverting in 15 s\.` No toggle/confirmation marker follows startup in the log. Status Failed, cleanup exit 0, no post-launch preference fingerprints. Successful foreground focus did not establish coordinator input readiness; this is a readiness failure hypothesis, not proof that F11 was received or rejected by the game. No corrected native maximize/restore proof from Candidate 3.

### Priority matrix (eight exact cells)

`reports/Matrix-Candidate3-Priority/identity.json` names Candidate 3 player and matching EXE SHA-256; `matrix.csv` records 47 captures per exact-size cell, 39 baseline-comparable and eight supplemental, two unverified markers per cell. Stage Final is only the harness label.

| Requested = actual | Exit / result | Captures | Findings |
|---|---|---:|---:|
| 800×600 | 0 / PASS | 47 | 0 |
| 1024×576 | 0 / PASS | 47 | 0 |
| 1280×720 | 0 / PASS | 47 | 0 |
| 3840×1080 | 1 / LAYOUT_FINDINGS | 47 | 1 |
| 900×1200 | 0 / PASS | 47 | 0 |
| 1920×1080 | 0 / PASS | 47 | 0 |
| 1280×1024 | 0 / PASS | 47 | 0 |
| 1440×1080 | 0 / PASS | 47 | 0 |

Total 376 captures, seven passing cells, one comparable finding and zero supplemental findings; 16 unverified markers. The exact remaining finding in `3840x1080/layout.tsv` is `home-125`, `text-overflow`, `Home showcase/Home footer/Home context`: local (1041.63, 86.18), preferred 595.1013×98.05217, text `Physics-driven competitive spinning-top battles Level 1 • 647 SUPI`. Other nine requested matrix cells have not been established on Candidate 3; earlier Candidate 2 results cannot be carried forward as passes.

## Post-Candidate 3 changes and Candidate 4 build snapshot

The exact source delta from Candidate 3 (`eb8c530`) to `dd31aca1b615592e651643c61ee4f363a4b15d3d` comprises three files, 100 insertions and 3 deletions, not compiled into Candidate 3:

- `Assets/Project/Scripts/Core/CombatGame.Display.cs`: Windows standalone-only, isolated native QA GUID detection, `ObserveNativeDisplayQaInput` readiness marker after focused Menu with current enabled keyboard, idle manager/no confirmation and F11 released; logs actual F11 edge/current device, focus, enabled/held, applying/modal and acceptance predicate. Called from real `UpdateDisplayUi`; diagnostic only, no queued input or changed normal toggle behavior.
- `Assets/Project/Scripts/Ui/GameHud.Showcase.cs`: compact footer anchors change lower .02→.005 and upper .135→.14, using existing lower margin to fit two-line 125% context without taking dashboard space.
- `Documentation/QA/Invoke-WindowsNativeDisplayQA.ps1`: adds `GetAsyncKeyState`, foreground-owned neutral input wait (300 ms quiet within five seconds), same-GUID READY marker requirements (focused Menu, enabled, idle), captures F11 edge after per-input log offset and requires accepted/current/focused/enabled. No retry or unrelated-window input. Script waits for readiness after verified fresh borderless step and before F11. Source correction is not evidence of successful external input.

Candidate 4 build was underway at assignment and completed during inspection. `reports/Build-Candidate4` now records source `dd31aca1b615592e651643c61ee4f363a4b15d3d`, build `build_b1da36510308`, GUID `c47b6eca7a6a4d0bab10c038bb599798`, `Builds/WindowsDisplayCandidate4/BeybladeCombatSimulator.exe`, Succeeded StandaloneWindows64, 129043459 bytes, 19097 ms, **0 warnings / 0 errors**, recorded start/end UTC 2026-12-03T04:36:46.2526153Z / 2026-12-03T04:37:05.3498559Z. EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`; assembly SHA-256 `C199E2B1DA9C7E4D3097812D9DFA1349ADBFBF475C3AF659E5ACD4FDFF65136B`. Therefore these changes are now represented in Candidate 4 build identity, not in Candidate 3. The observed `Native-Candidate4/Status.json` snapshot was Running with one passed fresh borderless step, no finishedUtc; no terminal scenario claim. The Candidate 4 state/matrix/full regression gates remain pending.

## Candidate 4 — complete native layout matrix, EditMode and aborted external scenario

The Candidate 4 build identity is recorded above. `reports/Native-Candidate4-Tests/EditMode.xml` (364938 bytes) reports 402 total, 402 passed, zero failed/skipped/inconclusive, result Passed, duration 149.0269599 s. The XML includes 23 passing DisplayArenaAspectTests, 26 DisplayOptionsTests and 25 DisplayPersistenceTests. These are Candidate 4 EditMode results, not a final combined suite or Candidate 5 results; a matching final PlayMode run remains pending.

`reports/Matrix-Candidate4/identity.json` identifies the Candidate 4 player and matching EXE SHA-256; all 17 requested rows appear in `matrix.csv`. Fourteen exact-size cells contain 47 captures each (39 comparable and eight supplemental). The three mismatched resolutions remain explicitly unverified, not passes.

| Requested | Actual | Exit / status | Captures | Findings | Unverified |
|---|---|---|---:|---:|---:|
| 1280×720 | exact | 0 / PASS | 47 | 0 | 2 |
| 1366×768 | exact | 0 / PASS | 47 | 0 | 2 |
| 1280×1024 | exact | 0 / PASS | 47 | 0 | 2 |
| 1440×1080 | exact | 0 / PASS | 47 | 0 | 2 |
| 1600×900 | exact | 0 / PASS | 47 | 0 | 2 |
| 1680×1050 | exact | 0 / PASS | 47 | 0 | 2 |
| 1920×1080 | exact | 0 / PASS | 47 | 0 | 2 |
| 1920×1200 | exact | 1 / LAYOUT_FINDINGS | 47 | 3 | 2 |
| 2560×1080 | exact | 0 / PASS | 47 | 0 | 2 |
| 2560×1440 | 2560×1207 | 1 / ENGINE_SIZE_UNVERIFIED | 0 | — | 1 |
| 3440×1440 | 3440×1207 | 1 / ENGINE_SIZE_UNVERIFIED | 0 | — | 1 |
| 3840×2160 | 3840×1207 | 1 / ENGINE_SIZE_UNVERIFIED | 0 | — | 1 |
| 1024×768 | exact | 0 / PASS | 47 | 0 | 2 |
| 800×600 | exact | 0 / PASS | 47 | 0 | 2 |
| 900×1200 | exact | 0 / PASS | 47 | 0 | 2 |
| 3840×1080 | exact | 0 / PASS | 47 | 0 | 2 |
| 1024×576 | exact | 0 / PASS | 47 | 0 | 2 |

Totals: 658 captures, 13/14 exact-size passes, three comparable findings, zero supplemental findings, 31 unverified markers (28 connected-roster/live-pause markers plus three size mismatches). The previous Candidate 3 ultrawide footer finding is absent in Candidate 4. `1920x1200/layout.tsv` records three `text-overflow` findings: home-125 mode description `Tournaments and encounters` (local 313.62×51.14, preferred 333.9366×58.4389); home-125 profile values `LEVEL 1 • 647 SUPI 0 wins / 3 losses • 138 XP` (local 396.39×90.58, preferred 402.2418×108.5294); setup-125 availability reason `Unavailable — Only one owned choice. Earn or buy more in Shop.` (local 669.16×52.16, preferred 758.1879×58.4389). This is a complete Candidate 4 matrix execution, not complete layout acceptance or virtual high-resolution verification.

**External native Candidate 4 aborted, not passed.** `reports/Native-Candidate4/Status.json` retains the raw Running snapshot with one passed fresh isolated native borderless startup step at 2026-12-03T10:08:11.5223676Z, matching Candidate 4 hashes and QA ID `5842588c3d094644aecd21a5f95c4c6c`; `error` and `finishedUtc` are null. `Fresh.log:36–41` verifies FullScreenWindow 1920×1080 @ 179999/1000 on MSI and the exact readiness marker `DISPLAY_NATIVE_QA READY id=5842588c3d094644aecd21a5f95c4c6c frame=4 focused=True screen=Menu keyboard=1 layout=Keyboard enabled=True idle=True`. `Abort.txt` explicitly records prime abort after over 100 seconds following fresh startup: READY existed but the script never recorded readiness/focus completion or injected F11; owned player PID 38608 closed and wrapper PID 38084 stopped. Status.json intentionally preserved as raw Running; not a pass. There is no F11 edge, maximize/restore, relaunch or terminal native success in this run. Do not rewrite the raw status or infer a game input failure from a hung harness.

## Post-Candidate 4 correction and Candidate 5 build snapshot

Commit `d547d6cb765f22eefb1b9313750cd6dc5027486c` (Resolve remaining 16:10 text bounds and bound native activation) changes three files, 62 insertions / 41 deletions: compact home mode description and profile value anchor bounds in `GameHud.Showcase.cs`, availability reason bounds in `GameHud.cs`, and `Documentation/QA/Invoke-WindowsNativeDisplayQA.ps1` removes input queue attachment/synchronous activation, bounds direct activation to 1500 ms and foreground verification to 15 seconds, records phases and partial status, observes held keys, requires owned foreground/neutral input and preserves failed cleanup evidence. These changes were not compiled into Candidate 4; the Candidate 5 build was underway at assignment and completed during review.

`reports/Build-Candidate5` identifies source `d547d6cb765f22eefb1b9313750cd6dc5027486c`, build `build_65212c0f870f`, GUID `866d66af93d94ec1948fe59a8bbddc00`, output `Builds/WindowsDisplayCandidate5/BeybladeCombatSimulator.exe`, Succeeded StandaloneWindows64, 129043459 bytes, 21549 ms, 0 warnings / 0 errors, recorded start/end UTC 2026-12-03T04:45:43.7972948Z / 2026-12-03T04:46:05.3472321Z. EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`; assembly SHA-256 `7AE374B5E908512972AF4E592417C5AEAA9D7045B931090A99521ED8066FFA12`. At inspection `Native-Candidate5/Status.json` was Running, QA ID `9fa38926bc624dfb8018c46ae2b044be`, zero steps, waiting for the isolated native QA persistence key marker; no terminal result claimed. Corrected matrix/native results and final regression remain pending.

## Candidate 5 — corrected 16:10 layout and aborted native harness

The build identity above remains the reference artifact. `reports/Native-Candidate5/Status.json` preserves the raw Running state, matching both Candidate 5 hashes, QA ID `9fa38926bc624dfb8018c46ae2b044be`, and exactly one passed fresh isolated native borderless startup step at 2026-12-03T10:16:50.4102226Z. `Fresh.log:36–41` verifies FullScreenWindow 1920×1080 @ 179999/1000 on MSI and `DISPLAY_NATIVE_QA READY id=9fa38926bc624dfb8018c46ae2b044be frame=4 focused=True screen=Menu keyboard=1 layout=Keyboard enabled=True idle=True`. Status records player PID 25516, same session 6, Default desktops, already-foreground and focused true. The final recorded phase was `Input: wait for neutral keyboard and mouse` at 2026-12-03T10:16:50.4842014Z. `Abort.txt` explicitly records prime abort because the harness stalled in that added scan before F11, despite READY and owned foreground; player/wrapper cleanup was attempted. No F11 edge, completed toggle, maximize/restore or terminal native pass. Preserve raw status and abort separately; no fabricated exit code or cleanup success.

The subsequent QA-only commit `18168eb` (one file, 1 insertion/26 deletions) to `Documentation/QA/Invoke-WindowsNativeDisplayQA.ps1` removes `GetAsyncKeyState`, `HeldKeys`, `Wait-NeutralInput` and its readiness/key/drag call sites. The readiness snapshot now records `foregroundVerified` rather than claiming neutral input; the GUID-scoped READY and F11_EDGE checks, owned foreground verification and bounded activation remain. No production source change is implied by this harness correction. A subsequent run must retain its own evidence and identify the script revision; a QA-only change does not require rebuilding the unchanged player.

`reports/Native-Candidate5-Tests/EditMode.xml` records 402/402 passed, zero failed/skipped, result Passed, duration 148.0281987 s. During recheck, `reports/Native-Candidate5-Tests/PlayMode.xml` (87828 bytes) appeared and records 84 total, 81 passed, three failed, zero skipped/inconclusive, result `Failed(Child)`, duration 48.6062863 s. DisplayBoundPreviewTests and DisplayGamepadNavigationTests passed. Preserve the failed XML and exact failures:

| Failed test (BeybladeCombat.Tests namespace) | Actual assertion / source |
|---|---|
| `BattleHudPolishRuntimeTests.ExactTelemetryAndStaticModesPreserveLiveActionContract` | Expected less than 200.0f, actual 210.0f; `BattleHudPolishRuntimeTests.cs:216` |
| `MatchCinematicBannerTests.RealPhases_ExpireWithoutInventedCountdown_AndRepeatIsIdempotent` | Expected greater than 0.939999998f, actual 0.928034782f; `MatchCinematicBannerTests.cs:67` |
| `VfxTestbedMenuTests.RealHudSplitRetainsEveryActionAndRestoresGenericLayout` | Expected 0.625f ± 9.99999975E-05f, actual 0.0250000004f; `VfxTestbedMenuTests.cs:91` |

These are observed assertions, not independently diagnosed root causes. `PlayModeRerun.xml` (87827 bytes) repeated exactly these three failures, 81/84 passed, zero skipped/inconclusive, `Failed(Child)`, 65.3351673 s. Both failed runs are preserved. Following test-only commit `0f8751d` (Assert responsive HUD and cinematic geometry instead of legacy fixed bounds; three PlayMode fixture files, 98 insertions/7 deletions), `PlayModeFinal.xml` (84918 bytes) records 84/84 passed, zero failed/skipped/inconclusive, `Passed`, 69.694727 s. All three former failures individually pass, as do DisplayBoundPreviewTests and DisplayGamepadNavigationTests. This establishes the corrected ordinary suite, not explicit virtual test success or a newly built player: the changes are test-only. Together the archived Candidate 5 EditMode and corrected ordinary PlayMode results are 486/486, with the explicit virtual suite reported separately below.

`reports/Matrix-Candidate5/matrix.csv` at final recheck contains all 17 requested rows and fourteen exact-size PASS cells: 1920×1200, 1280×720, 1366×768, 1280×1024, 1440×1080, 1600×900, 1680×1050, 1920×1080, 2560×1080, 1024×768, 800×600, 900×1200, 3840×1080 and 1024×576. Each has 47 captures, zero comparable/supplemental findings and two unverified markers. Thus the specific Candidate 4 1920×1200 three-finding cell is now clean at the exact requested size (47 captures, exit 0). Three additional rows (2560×1440 → 2560×1207; 3440×1440 → 3440×1207; 3840×2160 → 3840×1207) are `ENGINE_SIZE_UNVERIFIED`, exit 1, zero captures and one unverified marker each. Total 658 captures, 14/14 exact passes, zero findings, 31 unverified markers (28 on exact cells and three size mismatches). Candidate 5 native matrix execution is complete; this is not 17/17 acceptance, and virtual/high-resolution coverage and remaining release gates remain pending.

### Candidate 5 completed state scenario

`reports/State-Candidate5/player.log` contains exactly 135 `DISPLAY_STATE_QA PASS` markers and terminal `DISPLAY_STATE_QA SUCCESS assertions=135 phase=non-risky frame pacing and native reset All assertions passed`; `exit.txt` is 0, `qa-id.txt` is `27566683791f493897fdf2f66fd29267`, isolated state root `aca81dac915e4d52b927fb1eee097422`. Actual player starts Windowed 1280×720, desktop 1920×1080, D3D12/Unity 6000.3.8f1. Verified actual engine Windowed/borderless transitions, draft/confirmation/Keep/Revert/timeout, monitor stepper and actual switch to `12:NE160WUM-NXA:0` FullScreenWindow 1920×1200 @ 165/1 then rollback to `12:MSI G244F E2:0` 1920×1080 @ 179999/1000, pacing and safe reset; production display preference untouched assertion passed. The six archived `Screenshots/` files are `state-01-borderless-confirmation.png`, `state-02-kept-borderless.png`, `state-03-windowed-confirmation.png`, `state-04-auto-reverted-borderless.png`, `state-06-reset-native.png`, `state-extra-monitor-confirmation.png`. Actual exclusive request 1920×1080 @ 50/1 again failed with `dxgi: swapchain SetFullscreenState failed (887a0022).` and verified restoration of prior borderless mode. The explicit `UNVERIFIED exclusive fullscreen` marker means successful exclusive operation is not certified despite state PASS/exit 0. Do not equate synthetic state input with external OS maximize/restore or physical hotkey proof.

### Candidate 5 no-neutral external rerun — terminal focus denial

`reports/Native-Candidate5NoNeutral/Status.json` matches Candidate 5 EXE/assembly hashes, isolated QA ID `a57557baa6884374a33397549741dc7b`, start/end UTC 2026-12-03T10:24:23.5577868Z / 2026-12-03T10:24:44.5035872Z. Exactly one step passed (fresh isolated native borderless startup). `Fresh.log:36–41` verifies actual FullScreenWindow 1920×1080 @ 179999/1000 and same-GUID READY at frame 4; raw `01-fresh-borderless.json` preserved. Focus attempt PID 41312, both sessions 6, Default desktops, foreground PID 12052 before and after, method `activation-denied`, focused false. Terminal status Failed, phase `Focus: verify owned foreground (bounded)`, exact error `Cannot focus owned player HWND (activation-denied). Run on unlocked interactive Windows desktop or manually activate the player.` Cleanup closeRequested/exited true, exitCode 0, error null. No F11 sent or completed toggle/maximize/restore. Unlike the original C5 scan hang, the bounded harness terminated and cleaned up; no native scenario pass. Commit `a230c87` (Restore bounded owned-window activation fallback) is QA script-only, one file, 58 insertions/10 deletions; its corrected focus path requires actual rerun evidence, not production rebuild or presumed success.

### Explicit virtual high-resolution suite — initial startup failures

`reports/Native-Candidate5-Tests/VirtualInitial.xml` (14500 bytes) records 0/3 passed, three failed, zero skipped/inconclusive, `Failed(Child)`, duration 2.706117 s. Each explicit `BeybladeCombat.Tests.DisplayVirtualLayoutTests` case (`Layout2560x1440`, `Layout3440x1440`, `Layout3840x2160`) failed with `DISPLAY_LAYOUT_QA FAILURE assertions=6 phase=startup System.InvalidOperationException: QA keyboard layout supports background delivery` at `OfflineRegression.cs:204` / `Check:2836`. Teardown additionally logs `Invalid index 0 7 1`, `Invalid index 1 7 2`, and `Invalid index 2 7 3`, respectively. No high-resolution screen/layout pass is established. Commit `5ce613f` (Isolate graphical Editor input routing and restore virtual GameView sizes) changes only `DisplayVirtualLayoutTests.cs` (86 insertions/19 deletions); its corrected run remains pending at inspection. Preserve initial failed XML; do not weaken the actual virtual size requirement or infer Windows native mode from GameView geometry.

### Candidate 5 scoped-focus external attempt — aborted before F11

`reports/Native-Candidate5ScopedFocus/Status.json` matches Candidate 5 EXE and assembly hashes, QA ID `0f8cbf8131884c4a85d2a89afdb60af5`, start 2026-12-03T10:27:58.0132314Z. Raw Running snapshot records one passed fresh startup at 10:28:04.2092239Z, PID 44596, caller/player session 6, Default desktops, method `attached-foreground`, focused true. `Fresh.log:36–41` records verified FullScreenWindow 1920×1080 @ 179999/1000 on MSI and same-GUID READY at frame 4. Last phase `WaitLog: ^DISPLAY_NATIVE_QA READY id=0f8cbf8131884c4a85d2a89afdb60af5 ` began 10:28:04.3075518Z. `Abort.txt` explicitly records prime abort after the READY wait remained stuck over 44 seconds despite a 30-second timeout; exact blocked call unproven, cleanup attempted, no F11. Keep raw Running and abort note; no terminal success/cleanup exit code inferred. This is distinct from prior scan stall and bounded focus denial.

QA-only commit `4c49415` (Bound native log reading and record precise QA phase traces; one PowerShell file, 128 insertions/36 deletions) adds a bounded worker for shared file reads, marker scan, process-exit observation and trace writes with per-stage diagnostics in `LogWaitTrace.log`, regex timeout, cancellation and deadline-bounded join; status writes and marker offsets are also bounded. This is an authored harness correction, not successful input or native verification. No production rebuild needed for script-only delta; await independent rerun evidence.

### Candidate 5 offline and indexed Photon regression — terminal indexed, active offline

`reports/Offline-Candidate5/Status.json` recorded Running, start 2026-12-03T10:29:19.7315738Z, wrapper PID 10912, player PID 48272, exact Candidate 5 hashes, offline 1920×1080, null exitCode/terminalMarker/error. `Player.log` establishes isolated root `c4cc900e08ce4cd1a935d1dd54cd63a1`, actual Windowed 1920×1080, desktop 1920×1080, Unity 6000.3.8f1/D3D12. At inspection 953 `OFFLINE_QA PASS` markers and no terminal success/failure marker; most recent observed launch action checked the displayed charge and pose. This is partial evidence only, not a completed offline regression.

`reports/Indexed-Candidate5/summary.json` now records all four completed scenarios, each exit 0; prime confirms terminal orchestrator exit 0. Independent per-peer logs contain the actual terminal markers, not merely room creation. Raw summary preserves terminal state vectors and log paths.

| Scenario | Capacity / round | Winner / reason / elapsed (s) | Peer terminal evidence | Host replay ID / frames |
|---|---|---|---|---|
| 2-complete | 2 / 2 | 1 / SpinOut / 141.521 | 2 PASSED | `5ef0ed314fad4a9d8f713099ac1f6924` / 484 |
| 4-complete | 4 / 4 | 0 / SpinOut / 128.242 | 4 PASSED | `5752c68b0c73442d87c4f29f41c381b9` / 438 |
| 8-complete | 8 / 7 | 5 / SpinOut / 105.579 | 8 PASSED | `cf059334d19445f695976aa3debcd0b4` / 361 |
| 4-departure | 4 / 4 | 1 / SpinOut / 138.446 | 3 PASSED, slot 2 DEPARTED | `cfd235be9fc744bcb51e06473970234a` / 474 |

The departure host and surviving peers log `BCS_SMOKE INDEXED CONTINUED count=4 departed=2 elapsed=0.888`; the departed peer logs `DEPARTED count=4 slot=2 round=4`. Four host logs independently contain `HOST REPLAY VERIFIED`. This establishes the indexed matrix, not a separate continuous recovery/rejoin/playback scenario or connected graphical roster screenshots. Offline remained Running at recheck (1429 PASS markers at the recorded snapshot, no terminal marker); do not treat that count as a terminal pass.

### Explicit virtual rerun — actual sizes reached, layout findings remain

`reports/Native-Candidate5-Tests/VirtualRerun.xml` (266921 bytes) records 0/3 passed, 3 failed, zero skipped/inconclusive, `Failed(Child)`, 132.5498632 s. Unlike VirtualInitial, each corrected fixture reaches the requested actual Editor GameView dimensions, executes 45 screens and 344 assertions before failing the zero-findings requirement. All three roots were already archived by prime; source and destination were verified read-only by relative path and SHA-256 for all 51 files per root, zero mismatches. Originals remain in `DisplayVirtualLayoutQA/<GUID>`; archives under `reports/Virtual-Candidate5-<GUID>/` retain 45 PNGs, raw TSV, profiles and replays each.

| Exact virtual size | Root GUID | Screens / PNGs | Reachability PASS rows | Text-overflow findings | UNVERIFIED |
|---|---|---:|---:|---:|---:|
| 2560×1440 | `8c04366110ab46d5918e2a1ccfc80f72` | 45 / 45 | 396 | 87 | 3 |
| 3440×1440 | `74cea78d2184482989b3302c10e90483` | 45 / 45 | 396 | 101 | 3 |
| 3840×2160 | `8f3d7636cbf1484591e70060f41a70ae` | 45 / 45 | 396 | 471 | 3 |
| Total | three roots | 135 / 135 | 1188 | 659 | 9 |

Each root explicitly leaves connected roster, absent live Pause screen and Editor-native aspect-lock Apply unverified. Findings are all `text-overflow`; no claim that they are all production defects or false positives. The XML terminal failure remains valid pending a measurement audit and corrected rerun.

### Independent measurement and residual visual review (preliminary)

Worker 4 measured actual RPM glyph bounds 220×38 px at scale 1.333, 235×41 at 1.414, and 332×59 at 2.0: approximately 165–166×29 logical units, fitting a 41-unit logical height. Raw TSV reports preferred heights 50.25, 53.03301 and 76 against that same 41-unit rect; division by canvas scale gives approximately 38 logical units. Worker 8 independently measured the 2560×1440 125% Graphics heading: rect 631.6×40 local, scale 1.6667, physical rect 1052.7×66.7, QA preferred physical 1078×165, actual glyph approximately 645×33 px on one line. These independently reported measurements suggest a scale-space mismatch in preferred-size auditing; a double-scale explanation is suspected, not yet proven by a runtime test. Raw findings must remain intact until the diagnosis and regression are verified; no threshold loosening or retrospective PASS.

Worker 5's preliminary visual audit reports the transient GO banner partially obscuring competitors at 900×1200 and 3840×1080, and faint duplicate text behind controls during Astral Wings at 1024×576 (idle clean). The latter cause is unverified; worker investigation underway. These residual visual observations are distinct from zero automated native findings and must not be silently dismissed. The three-worker measurements/observations are attributed handoff evidence, not claimed as this reviewer's independent image measurements.

### Final settings diff verification

`git diff 8d052f4 -- ProjectSettings/ProjectSettings.asset` independently confirms only defaultScreenWidth 1024→1280, defaultScreenHeight 768→720, resizableWindow 0→1. No unrelated YAML settings change is present in that diff.

## Post-Candidate 5 integrated source — verification pending

The following committed changes are beyond the Candidate 5 managed assembly (`d547d6c`). Prime reports integrated recompilation completed cleanly. EditMode was running at initial inspection; on recheck `reports/Native-Candidate6-Tests/EditMode.xml` (364951 bytes) records 402/402 passed, zero failed/skipped/inconclusive, `Passed`, duration 133.3446016 s. This is actual successor EditMode evidence only; new focused PlayMode tests and full PlayMode remain pending. Candidate 6 build identity is now recorded separately below. Preserve the Candidate 5 identity, raw matrix and virtual failures.

| Commit | Verified source change | Required evidence |
|---|---|---|
| `9f62cc4` | Matrix script requires managed assembly, rejects competing players and records EXE + DLL SHA-256. Native script separately observes sorted Unity `Screenmanager` registry names, kinds, values and SHA-256 (Base64) fingerprints at fresh/restart/close/failure stages; never restores these engine-owned values. | Fresh identity and native status with engine preference observations; application confirmed-key isolation is not proof Unity engine preferences stay unchanged. |
| `34ff324` | QA `MeasureLayoutText` regenerates text with actual generation settings, calibrates best-fit units with fixed-size probe, converts raster font sizes once and logs glyph/extents/preferred-local metrics. Rich-text explicit sizes retain logical generation scale. Existing 5% + 2-unit overflow tolerance and 10 physical-pixel floor remain. | `DisplayTextMeasurementTests.BestFitMatchesFixedFontGeometryAtFractionalCanvasScales` and `GenuineTruncationOverflowAndSmallFontStillFail` authored, not yet executed; corrected virtual and native matrix must run. No retrospective reclassification of 659 findings. |
| `4643e54` | State QA logs actual mode catalog and predeclares native-nearest rational refresh and distinct lower enumerated refresh at the same size/monitor; requires foreground immediately before apply. Checks direct Unity refresh, candidate persistence isolation and desktop/UI rollback independently for each trial. | Actual focused trials, exact readback or explicit refusal/rollback; unfocused trial is inconclusive, absent alternate remains unverified. Candidate 5's 50 Hz refusal is not evidence of native-nearest capability. |
| `ad8ba4b` | Production battle announcement now compact (24% safe width), positioned below clock/remaining strip, with side-by-side headline/detail and 125% HUD allowance; managed split testbed always enables viewport clear, including ordinary split. Adds focused `BattleAnnouncementUsesCompactHudGapAndRetainsDetail` and `ManagedTestbedClearsWholeOutputAndRestoresCameraOnExit` tests. | Fresh rendered GO/testbed captures at residual cases and focused/full tests; do not assert ghosting/occlusion fixed from source alone. |
| `6977f62` | Opt-in `-CaptureLobby -CaptureWidth N -CaptureHeight N` indexed harness launches graphical host only, guests remain headless. Host checks actual authoritative all-ready roster, visible UI/action/empty-slot text and viewport fit at requested dimensions; captures real PNG before round starts, requires matching round, decodes PNG dimensions, hashes file and checks binary identity before/after. | Actual full/partial connected lobby captures plus independent peer completion. Default headless mode unchanged; prior indexed results cannot certify graphical roster visibility. |

At latest inspection Candidate 5 offline remains Running (matching hashes, null exitCode/terminalMarker/error), with exactly 1877 `OFFLINE_QA PASS` markers and no terminal SUCCESS/FAILURE marker. The latest log records the `career championship elite_cup attempt 1` phase, including real high-quality launch timing/tilt and selected stadium checks. Candidate 5 indexed matrix remains terminal exit 0 with all four scenario rows and four host replays; do not carry these forward as new-artifact terminal results. New production presentation and QA source require fresh verification.

## Candidate 6 build identity — clean build, recovery complete

`reports/Build-Candidate6/build-identity.json` and `build-status.txt` establish the new Windows standalone artifact. Read-only SHA-256 recomputation of both actual binaries and the `boot.config` GUID check all match the recorded identity. HEAD at inspection matches the recorded source commit.

| Field | Recorded value |
|---|---|
| Source commit | `6977f62c742b435d46fb83838c81bcf947eaf5ed` |
| Build ID / GUID | `build_ebf469a88729` / `264cb88ca20f4c9b91ac207ac917a487` |
| Output | `Builds/WindowsDisplayCandidate6/BeybladeCombatSimulator.exe` |
| Platform / result | StandaloneWindows64 / Succeeded |
| Size / duration | 129059331 bytes / 34360 ms |
| Warnings / errors | 0 / 0 (empty warning/error arrays) |
| Recorded build start/end | 2026-12-03T05:34:51.0984302Z / 2026-12-03T05:35:25.4584453Z |
| Identity captured UTC | 2026-12-03T11:06:06.0497831Z |
| EXE SHA-256 | `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889` |
| Assembly SHA-256 | `AEDEA898850BFF314C48DC8B3D7F5C05F65D62B841BCD2C7655F27B22940A16A` |

The full output file manifest and build steps are preserved in `build-status.txt`; the unchanged launcher EXE hash alone cannot distinguish Candidate 5 and Candidate 6. The managed assembly hash and build GUID identify the new artifact. Clean build and earlier EditMode results are not proof of native, visual, or online completion.

### Candidate 6 headless continuous recovery and replay — terminal pass

`reports/Recovery-Candidate6/orchestrator-exit.txt` contains 0. Prime confirms the original orchestrator output PASSED and invocation with `-RequirePrestige`; the archived six role logs all name Candidate 6 binary paths and independently contain the required stage markers. Guest and replay logs end with `BCS_SMOKE PASSED recovery` and `BCS_SMOKE PASSED replay playback`, respectively. The actual room was `asia@BCS-99aab2435f55`, protocol 5, Fusion 2.1.4. All six roots are distinct, all roles have `NO LOCAL REWARDS` (22 total markers), none contains `BCS_SMOKE FAILED`. Compared the logs against `Invoke-OnlineRecoverySmoke.ps1` post-playback assertions.

| Stage | Actual evidence |
|---|---|
| Admission | Altered catalog rejected; protocol probe 4 vs current 5 rejected (`ConnectionRefused`); two host refusal markers; missing-room diagnostic then successful retry; third peer refused with pair intact round 2. |
| Launch timeout | Round 2 one launch committed, other absent; both peers reset to round 3, waited 29.949 / 29.881 s (host/guest), negative assertions and ready UI verified. |
| Launch departure | Round 3 guest voluntary leave clean, host reset, same-room fresh join, both ready round 5. |
| Completed matches | Host/guest exact results and locked selections match rounds 5 and 6; rematches requested and fresh rounds verified. |
| Prestige / equal access | Round 6 host `blade_solaris/ratchet_anchor/tip_needle/Right`, guest `blade_frostbite/ratchet_feather/tip_ball/Left`, stadium `bank`; both identical replicated selections and `EXPANDED EQUAL ACCESS` markers. Host actual keyboard J launch charge 0.770074, quality 0.962593, rpm 7462.593, aim 2.752, tilt 9.001, Right; guest pointer launch. |
| Negative controls | Invalid remote loadout, stale ready, malformed control and RPC spam rejected/bounded; sender throttling and expiry; resets iterations 1–4, authoritative applied control 2–4, live pre-loss control round 7 and abandoned state cleared; stale round 7 request rejected after rejoin round 8. |
| Recovery | Guest recoverable round 7, reconnect API succeeds same room, both ready/running round 8 (elapsed 0.654/0.671 s). Host `HOST ABRUPT EXIT round=8` then final `NO LOCAL REWARDS`; guest reports host loss Timeout, match abandoned, rejoin failure recoverable, hosts `BCS-99aab2435f55-recovery` round 1, leaves and PASSED. |
| Host departure semantics | Orchestrator requires ordered running, abrupt exit and final no-rewards evidence before waiting for self-exit or forcibly terminating its owned host. Prime reports forced host departure; per-process logs and exit file alone do not preserve the orchestrator's `mode=orchestrator-forced`/host exit-code line, so no unverified numeric host exit code is asserted. Orchestrator exit 0 is independently archived. |

| Iteration / round | Actual authoritative outcome (elapsed, RPM A/B) | Host replay ID | Frames / playback collisions |
|---|---|---|---|
| 1 / 5 | winner 0, SpinOut, 148.475 s, 1033.36 / 0.00 | `dbc904a0d62149b58c09f9d18fc8555c` | 507 / 138 |
| 2 / 6 | winner 0, SpinOut, 191.342 s, 622.72 / 0.00 | `fa16de232f29433391373fa301cd9451` | 653 / 17 |
| 3 / 7 | winner 0, Disconnect, 0.279 s (host abandonment) | `fd525f826a954074a11168f7d1a690e2` | 2 / 0 |

All three unique host IDs and frame counts match independent `HOST REPLAY CONTENT VERIFIED` (slots=2) and `HOST REPLAY PLAYED` markers in `replay.log`. Playback uses the original host root `d965a87cffb6429788a6fe0030befc30`, copied into independent playback root `a26e6562d78143f4959123fa06dae084`; archive selection, play, pause, restart and return exercised for each. Guest has `GUEST NO REPLAY` for both completed matches. This is actual continuous recovery/replay pass, not graphical connected-lobby proof.

### Candidate 6 headless indexed matrix — terminal pass

`reports/Indexed-Candidate6/orchestrator-exit.txt` contains 0; `summary.json` contains all four rows with exit 0. Read-only inspection of all 18 role logs confirms Candidate 6 binary paths, 18 no-rewards markers and no `BCS_SMOKE FAILED` markers. Within each scenario, all process roots are distinct; each surviving peer reports the same authoritative winner, reason, elapsed time and terminal state vector. The four host logs independently record verified replay IDs and frame counts.

| Scenario / room | Round | Winner / reason / elapsed (s) | Peer evidence | Host replay ID / frames |
|---|---:|---|---|---|
| 2-complete / `asia@BCS-N2-0a9a1cc08de1` | 2 | 1 / SpinOut / 141.521 | 2 PASSED | `e142296a68fa4e1ba4d74b37f4a6daed` / 484 |
| 4-complete / `asia@BCS-N4-9f1d4e28e1d0` | 4 | 2 / SpinOut / 129.933 | 4 PASSED | `ba072b4748b84fbb94901b9e25a9acbe` / 444 |
| 8-complete / `asia@BCS-N8-c826b1adbfc2` | 7 | 4 / SpinOut / 110.558 | 8 PASSED | `4516e43888424f8384f5fad371b7fe7a` / 378 |
| 4-departure / `asia@BCS-N4-e7c96fafaeb3` | 4 | 2 / SpinOut / 140.263 | 3 PASSED, slot 3 departed | `2376cf5ad5fc42f8bce62656afdd73c2` / 480 |

The departure host records `BCS_SMOKE INDEXED CONTINUED count=4 departed=3 elapsed=0.983`. The matching terminal vector marks slot 3 `Disconnect`. All surviving peers agree on the three remaining participants' terminal state. The complete scenarios and departure are verified headless network evidence, not graphical connected-lobby captures or independent playback of these four additional recordings.

### Candidate 6 headless partial occupancy — terminal pass

`reports/Indexed-Partial-Candidate6/orchestrator-exit.txt` contains 0; `summary.json` (611 bytes) records scenario `8-capacity-2-present`, Capacity 8, CompetitorCount 2, room `asia@BCS-N2-911761376a5d`, round 2, slots 0/1, Exit 0. The host logs `PARTIAL SOLO capacity=8 count=1 empty=7`; both peers log `PARTIAL ALL READY capacity=8 count=2 empty=6`, `INDEXED READY`, `INDEXED CONTROL` sequence 6 and `INDEXED RUNNING` (host/guest elapsed 0.592/0.625 s), all in round 2. Both report winner 1, SpinOut, elapsed 141.525 s and identical terminal vectors matching the summary. Host replay `5a7a61ce67d8456c92d6ba90f435f797`, 484 frames, verified in `host.log`. Both peers record `NO LOCAL REWARDS`, `PARTIAL RESET capacity=8 count=2 empty=6` in round 3, `INDEXED REMATCH` and `INDEXED PASSED`; distinct isolated roots `9e26aba2983c48d28b6b4b0affda47a8` (host) and `21a8ba4e65304bba806e9244bb8aa617` (guest). Actual start and cleanup gates are preserved. This proves partial occupancy and reset behavior in the headless indexed scenario, **not graphical connected-roster visibility**: actual full/partial lobby PNGs, visible roster bounds and decoded dimensions remain unverified. Candidate 5 offline remains separate: raw status Running, 2505 `OFFLINE_QA PASS` markers at inspection, latest phase `career championship masters_cup attempt 2`, null exitCode/terminalMarker/error. No Candidate 6 offline pass is inferred.

### Standalone state observation runner — authored, runtime pending

Worker 7 prepared `Documentation/QA/Invoke-DisplayStateObserved.ps1` (13818 bytes, untracked at inspection). Read-only source review confirms it requires a new evidence directory, matching interactive/input desktop and no competing player, launches the isolated state QA with explicit 1280×720 Windowed geometry and unique GUID, binds EXE/DLL hashes, acquires owned foreground, and observes actual `EXCLUSIVE_APPLIED` intervals with the existing bounded Win32/log reader. The independent native geometry snapshot is accepted only for the owned visible, non-minimized matching client dimensions, with a completed post-observation scan showing no rollback yet; otherwise the observation is explicitly unverified. The engine marker supplies mode/rational refresh; Win32 geometry alone is not exclusive proof. Terminal validation requires actual exit 0, consistent SUCCESS/PASS count and isolated completion marker, exactly one focused outcome per planned trial with verified rollback, unchanged production custom display record, isolated key present and unchanged binary hashes. Engine-owned Screenmanager values are separately read-only observations before/after, not restored or assumed unchanged. No run, snapshot or terminal result has been observed yet; the prepared source does not establish exclusive success, native hotkeys or other external scenario completion.

### Candidate 5 offline — genuine Masters Cup outcome, still active

Worker 2 reports genuine Masters Cup attempt 1 elimination, not a fabricated win or harness failure. Read-only inspection of `reports/Offline-Candidate5/Player.log` corroborates the actual championship round archive, `championship celebration matches committed tournament outcome: no title` and `elimination grants no championship reward`, followed by a new `Enter cup: Masters Cup` action. Attempt 2 Rift trial uses the owned legal `blade_zephyr/ratchet_feather/tip_needle` Right build (forecast 2/2, not a result); the next Vortex trial plan uses owned `blade_aegis/ratchet_feather/tip_needle` Left (forecast 2/2, not a result). Latest actual Vortex launch commits displayed charge 0.79064, quality 0.98830, RPM 6988.30, zero aim/tilt; the selected stadium reaches physics and presentation. At inspection exactly 2577 `OFFLINE_QA PASS` markers, raw status Running and null exitCode/terminalMarker/error. No Masters title or offline terminal success claimed. Preserve genuine loss/no-reward evidence and legitimate retry.

State observer runner was subsequently committed as `f811f0f` (Add bounded focused display state observation runner); runtime evidence remains pending.

### Latest Candidate 5 offline snapshot and release report index

Read-only recheck of `Offline-Candidate5/Player.log` counts 2648 PASS markers; raw `Status.json` remains Running, null exitCode/terminalMarker/error, no terminal SUCCESS/FAILURE marker. Masters Cup attempt 2 has reached the actual Masters final launch: `blade_aegis/ratchet_feather/tip_needle` Right (forecast 2/2, not an outcome), displayed charge 0.79116, committed quality 0.98896, RPM 6988.96, aim/tilt zero; selected stadium reaches physics and presentation. Genuine attempt 1 elimination remains documented. No Masters title or offline terminal pass asserted.

Separate `reports/baseline-comparison.md` records the immutable baseline versus Candidate 5 comparison: 546 vs 546 comparable captures, 2900 vs zero reported findings; 112 supplemental captures separately (658 expanded Candidate 5 total). Candidate 6 comparison fields remain pending. `RELEASE_CHECKLIST.md` consolidates artifact-specific evidence delivery and remaining gates, distinct from the manual hardware checklist. Neither document asserts final acceptance.

## Release evidence outstanding

Historical failed candidates and harness attempts remain above. Candidate 5 built cleanly, EditMode 402/402 and corrected ordinary PlayMode 84/84 passed, state 135/135 passed, all 14 exact matrix cells passed with 658 captures/zero findings, indexed Photon 2/4/8 and departure completed exit 0. Three native size mismatches and successful exclusive mode remain explicitly unverified. Virtual initial startup failed; rerun reached exact virtual sizes but failed with 659 raw findings. New calibrated QA, exclusive trials, presentation fixes, identity/fingerprint observations and connected-lobby capture are committed; successor EditMode 402/402 and clean Candidate 6 build verified. Candidate 6 continuous recovery/replay terminal exit 0 with prestige and three host recordings played; Candidate 6 indexed 2/4/8, departure and partial-only all terminal exit 0 with five host replays verified. Graphical full/partial connected-roster evidence remains explicitly unverified. Candidate 5 offline active at 2648 markers, genuine Masters Cup attempt 1 elimination, attempt 2 Masters final launched, no terminal outcome. Standalone state observation runner committed `f811f0f`, runtime pending. Scoped-focus external native attempt aborted before F11 despite READY; bounded reader correction requires actual rerun. Terminal release status is NOT ACCEPTED. The eight-criterion table above follows the exact PROMPT wording and is the final report structure; all incomplete gates remain open. Require new revision focused/full PlayMode, corrected native and virtual matrices, actual focus/native transitions, exclusive trial evidence, residual visual review, graphical connected-lobby capture, terminal offline evidence, remaining hardware gates and prime acceptance. Preserve all failed candidates and unverified limitations.
