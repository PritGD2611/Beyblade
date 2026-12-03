# Native and visual verification checklist

Record actual dimensions, refresh, mode, monitor name, DPI, build identity, log and screenshot for each case. A case without direct evidence remains UNVERIFIED. Use an isolated QA ID for automated tests and never clear unrelated user preferences. Run external native QA on the unlocked interactive desktop with no concurrent graphical test or operator input; release held keys/buttons before starting. Preserve aborted/failed raw status and logs with an explicit abort/failure note. A READY marker or partial pass count is not a complete native scenario.

- [ ] Fresh first launch at native desktop; confirm borderless physical client/monitor bounds. Repeat on a 1920×1080 monitor if the test host has different native dimensions.
- [ ] F11 and Alt+Enter each toggle once; Keep and restore the remembered window geometry. Escape Revert and 15-second timeout restore the confirmed setting; restart to check it persisted.
- [ ] Drag resize, maximize, restore, minimize, alt-tab and relaunch. Check visible title bar, usable work area, and saved position/size. Verify sleep/wake and external desktop mode changes.
- [ ] Exclusive mode: enumerate real resolution/refresh pairs, apply and read back, test unsupported selection recovery; return to native borderless. Record successful exclusive operation separately from safe rejection/recovery (the latter does not establish exclusive support). Reset in settings and `-reset-display` at launch.
- [ ] Repeat at Windows DPI 100%, 125%, 150%, 200%; measure actual client and monitor bounds, not physical screen density.
- [ ] Two or more displays: select each, move window across displays with different DPI, unplug the active display and verify safe native fallback. Reconnect and test changed monitor modes.
- [ ] Every game screen at all matrix sizes including 4:3, 5:4, 16:10, portrait, 21:9 and 32:9; 100%/125% HUD scale (distinct from Windows DPI), high contrast, reduced motion, pointer/wheel, keyboard and gamepad navigation. Inspect actual connected 8-player lobby and 2/4/8-player battle/results/replay. Verify exact engine size; a clamped cell remains unverified. Keep any virtual GameView evidence distinct from native window evidence.
- [ ] Inspect camera and preview aspect, 16:9 lock, VFX/post quality while resizing. Verify no progression, replay or online behavior changes.

See `acceptance-report.md` for the actual evidence ledger; check only cases demonstrated on the stated artifact. The absent separate live pause screen is a scope limitation, not a passing test.

## Outstanding on Candidate 5 (partial release evidence)

- [ ] Complete external native scenario after the bounded log-reader correction; fresh startup and READY alone do not certify F11, Alt+Enter, maximize/restore, persistence, restart or focus recovery.
- [ ] Resolve the explicit virtual audit discrepancies: rerun reached all three exact GameView sizes, 135 captures, 659 raw text-overflow findings. Independently measured glyphs suggest a scale-space mismatch, not yet proven. All three native sizes remain clamped/unverified.
- [ ] Resolve/verify residual visual observations: GO banner occlusion at 900×1200 and 3840×1080; faint duplicate text during Astral Wings at 1024×576 (cause unverified).
- [ ] Complete offline and separate recovery/rejoin/replay regressions. Indexed Photon 2/4/8 and 4-departure completed exit 0, with four verified host replays; these do not establish separate recovery or connected graphical roster evidence.
- [ ] Confirm hardware-only exclusive success, DPI levels, hot-plug/sleep/wake and connected roster visual evidence where feasible; retain unverified limitations separately.

Candidate 5's 402/402 EditMode, corrected 84/84 ordinary PlayMode, 135/135 state assertions and 14/14 exact-size layout cells (658 captures, zero findings) are archived evidence, not an overall release acceptance. All remaining checklist items require evidence on the stated artifact and prime's final disposition.

## Successor-source verification

- [ ] Confirm calibrated text measurement focused tests (true fit and true truncation/overflow/small font), rerun exact virtual and native matrix with EXE and DLL identity; preserve previous raw findings.
- [ ] Run focused native-nearest and distinct lower enumerated exclusive trials, confirm direct rational refresh or explicit safe refusal; retain inconclusive focus/unsupported cases separately.
- [ ] Recheck compact GO and full testbed clear on actual residual visual cases; verify camera restoration.
- [ ] Complete opt-in graphical connected full/partial lobby capture with real authoritative roster, viewport fit, exact decoded PNG, matching round and binary hashes; retain headless regression separately.
- [ ] Verify application preference isolation and report engine-owned Screenmanager changes separately; no assumption that all Unity preferences are unchanged.

## Current Candidate 6 evidence / Candidate 7 remaining

- [x] C6 fresh isolated no-override native borderless on 1920×1080 primary, OS-delivered automated F11 (`keybd_event`) accepted and Keep committed actual Windowed 1280×720. Decorated resizable/maximize-capable bounds verified, not actual maximize operation.
- [x] C6 actual D3D12 exclusive native-nearest 179999/1000 and lower 165001/1000 at 1920×1080 applied and reverted, state195/195; primary catalog 12 sizes/81 unique pairs, secondary actual 1920×1200 borderless transfer/rollback.
- [x] C6 focused text 2/2, engine Screenmanager mutations observed separately from app-managed custom record. State custom isolation passed; failed external final custom fingerprint absent.
- [ ] C7 complete physical sequence: C6 drag aborted foreground/owner lost; HitTest attempt blocked atomic status write before first observation (zero steps). Preserve failures; repeat fresh, F11, actual drag, maximize/restore, Alt+Enter, timeout, minimize/focus, saved geometry/restart and reset-launch.
- [ ] C7 exclusive snapshot correlation: both C6 Win32 snapshots missed proven interval despite verified engine apply; use bounded hold `cc02cd7` and retain exact rational/actual log plus timely JSON. Verify other monitor catalog, visible native label, remaining supported pairs.
- [ ] C7 inspection/camera regression: C5 offline failed repeat Rookie at 125% HUD arena-rim assertion (2996/26, exit1). Archive integrity pass only; `7d3563b` fix pending actual rim/root/paused inspection and full offline test. Retest GO/Astral Wings, native/virtual matrices and real connected graphical roster.
- [ ] Strict engine isolation requires separate Windows test account/disposable environment; never restore/delete arbitrary registry keys. Actual engine changes are documented, not a passing isolation check.
- [ ] Hardware-only gaps unchanged: DPI125/150/200, unplug/reconnect, external desktop change, minimize/alt-tab/sleep-wake, physical gamepad, all advertised exclusive pairs and native clamped sizes. C7 final acceptance pending; only prime accepts.

Prior checklist sections preserve historical requirements and results; this section supersedes their pending/running status descriptions, not their raw evidence.

### Retry checkpoint and input scope

- [x] C6 HitTestRetry actual OS-injected drag to1184×624, native maximize IsZoomed true and exact restore passed; actual Alt+Enter/Escape returned mode/size but strict client left shift7px failed. No complete native gate.
- [x] C6 retry atomic status write transient Win32=1175 recovered; app custom fingerprint unchanged on failed cleanup, engine fingerprint changed.
- [x] C7 CameraFocused/SettingsFocused 1/1 each, compile clean per prime; full EditMode active. `b159a2e` origin and `48ad898` actual indexed inspection native proof pending.
- [ ] Repeat C7 exact Revert, timeout, restored geometry, focus/minimize and restart/reset-launch; no tolerance changes. Test manual physical keyboard F11/Alt+Enter/Escape, physical mouse and gamepad separately: Windows `keybd_event`/`mouse_event` automation is not human/device proof. Preserve C6 both exclusive engine successes and independent correlation gap.

- [x] C7 full ordinary EditMode 405/405 and PlayMode 90/90 terminal passed. Manual hardware, native standalone, explicit virtual and remaining release checks still open.

### C7 exact virtual checkpoint

- [x] C7 explicit virtual three exact cells, 135 PNGs/zero findings, three scope gaps per cell. This is Editor GameView, not native display proof. Worker4 unchanged glyph bounds and calibrated measurements verified; C5 raw failures preserved.
- [x] C7 actual clean standalone build identity verified during recheck. Manual device/native hardware checks, native locked aspect at these sizes and real connected roster/pause scope gaps remain open. No release acceptance.

## Candidate 7 automation and remaining manual checks

Completed automated Windows native 10/10 (real OS-delivered input, exact origin, restart), state retry 211/211 with both exclusive applications observed and rolled back, and 14 exact native matrix cells/658 zero findings. Three exact virtual high-res cells/135 zero findings are separate. Initial C7 state 171 retained both exclusive rejections. Manual checks still open:

- [ ] Physical keyboard, mouse and gamepad navigation/confirmation on hardware (synthetic/OS-automated tests are not physical-device proof).
- [ ] Actual OS DPI 125%, 150%, 175%, 200%; monitor unplug/replug, desktop mode changes, sleep/wake and mixed-DPI migration; every relevant exclusive rate/monitor (intermittent refusal must revert).
- [ ] Real native 2560×1440, 3440×1440, 3840×2160 on suitable hardware; tested OS clamped all to height 1207, virtual passes do not substitute.
- [ ] Connected full/partial roster at other aspect ratios and accessibility scales; C7 full 2/4/8 at 1920×1080 and pre-departure 4/4 terminal passed, separate partial 2/8 READY/six EMPTY terminal exit0 with decoded/hash-verified PNG. Independently verify actual screenshots/terminal online report at other aspects, no fake roster; dedicated live Pause absent, report limitation rather than claim pass.
- [ ] Continuous live VFX transition/preview review and actual terminal offline inspection, remaining real full offline acceptance. C7 1000×600 MultiBey FAILED/INCOMPLETE, exit -2147483645 (0x80000003), 186 PASS and two real completed matches; third Rift reached launch/physics/presentation then D3D12 swapchain present/device removal 0x887A0005 (explicit no local/non-local OOM). Windows event1000 names exact Candidate7 UnityPlayer.dll; root cause not proven. Still-frame captures and focused camera tests do not certify every frame or close this failed offline gate. Online recovery running separately, no terminal result inferred. Release NOT ACCEPTED.
- [ ] Verify saved production settings on user hardware, reset-launch behavior as applicable. Unity Screenmanager engine-owned keys may change under actual mode switches even when application custom QA key is isolated; do not clear or restore registry keys as QA.

Recovery-Candidate7 subsequently passed the headless continuous recovery/replay orchestrator and independent three-recording archive audit. The original C7 startup-reset probe was incomplete: the engine requested fallback after initial verification failure, but the verifier closed before terminal recovery. The original evidence is retained; a fresh isolated seed and actual terminal reset recheck remain required. The 1000×600 D3D12 gameplay retry is still active at this checkpoint.

Release checklist records artifact-specific completed vs pending tests.

Subsequent C7 multi-bey retry ended actual exit0, 394 assertions/seven matches; both original and copied archive validators passed and exact terminal eight-top accessible inspection verified all roots/rim and restoration. Independent visual review confirms all roster metrics/actions readable but compact live tactical/telemetry overlays dim lower tops and opaque 125% high-contrast panels hide some competitors; manual review of combat tracking remains open. The first reset seed crashed at D3D12 0x8007000E during severe host resource pressure; the second kept a genuine Windowed record but failed later cursor drag and exited gracefully. Neither is a full external native pass. Original independent C7 native 10/10 remains valid, startup reset terminal recheck and separate complete offline route still pending. See current acceptance report.

Actual startup-reset retry subsequently Passed/DirectSuccess, exit0 with exact independent 1920×1080 native bounds, verified persisted reset record and cleared remembered window, unchanged production custom fingerprint. Retain failed earlier probes and changed Unity-owned Screenmanager observations. Separate full offline Career run active at 1920×1080; no terminal claim. Hardware-only gaps remain.

### Full offline Career restart checkpoint (Candidate 7)

`Offline-Candidate7` was interrupted by a verified Windows reboot at 2026-12-03 18:53:02 +05:30 (EventLog 6006/6005). The wrapper returned 1073807364, original Status.json remains Running, no player exit or terminal marker exists. The log contains 566 PASS markers and one completed Practice match (winner1, SpinOut135.81); no rewarded matches. The original log/status are retained; InterruptionEvidence.json identifies the reboot and original SHA-256s. All 19 isolated files/11,442,581 bytes were copied and hash-verified; PartialIntegrityAudit.json reports independent PASS for preserved profile/replay/migration integrity only (primary revision3, processed0, one replay). This is incomplete execution, not application failure or release acceptance. Fresh unchanged-artifact `Offline-Candidate7-RestartRetry` started at 18:55:49 +05:30, PID16500, isolated root 2fcce5faf8d141da897a1c06fe829017, actual 1920x1080. No terminal outcome yet. Prior seven-match 1000x600 and startup-reset passes remain valid. Full offline and scoped visual/hardware gaps remain open; NOT ACCEPTED.


## Latest Candidate 9 checklist (automated results separate from manual hardware)

The acceptance ledger supersedes earlier running snapshots. C9 exact source `bccf717d8ae02ac82bf26c311375cc6ee208a2f9`, GUID `ac748ad25b0443e59b82b1d11e103aaa`, clean Windows build and 503/503 executed Unity tests. Do not mark the manual hardware cases at the start of this file passed solely on automated evidence.

- [x] Automated real Windows native sequence: Native-Candidate9 terminal10/10, 15 snapshots; native borderless1920×1080, OS-delivered F11/Alt+Enter, Keep/Escape/timeout, real drag, maximize/restore, focus/minimize and restart, exact restored outer312,136 1200×663/client320,167 1184×624 at96 DPI.
- [x] State-Candidate9-Observed terminal211/exit0: actual 1920×1080 exclusive179999/1000 and165001/1000 both applied and reverted, correlated Win32 snapshots (engine supplies mode/rate); actual secondary1920×1200 borderless transfer/rollback, pacing and reset. StartupReset-Candidate9 DirectSuccess exit0 from verified isolated restart seed. Production custom display key absent→absent; Unity Screenmanager changed, not strict registry isolation.
- [x] Exact native matrix15 PASS/795 decoded hash-matched captures, zero findings; 1000×600 home-125 Career subtitle now wraps fully without overlap. All 90 accessible live GO/off/on samples passed rim and enabled-renderer envelope checks (zero clipped), usable lanes, 45 locked16:9 samples and 60 actual standalone virtual-keyboard F3 edges. Same 14 baseline exact sizes compare546→546 captures, 2,900→0 findings, with measurement calibration qualification. Additional and supplemental captures counted separately.
- [x] Explicit Editor virtual3/3, 144 exact captures/zero findings across2560×1440,3440×1440,3840×2160. Actual HUD telemetry action in Editor; native apply/lock and F3 unverified in virtual scope. C8 original F3 failure and home-125 overflow retained, C7 full offline failure retained.
- [x] C9 connected graphical full/partial exit0, five actual1920×1080 lobby captures, 20 unique roles, 19 matching terminal observations plus departure, five host replays/2,240 frames; no local rewards. Headless recovery and playback exit0, six isolated roles, three verified host recordings/1,164 frames. Actual stdout/exit retained in2d5e839; forced host round8 exit -1 intentional, overall orchestrator exit0. No graceful-host-exit claim.
- [ ] Full Offline-Candidate9 is Running at1920×1080 on exact C9 at this checkpoint; strict terminal validator and archive recheck pending. Multi-bey pending. No final release acceptance.

### Outstanding manual or separately scoped checks

- [ ] Real native2560×1440,3440×1440,3840×2160 on suitable hardware: current native startup requests actually applied respective widths ×1207, each exit1 with no captures/null findings; matrix wrapper exit1. Virtual PASS cannot substitute.
- [ ] Actual Windows DPI125%,150%,175%,200%, mixed-DPI migration, physical keyboard/mouse/gamepad navigation, scroll/wheel, confirmation and recovery on user hardware. Current native test used automated OS input at96 DPI; standalone and Editor synthetic input are not physical-device proof.
- [ ] Monitor unplug/reconnect, external desktop mode changes, sleep/wake, every relevant exclusive monitor/resolution/refresh pair (actual refusal must safely revert). Two real exclusive rates and secondary transfer pass only within observed scope.
- [ ] Connected full/partial rosters at other aspects/accessibility scales and actual scrolling to the below-fold Main menu in eight-capacity rooms; five 1920×1080 stills do not establish connected compact/portrait/ultrawide layouts or post-departure stills. Dedicated live Pause absent; report as limitation.
- [ ] Continuous camera tracking, dynamic preview resizing, post/VFX transitions during actual resize, independent world glyph/leader separation and visibility through whole live matches. Sampled bounds/stills and existing camera/preview tests do not certify every rendered frame.
- [ ] Production saved settings on user hardware; strict engine-wide preference isolation would require dedicated Windows account/disposable machine, not clearing/restoring shared registry values.

**Release NOT ACCEPTED.** No unfinished runtime result counted as pass. Record exact artifact/logs, actual size/mode/rate/DPI and screenshot for any newly demonstrated manual case.
