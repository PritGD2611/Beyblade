# Intermediate EditMode failure triage

Source: `failures.txt`, 295 tests, 281 passed, 14 failed, 0 skipped/inconclusive, 59.18 s. This intermediate run preceded completed contact/network integration. No failure is classified as passed until the replacement candidate runs the test again.

| Count | Failure group | Disposition |
|---:|---|---|
| 6 | CareerEncounterBalance (poor Rift launch), CareerPresentationProgression, FifthPassCareer, SixthPassCareer, and two SeventhPassCareer tests | Recalibrate exact win/loss fixtures using real deterministic results after contact integration. Preserve win, loss, qualification, persistence and atomic retry requirements. |
| 1 | MultiBeySimulationQaTests bot duel | No top contact in one sampled match. Keep duration and contact acceptance assertions; investigate AI/physical behavior after integration. |
| 1 | PrestigeCatalog legacy digest | Test now requests protocol 4 explicitly and retains the exact historical SHA-256; production must serialize original protocol 4 constants, separately from the new current protocol. |
| 2 | ReplayInspectionTests archive round-trip | Compare optional arrays by semantic length and element contents; null and empty are equivalent only when there are zero elements. Other report fields remain checked. |
| 4 | TopMaterialVfxTests | Current working source already uses BattleTuning.ReferenceRpm at healthy-spin samples and explicitly tests the legacy 1250 RPM response. Intermediate failure reflects older source. Rerun. |

Career group comprises six tests (1 encounter, 1 presentation, 1 fifth-pass, 1 sixth-pass and 2 seventh-pass); the total is 14. A poor launch is no longer mechanically equivalent to a low absolute spin reserve: the new type-dependent launch range is deliberately narrow and much higher. That can invalidate an exact historical losing loadout, but it does not justify replacing the genuine loss assertion with an arbitrary terminal outcome. Likewise, historical championship wins require new legal, measured loadout/launch strategies. Calibration is assigned to worker6; these assertions remain unchanged.

Protocol 4's prefix used fixed delta 1/240 s, 60 s match limit, 30 s launch deadline, 650–1250 RPM, maximum tilt 25°, maximum aim 45°, control quantization 127, send interval .1 s, stale interval .35 s. Keep the historical serialization stable, not a digest recalculated using current BattleTuning.
