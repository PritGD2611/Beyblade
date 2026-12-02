# Tenth-pass Career outcome correction — targeted acceptance

## Disposition

The standalone loss, blocked-save retry, elimination and abandonment gap in the prior tenth-pass release is now closed for **Windows10CareerOutcomeCandidate2** at both requested resolutions. This is targeted acceptance, not yet broad release promotion. `CandidateIdentity.json` is the candidate build identity; `Windows10Career/BuildIdentity.json` and the prior acceptance record remain historical evidence of a different assembly. The existing Windows10Career and Windows9PrestigeRefined player packages were not overwritten.

Unity 6000.3.8f1 Windows x64 build GUID `d5fab1ac89c84a7f8370f85609045ddc`, zero build errors and zero warnings. EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`; managed assembly SHA-256 `8E3A4AAD799B735A8BE22420C74100E11E56C9BA4FE2F03213169E9DF049155B`. The assembly hash, rather than the unchanged Unity player executable alone, distinguishes the corrected implementation.

## Implementation

The completed tournament match is committed through a guard for the exact active tournament and round. If the save fails, the Results view displays zero committed progression and offers Retry tournament save rather than advancing the bracket. The action retries the same measured match, does not simulate a new match or create a duplicate replay, and refreshes the debrief using committed state. Existing progression transactions retain atomic save and duplicate-match protection. Pending retry is an in-memory completed-result action, not a claim of process-restart recovery of an uncommitted result.

The explicit `-career-outcome-qa` flag runs only in a fresh CareerOutcomeQA GUID directory, separate from normal saves and other QA modes. Rookie is genuinely won through UI and keyboard launch; Elite's real defeat uses a deliberately weak but legal launch. The backup is genuinely locked with a Windows file handle for both initial save and first retry. Strict battle-result waiting remains intact. Escape is deliberately issued in a separate active match, not used as a substitute for a completed defeat; explicit voluntary abandonment follows through the actual tournament UI.

## Measured standalone results

| Gate | Actual exit | Assertions | Completed matches | Screenshots | Archive files / bytes |
|---|---:|---:|---:|---:|---:|
| Outcome1000 | 0 | 227 | 4 | 8 | 22 / 2,534,090 |
| Outcome1920 | 0 | 227 | 4 | 8 | 22 / 4,100,441 |

Each run has actual `CAREER_OUTCOME_QA SUCCESS assertions=227 phase=outcome complete All assertions passed`, independent `Validate-CareerOutcomeRetry.ps1` PASS and copied archive integrity PASS. The fourth completed match is an actual Elite SpinOut defeat, not a fabricated result; the fifth attempted match is deliberately interrupted and is not counted as completed. Both independent validators confirm exact original replay identity, identical primary and backup bytes across the two blocked attempts, exactly one committed loss/revision/ordinary reward transaction following retry, no Elite cup prize, and no reward or completed replay from the abandoned run. Final profile 1387 SUPI, 466 XP, 3W/1L, one Rookie title. The Elite loss grants 27 SUPI and 31 XP once. Elimination and abandonment each reload from the saved profile; the final abandoned run is distinct from the eliminated run.

Measured compact loss: 49.35 s, 0.868 ms mean frame, 1.312 ms p95 frame, 11844 substeps and 5.104 us mean substep. Full HD loss: 49.33 s, 1.296 ms mean frame, 1.879 ms p95 frame, 11838 substeps and 5.515 us mean substep. Existing Unity Editor was open; these are measured scenario samples, not a hardware guarantee.

## Direct screenshot inspection

All eight actual captures at each resolution were inspected. Rookie title has gold committed champion treatment and primary actions. The Elite rival preview contains the actual Nova Prism loadout and reachable prepare action. The high-contrast 125% blocked defeat shows NOT SAVED, 0 SUPI/XP delta, 3W/0L, 1360 SUPI, Active (0/3), explanatory retry text and a readable Retry tournament save button. The committed defeat shows SAVED, +27/+31, 3W/1L, 1387 SUPI, Eliminated (1/3), and Tournaments replaces Retry. The eliminated bracket shows LOST and two UNPLAYED rows; re-entry is available and Masters remains tier-locked. The new active bracket displays Next and Abandon; the compact Abandon caption is tight but readable. The abandoned bracket shows 0/3 played, all UNPLAYED, zero Elite titles. Returned home shows actual Ember Talon and final profile values. Lower result telemetry uses a visible scroll region, not a clipped primary action. No new blocking visual defect was observed in these captures. This is screenshot inspection, not independent human usability or audio audition.

## Preserved failed attempt

The first outcome candidate is archived separately at `Windows10CareerOutcomeCandidate/Outcome1000`. Actual exit 1 at 141 assertions: real Elite loss, blocked profile save and zero progress had passed; the strict Retry button raycast failed before the newly rendered frame was captured. `PartialFailureAudit.json` confirms unchanged primary/backup and genuine uncommitted loss replay. Candidate2 changed the QA sequencing to wait for a rendered screenshot, retained the strict raycast and used actual pointer dispatch. Both subsequent executions passed. The first attempt is not retroactively declared passed, and its exact raycast cause was not independently captured. The old historical 1527-assertion unexpected Menu transition remains unexplained; these new deliberate Escape tests are not evidence of its cause.

## Further release gates

Because a production coordinator branch changed, the old exact-binary broad offline, visual and online gates cannot be relabeled as new candidate evidence. Full offline, dual-resolution visual and real Photon verification are tracked separately. Do not promote solely on this targeted acceptance document. Previous native test executions cover unchanged services and presentation contracts; any new native evidence must be separately recorded. Same-machine cloud topology and lack of human audio audition remain limitations.
