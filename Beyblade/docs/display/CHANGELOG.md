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


## Candidate 8 and 9 — verified display evidence (release not yet accepted)

- C8 integrated actual indexed live HUD/camera geometry: compact rails/footer, measured physical playfield, stable GO reservation, viewport intersection, render-envelope and rim fitting, label revalidation, separate replay/inspection paths. QA-only Career forecast samples eight achievable charge points and excludes the previously failed strategy on the corresponding retry round; genuine UI launch, actual outcome/reward rules and two-attempt cap retained. C7 full offline RestartRetry actually failed Endurance Cup on its second attempt (exit1, 2,375 PASS, 19 matches); both real Guard losses and valid partial archive retained. No forced win or reclassification.
- C8 initial focused 9/10 failures retained; exact 800×600 focused 10/10, ordinary 405 EditMode +95 PlayMode passed. Original explicit virtual F3 route failed 0/3 after 141/144 captures; Editor-only real HUD telemetry action retry passed 3/3, 144 exact captures, zero findings. Standalone F3 remains independently exercised. C8 priority matrix 4/5 PASS, 265 captures; sole actual 1000×600 home-125 Career subtitle overflow. Both failed and successful evidence retained.
- C9 source `bccf717d8ae02ac82bf26c311375cc6ee208a2f9` reserves extra height for Career description on short landscape home tiles without lowering font range or weakening checks. Actual 1000×600/125% home capture shows fully readable two-line subtitle and no caption overlap; that cell passed all 53 captures/636 assertions. C8 finding preserved.
- C9 clean Windows build `Phase8-Candidate9`, GUID `ac748ad25b0443e59b82b1d11e103aaa`, 129,086,083 bytes, 17,229 ms, zero errors/warnings. Exact executable/DLL/boot GUID verified; 405/405 EditMode, 95/95 ordinary PlayMode (three explicit skipped), separate 3/3 explicit virtual =503/503 executed, no double counting.
- C9 18-request native matrix: 15 exact cells PASS, 795 exact PNGs, zero findings, 9,540 PASS markers; original/copy SHA-256 and dimensions checked. Like-for-like 14 shared cells/546 baseline captures with 2,900 findings versus 546/zero (measurement calibration qualification retained); 196 supplemental shared-cell captures, additional 1000×600 53 separately. All 90 accessible GO/off/on live samples pass usable measured lane, 96 rim points and 64 renderer envelopes, zero clipped, 45 lock16:9 and 60 F3 virtual edges verified. Three native requests 2560×1440, 3440×1440, 3840×2160 actually clamped to corresponding widths ×1207, startup exit1/no captures/null findings; wrapper exit1, not full native PASS. Separate explicit virtual 144 exact PNGs at those three requested sizes/zero findings does not establish native geometry.
- C9 external native10/10/15 snapshots, exact restored window geometry and restart; state211/exit0, actual exclusive1920×1080 at179999/1000 and165001/1000 both applied/reverted with correlated Win32 geometry; secondary monitor transfer and pacing/reset verified; startup-reset DirectSuccess exit0. Custom production display key unchanged (absent→absent), Unity-owned Screenmanager changed; no registry-wide isolation claim.
- C9 connected full/partial graphical exit0, five scenarios, 20 isolated roles, 19 matching terminal observations plus one departure; five host replays/2,240 frames, five exact 1920×1080 lobby PNGs and no local rewards. Eight-capacity Main menu below fold, scroll reachability not established. Separate headless recovery exit0 and playback PASS, six isolated roles, three authoritative recordings/1,164 frames, no persisted profile/backup or local rewards. Commit `2d5e839` retains actual orchestrator stdout and exit: forced host departure round8 exit -1 is intentional, overall orchestrator exit0; earlier worker-only audit limitation superseded by retained stdout.
- Full `Offline-Candidate9` running at this checkpoint, multi-bey pending; no terminal pass inferred. Hardware-native clamps, Windows DPI125–200%, hotplug/desktop/sleep, physical-device input, other connected aspects/scroll reachability, absent separate live Pause, and continuous presentation/world-label separation remain unverified. **Release NOT ACCEPTED.** See acceptance-report and RELEASE_CHECKLIST for exact evidence and outstanding gates.
