# Offline standalone regression

This opt-in runtime harness is compiled into the standalone player. It starts only with the exact command-line argument `-offline-qa` and never in the Editor. Example PowerShell:

```powershell
& '.\Builds\Windows\Beyblade.exe' -offline-qa -logFile 'D:\Logs\offline-qa.log'
```

Use the actual release executable path. Run on a graphics-capable Windows session, without `-batchmode` or `-nographics` for meaningful frame measurements. Avoid interacting with its keyboard while it runs; leave the player focused for the optional full keyboard menu navigation check. Wait for the standalone process exit code and the final `OFFLINE_QA SUCCESS` or `OFFLINE_QA FAILURE` marker. Each assertion logs `OFFLINE_QA PASS`; each completed match logs mode, difficulty, winner, finish reason, simulated time, frame count, mean FPS, mean and p95 frame milliseconds, measured substep count, mean substep microseconds and peak simulation call milliseconds. `OFFLINE_QA HARDWARE` identifies actual screen dimensions and mode, desktop resolution/refresh, quality, target FPS/vsync, CPU, logical cores, RAM, GPU/VRAM, graphics API, OS and Unity version. The harness exits 0 only after the scenario completes, and 1 on assertion failure or watchdog expiry. Match watchdog 180 seconds; overall watchdog 2400 seconds (up to ten actual matches if a complete cup retry is necessary).

## Required coordinator hook

Before constructing services in `CombatGame.Start`, branch on `OfflineRegression.IsRequested`. In QA mode construct:

```csharp
_profile = new ProfileService(OfflineRegression.ProfilePath, Resources.Load<RewardRules>("RewardRules"));
_replayLibrary = new ReplayLibrary(OfflineRegression.ReplayPath, _catalog);
_input = new CombatInput(OfflineRegression.InputPreferenceKey);
```

Use normal constructors in normal play. All three QA paths/keys use a fresh per-process GUID; the profile and archive are retained under `Application.persistentDataPath/OfflineQA/<GUID>`, and input preferences under a separate GUID key. The harness checks all three actual private storage fields before any UI click or synthetic keyboard input, failing closed if the hook is missing. No currency, outcomes, career counters, or rewards are injected. No new privileged mutation methods are provided.

## Coverage and limitations

The harness exercises Easy, Normal and Hard single-player matches separately by selecting each difficulty through the configuration UI and checking the intro. Every completed match opens Match analytics, checks displayed initial/final RPM, retention, energy, distance, significant recorded impacts, control expenditure, contacts, landing metrics and frame summary against the underlying match, then returns to results. It purchases the cheapest affordable level-eligible cosmetic after AI battles, verifies exact ledger debit, equipped visual selection and reload, clears it through Inventory, and checks that ownership and gameplay equipment are preserved. If no cosmetic is affordable and eligible, the harness logs an explicit SKIP and continues.

The first practice match requests `01-launch.png`, `02-battle.png`, and `03-results.png` under the unique run's `Screenshots` directory. Accessibility captures `04-high-contrast-125.png` with both settings active. The updated setup UI also captures `05-setup-high-contrast.png` at 125% high contrast; all five files must exist and be nonempty before success. A frame boundary allows the requested UI to render. Screenshot rendering/encoding may perturb the practice frame timing, so compare the uncaptured single-player matches for performance. These files require visual review; automated existence checks do not establish visual quality.

Expanded checks include HUD scale limits and live application, contrast, reduced motion, music and effects volume, difficulty, keyboard and button replay controls, playback speed limits, tournament tier eligibility and resume, stadium/opponent selection, scenario-specific challenge increments from actual match results, and isolated v1/v2/v3 migration fixtures plus future-schema read-only protection. The coordinator must skip display and graphics-quality application during QA; the harness avoids display actions and checks that screen dimensions, display mode, graphics quality and the normal keyboard preference remain unchanged. Only its unique input preference key is deleted on controlled exit.

Do not use `-screen-*` overrides or resize the QA window. For strict isolation from Unity's own automatic engine-level screen preference writes, run under a dedicated Windows test account or disposable test machine: the same executable otherwise shares the per-user Unity preference namespace. Migration fixtures are stored in the run-specific directory, separate from the gameplay profile.

The harness uses actual active/interactable HUD buttons via their existing click callbacks, an Input System virtual keyboard for rebind/launch/replay, and the real frame-driven simulation and AI. It checks practice no-reward behavior, saved practice replay, immediate replay controls, shop purchase and ledger, equipment selection and save, audio/camera settings, rebind persistence, single-player result accounting, career tournament start and progression/elimination according to actual outcomes, challenge claim when earned, statistics/achievement/ledger screens, archive playback and deletion, and profile reload. Frame performance is reported as observed, without a hardware-independent FPS threshold. Reflection is used only to observe coordinator/service state and verify path isolation; private field renames require updating the harness. Reload checks instantiate new services inside the same process rather than starting a second executable. Keep the QA artifacts for diagnosis, or remove only the printed run-specific directory and preference key after the test.

The instrumented QA keyboard uses a derived Input System layout with explicit background support. Each queued press/release is observed through InputSystem.onAfterUpdate with a bounded three-second deadline and diagnostics for current device, focus, selection and replay state; a delivered press is never repeated. This changes only the opt-in QA driver, not normal keyboard handling. It was added after one intermittent synthetic replay-pause assertion failure; the historical cause remains unproven.

## Fifth-pass release acceptance

- **Navigation:** The real EventSystem raycast must hit the visible Play button, and pointer down/up/click event routing must enter configuration. The updated setup regression also requires unscrolled raycast hits for Start battle, Select stadium, Confirm arena and Prepare launch, including both fixed setup actions at 125% high contrast; an actual pointer click on Start battle enters the Easy match launch flow, then the real rebind/launch/tactics/result checks run. When the player has focus, synthetic Down/Enter must select and submit Practice. This is a UI-event integration check, not a physical mouse/keyboard hardware test. Unfocused keyboard-menu navigation is explicitly skipped, not reported as passed.
- **Simulation laboratory:** Changes a separate arena, uses an unowned published blade, edits rival/RPM/tilt/aim/spin/spawn settings, verifies independent 0.85 default launch qualities and cycles them independently of RPM, inspects the paused time-zero pose including stability and same-offset spawn positions, advances one 1/240-second tick, resumes, restarts and returns to setup/menu. No inventory, equipment, progression, ledger or replay-archive changes are allowed.
- **Tactical control:** Holds the actual rebound directional inputs during a real grounded match, verifies bounded diagonal input reaches the simulation, measures strictly positive energy expenditure and neutral release, and checks v3 replay persistence of control and vertical state. Tests the default bindings in practice and a UI-rebound battle binding in Easy single-player. All new analytics and report-based career challenge deltas are derived from observed match reports, not assumed results.
- **Championship:** The first Rookie Cup attempt selects owned Zephyr Halo / Core 60 / Glide Needle, left spin, tilt 8°, aim 0°, and high-quality launch timing through the real configuration and keyboard controls; no steering conserves energy. This is a configuration independently probed by the career worker, not a guaranteed outcome. If eliminated, the harness retains the result and may play one more legitimate cup, choosing an owned low-loss loadout from a bounded set of detached simulation forecasts (three build candidates, two spins, two launch qualities per round; no live simulation or progression mutations). It requires the actual full championship, exact opponent loadouts/spin, all round victories in career history, exactly one championship reward for the run ID, a persisted Champion status and the earned championship challenge. A failed retry fails the overall regression. There is no result forcing, test-only money, save rewind or privileged live input.

The earlier Windows4Verified 312-assertion result remains historical evidence. Windows5 completed the expanded graphical offline run with 630 assertions, exit 0 (`Temp/OfflineQA5.log`). All three Rookie rounds were actual SpinOut wins (3.04/22.70/22.51 s); the once-only championship reward and reload passed, and Comet wake, Prism ignition and Aurora coronation were all bought, equipped and cleared through normal UI. All four actual PNGs were reviewed; see TestingReport.md. Assertion totals may vary with navigation focus, eligible claims and actual outcomes.

Latest `Builds/Windows5UIVerified/BeybladeCombatSimulator.exe` passed 657 assertions, exit 0 (`Temp/OfflineQA5UIVerified.log`). It retains the above scope and checks the fixed setup actions and displayed keyboard launch signature. The initial Windows5UI attempt failed strict championship launch timing/pose validation; see TestingReport.md for the production fix and successful rerun. Five screenshots are retained under `Temp/QAVisuals5UIVerified`. Use a fresh output log when reproducing.

The subsequent test-only native PlayMode fixture SetupDirectionalNavigationScrollsEveryActionIntoPointerReachAtBothScales passed separately (1/1) with full nine-action setup traversal, native move/submit/click dispatch and scroll/raycast checks at normal and 125% high-contrast HUD scale. No runtime changes, rebuild or duplicate standalone run were required. The final isolated profile was also read back after replay testing, confirming one championship reward and no duplicate ledger IDs. See TestingReport.md for exact evidence and test command.

The next full end-to-end run on `Builds/Windows5FlowVerified/BeybladeCombatSimulator.exe` passed 899 assertions, exit 0 (`Temp/OfflineQA5FlowVerified.log`). It adds repeated native EventSystem submit cycles for all three actual owned part selectors and focus retention, real preview mesh identity/stack/camera/RenderTexture/rotation, reduced-motion preview freeze, a different stadium carried into physics and archive, completed practice rematch with no progression, exact locked-shop feedback, and ordinary Career via the pinned Start battle shortcut (actual draw, no progression, prior champion intact). The genuine three-win Rookie path and all prior regression requirements remain. Nine matches and five real screenshots (reviewed in `Temp/QAVisuals5FlowVerified`). Use a fresh log and isolated run; see TestingReport.md for measurements and limitations.

## Sixth-pass extension

The same `-offline-qa` player flag now also checks three persistent independent lab slots, exact limits/disabled reasons, independent rival launch controls, mode retention, prescribed Career difficulty and all four higher cups after the original Rookie path. Each championship uses normal owned free Zephyr/Core/Needle, high-quality timed launch and actual solver results; no forced victory, artificial balance change or injected SUPI. The five distinct cup titles, fifteen distinct winning match IDs, per-run rewards, triple-crown claim and fresh reload are required, respecting the 20-file replay cap. Five additional screenshot checkpoints cover the lab at 100% and 125% and the final tournament menu; ten total. Global watchdog 4800s, each battle 180s. Run from a fresh release path with a unique log: `Builds/Windows6/BeybladeCombatSimulator.exe -offline-qa -logFile <absolute log path>`. Use Start-Process -PassThru and WaitForExit to capture the actual GUI process exit code. Final acceptance requires OFFLINE_QA SUCCESS and exit 0.

Windows6 final run passed 1836 assertions across 21 real matches, exit 0; `Temp/OfflineQA6.log:1997` is the success marker. All five cups won, final isolated profile confirms five unique titles and 46 unique ledger IDs, and 10 visual checkpoints are in Temp/QAVisuals6. See ../TestingReport.md for match-by-match performance and exact build hash.

## Seventh-pass extended standalone acceptance

Retains sixth-pass journeys and 10 checkpoints; adds a legitimate repeat Rookie after all original five cups, exact six-run title/ledger and three new title claim checks, other defence goals locked, lab jump focus/raycast and no mutation at both scales, actual terminal arena inspection and restored summary at 100/125%, immediate/saved replay ±5s and sampled evidence, terminal measured-report and rebind-focus assertions. Seven additional screenshots 11–17; 17 total. Global watchdog 5400 s; battle watchdog 180 s. Run exact release via Start-Process -PassThru with -offline-qa -logFile <absolute unique path>, WaitForExit and record exit. Do not use real profile or overwrite retained logs. Full standalone success requires OFFLINE_QA SUCCESS and exit 0.

The initial Windows7 run completed 2395 assertions and 24 matches (exit 0), but direct visual review found crop/jump layout defects. Corrected full acceptance uses a fresh log and uniquely named executable:
```powershell
$exe=(Resolve-Path Builds/Windows7ContextVerified/BeybladeCombatSimulator.exe).Path
$log=Join-Path (Get-Location) 'Temp/OfflineQA7ContextVerified.log'
if(Test-Path $log){throw 'Use a fresh log'}
$p=Start-Process -FilePath $exe -ArgumentList @('-offline-qa','-logFile',('"'+$log+'"')) -PassThru
$p.WaitForExit()
$p.ExitCode
```
The corrected QA also requires the full physical rim in viewport and the adjacent lab controls visible immediately after each jump. Run in a graphics-capable session, never overlap independent graphical runs, and inspect the actual retained screenshots.

Corrected Windows7ContextVerified completed with exit 0 and OFFLINE_QA SUCCESS assertions=2401 (Temp/OfflineQA7ContextVerified.log), all 24 real matches, 18 tournament wins, six unique titles. 17 captures retained and reviewed in Temp/QAVisuals7ContextVerified. Independent disk profile/replay checks passed; see ../TestingReport.md for exact identity and measurements.


## Eighth integrated pass - implementation and initial native evidence

Eighth regression retains all prior five cups plus repeat Rookie, selectors, settings, lab slots, replay and strict pointer/keyboard assertions. Adds six encounter matches (Circuit, deliberate low-quality Rift objective miss, Rift first clear and repeat, Vortex, Prism), ordinary reward vs exactly one first-clear bonus per ID, stable title history and reload, recorded launch input/encounter identity; lab matched/unequal comparison, pin/clear and unchanged save/archive checks at 100/125. New actual screenshot checkpoints 18-25 (25 total expected). Global watchdog 6600 s; per match 180 s. Reproduce on a new log path, no simultaneous graphical players: $exe=(Resolve-Path Builds/Windows8/BeybladeCombatSimulator.exe).Path; $log=Join-Path (Get-Location) 'Temp/OfflineQA8-repro.log'; if(Test-Path $log){throw 'Use a fresh log'}; $p=Start-Process -FilePath $exe -ArgumentList @('-offline-qa','-logFile',('"'+$log+'"')) -PassThru; $p.WaitForExit(); $p.ExitCode. Actual acceptance requires exit 0, terminal success and direct visual/read-only persistence checks.


## Eighth-pass actual offline evidence

Actual Windows8 run passed 3023 assertions, 30 matches, exit0; success marker line 3250. All 25 actual screenshots reviewed. Durable evidence under Documentation/QA/Evidence/Windows8, including copied log and XML. After completed run, use powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Validate-EighthOfflineEvidence.ps1 -Root <absolute isolated OfflineQA GUID directory from BEGIN marker>. This is read-only, checks profile/ledger/cup/encounter/replay/migration evidence, refuses normal user profile path. Retain independent report in unique evidence directory. Per-process execution policy matches existing QA script; no system policy change. Actual profile validation passed. Never start cloud QA before graphical process exits.


## Eighth integrated pass - final accepted release

Final accepted Windows8 uses exact assembly 51C9324E44B6159094DA34125E749769359929805FF6675847C56322ECEFFDB5, same as successful cloud regression. Durable copies of all actual captures, native XML, full log, process exit, read-only report and isolated QA data in Documentation/QA/Evidence/Windows8; preserve them, use a fresh path for repetition. No production failure requiring rebuild was observed. Encounter-detail text/actions exercised, separate detail screenshot not captured. All other 25 captures reviewed. Do not confuse native alternate-strategy tests with GUI free-route outcomes.

## Ninth integrated pass — Prestige visual QA (candidate evidence, not final acceptance)

The original strict `-offline-qa` journey remains separate and intact: require at least 3023 assertions, 30 actual matches, 25 captures, successful independent disk validation and process exit 0. The new `-visual-qa` mode uses the same fail-closed coordinator path checks, but a fresh `VisualQA/<GUID>` directory and distinct keyboard preference key. Do not combine QA flags or run graphical players concurrently. Unlike the original offline mode, visual QA requires explicit exact screen dimensions. It checks the actual player dimensions after startup settles, and requires all 32 named PNGs to have complete headers/end markers and match the requested pixel dimensions. An OS-clamped window is a failure, not a substitute resolution.

Run from the project root in a graphics-capable Windows session, using the actual candidate executable (update the executable path if the corrected candidate has a different build directory). These commands run the two sizes sequentially with distinct new logs and retain the actual process exit status. Do not use batch mode or null graphics. Keep the original candidate evidence unchanged.

```powershell
$exe = (Resolve-Path 'Builds/Windows9Prestige/BeybladeCombatSimulator.exe').Path
foreach ($size in @('1000x600','1920x1080')) {
    $w, $h = $size.Split('x')
    $log = Join-Path (Get-Location) "Temp/Visual9Prestige-$size-repro.log"
    $exitFile = "$log.exit.txt"
    if ((Test-Path $log) -or (Test-Path $exitFile)) { throw 'Use fresh evidence paths' }
    $p = Start-Process -FilePath $exe -ArgumentList @('-visual-qa','-screen-fullscreen','0','-screen-width',$w,'-screen-height',$h,'-logFile',('"'+$log+'"')) -PassThru
    $p.WaitForExit()
    "EXIT=$($p.ExitCode)" | Set-Content -LiteralPath $exitFile
    if ($p.ExitCode -ne 0) { throw "Visual QA failed at $size" }
}
```

For each run take its exact isolated path from `VISUAL_QA BEGIN root=` and its actual log path; execute the independent read-only validator and retain its JSON output at a fresh path. The validator checks the isolated profile, ledger, replay, log completion and exact named PNG set, dimensions and hashes; it does not judge aesthetic quality.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Validate-PrestigeOfflineEvidence.ps1 -Root '<absolute VisualQA GUID path from BEGIN>' -LogPath '<absolute corresponding visual log path>'
```

The 32 actual captures per size include home, original/purchased modular customization, shop and both purchase inspections, all ten distinct blade assemblies through the lab UI, settings/accessibility, career and tournaments, 125% high-contrast home/configuration/shop, real launch/live impact/results, arena and replay inspection, legal burst setup, live lab impact and authoritative burst. The targeted QA correction requires the first offered shop Inspect and pinned Main menu to be immediately raycast-visible without scrolling at both 100% and 125% HUD scales, then exercises their actual pointer dispatch and checks candidate inspection changes neither equipment nor save/ownership. The actual two purchases debit 220 SUPI (Inferno) and 180 SUPI (Anchor) from 500, leaving 100; no fabricated progression. Contact captures must use measured authoritative impacts, not injected effects. The revised live impact check requires a meaningful real recorded impulse of at least 0.025 N·s with capture age 0.035–0.15 s. Capture 18 now requires a distinct real nonterminal lab contact using a bounded detached recipe search followed by normal lab UI controls; capture 19 requires the real terminal burst and natural burst animation with the finished simulation tick unchanged. The new lab recipe and terminal animation checks await native re-verification. No lab rewards or competitive archive are allowed.

### First candidate actual evidence

The first Windows9Prestige 1000×600 windowed candidate completed **603 assertions, 32 actual PNGs, exit 0**. The durable `Documentation/QA/Evidence/Windows9Prestige/Visual1000x600.log` records the isolated run GUID `60830272f50e42dda9ba37500ab156cc` (line 36), actual dimensions (line 40), practice impact at 0.300 s / 0.05463759 N·s (line 420), actual first-tick double burst ending in Draw at 0.004166667 s (line 544), and terminal success (line 712). `Visual1000x600.exit.txt` records EXIT=0; `Visual1000x600.validation.json` independently reports PASS for disk and completion log, 32 PNGs all 1000×600, balance 100, the two exact purchases plus starter transaction, no processed matches/claims/achievements/titles, and one persisted practice replay with six collisions. The actual images are retained in `Visual1000x600/`.

This is initial functional and disk evidence only. Direct visual inspection revealed dark/undersized equipment previews, hidden shop actions at 125% HUD scale, confusing slot-colored VFX and launch residue overpowering the contact effect. The initial immediate lab burst also provided essentially terminal frames rather than a distinct live contact and developing burst. Targeted preview framing/lighting, compact/pinned shop layout, slot color/contact effect and natural terminal-burst presentation corrections, together with stronger pointer and capture assertions, are pending re-verification on the corrected build. Both exact-size runs, independent validation and direct review of their 32 captures, plus the strict original offline regression and other release gates, are still required; neither the initial 603 assertions nor independent PASS establishes final visual or release acceptance.

### Refined candidate actual two-resolution evidence — 1 December 2026

The subsequent refined Windows x64 candidate completed both exact-size graphical runs, resolving the pending visual QA execution above. Use `Builds/Windows9PrestigeRefined/BeybladeCombatSimulator.exe` in the preceding reproduction commands, with fresh log/exit paths. Exact executable: `D:\Unity\Beyblade\Beyblade\Builds\Windows9PrestigeRefined\BeybladeCombatSimulator.exe`; SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`. Its `BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll` SHA-256 is `20227BEC77E5BC839242F6F0D272D54B836295995118859A6CE6319AADD21519` (read-only file hash verification). `Build9RefinedStatus.json` records build `build_8c78b35da849`, StandaloneWindows64, Succeeded, 128,500,399 total bytes, 25,745 ms, zero build warnings/errors. This identifies the refined visual candidate, not an accepted full offline/cloud release.

Both runs have durable evidence under `Documentation/QA/Evidence/Windows9PrestigeRefined/`: `Visual1000x600.log` and `Visual1920x1080.log`, respective `.exit.txt` and `.validation.json` files, 32 PNGs in each size-named subdirectory, and separate `Visual1000x600-IsolatedData` / `Visual1920x1080-IsolatedData` persisted profile/replay copies. Exact live isolated roots from the BEGIN markers and independent reports:

| Requested and actual windowed size | Isolated root | Assertions | PNGs | Exit | Independent validation |
| --- | --- | ---: | ---: | ---: | --- |
| 1000×600 | `C:\Users\Prit\AppData\LocalLow\DefaultCompany\Beyblade\VisualQA\01824505440348c6bad6935c19ca9af8` | 691 | 32 | 0 | PASS |
| 1920×1080 | `C:\Users\Prit\AppData\LocalLow\DefaultCompany\Beyblade\VisualQA\c8a8563301df4c0d8a26ebe0554c4c21` | 691 | 32 | 0 | PASS |

Both logs have `VISUAL_QA SUCCESS assertions=691` at line 802, 88 more passed assertions per run than the first candidate. All 64 retained PNG hashes and both log hashes match the respective independent validation JSON; all 32 PNGs in each run have exactly the requested dimensions, and the in-player checks pass complete PNG end/header and exact dimensions. No matching error, exception, warning or skip markers were found during the read-only log audit. Log SHA-256 values: 1000×600 `30C89EA4D66251E9E289B03ED1922A7DD33D974307000829931A7305227F005E`; 1920×1080 `70F055D4BD211408C02C20FA1EDD20E6D0AD97918EEC3142577743450581CE94`. Both independent reports have scope `Disk and completion log` (not a subjective art review).

The strengthened raycast and pointer-dispatch assertions now pass for the first offered `Inspect: Nova Prism` and pinned `Main menu` without scrolling at 100% and 125% (lines 123–146 and 409–432 in both logs). Inspection opens the real assembled candidate without purchase/equip/save mutation. Actual Inferno and Anchor purchases reconcile 500→280→100 SUPI; each report confirms three transactions including starter balance, zero experience/wins/losses/career results/processed matches/claims/achievements/titles/encounter clears/lab slots, and exactly one practice replay (Draw, six collisions). The independent report's match summary is not a count of full competitive matches: there is one completed practice match and an authoritative terminal lab burst, plus a distinct nonterminal lab contact run that returns to setup. No competitive lab archive or progression is created.

| Actual event (log lines 464, 554, 634) | 1000×600 | 1920×1080 |
| --- | --- | --- |
| Practice impact time / impulse / capture age | 0.3041667 s / 0.05431385 N·s / 0.03750002 s | 0.3041667 s / 0.05430928 N·s / 0.03750002 s |
| Nonterminal lab impact time / impulse / capture age | 0.1708333 s / 0.08510824 N·s / 0.03749999 s | Same |
| Actual double burst / presentation age at capture | Draw at 0.004166667 s / 0.0365529 s | Draw at 0.004166667 s / 0.0351693 s |

Both legal detached recipe searches found the qualifying recipe on the first trial, then normal lab UI settings reproduced it. Both terminal burst assertions require the actual finished simulation tick to stay fixed while natural presentation animates. Captures 13, 18 and 19 are distinct real events, with 18 showing a running lab and 19 showing both HUD slots BURST/0 RPM. Direct review of representative refined captures confirms the first Inspect and pinned exits visibly accessible, brighter recognizable assembled equipment, cyan A/amber B identity and meaningful contact/burst effects. Compact lab previews remain smaller than home; thin launch-position rings can remain visible during early contact and early burst geometry is still closely clustered. Results chart content below the initial scroll fold is not missing content. Screenshot checks alone do not establish subjective visual quality.

#### Sampled practice performance (not a benchmark of all modes)

Actual HARDWARE and MATCH lines 40 and 470 in both logs: Windows 11, Unity 6000.3.8f1, Intel Core i7-14650HX (24 logical processors), 15,986 MB RAM, NVIDIA GeForce RTX 5060 Laptop GPU (7,899 MB VRAM), D3D12, desktop 1920×1200 at 165 Hz, PC quality, windowed, target FPS -1 and vsync 0. Both practice matches ended in a genuine 60.00 s Draw. `FramePerformanceMeter` retains a rolling maximum of 8192 valid samples; these means/percentiles describe the latest retained sample window, not the total number of rendered frames across the match. Screenshot capture can perturb timings. Simulation measurements count 14,400 actual substeps per match.

| Practice measurement | 1000×600 | 1920×1080 |
| --- | ---: | ---: |
| Retained frame samples | 8192 | 8192 |
| Mean FPS (1000 / mean frame ms) | 795.52 | 656.64 |
| Mean frame ms | 1.257 | 1.523 |
| P95 frame ms | 2.733 | 2.321 |
| Measured substeps | 14,400 | 14,400 |
| Mean substep µs | 5.978 | 6.551 |
| Peak simulation call ms | 3.384 | 3.630 |

These are observed local, uncapped practice measurements only, without an arbitrary minimum FPS guarantee. The refined two-resolution visual regression and independent disk/log validations passed; strict original `-offline-qa` (at least 3023 assertions, 30 actual matches, 25 captures) and full cloud/recovery acceptance remain separate gates and are not claimed by this evidence section.


## Final refined offline acceptance

Full standalone `-offline-qa` on Windows9PrestigeRefined exited 0 with 3023/3023 assertions, 30 actual matches and 25 captures, all reviewed. Both visual runs each passed 691/32 with exact dimensions. Independent validators pass for all three. Use the new *.validation.corrected.json summaries; original reports remain retained. The only reporting fix is rename of the local match-record array away from PowerShell $Matches; no gate changed. Actual cloud retry then passed on identical binary. Final acceptance and evidence identity in TestingReport.md and Evidence/Windows9PrestigeRefined/BuildIdentity.json.


## Tenth-pass final Career acceptance

Windows10Career refined complete standalone PASS 3145/30/exit0; 29 PNGs (25 baseline + 4 Career). Both dedicated visual runs 913/43/exit0 at 1000x600 and 1920x1080. Independent envelope/ledger/replay/migration/PNG and archive checks PASS. Final offline 58 isolated files hash-verified. Earlier 1527 failure and two interrupted runs retained, cause not proved; QA isolation and diagnostics plus Candidate3 and refined successful complete runs do not prove physical input caused the prior interruption. See Evidence/Windows10Career/Acceptance.md.


## Tenth-pass supplemental Full HD outcome acceptance

Unchanged Windows10Career exact binary: additional complete 1920x1080 offline PASS 3145 assertions / 30 actual matches / exit 0 / 29 correct PNGs; independent disk, outcome and archive integrity PASS, 58 archived files hash-matched. Actual Elite champion, terminal bracket, defeat/first clear, zero-reward draw and achievements inspected at Full HD; previous compact-only limitation superseded. Aggregate exact-final-binary graphical executions 8116 assertions / 68 matches / 144 captures, native and Photon gates retained. No production rebuild. Standalone Elite elimination and voluntary abandonment remain unexercised separately (native measured loss/atomic-write/retry/elimination/abandonment PASS); documented scope acceptance unchanged, not unconditional all-branch certification. See QA/Evidence/Windows10Career/FullHDOutcomeAcceptance.md and SupplementalOutcomeIdentity.json.


## Tenth-pass Career outcome correction (targeted acceptance)

The new Windows10CareerOutcomeCandidate2 assembly `8E3A4AAD799B735A8BE22420C74100E11E56C9BA4FE2F03213169E9DF049155B` closes the previously unexercised packaged Elite loss, blocked-save retry, elimination and abandonment branches. Actual `-career-outcome-qa` passed 227 assertions / 4 completed matches / 8 captures / exit 0 at each of 1000x600 and 1920x1080; independent profile, checkpoint, replay and copied archive checks PASS. The new Retry tournament save action saves the original completed result without replaying the battle. Real blocked attempts leave both profile files unchanged; successful retry grants +27 SUPI/+31 XP once, and the distinct abandoned run grants nothing. Retry is available for the current in-memory result, not guaranteed across process restart. Full six-role Photon rerun on this exact assembly exit 0 and independent archive PASS. Prior accepted Windows10Career and rollback are preserved. Broad graphical regression evidence is tracked separately; targeted success alone does not authorize release promotion. Prior failed 141-assertion outcome attempt retained, exact raycast cause not proved. See `Evidence/Windows10CareerOutcomeCandidate2/OutcomeAcceptance.md` (path relative to Documentation/QA).