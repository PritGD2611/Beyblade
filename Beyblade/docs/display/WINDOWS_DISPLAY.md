# Windows display defaults, launch overrides, and native evidence

Target: Unity 6000.3.8f1 Windows x64 standalone. The Editor Game view can validate layout but cannot establish Windows fullscreen, window styles, maximization, or DPI behavior.

## Player Settings

The approved surgical change in `ProjectSettings/ProjectSettings.asset` is:

```diff
-  defaultScreenWidth: 1024
-  defaultScreenHeight: 768
+  defaultScreenWidth: 1280
+  defaultScreenHeight: 720
-  resizableWindow: 0
+  resizableWindow: 1
```

Keep `fullscreenMode: 1` (Fullscreen Window), `defaultIsNativeResolution: 1`, `allowFullscreenSwitch: 1`, `useFlipModelSwapchain: 1`, `runInBackground: 1`, `visibleInBackground: 1`, `usePlayerLog: 1`, and `forceSingleInstance: 0`. The native default is a desktop-sized borderless window; 1280×720 is the fallback window size, subject to work-area clamping. Keeping background execution and multiple instances supports existing independent-client network regression.

The Windows-only `WindowsDisplayBuildGuard` implements `IPreprocessBuildWithReport`. It checks the public PlayerSettings values and the serialized native-resolution flag, fails with a consolidated diagnostic, and never changes settings. It covers BuildPipeline and normal Editor Windows builds; non-Windows targets are ignored. Build-profile-specific overrides must be checked if introduced in the future. The guard deliberately rejects the pre-fix YAML, so a baseline build must precede its use.

## Launch flags

Unity's [standalone player command-line arguments](https://docs.unity3d.com/6000.3/Documentation/Manual/PlayerCommandLineArguments.html) include:

| Flag | Meaning |
|---|---|
| `-screen-fullscreen 0` | Start in windowed mode. |
| `-screen-fullscreen 1 -window-mode borderless` | Request borderless fullscreen. Desktop geometry determines the actual result. |
| `-screen-fullscreen 1 -window-mode exclusive` | Request exclusive fullscreen; verify actual mode and refresh rate. |
| `-screen-width 1280 -screen-height 720` | Request client/render size; the OS and mode can constrain it. |
| `-popupwindow` | Remove the ordinary window frame; alone, this does not establish fullscreen. |
| `-monitor N` | Request a display, using Unity's one-based launch monitor index. |
| `-logFile path` | Store engine/manager evidence at a specified path. |
| `-reset-display` | Project recovery flag; reset only display preferences, not the player profile. |

When testing the production first-launch default, omit the Unity screen, window-mode, popup and monitor overrides. The fresh-state native QA test uses `-display-native-qa -display-native-qa-id <N-format GUID>` with a unique isolated `display.v2.qa.<GUID>` preference record and profile. The same GUID is reused on restart to prove persistence, and production `display.v2.confirmed` is not cleared or written. In contrast, existing graphical QA explicitly requests windowed sizes, including 1000×600, and must retain those dimensions. Existing network QA passes `-batchmode -nographics --bcs-online-qa`, which has no interactive window to observe.

Examples for a prime-led standalone session, using a new build and separate logs:

```powershell
# Launch commands for the QA operator; the observer never launches the game.
$p = Start-Process -FilePath $exe -ArgumentList @('-screen-fullscreen','0','-screen-width','1280','-screen-height','720','-logFile',('"' + $log + '"')) -PassThru
# Once the main window is visible and the requested mode has settled:
& .\Documentation\QA\Observe-WindowsPlayerWindow.ps1 -PlayerPid $p.Id -Expected Windowed -ClientWidth 1280 -ClientHeight 720
```

## Native evidence

`Documentation/QA/Observe-WindowsPlayerWindow.ps1` observes an existing PID, without sending input, changing windows or launching the game. Run from the interactive desktop session containing that player. It records UTC, PID, HWND, client bounds mapped to screen coordinates, outer window bounds, monitor and work-area bounds, caption/resize/maximize style bits, visibility, minimized/maximized state, target window DPI and awareness, and the monitor scale factor if available. Its observer thread is temporarily per-monitor-DPI-aware v2 to avoid virtualized Win32 coordinates. A missing DPI context, missing window or failed Win32 query is an error, not a successful observation.

Use one JSON output per step (fresh evidence paths, without overwriting prior logs):

```powershell
& .\Documentation\QA\Observe-WindowsPlayerWindow.ps1 -PlayerPid $p.Id -Expected Borderless | Out-File -Encoding utf8 $borderlessJson
& .\Documentation\QA\Observe-WindowsPlayerWindow.ps1 -PlayerPid $p.Id -Expected Windowed | Out-File -Encoding utf8 $windowedJson
& .\Documentation\QA\Observe-WindowsPlayerWindow.ps1 -PlayerPid $p.Id -Expected Maximized | Out-File -Encoding utf8 $maximizedJson
```

Borderless asserts that the visible client exactly covers its monitor and has neither a caption nor a resize frame. Windowed asserts caption, resizable frame, maximize box, client within work area, and restored (not maximized) status. Maximized asserts the same native styles and `IsZoomed`. Width/height checks are optional because Windows work areas may constrain a requested size. The observer emits JSON before throwing on failed assertions. `-Expected Observe` reports raw state (not a mode assertion). The outer Win32 window rectangle may include invisible resize borders; the client rectangle is the relevant coverage measurement. A windowed style check alone cannot prove drag resizing works: perform an actual drag and compare snapshots.

Pair every native observation with settled engine `Screen.fullScreenMode`, `Screen.width/height`, and current refresh-rate logs, plus the matching screenshot. Neither a borderless style nor a monitor-sized client proves exclusive fullscreen; verify the engine's actual mode separately. A requested setting or CLI flag is not evidence of its result.

DPI: Unity 6000.3 has no dedicated Windows DPI awareness field in this project's YAML. The native window's DPI (`GetDpiForWindow`) can differ from monitor scaling for system-aware or unaware apps. Compare the recorded awareness and monitor scaling; do not infer Windows scaling from `Screen.dpi`, which describes physical display DPI and may be unavailable. Do not divide physical work-area coordinates by DPI a second time. Verify at actual Windows 100%, 125%, 150% and 200% scaling, including a monitor transition where possible. Record separate snapshots of startup, toggle, drag, maximize, restore and relaunch, with the native and engine dimensions. Multi-monitor/unplug and exclusive mode require real hardware support; mark untested combinations as unverified.

The observer supports a launch-free interop compile check:

```powershell
& .\Documentation\QA\Observe-WindowsPlayerWindow.ps1 -CompileOnly
```

## Automated native sequence

From the project root, on an unlocked interactive Windows desktop, close other instances of the game and run the exact candidate executable with a new evidence directory:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Documentation\QA\Invoke-WindowsNativeDisplayQA.ps1 -PlayerExe 'Builds\WindowsDisplayFinal\BeybladeCombatSimulator.exe' -OutputDir 'docs\display\reports\native-final'
```

Replace the executable path with the actual newly built candidate if its directory differs. The process-local execution policy does not change machine or user policy. The script verifies the isolation marker containing its generated GUID before sending input, then requires independent native observations and new engine verification/status log lines. It records the executable and managed assembly SHA-256, QA ID, both player logs, per-step window JSON, and an incremental `Status.json` with pass/failure and the exact error. It tests fresh native fullscreen; F11 and Alt+Enter; Keep and Escape/Revert; automatic timeout; real mouse resize; OS maximize and restore; minimize, foreground loss and regain; and graceful restart with the previous window position and size. The production confirmed display preference fingerprint is checked before and after both player runs, without modifying the registry. The isolated QA records are intentionally retained as evidence.

The desktop must not be used by another person or graphical QA runner during the sequence; release any held keys/buttons before launch. Keyboard/mouse input is sent only after the candidate owns foreground focus and its isolated GUID-scoped READY marker has been verified; F11 additionally requires an accepted edge from the actual coordinator. The harness bounds foreground activation and fails closed if Windows refuses focus. The all-key neutral scan was removed after a measured harness stall; do not claim automatic neutral-key verification. The inward drag fixture requires an initial window larger than 1120×672; smaller usable desktops require a different manual fixture. The sequence is single-monitor and does not change Windows DPI or monitor configuration, so it cannot establish exclusive mode, multi-monitor hot-plug, or all DPI levels. These remain separate checks. A failed native assertion or absent new engine marker stops the sequence and preserves partial evidence. If an external abort is necessary, retain the raw incremental status with a separate abort note; a Running snapshot or READY marker is not a pass. The script attempts a normal close of its own player only.

Launch-free verification of the orchestrator and observer interop:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Documentation\QA\Invoke-WindowsNativeDisplayQA.ps1 -CompileOnly
```

The script is compatible with Windows PowerShell 5.1. If local script execution is disabled, use the approved local execution method for the reviewed script; do not weaken machine-wide policy.

## Scope and limitations

No macOS, Linux, mobile or WebGL standalone build is part of this task. The guard's API compatibility is checked independently against the installed Unity 6000.3.8f1 assemblies, but the actual build callback, native player window transitions, DPI levels and multi-monitor behavior require prime-led build/player testing. The reference screenshots directory `docs/reference/display/` is absent from the workspace.

## Candidate 6 observed evidence and preference boundary

Observed-state runner `Documentation/QA/Invoke-DisplayStateObserved.ps1` records exact binary hashes, unique application QA GUID, focused real UI trials, terminal assertions and separate Win32 snapshots. `reports/State-Candidate6-Observed` passed 195/195, exit0 on D3D12: actual ExclusiveFullScreen 1920×1080 at 179999/1000 and 165001/1000, both directly read back and reverted; 12 primary sizes/81 unique rational pairs, secondary 1920×1200 actual borderless switch/revert. Both independent Win32 exclusive observations are UNVERIFIED because rollback ordering is ambiguous. Geometry cannot prove exclusive mode/rate; `cc02cd7` adds a brief bounded hold of the verified candidate for C7 observation, pending runtime verification.

`reports/Native-Candidate6` is Failed, two passed steps only: no-override fresh isolated borderless 1920×1080 at 96 DPI on primary MSI; OS-delivered automated F11 (`keybd_event`) edge accepted, Keep commits Windowed 1280×720. Independent client and 1296×759 outer fit 1920×1032 work area; caption, resize and maximize bits enabled. Drag stopped "Foreground or owner lost during drag"; later maximize/restore, Alt+Enter, minimize, restart and reset-launch not demonstrated. `reports/Native-Candidate6HitTest` failed before first native observation: atomic status write `IOException: Unable to remove the file to be replaced.` Zero completed steps, cleanup exit0, not a native pass. Preserve temporary file, raw status and logs. Do not bypass ownership, focus or status checks.

QA GUID isolates application-managed custom display record/profile/input, NOT Unity's per-user engine-managed Screenmanager registry namespace. Actual C6 observed-state custom production key absent before/after and isolated reset persisted; seven Screenmanager values changed (mode, requested refresh numerator/denominator, height, native flag, remembered width/height). Actual C6 native run changed engine mode, size, native flag and X/Y after failure cleanup; HitTest fresh and cleanup fingerprints also differ from baseline. Failed external statuses lack final production custom fingerprint. Thus strict engine preference isolation is not achieved on this shared account; use dedicated test account/disposable machine where required. Read-only typed before/after snapshots are evidence, not registry restoration instructions. Do not clear unrelated keys. C7 new candidate, separate evidence directories and complete external sequence pending.

### C6 HitTestRetry and C7 native correction

The retry is Failed with four completed steps: fresh, OS-delivered automated F11/Keep, actual drag (1280×720→1184×624), actual maximize (IsZoomed=true, 1920×1009 client)/restore to exact resized geometry. Actual Alt+Enter/Escape transition returned size1184×624, but client left313→306; strict 2px assertion failed. `b159a2e` corrects native outer origin using SetWindowPos in signed desktop coordinates, verified against saved monitor-local GetWindowRect and work area; rerun C7 without relaxing strict Same-Client. `b9e927c` verifies owned HTBOTTOMRIGHT/cursor and records per-step drag ownership, retries bounded atomic transient errors only. Actual `Status.json.retry.log` shows Win32=1175 recovered; later strict geometry failure remains. Retry before/after cleanup production custom fingerprint unchanged, shared Screenmanager changed.

Native runner uses `keybd_event` for F11/Alt+Enter/Escape and `mouse_event` for pointer actions: OS-delivered automated input to a real standalone HWND, distinct from Unity virtual Input System devices and from a human operating physical keyboard/mouse. Manual device checks remain unverified. C6 both exclusive engine trials still verified; external timing unverified. C7 integrated compile clean and focused camera/settings 1/1 each, full EditMode active, final artifact and full native rerun pending.

At final documentation recheck C7 ordinary Editor suites were terminal 405/405 EditMode and 90/90 PlayMode. These do not establish native window behavior; C7 standalone rerun remains pending.

### C7 build/virtual checkpoint

C7 explicit virtual 3/3 Passed (61.3694681s): 135 exact PNGs (45 each at 2560×1440, 3440×1440, 3840×2160), zero findings versus C5 raw 87/101/471, nine explicit UNVERIFIED (connected roster, native lock Apply, absent live Pause per cell). All 153 archive manifest entries independently verified, all 135 sampled metrics cachedFit=regeneratedFit/pixelFit=True. Worker4 reports unchanged old/new pixel RPM bounds 220×38,235×41,332×59 and clock111×32,119×34,168×49; calibrated measurement correction, not retroactive C5 pass or native proof. C7 build completed during recheck: build_9bbbb22b2f81, source48ad898, GUID e97994422f1a4c0b950297b188ecbee9, 129065027 bytes/94846ms, zero errors/warnings, EXE/DLL hashes and boot GUID independently match identity. Ordinary495/495 + explicit virtual3/3 =498/498; focused subsets not added. New standalone matrix/native/graphical/offline/online and hardware checks pending, release NOT ACCEPTED. The virtual exact dimensions do not remove previously clamped native sizes or establish Windows DPI/window state.

## Candidate 7 observed native evidence

`reports/Native-Candidate7/Status.json` Passed all 10 steps: native 1920×1080 borderless, accepted actual OS F11, Keep 1280×720 Windowed, real drag 1184×624, maximize/restore, Alt+Enter/Escape, timeout, exact restored origin/size, minimize/focus and graceful restart. Verified production custom record absent before/after. Unity-owned Screenmanager changed at first close (mode 1→3, native-use 1→0, width/height 1920×1080→1184×624, remembered window 1280×720→1184×624, position 0,0→319,136), stable through subsequent restart/close. No registry writes/restores by harness. Raw engine key isolation is not established.

Initial `State-Candidate7-Observed` 171 passed assertions with two DXGI 0x887a0022 exclusive failures and safe rollback. Separate same-artifact `State-Candidate7-ExclusiveRetry` 211 passed, both native-nearest 179999/1000 and lower-enumerated 165001/1000 at 1920×1080 really applied/reverted, both Win32 geometry observations correlated pre-rollback (engine log proves mode/rate). Intermittent refusal remains possible, not universal support. Real secondary monitor transfer/rollback 1920×1200 and reset/pacing verified. CLI explicit display overrides and offline/online QA bypass normal custom persistence; headless peers avoid native calls. C7 full graphical host capture (2/4/8/departure) terminal exit0 at actual 1920×1080 with four decoded/hash-matching PNGs; separate partial run active. Physical hardware and actual non-100% Windows DPI/monitor change/sleep-wake still unverified; no change to engine registry policy.


## Candidate 9 current verified Windows evidence (not final acceptance)

The surgical PlayerSettings diff above remains unchanged (fallback1280×720 and resizable enabled; native Fullscreen Window defaults retained). C9 exact source `bccf717d8ae02ac82bf26c311375cc6ee208a2f9`, GUID `ac748ad25b0443e59b82b1d11e103aaa`, clean Windows x64 build129,086,083 bytes/17,229ms, zero errors/warnings. Build and exact binary identity independently rechecked:
- EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`
- Assembly-CSharp.dll SHA-256 `AD65AD6A06724AA8AC4E375798665631E7130C6504D6EC54D98BC07858A66B31`

`reports/Native-Candidate9/Status.json` Passed10/10 with15 independent Win32 geometry snapshots. Actual fresh primary native borderless1920×1080, F11 and Alt+Enter, Keep/Escape/timeout, drag1280×720→1184×624, maximize/restore, focus/minimize and graceful restart; restored outer312,136 1200×663 and client320,167 1184×624, 96 DPI. OS-delivered automated keybd_event/mouse_event is not physical hardware input. Production application display key absent before and after. Engine-owned Screenmanager changed; no strict registry-wide isolation or automatic key restoration.

`reports/State-Candidate9-Observed` terminal211 PASS exit0. Actual primary catalog12 sizes/81 unique rational mode/rate pairs, native-nearest179999/1000 and distinct lower165001/1000 at1920×1080 ExclusiveFullScreen applied and reverted; independent Win32 snapshots correlated with engine verified interval before rollback (Win32 geometry alone does not establish exclusive mode/rate). Secondary actual1920×1200 borderless transfer/rollback, VSync/FPS pacing, truthful actual readback and reset passed. Eight exact state PNGs archived and hash-verified. `StartupReset-Candidate9` DirectSuccess exit0 from verified full native restart seed; production custom record remained absent, isolated reset fingerprint stable at close. Other exclusive combinations and hardware-dependent refusal remain separate.

`reports/Matrix-Candidate9` terminal18 requests:15 exact PASS/795 PNGs, zero findings; original/copy lengths/hashes and actual PNG dimensions independently verified. Three requests fail exact startup size:

| Requested | Actual | Status | Captures |
|---|---|---|---:|
| 2560×1440 | 2560×1207 | ENGINE_SIZE_UNVERIFIED, exit1 | 0 |
| 3440×1440 | 3440×1207 | ENGINE_SIZE_UNVERIFIED, exit1 | 0 |
| 3840×2160 | 3840×1207 | ENGINE_SIZE_UNVERIFIED, exit1 | 0 |

Matrix wrapper exit1 due unverified requests, not an overall PASS. No substitute screenshots or zero-finding inference for clamps. C9 separate explicit Editor virtual3/3 at those exact requested sizes/144 PNGs/zero findings establishes virtual layout only. Normal Windows sizes include actual compact1000×600 with corrected home-125; six new accessible live samples per exact size (90 total) pass actual GO/telemetry, full rim/renderer envelope, locked/asymmetric playfield checks, with60 standalone virtual F3 edges. No continuous-frame or manual device proof. C9 405 EditMode +95 ordinary PlayMode +3 explicit virtual =503/503 executed.

C9 connected graphical full/partial exit0 at1920×1080, five exact actual lobby captures and five host replays/2,240 frames across20 isolated roles, no local rewards. Separate `Recovery-Candidate9` headless terminal orchestrator exit0 and playback PASS: actual stdout/exit files retained by commit `2d5e839`, including `BCS_SMOKE ORCHESTRATOR HOST DEPARTURE mode=orchestrator-forced round=8 exit=-1`. This expected deliberate host termination is not graceful exit or overall orchestration failure. Guest recovers and three authoritative host recordings/1,164 frames play in isolated root; no local rewards. Earlier independent audit lacked stdout/host exit observation, now corrected by retained evidence. No connected scroll proof from stills (Main menu below fold in eight-capacity rooms), nor other connected aspects or physical hardware validation.

Full Offline-Candidate9 Running, multi-bey pending at this checkpoint. **Release NOT ACCEPTED.** Unverified: native high-resolution clamps, other OS DPI levels125–200% and mixed-DPI migration, monitor hotplug/desktop mode change/sleep-wake, other exclusive pairs, physical keyboard/mouse/gamepad, connected scroll/aspect coverage, absent live Pause and continuous presentation. Do not change production or engine registry keys for QA; keep raw historical failures, exact manifests, and manual checklist current.
