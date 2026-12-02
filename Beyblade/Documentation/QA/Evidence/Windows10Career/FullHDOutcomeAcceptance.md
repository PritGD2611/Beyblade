# Tenth-pass supplemental Full HD outcome acceptance

## Disposition

The unchanged Windows10Career build remains ACCEPTED_DOCUMENTED_SCOPE. This addendum closes the earlier compact-only Elite/defeat/draw pixel-evidence limitation. It does not claim every requested standalone branch has been exercised. No gameplay, production code, assets, build, historical acceptance record, or normal profile was modified. The existing user Editor session was left running.

- Unity 6000.3.8f1, Windows x64, build GUID `7ee56801dbc348d38a397f798b0ecc44`.
- Executable `Builds/Windows10Career/BeybladeCombatSimulator.exe`.
- EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`.
- Assembly SHA-256 `374BCBCCAD926D4CD9B147CFAE10840DADE849A5E6842B59C91AED23EEB2CCAC`.
- Original Acceptance.md and BuildIdentity.json remain byte-identical; ninth-pass rollback assembly rechecked unchanged.

## Actual additional player execution

`RefinedOffline1920EliteEvidence/`: 1920x1080, started 2026-12-01T18:21:59.6721228Z, finished 2026-12-01T18:33:20.6180295Z. Actual player PID 36000, wrapper PID 34472; exit 0 and `OFFLINE_QA SUCCESS assertions=3145 phase=eighth-pass encounters and lab persistence All assertions passed`. Exactly 3145 PASS lines, 30 actual MATCH records. No FAILURE/UNEXPECTED_QUIT or searched crash/unhandled/null-reference markers. Full independent disk validator, new supplemental outcome validator and archived-data integrity validator PASS. All 58 source files (17,211,683 bytes) copied into IsolatedData and matched by SHA-256. All 29 complete PNGs are 1920x1080, and eight direct-inspection copies match the final archive. Actual player completed, no interruption or forced termination.

Primary profile rev105 and backup rev104 both 8635 SUPI, 6383 XP, 64 transactions, 26 processed matches, 6 titles, 5 achievements, 12 owned items. Overall 24 wins/2 losses, career 23 wins/1 loss, 17 claims, 4 unique encounter clears and 3 lab slots. Twenty replay archives, 3427 measured frames, 4,298,439 bytes; v1/v2/v3 migrated and future v99 unchanged. Fresh independent Elite title run ID `81a0192e9b8a497d96d190277f2bfadf`, exactly one 400 SUPI title reward. Actual Hard final SpinOut win at 3.15 seconds; actual Rift Pursuit loss at 24.57916831970215 seconds, match `5477f73bc7554bcdb774edbf30b2364a`, replay and persisted history agree; subsequent genuine first-clear victory at 12.029167175292969 seconds. Ordinary Career draw at 60 seconds, no progression.

## Direct pixel observations

- Elite champion: gold title and committed-prize header, actual +620 SUPI/+395 XP, level 13/tier 4, 9W/0L, 3733 SUPI and Champion (3/3). Tournaments, Replay, Match analytics, Career, Main menu and Inspect arena visible. Lower telemetry is partly below scroll viewport with visible scroll indicator and keyboard paging hint.
- Elite terminal bracket: all three WON cards, title prize 400 SUPI/300 XP, selected Elite cup, unlocked navigation, other cups, and footer visible; no obstructed primary action.
- Ordinary draw: 0 SUPI/XP, NO SAVED PROGRESSION, 60s duration, rematch/replay and primary navigation visible.
- Achievements: readable unlocked/locked entries. The capture reflects its actual earlier run point, not a fabricated final-state count.
- Rift Pursuit defeat: SpinOut, ordinary +32 SUPI/+35 XP, objective missed; first clear: +250 SUPI/+190 XP and objective earned. Both are directly inspected actual result captures at 125% high contrast.
- Restored repeat-Rookie title debrief and unobscured arena inspection, including return action, directly observed. Lower details use scrolling; no demonstrated new blocker requiring a rebuild.
- Revisited exact-binary Full HD Rookie title, paged RPM graph, live impact/double-burst frames, and Solaris/Frostbite/Obsidian/Venom previews; compact accessibility, equipped model, launch and reduced-motion settings. Existing direct-pixel reviews and dedicated visual gates remain valid. Art remains stylized; no human listening claimed.

Observed additional Full HD match mean frame times 1.278-2.031 ms, p95 1.900-3.644 ms, with Editor concurrently open; these are not a dedicated benchmark or hardware guarantee. Elite final 1.627 ms mean/2.832 ms p95; actual loss 1.888/3.235 ms. Prior dedicated four-match visual samples remain 0.793-0.847 ms mean at 1000x600 and 1.222-1.449 ms mean at 1920x1080, without this concurrent-Editor condition.

## Evidence and coverage boundary

New `Documentation/QA/Validate-CareerOutcomeEvidence.ps1` read-only validator ties actual exit, identity, terminal counts, Elite title/cup reward, recorded defeat, ordinary result, complete PNG dimensions and hashes to the independent disk validator. PASS on both existing compact `RefinedOffline/CareerOutcomeValidation.json` and new Full HD `RefinedOffline1920EliteEvidence/CareerOutcomeValidation.json`. It is not a substitute for human pixel review or archive integrity. SupplementalOutcomeIdentity.json binds these results to the unchanged release. The initial four final-player gates remain passed, including corrected six-role real Photon exit0. Aggregate completed exact-final-binary offline/visual executions: 8116 assertions, 68 real matches, 144 PNGs (not unique tests or screenshots). Native recorded executions remain 43 passed, including overlaps; not rerun. No new native/cloud claim.

The packaged offline driver uses legitimate winning attempts and asserts tournament elimination if one naturally occurs; both Elite runs won first attempt. Zero actual packaged Elite-elimination captures and no separate packaged voluntary abandonment execution. Existing native measured Elite defeat at 49.175s, atomic failed write and retry, duplicate-result rejection, elimination and abandonment tests are valid separate evidence, not those missing standalone branches. The exact packaged player lacks a separate manual-isolated Career test mode; normal mode uses the normal player profile. Do not change that profile, fabricate defeat, or force-close the active Editor to manufacture coverage. Consequently the broader request for explicit standalone Elite loss and abandonment remains unverified, not an unconditional release sign-off. Previous Menu-transition cause remains unproved; same-machine cloud only, no human audio audition, exhaustive hardware or full scripted cinematic claim. See original Acceptance.md for historical attempts and the scoped accepted release.
