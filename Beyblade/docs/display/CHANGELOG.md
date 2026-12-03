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
