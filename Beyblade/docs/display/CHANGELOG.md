# Display overhaul changelog

## Candidate implementation (release verification in progress)

- Central display transaction manager, confirmed-only versioned migration, resolution/refresh and monitor selection, rollback/reset, native hotkey handling, pacing and actual readback.
- Adaptive safe-area HUD, compact menu and settings layouts, 2/4/8 participant presentation, preview RT resizing, bounded camera aspect and optional 16:9 framing.
- Dedicated settings steppers and confirmation overlay; F11 reservation with targeted legacy binding migration.
- Windows defaults changed from 1024×768 to 1280×720 and resizable window enabled. Native borderless and fullscreen switching were already enabled and are retained. Build guard prevents regression.
- Baseline: 14 exact native sizes, 546 captures, three hardware-clamped requests; new state, persistence, resolution, camera, preview and virtual layout tests. Final results are recorded separately in `acceptance-report.md` only when actually run.
