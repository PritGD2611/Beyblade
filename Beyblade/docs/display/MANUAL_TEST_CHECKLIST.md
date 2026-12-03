# Native and visual verification checklist

Record actual dimensions, refresh, mode, monitor name, DPI, build identity, log and screenshot for each case. A case without direct evidence remains UNVERIFIED. Use an isolated QA ID for automated tests and never clear unrelated user preferences.

- [ ] Fresh first launch at native desktop; confirm borderless physical client/monitor bounds. Repeat on a 1920×1080 monitor if the test host has different native dimensions.
- [ ] F11 and Alt+Enter each toggle once; Keep and restore the remembered window geometry. Escape Revert and 15-second timeout restore the confirmed setting; restart to check it persisted.
- [ ] Drag resize, maximize, restore, minimize, alt-tab and relaunch. Check visible title bar, usable work area, and saved position/size. Verify sleep/wake and external desktop mode changes.
- [ ] Exclusive mode: enumerate real resolution/refresh pairs, apply and read back, test unsupported selection recovery; return to native borderless. Reset in settings and `-reset-display` at launch.
- [ ] Repeat at Windows DPI 100%, 125%, 150%, 200%; measure actual client and monitor bounds, not physical screen density.
- [ ] Two or more displays: select each, move window across displays with different DPI, unplug the active display and verify safe native fallback. Reconnect and test changed monitor modes.
- [ ] Every game screen at all matrix sizes including 4:3, 5:4, 16:10, portrait, 21:9 and 32:9; 100%/125% scale, high contrast, reduced motion, pointer/wheel, keyboard and gamepad navigation. Inspect actual connected 8-player lobby and 2/4/8-player battle/results/replay.
- [ ] Inspect camera and preview aspect, 16:9 lock, VFX/post quality while resizing. Verify no progression, replay or online behavior changes.

See `acceptance-report.md` for the actual evidence ledger; check only cases demonstrated on the stated artifact. The absent separate live pause screen is a scope limitation, not a passing test.
