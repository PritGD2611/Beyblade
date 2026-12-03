# Display overhaul changelog

## Candidate implementation (release verification in progress)

- Central display transaction manager, confirmed-only versioned migration, resolution/refresh and monitor selection, rollback/reset, native hotkey handling, pacing and actual readback.
- Adaptive safe-area HUD, compact menu and settings layouts, 2/4/8 participant presentation, preview RT resizing, bounded camera aspect and optional 16:9 framing.
- Dedicated settings steppers and confirmation overlay; F11 reservation with targeted legacy binding migration.
- Windows defaults changed from 1024×768 to 1280×720 and resizable window enabled. Native borderless and fullscreen switching were already enabled and are retained. Build guard prevents regression.
- Baseline: 14 exact native sizes, 546 captures, three hardware-clamped requests; new state, persistence, resolution, camera, preview and virtual layout tests. Final results are recorded separately in `acceptance-report.md` only when actually run.

## Candidate 5 verification checkpoint (not a release)

- Actual Windows `DisplayInfo.resolutions` unsupported exception handled via current-monitor-only Unity mode list or verified Win32 catalog. Actual exclusive 50 Hz request rejected; safe rollback verified. Real borderless monitor switch and restore passed in state QA.
- Clean candidate build; 402/402 EditMode, corrected 84/84 ordinary PlayMode, 135/135 state, 14/14 exact native layout cells with 658 captures and zero findings. Indexed Photon 2/4/8 and 4-departure exit 0, four host replays verified.
- Three native high-resolution requests remain clamped. Exact virtual rerun reached all three sizes, but failed with 659 raw overflow findings across 135 captures. Scale-space discrepancy investigation and residual visual review are open; no virtual pass claim.
- External harness corrections are QA-only; scoped-focus run aborted despite READY. Bounded log reader committed, native terminal rerun pending. Offline remains active, separate recovery and hardware checks remain open. No release acceptance yet.

## Integrated successor changes (source committed; verification pending)

- `9f62cc4`: matrix DLL identity and competing-player guard; observe engine-owned Screenmanager preference fingerprints independently of application isolation.
- `34ff324`: calibrated legacy TextGenerator units and diagnostic measurement, focused positive/negative tests authored; no relaxed thresholds or retrospective virtual pass.
- `4643e54`: independent focused native-nearest and lower enumerated exclusive refresh trials with direct readback and rollback.
- `ad8ba4b`: compact battle announcement and whole-output clear in managed split testbed, focused tests authored.
- `6977f62`: opt-in authoritative graphical host lobby evidence, headless guests and exact decoded PNG/hash/round/identity verification.
- Integrated recompile clean per prime; successor EditMode 402/402 passed in archived XML on recheck. Candidate 5 offline active at 1781 PASS markers and indexed terminal exit 0 retained as prior artifact evidence. New focused/full PlayMode, build and release verification remain pending.

## Candidate 6 verified state and partial native retry; Candidate 7 pending

- C5 offline terminal exit1/2996/26, repeat Rookie arena-rim assertion; independent archive integrity passed, not scenario completion.
- C6 focused text2/2, state195/195 exit0, both D3D12 exclusive exact rates 179999/1000 and 165001/1000 applied/reverted at1920×1080. Primary 12 sizes/81 pairs; external exclusive correlation missed.
- C6 HitTestRetry four passed steps: fresh, OS-delivered automated F11/Keep, native drag 1184×624, maximize/restore; Alt+Enter/Escape returned size but 7px left drift failed strict 2px. Actual atomic Win32=1175 recovered. Custom retry production fingerprint unchanged; engine preferences changed. Manual physical input remains unverified.
- `7d3563b`: full arena rim + terminal roots in paused indexed inspection; `cc02cd7`: bounded exclusive observation hold.
- `b159a2e`: exact native outer-origin correction and pure signed desktop conversion coverage.
- `c88a23a`: truthful busy refresh stepper reason; C7 SettingsFocused1/1 passed.
- `b9e927c`: owned native corner hit-tests, drag trace, bounded atomic retry, failure cleanup fingerprints.
- `48ad898`: actual eight-top terminal inspection verifies all roots, rim, terminal states and unchanged persistence.
- C7 CameraFocused1/1 and SettingsFocused1/1 archived, integrated compile clean per prime; full EditMode active at handoff. Full tests/build/native/offline/matrix/graphical acceptance pending. NOT ACCEPTED.

- Final recheck: C7 full ordinary EditMode405/405 and PlayMode90/90 passed (495/495 combined, explicit virtual separate); standalone build and release gates pending.

- C7 explicit virtual 3/3 Passed (61.3694681s): 135 exact PNGs (45 each at 2560×1440, 3440×1440, 3840×2160), zero findings versus C5 raw 87/101/471, nine explicit UNVERIFIED (connected roster, native lock Apply, absent live Pause per cell). All 153 archive manifest entries independently verified, all 135 sampled metrics cachedFit=regeneratedFit/pixelFit=True. Worker4 reports unchanged old/new pixel RPM bounds 220×38,235×41,332×59 and clock111×32,119×34,168×49; calibrated measurement correction, not retroactive C5 pass or native proof. C7 build completed during recheck: build_9bbbb22b2f81, source48ad898, GUID e97994422f1a4c0b950297b188ecbee9, 129065027 bytes/94846ms, zero errors/warnings, EXE/DLL hashes and boot GUID independently match identity. Ordinary495/495 + explicit virtual3/3 =498/498; focused subsets not added. New standalone matrix/native/graphical/offline/online and hardware checks pending, release NOT ACCEPTED.

## Candidate 7 — verified evidence reconciliation

- C7 build/source identity and 405 EditMode + 90 ordinary PlayMode + 3 explicit virtual passed; focused subsets include corrected exclusive busy refresh wording.
- Initial native state 171 assertions, both exclusive requests safely rejected; independent same-artifact retry 211 assertions, actual 1920×1080 179999/1000 and 165001/1000 applied/reverted and independently correlated Win32 observations. Prior rejection remains recorded.
- External native 10/10 including exact restored origin, resize/maximize, OS hotkeys, focus/minimize and graceful restart. Custom key unchanged, Unity Screenmanager changed (not full registry isolation).
- Final matrix 14 exact cells, 658 PNGs, zero findings; three clamped native requests remain unverified; separate three virtual exact cells, 135 PNGs, zero findings.
- Full graphical indexed 2/4/8 plus departure exit0, four actual 1920×1080 captures with decoded dimensions/hashes; separate partial run active, not terminal. Full C7 offline and remaining artifact-specific evidence open; earlier C5 offline failure retained.
