# Multi-Bey changelog

## Development candidate (checkpoint verified; final acceptance pending)

- Introduce configurable archetype launch RPM, spin loss and steering tuning through `BattleTuning`.
- Generalize simulation, AI targeting, elimination and placement to 2–8 competitors while retaining duel compatibility accessors.
- Introduce Normal competitor selection (default four) and multi-competitor Career stages, placement-based rewards and knockout accounting without replacing historical save files.
- Add indexed arena presentation, camera framing, roster HUD, spectator feedback and multi-top replay recording/playback.
- Expand host-authoritative Fusion rooms and snapshot protocol to indexed competitors, including configurable room capacity and explicit host start.
- Add automated simulation, lifecycle, reward, presentation and networking coverage, and a manual regression checklist.
- Preserve collision telemetry fields in replay; validate added indexed state fields and protocol fingerprints; cap active rebound energy extraction and improve predictive bot pursuit.
- Calibrate historical Career scenarios for the revised spin-loss model: two new rival loadouts use ball rather than needle tips, and the fixed Rift verification inputs are selected from measured outcomes. Existing saved tournament snapshots are not rewritten.
- Build Windows x64 successfully with zero build warnings or errors; record native and standalone evidence separately.
- Checkpoint passed 398 native tests, 222 standalone assertions, and independent 2/4/8-client completion plus four-client departure. Preserve failed legacy recovery run separately; fix the smoke driver's stale round expectation without changing authority.
- Add direct Next arena navigation, extended rematch and changed-venue tests, partial-capacity smoke, real indexed Career and legacy persistence integration coverage.
- Keep first post-contact rendered pose visible before 30–60 ms presentation-only hold; prioritize heavy impact sound over a same-frame light sound. Resize and separate projected slot labels, reduce excessive follow zoom, and improve scaled roster readability. Dense labels may be omitted if all bounded candidate positions overlap; matching slot rings and HUD remain.

- Complete 408-case native regression, actual 1080p standalone and partial-room verification; correct replay QA structural comparison after live recovery, and validate retained network stages plus separate successful Final2 playback without relabeling the failed orchestrator.

- Final acceptance: final-source native 408/408, 362/362 actual standalone at each of 1000×600 and 1920×1080, independently audited profiles/replays, and fresh Final2 continuous Photon recovery exit 0. Preserve all previous candidate evidence.

## Tuning reference

All values below are the serialized `Assets/Project/Resources/BattleTuning.asset` defaults; use its inspector ranges in `BattleTuning.cs`. Changing gameplay tuning requires protocol-5 fingerprint agreement, native balance tests and fresh online verification.

| Profile | Min/max launch RPM | Ground loss RPM/s | Air loss RPM/s at reference | Drive / knockback taken / damage taken / recoil / reflect |
|---|---|---:|---:|---|
| Attack | 6500/7500 | 35 | 12 | 1.55 / 1 / 1 / .22 / .2 |
| Defense | 6000/7000 | 32 | 10 | .95 / .65 / .65 / .48 / .85 |
| Stamina | 7500/8000 | 34 | 10 | .65 / 1 / .78 / .55 / .2 |
| Balance | 6500/7500 | 35 | 10 | 1 / .9 / .9 / .4 / .35 |

| Knobs (exact serialized field names) | Defaults and purpose |
|---|---|
| `ReferenceRpm`, `MaxExplicitRpm`, `MatchTimeoutSeconds`, `KnockoutCreditSeconds` | 7000 normalization, 16000 explicit/lab bound, 300s timeout, 3s recent-hit KO attribution; terminal threshold `StopRpm` is shared constant 35 |
| `GripLossExponent`, `StaminaLossExponent`, `AirRadiusExponent`, `SurfaceFrictionOffset` | .25, .35, .5, .45: grip/stamina/radius/surface scaling of spin drain |
| `MaxLaunchTravelSpinFactor`, `LaunchTravelReferenceRpm`, `MaxLaunchTravel` | 1.12, 1000, 4: bound planar launch travel independently of RPM rebalance |
| `ScrapeTorque`, `ScrapeDrag` | .032, 2.5: scraping spin/planar loss |
| `GyroMinimumSeconds`, `GyroSupportBandSeconds`, `StabilityRecoveryBase`, `StabilityRecoveryBalance`, `UnsupportedInstability` | .028, .152, .12, .16, .45: gyro support and stability recovery/loss |
| `SteeringAcceleration`, `SteeringSlipLoss`, `SteeringStabilityLoss`, `BurstRecoveryPerSecond` | 1.15, .12, .045, .16: steering response/cost and stress recovery |
| `ContactRestitution`, `ContactSpinKick`, `ContactMaxSpinEnergyTransfer`, `ContactFriction` | .42, .8, .4, .12: rebound, rotor drive, bounded rotor energy transfer, tangential friction |
| `ContactCooldownSeconds`, `ContactHeightTolerance`, `ContactEventMinimum`, `CleanHitShare` | .085s, .012m, .0005, .65: pair cooldown, vertical contact gate, event threshold, clean attack share |
| `ContactRpmLossPerShock`, `ContactDamageSpinFloor`, `ContactHighSpinBurstFactor`, `ContactStabilityPerShock`, `ContactBurstPerShockSquared` | 38, .65, .45, .062, .04: spin/stability/stress response |
| `ContactStaggerThreshold`, `ContactStaggerPerShock`, `ContactMaxStagger`, `StaggerControlMultiplier` | 1.65, .065, .35s, .2: short steering impairment |
| `ContactMomentumGain`, `ContactMomentumDecay`, `ContactMomentumDrive`, `ContactHopEnergyFraction` | .18, .12, .18, .04: successful hit momentum and bounded vertical response |
| `AttackThreshold`, `DefenseThreshold`, `StaminaThreshold`, `StaminaAttackCeiling`, `StaminaLowAttackThreshold` | 1.22, 1.22, 1.12, 1.05, .95: classify assembled part stats |

These entries describe implementation scope, not a release certification. See `acceptance-report.md` for measured results, remaining blockers and exact candidate identity.
