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
| 1 | On a 1920×1080 monitor, a fresh launch is **fullscreen (borderless) at 1920×1080**, with no clipped or misplaced UI. | Candidate 6 `Native-Candidate6` fresh no-override isolated startup: engine 1920×1080 borderless at 179999/1000, Win32 full primary coverage at DPI96. Candidate 5 exact 1920×1080 matrix had 47 captures/zero findings. | **PARTIAL:** fresh native geometry verified on C6; current C7 clean UI/matrix pending. |
| 2 | In Settings I can choose **Fullscreen Window / Exclusive Fullscreen / Windowed**, and the choice **actually applies**. The screen shows the **real** mode and resolution afterward. | C6 `State-Candidate6-Observed`: 195/195, exit 0, real Windowed 1280×720, FullScreenWindow 1920×1080, both focused D3D12 exclusive 1920×1080 trials (179999/1000 and 165001/1000) applied without substitution, actual readback and verified rollback. | **VERIFIED engine three-mode application on C6 host.** Independent exclusive Win32 temporal correlation UNVERIFIED; actual-mode header scrolled out of modal screenshots. C7 regression pending. Prior C5 50 Hz refusal remains historical. |
| 3 | The resolution list shows only modes my monitor supports, **native is marked and selected**, refresh rates are selectable, and 5:4/4:3 junk modes don't appear on a 16:9 monitor (unless the display truly supports them). | C6 EditMode 402/402; live primary catalog 12 sizes/81 unique rational pairs, all ≥1280×720; supported 4:3/5:4 retained, native-nearest 1920×1080 preselected, 180/165 Hz selected/applied, actual second monitor 1920×1200 and rollback. Win32 fallback rejects ambiguous mapping. C7 busy reason focused Settings 1/1 passed. | **SUBSTANTIALLY VERIFIED on primary C6.** Exclusive '(Native)' resolution label not visible in scrolled captures; alternate-monitor full catalog/all advertised exclusive pairs and C7 rerun pending. C6 busy modal reason misleading; `c88a23a` focused test passed, C7 live UI pending. |
| 4 | In Windowed mode the window is **resizable and maximizable**; size/position persist. | C6 HitTestRetry actual OS-injected drag resized 1280×720→1184×624; maximize IsZoomed=True (1920×1009 client), restore exactly matches resized client. Alt+Enter/Escape restored size but shifted left 7 px (313→306), strict 2 px tolerance failed. | **PARTIAL:** C6 resize and maximize/restore verified; exact Revert failed, C7 `b159a2e` correction awaits native rerun, minimized/focus and restart persistence pending. |
| 5 | **Alt+Enter / F11** work. A bad setting **auto-reverts** in 15 s, and **Reset display settings** always recovers. | C6 state 195/195 verifies virtual Input System F11, actual transitions, Keep/Revert, unscaled timeout and reset; OS-delivered automated `keybd_event` F11/Keep and Alt+Enter/Escape actual transitions verified on C6 HitTestRetry; strict Revert position failed. C5 failed 50 Hz safely recovered. | **PARTIAL:** C6 actual Alt+Enter/Escape mode/size but not exact origin restoration; C7 rerun, restart/reset-launch, focus/minimize pending. Retry final custom fingerprint unchanged; shared Screenmanager changed. Manual hardware keyboard remains UNVERIFIED. |
| 6 | **All screens** (including the Settings screen at 1280×1024, and the 2/4/8-player HUD) have **no clipping/overlap** at every size in the test matrix; ultrawide and 4:3/5:4 look intentional. | Baseline 546 comparable captures/2900 findings; C5 14/14 exact native cells, 658 captures/zero findings, three clamped sizes/31 unverified; virtual rerun 0/3, 135 captures/659 raw findings. C6 focused text measurement 2/2 passed; C7 explicit virtual 3/3, 135 exact PNGs/zero findings, nine unverified, calibrated method with unchanged sampled glyph bounds; headless indexed matrix and partial occupancy passed. | **INCOMPLETE:** C7 corrected exact native matrix, connected graphical roster, residual visual checks; absent independent live Pause scope gap; clamped native sizes remain UNVERIFIED. |
| 7 | The battle camera and menu 3D previews are **not cropped, stretched, or blurry** at any supported aspect; VFX still look right. | C5 ordinary PlayMode 84/84 and real previews/camera; GO/Astral Wings residual observations. C5 offline terminal arena-rim inspection assertion failed at 125% HUD. `7d3563b` unions rim and terminal roots in all-slot indexed result inspection, immediately refits paused camera, clears shake and adds tests. | **INCOMPLETE; actual C5 inspection failure.** C7 CameraFocused 1/1 passed, strengthened actual 8-player terminal QA `48ad898` awaits standalone run; full PlayMode and visual/offline rerun pending. |
| 8 | All existing tests pass; new tests added; project compiles clean; the final report lists root causes with evidence, before/after harness results, files changed, the `ProjectSettings` diff, and **everything UNVERIFIED** with the manual checklist. | C6 build/402 EditMode/2 focused text/195 state passed; recovery and indexed/partial headless terminal exit 0. C7 integrated compile clean per prime; CameraFocused 1/1 and SettingsFocused 1/1 archived, full EditMode 405/405 and ordinary PlayMode 90/90 terminal passed. C7 explicit virtual 3/3 and clean build identity verified (498/498 total across ordinary/explicit suites). C5 offline terminal exit 1 at 2996 assertions/26 matches; independent archive integrity passed, not scenario completion. C5 prior matrix and ordinary tests retained. | **INCOMPLETE; NOT ACCEPTED.** C7 offline terminal pass, corrected native matrix, native/graphical checks, remaining hardware limitations and prime disposition pending. |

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

### Candidate 5 Masters championship — verified victory, offline still running

Read-only inspection used the actual Candidate 5 isolated OfflineQA root from its BEGIN marker: `c4cc900e08ce4cd1a935d1dd54cd63a1`. In that root, the actual `profile.json` and `Replays/replay-540419462bd1416483d294e9ecc46a80.json` envelopes were parsed without modifying them. Attempt 1 Vortex loss remains in persisted history: match `dceaa2de898641c498aea626bccd9c5a`, seven competitors, placement 2, Win=false. Attempt 2 then records Rift and Vortex wins (six/seven competitors, placement 1), and the Masters final eight-competitor victory, placement 1, match/replay `540419462bd1416483d294e9ecc46a80`. Replay metadata and measured report both record winner 0, reason enum 1, duration 144.5208435 s, 494 actual frames, 1943 recorded collisions, not truncated, measured report present. The replay is offline Career, not a host-authoritative online recording. Final loadout Aegis/Feather/Needle Right, actual launch quality 0.9889554 and RPM 6988.9556.

Persisted Masters championship run ID `024fe42b3c5f429aa4f946bb4a0b4413` occurs once in the five distinct championship records. Exactly one matching Tournament reward transaction `8fa806e1cbea482abd7a09bdb78cf7de` credits +650 SUPI (5690→6340), distinct from the final match reward +120 SUPI. Actual log confirms Masters Cup celebration, championship reward granted exactly once, earned cup/wins retained, distinct championship history survives reload, and persisted ledger chain/unique transactions. At the requested snapshot and first inspection 2807 PASS markers, repeat Rookie at 125% HUD and actual launch; later read-only recheck 2874 PASS markers, with another recorded four-competitor placement-1 win. The regression remains nonterminal: no SUCCESS/FAILURE marker; last archived Status.json Running, no terminal exit code. Do not equate championship success with completed offline regression or Candidate 6 evidence.

## Eight worker contributions — evidence-linked, provisional

This summary reflects the assigned roles in PROMPT §4, PLAN and the recorded handoffs/commit history, not individual Git author attribution for shared integration commits. Prime alone launched Editor/builds and integrated changes. Contributions do not imply all verification gates have passed.

| Worker | Contribution and evidence | Remaining verification |
|---|---|---|
| 1 — Recon / evidence | `PROJECT_NOTES.md`, `ROOT_CAUSES.md`, PLAN/CONTRACTS, acceptance ledger, immutable-baseline comparison, decisions/guide/checklists; independently reconciled real build/test/online/native/virtual evidence, raw failure history and offline championship/reward. | Final artifact-specific reconciliation and prime acceptance. |
| 2 — Display manager | Transactional apply/readback/Keep/Revert/reset, startup and persistence, normal-window geometry handling (`a945476`, `f6f40e0` shared integration); actual offline outcome audit and legal Masters retry evidence. | Candidate 6 state/external native and terminal offline. |
| 3 — Resolution/monitor logic | Real mode catalog, rational refresh, native marking/deduplication, fallback and pure tests (`a945476`, `50bbf24` shared integration); actual unsupported Unity enumeration handled rather than invented modes. | Focused native-nearest/lower enumerated trials and hardware monitor/DPI limitations. |
| 4 — HUD/layout | Adaptive safe area, compact Settings/home/dashboard/indexed geometry (`37e47f6` and later measured fixes); independent RPM glyph-vs-local-rect measurement on three virtual sizes. | Candidate 6 corrected matrix, connected roster and residual visual checks. |
| 5 — Camera/render/VFX | Hor+ and lock framing, resize-aware preview RT, shared camera/testbed geometry (`f810ed7`, `38426c6`); observed GO occlusion/Astral Wings ghost text; compact announcement and full split clear (`ad8ba4b`). | Focused/full PlayMode and actual residual captures. |
| 6 — Settings/input | Real steppers, actual vs draft, confirmation modal, startup/hotkey/input routing (`fd71955`, `a1c6b32`, `dd31aca` shared integration), gamepad regression. | Actual external F11/Alt+Enter/restart and hardware controller. |
| 7 — Windows build/native QA | Windows build guard, Win32 observer, bounded owned-focus/log-reading harness and engine preference observations (`bb1465d`, `4c49415`, `9f62cc4`); standalone state observer `f811f0f`. Prime applies surgical ProjectSettings. | Actual native terminal scenario and observed exclusive intervals. |
| 8 — QA/matrix | Immutable baseline and matrix harness (`fde089c`, `502c285`), regression suites, raw failure preservation, independent Graphics glyph measurement; calibrated QA/focused negative and positive tests (`34ff324`), graphical capture contract (`6977f62` shared integration). | Candidate 6 focused/full tests, exact native/virtual matrices and graphical evidence. |

## Release evidence outstanding

Historical failed candidates and harness attempts remain above. Candidate 5 built cleanly, EditMode 402/402 and corrected ordinary PlayMode 84/84 passed, state 135/135 passed, all 14 exact matrix cells passed with 658 captures/zero findings, indexed Photon 2/4/8 and departure completed exit 0. Three native size mismatches and successful exclusive mode remain explicitly unverified. Virtual initial startup failed; rerun reached exact virtual sizes but failed with 659 raw findings. New calibrated QA, exclusive trials, presentation fixes, identity/fingerprint observations and connected-lobby capture are committed; successor EditMode 402/402 and clean Candidate 6 build verified. Candidate 6 continuous recovery/replay terminal exit 0 with prestige and three host recordings played; Candidate 6 indexed 2/4/8, departure and partial-only all terminal exit 0 with five host replays verified. Graphical full/partial connected-roster evidence remains explicitly unverified. Candidate 5 offline active at 2807 markers at requested snapshot, later 2874, genuine Masters Cup attempt 1 Vortex loss retained and attempt 2 title verified, repeat Rookie underway; no terminal offline outcome. Standalone state observation runner committed `f811f0f`, runtime pending. Scoped-focus external native attempt aborted before F11 despite READY; bounded reader correction requires actual rerun. Terminal release status is NOT ACCEPTED. The eight-criterion table above follows the exact PROMPT wording and is the final report structure; all incomplete gates remain open. Require new revision focused/full PlayMode, corrected native and virtual matrices, actual focus/native transitions, exclusive trial evidence, residual visual review, graphical connected-lobby capture, terminal offline evidence, remaining hardware gates and prime acceptance. Preserve all failed candidates and unverified limitations.

## Candidate 5 terminal offline failure and independent archive audit (supersedes running snapshots above)

`reports/Offline-Candidate5/Status.json` is terminal FailedOrIncomplete, finished 2026-12-03T11:46:38.8560036Z, exit 1. Exact C5 managed SHA-256 `7AE374B5E908512972AF4E592417C5AEAA9D7045B931090A99521ED8066FFA12`; isolated root `c4cc900e08ce4cd1a935d1dd54cd63a1`. Original log has 2996 PASS and 26 MATCH markers; terminal failure is `OFFLINE_QA FAILURE assertions=2996 phase=career championship rookie_cup attempt 1 System.InvalidOperationException: inspection retains actual arena rim in view`. This was repeat Rookie result inspection at 125% HUD, not a physics, reward or persistence failure. Earlier snapshots remain accurate for their inspection times, not current status.

The archive `reports/Offline-Candidate5/TerminalEvidence-c4cc900e08ce4cd1a935d1dd54cd63a1/` preserves the wrapper and isolated root after termination. `AuditScope.md`, `SHA256-manifest.json` and `CareerArchiveIntegrity.json` record 51 raw files / 64,804,750 bytes, source/copy lengths and SHA-256 all matching; manifest SHA-256 `0A6BB068FC643804B94D26037C03F8FDC54E3B4C385BAB945B796E74B980A053`. Unchanged archive integrity validator passed envelope checksums, ledger uniqueness/arithmetic, backup prefix, ownership, grants, processed/history outcomes, replay checksums and reports, placements, frame/state/collision ordering and migrations. Primary revision 90: 58 transactions, 24 processed matches, six titles, 7850 SUPI/5863 XP; backup revision 89: 56 transactions, 23 processed matches, five titles. 20 retained replays / 12,310 frames (archive cap, not every historical match). Primary history: 20 Career wins and one loss; six single matching title rewards Rookie 200, Rift 240, Elite 400, Endurance 360, Masters 650, repeat Rookie 200 SUPI. Genuine Masters Vortex defeat `dceaa2de898641c498aea626bccd9c5a` retained, final win `540419462bd1416483d294e9ecc46a80`; repeat Rookie run `e44b25e6c65c48a1b61c0a2bb178641c` has three winning matches. Four encounters were not reached; no clear/reward exists. Older exact-30-match scenario validators cannot certify this partial run or automatically certify a retry with additional legitimate rounds. No validator weakened; archive integrity is NOT offline acceptance.

Commit `7d3563b` (Fit indexed result inspection to the complete arena rim) addresses the production cause: prior indexed all-slot camera fitted a tight terminal cluster instead of including the stadium rim, and paused presentation could skip camera refit. It clears residual shake, refits immediately when entering inspection, keeps the paused inspection camera current, unions actual root bounds with full rim bounds (retains ring-out roots beyond rim) and includes wall top. Changes limited to ArenaPresentation.Indexed.cs and SeventhPassInspectionTests.cs (85 insertions/1 deletion). C7 focused tests and real repeated inspection/offline route still required; do not infer correction from commit alone.

## Candidate 6 actual focused text and observed native state

`reports/Native-Candidate6-Tests/TextFocused.xml`: 2/2, Passed, 0 failures, duration 0.2008179s; BestFitMatchesFixedFontGeometryAtFractionalCanvasScales and GenuineTruncationOverflowAndSmallFontStillFail both passed. This validates the calibrated measurement fixture, not the full matrix. EditMode 402/402 remains separate.

`reports/State-Candidate6-Observed/Status.json` matches C6 EXE and assembly hashes/build identity, QA GUID `4bf26f8cde12485c81abb4d9d34e007a`, status Passed, exit0; 195 PASS markers and one SUCCESS/STATE_COMPLETE in player.log. Primary MSI G244F E2 at 1920×1080, 179999/1000. Lines149–160 log 12 resolution sizes and 81 unique rational pairs, no size below 1280×720; genuine 1280×960, 1280×1024 and 1440×1080 supported, not junk. Native-nearest and lower rate were predeclared, foreground True, D3D12. Both actual engine exclusive trials applied at 1920×1080 (179999/1000, 165001/1000), exact direct Screen.currentResolution readback without substitution, confirmed record retained during pending candidate, explicit Revert restored 179999/1000 (lines169–255). Actual Windowed 1280×720 and FullScreenWindow 1920×1080 also applied; actual borderless secondary NE160WUM-NXA 1920×1200 at 165/1 and rollback verified (lines263–292). Timeout, pacing and reset passed. Thus criterion 2 engine application VERIFIED on C6; not a universal hardware guarantee. Criterion 3 substantial primary verification; alternate-monitor exclusive catalog and every advertised pair not exercised.

All eight archived PNGs decoded, sizes and SHA-256 match ArchiveManifest.json: six 1920×1080, one 1280×720, one 1920×1200. Both exclusive confirmation captures show 180/165 Hz, visible Keep/Revert and MSI native text; the scrolled viewport omits actual-mode header and exclusive resolution "(Native)" label, so those are not independently visible in these captures. Secondary capture shows Native — 1920×1200 •16:10. The disabled refresh reason during exclusive modal says "No alternative refresh rate" despite actual alternatives; minor truthfulness limitation, not proof of missing modes. Both raw exclusive JSONs identify PID25348/HWND0x240B8A, visible 1920×1080 primary coverage at 96 DPI. Status marks both observations Unverified because rollback may have occurred before/during observation; retain raw files, do not infer external temporal correlation or exclusive from native style. Commit `cc02cd7` holds verified exclusive state briefly for observation; C7 rerun pending.

State custom production display record absent before and after; isolated record retained/reset to 1920×1080 borderless at 179999/1000. Seven engine-owned Screenmanager values changed (fullscreen mode 2→1, requested refresh 50/1→165001/1000, height 1009→1080, native flag 0→1, remembered window 1920×1080→1280×720). This is actual engine preference mutation on the shared account despite custom isolation. Never delete/restore arbitrary registry keys; strict engine isolation requires a dedicated Windows test account/disposable environment.

## Candidate 6 external native attempts — partial and failed, not terminal pass

`reports/Native-Candidate6/Status.json` matches C6 hashes, QA GUID `1aad21d8c9e344a3aed262a6b961fd92`; Failed at Resize: drag owned window, error "Foreground or owner lost during drag." Two passed steps: fresh isolated native borderless 1920×1080, OS-delivered automated F11 (`keybd_event`) accepted frame188 and Keep commits Windowed 1280×720. Independent JSONs 01/02/03 show fresh primary coverage and kept window client (313,167)–(1593,887), outer (305,136)–(1601,895), 1296×759, caption/resize/maximize box enabled within 1920×1032 work area at DPI96. This does not prove actual drag or maximize/restore, Alt+Enter, minimize, persistence or restart. Engine fingerprint before/fresh identical; after failure cleanup changed, including fullscreen mode1→3, size1920×1080→1280×720, native flag1→0 and recorded X/Y 0,0→312,136. Final custom production fingerprint absent from failed status; no full isolation pass claimed.

`reports/Native-Candidate6HitTest/Status.json`: same build, QA GUID `c4d7c0734346401da51e4bac45bfedd3`, Failed, zero completed steps. Fresh.log established engine startup verified, but atomic status replacement blocked before observation at "Observe: 01-fresh-borderless": `Cannot persist QA status: IOException: Unable to remove the file to be replaced.` Retain raw status, temporary status file and trace; own player cleanup exited0, not harness success. No actual HitTest/drag or fresh Win32 observation in this attempt. Screenmanager fingerprint changed by FreshStartup and remained changed after failure cleanup (mode3→1, size1280×720→1920×1080, native0→1, X/Y312,136→0,0); custom final fingerprint not recorded. Do not attribute the failure to game geometry or assume file-lock cause beyond the exact IOException.

## Current release disposition — Candidate 7 pending

The earlier Running snapshots and pending notes above are historical. Candidate 5 offline is terminal FAILED; archive integrity passed independently, not a substitute. Candidate 6 state and focused text passed; external native partial/failed; engine exclusive application genuinely verified on this host, external temporal correlation not. Candidate 6 headless recovery/indexed/partial results remain valid for its exact artifact. Candidate 7 includes `7d3563b` camera correction and `cc02cd7` bounded observation hold; new artifact identity and affected tests/build, full native and virtual matrix, actual full/partial graphical lobby, residual presentation, complete offline scenario and native external rerun pending. Hardware limitations: all advertised exclusive modes, alternate-monitor full catalog, unplug/reconnect, desktop mode changes, DPI125/150/200, minimize/alt-tab/sleep-wake, physical gamepad, three clamped native sizes, absent separate live Pause screen and shared engine preference isolation. Final acceptance remains NOT ACCEPTED; prime alone determines disposition. See revised eight-criterion table.

## Candidate 6 HitTestRetry — four completed native steps, strict restoration failure

`reports/Native-Candidate6HitTestRetry/Status.json`: Failed, GUID `9f97c1dd10b44b5381abec42bb374822`, exact C6 EXE/DLL hashes as above; cleanup PID22140 exited0. Four actual steps passed (fresh native borderless, OS-delivered automated F11/Keep, mouse drag resize, native maximize and restore). Input uses Windows `keybd_event` / `mouse_event`, not a human physical keyboard/mouse. State scenario uses Unity virtual input; distinguish both from manual device testing.

Raw JSON: 03-kept-windowed client (313,167)–(1593,887), 1280×720; 04-drag-resized (313,167)–(1497,791), 1184×624, outer (305,136)–(1505,799), 1200×663. Status dragTrace records corner (1597,891), HTBOTTOMRIGHT=17 and all six owned foreground steps. 05-maximized: IsZoomed=true, client (0,23)–(1920,1032), 1920×1009, outer (-8,-8)–(1928,1040) includes invisible borders; 06-restored exactly matches 04. Fresh.log confirms MaximizedWindow then Windowed and remembered restored geometry. 07-alt-enter-borderless full primary 1920×1080; 08-escape-reverted actual Windowed 1184×624, but client left 306 rather than 313 (outer left298 vs305), top167 unchanged. Strict Same-Client tolerance2 failed, status error "Explicit Revert differs in client left". Do not count complete Alt+Enter/Escape restoration or later timeout/minimize/restart. Actual `Status.json.retry.log` records transient IOException Win32=1175 at 11:55:05.8021061Z, attempt1; subsequent status persisted and reached strict Revert failure. Atomic retry recovery is observed, not a pass of geometry.

Retry custom production before/after failure cleanup both absent, unchanged=true, isolated fingerprint recorded; engine Screenmanager changed after cleanup (before/fresh same fingerprint, after different). Prior failed attempts' missing final custom fingerprints remain historical. C6 state 195/195 and both actual D3D12 exclusive successes remain valid; external observation ordering still missed. No manual hardware keyboard, mouse or controller certification.

## Post-C6 source and Candidate 7 focused verification

- `b159a2e`: replace tolerance-based native origin correction with exact GetWindowRect-space outer origin via SetWindowPos (NOSIZE/NOZORDER/NOACTIVATE/NOOWNERZORDER), monitor-local to signed desktop coordinates, bounded readback requiring exact origin/work-area containment and actual engine match. Added pure native origin test; strict external 2px test unchanged. Addresses measured seven-pixel C6 Revert shift; native proof pending.
- `c88a23a`: busy confirmation refresh controls truthfully show transaction status instead of "No alternative refresh rate" when actual alternatives exist; adds focused PlayMode test.
- `b9e927c`: QA-only bounded native corner hit-test, cursor/owner/foreground trace, atomic status retry for transient Win32 32/33/1175 without deletion/non-atomic fallback; final custom preference fingerprint after failure cleanup. C6 retry demonstrates actual hit and recovered 1175; prior zero-step atomic failure preserved.
- `48ad898`: strengthens standalone multi-bey actual terminal inspection of 8 competitors at high contrast/reduced motion/125% HUD: distinct actual roots and all-slot projection, 48 rim samples, all terminal states unchanged, real inspect/return PNGs and unchanged rewards/profile/archive. Original rim assertion retained, no fabricated outcome; actual run pending.
- `reports/Native-Candidate7-Tests/CameraFocused.xml`: 1/1 Passed, 0 failed/skipped/inconclusive, 1.7094407s, IndexedInspectionFitsRecordedRookieClusterAndOutlyingRootsWhilePaused. `SettingsFocused.xml`: 1/1 Passed, 0 failed/skipped/inconclusive, 0.2665324s, RefreshRateStepperReportsBusyRatherThanMissingAlternatives. Both PlayMode focused evidence; integrated compile clean per prime, full EditMode active at handoff. Do not infer complete suite, final build or actual offline success.

Current dispositions supersede earlier pending statements: #1 partial; #2 C6 actual three-mode engine verified; #3 substantial primary, focused busy wording fix passed C7; #4 partial actual resize/maximize/restore C6 with exact origin failure; #5 partial OS automated hotkey transitions, exact restore/restart/manual device pending; #6 incomplete; #7 incomplete (C7 focused camera passed, full visual and actual standalone inspection/offline pending); #8 incomplete, full EditMode active. Candidate7 not accepted. All historical raw evidence preserved.

### C7 full ordinary native suites — terminal results at final documentation recheck

`reports/Native-Candidate7-Tests/EditMode.xml` and `EditMode-status.txt`: **405/405 Passed**, zero failures/skips/inconclusive, 63.0708026 s; status completed. `PlayMode.xml` and `PlayMode-status.txt`: **90/90 Passed**, zero failures/skips/inconclusive, 54.4096598 s; status completed. Includes the new origin, camera, busy-state, calibrated text, gamepad and other ordinary coverage. Focused tests are subsets, not extra counts; total ordinary suite 495/495, explicit virtual layout tests separate (not passed by this result). Earlier active status is historical. C7 build identity, standalone native/observed state, corrected native/virtual matrices, actual indexed terminal/offline and graphical roster evidence remain pending. Criteria 4/5/7/8 are not closed by Editor suites. NOT ACCEPTED.

## Candidate 7 explicit virtual layout verification — terminal pass (not native mode proof)

`reports/Native-Candidate7-Tests/Virtual.xml` reports Passed 3/3, zero failed/skipped/inconclusive, duration 61.3694681 s. Each archived exact GameView run has 45 decoded PNGs, 396 PASS audit rows, 91 INFO rows (including 45 text-metrics), zero FAIL rows and three explicit UNVERIFIED rows.

| Exact GameView | C5 raw findings | C7 findings | C7 captures | UNVERIFIED | C7 archive suffix |
|---|---:|---:|---:|---:|---|
| 2560×1440 | 87 | 0 | 45 | 3 | `871330a48b44453ab9a3d71b6a35e869` |
| 3440×1440 | 101 | 0 | 45 | 3 | `f7ab48c31645486fbb2621934dc17ca0` |
| 3840×2160 | 471 | 0 | 45 | 3 | `4902c8ba7cc04486a5fd0534d7b6a3cc` |
| Total | 659 | 0 | 135 | 9 | |

Archives `reports/Virtual-Candidate7-<suffix>/` contain 51 raw manifest entries each (plus manifest); independently decoded all 135 PNGs at exact requested dimensions and checked all 153 listed lengths/SHA-256 hashes, zero mismatches. Independently parsed TSVs: all 135 sampled text-metrics have cachedFit=regeneratedFit and pixelFit=True; no audit FAIL. The nine UNVERIFIED markers are connected graphical roster, native lock Apply (Editor rejects native changes), and absent independent live Pause, once each per cell. These remain explicitly unverified, and native high-resolution requests clamped previously are still separate.

Worker4's independent pixel audit reports identical old/new rendered RPM glyph bounding boxes (220×38, 235×41, 332×59) and clock (111×32, 119×34, 168×49), respectively by ascending resolution. The old C5 87/101/471 raw overflow findings are retained unmodified; combined with positive/negative focused measurement tests and unchanged measured pixels this supports correction of the raster/logical scale-space measurement, not a claim that 659 visible defects were fixed or thresholds weakened. C5 and C7 findings differ by calibrated measurement method; no retroactive C5 pass. Virtual 135 captures excluded from native 546-comparable / 658-expanded denominators.

During documentation recheck the previously active C7 clean build became terminal: `reports/Build-Candidate7/build-status.txt` status completed, result Succeeded, errors[] warnings[]; `build-identity.json` source `48ad8980f8985242fcbc50d53cb1dc970096f781`, build `build_9bbbb22b2f81`, GUID `e97994422f1a4c0b950297b188ecbee9`, 129,065,027 bytes, 94,846 ms. Actual EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`, managed DLL SHA-256 `77F16FE4879C84F1D61E8BF66F26D0F8DCD946FF515473C395781E4693A90215`; independently recomputed both actual hashes and boot GUID match. Artifact at `Builds/WindowsDisplayCandidate7/BeybladeCombatSimulator.exe`. C7 ordinary 495/495 plus explicit virtual 3/3 = 498/498 across separate suites, focused tests are subsets. Native/graphical/online/offline standalone verification on this artifact remains pending; C6 exclusive success retained as prior evidence. Criterion6 remains INCOMPLETE (native matrix, actual connected roster, residual visual checks, hardware clamped sizes, absent live Pause); criterion8 remains INCOMPLETE despite clean build and test suites. Release NOT ACCEPTED.

## Current Candidate 7 reconciliation (supersedes earlier pending entries)

Artifact: `reports/Build-Candidate7/build-identity.json`, build `build_9bbbb22b2f81`, source `48ad8980f8985242fcbc50d53cb1dc970096f781`, GUID `e97994422f1a4c0b950297b188ecbee9`; EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`, assembly SHA-256 `77F16FE4879C84F1D61E8BF66F26D0F8DCD946FF515473C395781E4693A90215`. Clean build, ordinary EditMode 405/405 + PlayMode 90/90; explicit virtual 3/3 separately, total 498/498 (focused subsets not added). SettingsFocused and full PlayMode both contain the passing `RefreshRateStepperReportsBusyRatherThanMissingAlternatives` test.

### Actual native display and exclusive retry

- `State-Candidate7-Observed/Status.json` and player.log: 171 successful assertions, exit 0, two focused D3D12 exclusive attempts rejected (DXGI 0x887a0022), both safely restored verified prior borderless state and isolated record. Retain the explicit UNVERIFIED outcomes from this run.
- Separate same-artifact `State-Candidate7-ExclusiveRetry/Status.json`: GUID `eb1e215ce0e84507b62b297e6b7bf1aa`, Passed, exit 0, 211 assertions, STATE_COMPLETE; both trials AppliedAndReverted. Actual Unity currentResolution readback at 1920×1080, 179999/1000 and 165001/1000 (player.log lines 189, 251), EXCLUSIVE_APPLIED at lines 193, 255; rollback verified at 216, 278. Both observation records are Observed, with independent owned visible non-minimized Win32 geometry snapshots `exclusive-native-nearest.json` and `exclusive-lower-enumerated.json` covering monitor at 1920×1080 before rollback. The engine marker, not Win32 style alone, supplies mode/rate. Actual secondary monitor 1920×1200 transfer and rollback, pacing and reset passed. Exclusive success is now demonstrated on this artifact, but intermittent DXGI rejection remains real and all advertised modes/other hardware are not certified.
- `Native-Candidate7/Status.json`: Passed all 10 external steps. Fresh native borderless 1920×1080; actual OS-delivered automated F11 edge and Keep; drag resize 1184×624; maximize/restore; Alt+Enter/Escape; timeout; both hotkeys with exact restored size/origin; minimize/focus restore; graceful restart same geometry; production custom fingerprint absent→absent. These are real OS events, not manual physical keyboard/mouse/controller proof.
- Custom display key unchanged in both state retry (empty custom before/after; isolated GUID absent→present) and native external run. Unity-owned Screenmanager values did change: native close persisted mode 1→3, native-use 1→0, client 1920×1080→1184×624, remembered window 1280×720→1184×624, position (0,0)→(319,136), stable through restart. State retry separately changed engine values from 1024×576 windowed to native borderless. PROMPT §3.3 and AGENTS #4/§5 require versioned persistence/migration and no broken existing settings, not identical raw engine registry values; do not claim strict registry isolation. No registry restoration performed. CLI/QA session path preserves requested geometry and does not save normal custom record; normal startup resolves saved/default config before menu.

### Actual final matrix and remaining visual scope

`Matrix-Candidate7/identity.json` matches C7 EXE/DLL; matrix.csv contains all 17 requests: 14 exact PASS, 658 PNGs, 546 comparable (39 × 14), 112 supplemental (8 × 14), zero findings in either set, 31 explicit unverified markers (two per exact cell plus three clamped sizes). Requested 2560×1440, 3440×1440, 3840×2160 returned 2560×1207, 3440×1207, 3840×1207 respectively, ENGINE_SIZE_UNVERIFIED, zero captures. Separate exact virtual 3/3, 135 PNGs, zero findings, nine unverified (connected lobby, native lock Apply, absent live Pause per size). No native denominator inflation or retroactive C5 virtual pass. Actual 1280×1024/1440×1080 Settings screenshots show all four sections including Keyboard controls, expanded layout, no accidental scrollbar; 125% screenshots wrap and use intentional scroll mask. Actual State-Candidate7-Observed modal screenshots show readable centered Keep/Revert and truthful disabled desktop refresh reason. C7 exclusive retry captures must be distinguished from the rejected run. Focused camera/inspection test and matrix still frames support framing/preview/VFX, not continuous proof of absence of one-frame glitches, all VFX events or actual terminal eight-slot Career result inspection. Candidate5 terminal offline failure and archive remain historical; do not claim full standalone offline pass from camera tests or matrix.

Independent final native audit: every one of the 658 original PNG headers matches its cell's exact requested dimensions, and filenames match the 47 completed screen labels per cell. All 14 exact runs exited 0 with distinct QA roots; all 546 historical baseline labels and 112 supplemental labels match C5 coverage. Immutable baseline findings were 2,631 text-small and 269 text-overflow (2,900 total); C5 and C7 each record zero comparable and supplemental findings. All 658 sampled text-metrics rows have matching cached/regenerated font sizes and visible glyphs; minimum sampled physical font is approximately 15 px (1366×768 result-2), not a whole-screen minimum. The audit records 5,698 successful control-reachability checks. Sampled native RPM glyph boxes at 1280×720, 1366×768 and 1280×1024 remain identical C5/C7 (123×21, 122×21 and 132×23 px). Representative actual C7 images retain residual usability limitations: 800×600/home-125 profile/loadout text is densely wrapped but readable; 1024×576/telemetry-8 lower translucent tactical/status panels partly obscure the arena and competitors, although the revised GO banner clears central competitors. These are visible limitations, not additional measured text-overflow findings. This is a representative visual review, not certification of every frame.

### Graphical connected roster (full and partial runs terminal)

`Indexed-Graphical-Candidate7/orchestrator-exit.txt` records 0; summary.json contains four Exit=0 scenarios and build-identity.json matches C7 EXE/DLL. Independent PNG decode confirms all four are actual 1920×1080 PNGs with SHA-256 matching summary; worker5 visually verified the actual 2/4/8 lobbies. Host capture markers: 2-complete count/capacity 2/2 round 2; 4-complete 4/4 round 3; 8-complete 8/8 round 6; 4-departure 4/4 round 3 **before** departure, not a post-departure roster. Host verified recordings respectively db2e3dea7a5547b2b6d697bba544f0aa/484 frames, fd7d473093b144a0b8009a9859393b0c/444, caf4ba3eecc04b0cb53b62c0107d1577/362, 4395176edf2a40988ccffc4cc27602a8/478; each host NO LOCAL REWARDS and INDEXED PASSED, departure CONTINUED departed=3 elapsed=0.779. Capture hashes: A6805E29F9DA4379F05EECCBBCDE1AA15E39D844F7580C66295328CB22460B5A, 66EACD9BAB5B5EB34F9E643D37956E968EF5E9EA46935213E95F66702778764A, 8525464AB1CC2015D1A10868436AD2E02A31ED8A01C5FC2433D32695444B6456, D1EF411763C891E1B08DF737AAAFF227CB3267F6D017C04448E67D80DF88C374 (same order).

Separate `Indexed-Partial-Graphical-Candidate7/orchestrator-exit.txt` and `summary.json` now both record exit 0; build-identity.json matches the same C7 EXE/DLL. Host `8-capacity-2-present/connected-lobby.png` independently decoded at 1920×1080; SHA-256 `0D66494C34C19DA406964CF10F3EA3B9337659EBC6D3435804A71323B1C7949E` matches summary. Actual image shows Round 2, 2/8 players, both READY, six EMPTY slots, room/loadout/arena and visible ready/start/copy/leave controls. Host and independent headless guest logs agree on slots 0/1, two ready participants, six empty slots, winner=1 reason=SpinOut elapsed=141.546 and identical authoritative terminal strings; both NO LOCAL REWARDS, reset round 3, INDEXED PASSED. Host replay `3bca675c9c3f4478b6d4f60de49629f3` verified, 484 frames. Distinct isolated roots retained. This closes full/partial graphical host-lobby evidence at 1920×1080 (five terminal scenarios across separate runs), not every peer's display or every aspect, not a dedicated Pause screen, and not complete continuous recovery/replay or offline acceptance. `MultiBey-Candidate7-1000x600` remains active at this checkpoint; no terminal claim. Keep live graphical, recovery/replay and full offline evidence artifact-specific.

### Terminal Candidate 7 1000×600 MultiBey regression (FAILED/INCOMPLETE)

The previously active `reports/MultiBey-Candidate7-1000x600` run is now terminal `FailedOrIncomplete`: `Status.json` binds the C7 EXE/DLL hashes above, isolated root `297c0f690c8c43a5b6f2860231e0005a`, finished 2026-12-03 12:40:35.9016313 UTC, exit -2147483645 (0x80000003), no terminal success marker. `Player.log` contains 186 `MULTIBEY_QA PASS` markers and two actual completed Normal SinglePlayer matches: two competitors, winner=1/SpinOut/139.13 simulation seconds; four competitors, winner=1/SpinOut/159.57 simulation seconds. The third match selected Rift, retained the four-competitor configuration, completed real launch input and created a fresh indexed match; lines 261–262 confirm the selected stadium reached actual physics and presentation. It did not complete. At lines 263–279 the log records D3D12 swapchain present failure 0x887A0005, device failure/removal with the same code and explicit not-out-of-local-memory/not-out-of-non-local-memory diagnostics, followed by an unrecoverable device error and crash. The Windows Application event 1000 at 2026-12-03 18:10:26 IST identifies the exact Candidate7 executable and `UnityPlayer.dll` (version 6000.3.8.32181), exception 0x80000003, fault offset 0x12f6f04, PID 0x696C (26988), report ID `f44c64cd-aeca-413b-afbc-4acffdd4be0a`. This establishes the observed graphics-device failure and crash, not its underlying cause; no driver, engine, hardware or game-code root cause has been proven. The crash dump, original logs, status, manifest and isolated data are retained. `CareerArchiveIntegrity.json` PASS is explicitly limited to envelope/ledger/ownership/grant uniqueness/history/replay terminal state/migration integrity for the two completed matches (two processed records, two replays/1,020 frames); it is not a terminal scenario pass. Do not count the third match, infer Career completion, or transfer earlier matrix/native/graphical passes to this failed gate. `reports/Recovery-Candidate7` is running separately at this checkpoint; no terminal result inferred. The earlier active-run statement above is historical and superseded by this terminal failure.

### Candidate 7 continuous online recovery — terminal pass

`reports/Recovery-Candidate7/orchestrator-exit.txt` records 0. The actual orchestrator emitted `BCS_SMOKE ORCHESTRATOR PASSED`; `replay.log` emitted `BCS_SMOKE PASSED replay playback`. `Audit.json` and `ArchiveManifest.json` independently bind the exact C7 executable, assembly and boot GUID, six distinct isolated role roots, 22 no-local-reward assertions, no persisted profiles in any role, and six hash-identical original/copied authoritative replay files. Both peers matched the round-5 winner0/SpinOut/148.475s and round-6 winner0/SpinOut/191.338s outcomes. Round7 host-authoritative Disconnect was winner0/0.279s; round8 intentional host departure was orchestrator-forced after the ordered running/abrupt-exit/no-rewards markers, followed by guest recovery. The three actual recorded/replayed IDs are `873b1f942c294a65b7c63742f617f9f1` (507 frames), `b2963e0d316b43d79b85de997b9bd759` (653), and `c09d37ccabf74b95a243139ff583f1b4` (2); 1,162 total frames and 155 collision entries. Catalog/protocol/missing-room/third-peer rejection, timeout/reset, voluntary-leave/rejoin, expanded Prestige loadouts, control negatives and authoritative playback all verified. This headless terminal pass closes the same-artifact continuous recovery gate; it is not graphical or offline evidence.

### Startup reset probe — failed/incomplete; original evidence retained

`reports/StartupReset-Candidate7` used the actual prior Native-Candidate7 isolated persisted windowed record (1184×624), with its exact historical fingerprint and no existing profile/replay root. The engine logged `Resetting display at startup`, attempted native 1920×1080 borderless, reported an initial verification failure despite matching printed geometry, and requested native borderless fallback. The original verifier rejected fallback before its terminal outcome, then gracefully closed the owned process (exit0; harness exit1). Neither fallback success nor terminal recovery failure was observed. The engine's verification also checks VSync/FPS cap and native HWND availability, which the failure's geometry-only message does not distinguish. The custom production fingerprint stayed absent, the isolated seed was cleared, and engine-owned Screenmanager values changed. No direct registry mutation. Commit `d09c0e6` preserves the first probe and verifier; a fresh real seed and bounded terminal retry are required. Separately, the unchanged C7 D3D12 `MultiBey-Candidate7-1000x600Retry` is active with a new isolated root; do not claim terminal success.

### Candidate 7 unchanged multi-bey retry — terminal pass

`reports/MultiBey-Candidate7-1000x600Retry/Status.json` reports actual exit0, `MULTIBEY_QA SUCCESS assertions=394 phase=indexed accessibility All assertions passed`, exact C7 executable/assembly hashes and distinct isolated root `f6f83637ad4348b3818d998ac9922e24`. The original device-removal failure is retained separately, not overwritten or reclassified. Seven actual matches completed: Normal 2/4/4 next-arena/4 rematch/8, Career 4, accessible Normal 8. All winner1/SpinOut, simulation seconds 139.13, 151.38, 175.01, 178.20, 142.61, 217.08, 140.81 respectively; losses are genuine measured outcomes, not forced wins. Independent committed validator passed against the original root and copied archive: 394 actual PASS markers, seven measured replay files/3,908 frames, seven migration fixtures, 30 decoded exact 1000×600 PNGs and 46 total files (29,779,853 bytes), every original/copy SHA and length matched. Primary revision14, balance1001, XP395, nine transactions/seven processed; backup revision13, balance946, XP345, eight transactions/six processed. `a3c66fc` archives the small audits, manifest, status and exit; large raw data retained locally. Manifest SHA-256 `FC141DB45D6403A46FC1C44CFD18BFD7712D336344D087B5A1537B47838BAECE`.

The actual accessible eight-top result at high contrast, 125% and reduced motion passed the strengthened all-slot projection, 48 rim samples, distinct roots, real modal removal/raycast/restore and unchanged authoritative terminal states/rewards/profile/archive. Worker5 directly inspected `IsolatedData/Screenshots/normal-8-accessible-{result,inspect,restored}.png`: complete playable rim with margins, all numbered labels visible, Return to results view legible and not covering rim/roots. Physical cluster overlaps prevent counting eight distinct silhouettes from the still alone; actual log verifies all eight roots. Result/restored preserve defeat 140.8s and +55 SUPI; placement list below scroll fold, six actions plus Inspect arena readable. This closes the sampled actual terminal inspection gate, not all live visuals or the separate full offline Career route.

Actual compact live visual limitation remains: at 1000×600 default 8-top live/telemetry, all roster metrics and actions readable, but translucent central panels dim lower competitors and labels. At 125% high contrast (`normal-8-accessible-telemetry.png`) opaque tactical/performance blocks hide several lower bodies/markers; all eight roster cards, three actions and performance text remain readable. This is a material HUD world-tracking limitation, not measured UI-to-UI clipping or proof of camera root crop. GO briefly covers some world numerals. The independent compact matrix review corroborates this at 800×600 and 1024×576. Do not certify unobstructed combat at these settings or infer all-frame VFX from stills.

### Fresh startup reset seed attempts — preserved failures and resource finding

`Native-Candidate7-ResetSeed` verified three steps (fresh borderless, F11/Keep, native drag), then wrapper `Thread failed to start` during maximize observation and owned player crashed exit -2147483645. Matching archived `Fresh.log` SHA-256 `5973FBAD48398615BDBC91741C2BA1453DC611AB4B6684F4BA9E52BE0C871A22` records D3D12 0x8007000E, no local/non-local GPU OOM flag, unrecoverable error. `CrashArchiveManifest.json` retains actual one-file crash directory, no dump present. Windows free physical memory observed 26,988 KiB and free virtual 413,676 KiB after failure. A specifically identified stalled project-owned C5 evidence-summary PowerShell PID28504 (not Unity or a graphical test) held 30,051,028,992 private bytes and had run since 17:18:33; command hash and ownership verified, existing C5 archive and integrity audit untouched. Only that process was terminated. `ResourcePressureEvidence.json` records free virtual 1,168,508→30,400,380 KiB and physical 762,596→4,452,588 KiB. This is concrete severe resource pressure at the seed failure, not proof of the cause of the separate earlier 0x887A0005 device removal.

`Native-Candidate7-ResetSeedRetry` after resource recovery verified fresh borderless and actual F11/Keep but failed native drag cursor positioning, then graceful owned exit0, production custom unchanged, isolated fingerprint present. Neither failed seed is a full external native pass; prior independent C7 10/10 remains valid. The second run's genuine confirmed Windowed record may be used only after exact seed-specific evidence/identity/geometry and live fingerprint checks. Startup reset terminal gate remains open pending that probe.

### Candidate 7 startup reset retry — terminal direct success

`StartupReset-Candidate7-Retry/Status.json` Passed/DirectSuccess, owned exit0, actual persisted seed GUID `6fbcb28705f74bc980a54cffdc7bfec7`. `cc1d2e6` added an explicit seed-only QA gate, preserving the default full-native success requirement; 15 negative checks and default full-run positive passed offline. The gate required the real preceding two passing native steps, exact drag failure and graceful cleanup, ordered F11/Keep markers, actual HWND/client/monitor bounds and matching v2 Windowed record (1280×720, outer312,136, native rate), live fingerprint and unchanged production. Seed scope is explicitly `verified seed only; full native sequence failed`. Actual `Reset.log` shows ordered `Resetting display at startup`, request and verified `FullScreenWindow 1920x1080 @ 179999/1000 monitor=12:MSI G244F E2:0`, then `Display settings verified.` No initial failure or fallback. `NativeBorderless.json` independently verifies full native client/outer bounds. Persisted v2 record at startup and after graceful close agrees: mode1, 1920×1080, rate179999/1000, fpsCap-1, VSync false, aspect unlocked, renderScale1, remembered window bounds cleared. Production fingerprint absent throughout; engine Screenmanager fingerprint changed separately, evidence stable. Earlier failed seed runs and incomplete fallback probe retained. This closes the sampled reset-launch gate; no universal hardware recovery claim.

The unchanged C7 full standalone offline Career regression was started separately at requested 1920×1080 after terminal reset and exact binary verification. `Offline-Candidate7/Status.json` currently Running; actual isolated root `bccb090541cf437892040e8e91d29be0`. No terminal result inferred. The previous C5 partial offline failure remains historical evidence.

### Current acceptance against PROMPT §6

| Criterion | Current evidence |
|---|---|
| 1 | Verified fresh native borderless and exact 1920×1080 layout on C7. |
| 2 | Verified all three modes applied on C7; exclusive retry two observed successes and earlier safe rejections retained. |
| 3 | Primary real catalog/rational rate/native marking and two applied rates verified; alternate monitor transfer verified, not every pair/monitor. |
| 4 | Verified C7 real resize, maximize/restore, exact origin and restart. |
| 5 | Verified OS hotkeys, Escape/timeout/Keep and state reset; actual startup reset retry DirectSuccess, native 1920×1080 and persisted cleared window bounds, exit0. Previous failures retained; manual hardware scope open. |
| 6 | 14 exact native cells/658 zero findings and three exact virtual cells/135 zero findings; full/partial graphical host lobbies verified at 1920×1080, actual 2/4/8-player gameplay/replay at 1000×600. Other connected aspects, absent live Pause, three native clamps, and demonstrated high-contrast live HUD world occlusion remain scoped gaps. |
| 7 | Actual accessible 8-top terminal inspection, all roots/rim and restoration passed on unchanged C7; focused camera and matrix corroborate. Live HUD world occlusion and continuous VFX/preview coverage remain limitations. |
| 8 | Clean C7 build, 498/498 tests, full/partial graphical indexed and continuous recovery exit0; unchanged 1000×600 multi-bey retry 394/394, seven actual matches, independent original/copied archive PASS. Original 186-assertion D3D12 crash and reset-seed failures retained. Separate complete same-artifact offline Career route not passed. No release sign-off. |

**Disposition: NOT ACCEPTED pending remaining artifact-specific terminal regressions and prime decision.** Hardware limitations: physical controller/manual keyboard/mouse, 125–200% actual OS DPI, monitor unplug/desktop resolution changes/sleep-wake, all exclusive combinations and real high-resolution native displays. Do not delete or overwrite historical failures.

### Full offline Career restart checkpoint (Candidate 7)

`Offline-Candidate7` was interrupted by a verified Windows reboot at 2026-12-03 18:53:02 +05:30 (EventLog 6006/6005). The wrapper returned 1073807364, original Status.json remains Running, no player exit or terminal marker exists. The log contains 566 PASS markers and one completed Practice match (winner1, SpinOut135.81); no rewarded matches. The original log/status are retained; InterruptionEvidence.json identifies the reboot and original SHA-256s. All 19 isolated files/11,442,581 bytes were copied and hash-verified; PartialIntegrityAudit.json reports independent PASS for preserved profile/replay/migration integrity only (primary revision3, processed0, one replay). This is incomplete execution, not application failure or release acceptance. Fresh unchanged-artifact `Offline-Candidate7-RestartRetry` started at 18:55:49 +05:30, PID16500, isolated root 2fcce5faf8d141da897a1c06fe829017, actual 1920x1080. No terminal outcome yet. Prior seven-match 1000x600 and startup-reset passes remain valid. Full offline and scoped visual/hardware gaps remain open; NOT ACCEPTED.
