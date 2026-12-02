# Multi-Bey changelog

## Development candidate (398 native tests passed; standalone gates pending)

- Introduce configurable archetype launch RPM, spin loss and steering tuning through `BattleTuning`.
- Generalize simulation, AI targeting, elimination and placement to 2–8 competitors while retaining duel compatibility accessors.
- Introduce Normal competitor selection (default four) and multi-competitor Career stages, placement-based rewards and knockout accounting without replacing historical save files.
- Add indexed arena presentation, camera framing, roster HUD, spectator feedback and multi-top replay recording/playback.
- Expand host-authoritative Fusion rooms and snapshot protocol to indexed competitors, including configurable room capacity and explicit host start.
- Add automated simulation, lifecycle, reward, presentation and networking coverage, and a manual regression checklist.
- Preserve collision telemetry fields in replay; validate added indexed state fields and protocol fingerprints; cap active rebound energy extraction and improve predictive bot pursuit.
- Calibrate historical Career scenarios for the revised spin-loss model: two new rival loadouts use ball rather than needle tips, and the fixed Rift verification inputs are selected from measured outcomes. Existing saved tournament snapshots are not rewritten.
- Build Windows x64 successfully with zero build warnings or errors; record native and standalone evidence separately.

These entries describe implementation scope, not a release certification. See `acceptance-report.md` for measured results, remaining blockers and exact candidate identity.
