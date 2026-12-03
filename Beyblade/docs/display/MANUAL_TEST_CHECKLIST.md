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
