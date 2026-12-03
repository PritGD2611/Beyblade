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
