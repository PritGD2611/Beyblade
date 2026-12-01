# Economy and progression

## Rules

The local player starts with 500 coins, no experience, and seven free catalog parts:
`blade_ember`, `blade_aegis`, `blade_zephyr`, `ratchet_standard`, `tip_flat`, `tip_ball`, and `tip_needle`.

A completed local single-player or career battle may earn:

| Reward | Coins | XP |
| --- | ---: | ---: |
| Win | 90 | 75 |
| Loss | 25 | 30 |
| Launch quality (0–1) | 0–30 | 0–20 |
| Winning burst finish | 25 | 15 |
| New career tier | 100 | 0 |

Quality is clamped to [0, 1] and the bonus rounded to an integer. Practice and online matches award nothing; their completion must never call the offline-only overload. Draws should be skipped by the coordinator, or explicitly treated as non-wins by its design. All counters and balances are integer-valued. Player level is 1 + total XP / 250 (integer division). Career tier is 1 + career wins / 3. Wins and losses are stored separately for career and overall local play.

Create a **Beyblade/Reward Rules** ScriptableObject and put it under a Unity Resources folder as `RewardRules.asset` to tune these numbers. In the absence of an asset, the defaults above are used. Level and tier thresholds are evaluated with the currently loaded rules; changing thresholds may change the displayed tier/level of an existing profile.

## Integration

Construct one `ProfileService` for the local player and share it between the game coordinator and UI. `Inventory`, `History` and `Settings` provide independent snapshots. Use `Owns(id)` to gate equipment. Use the trusted content catalog to look up price and ID, then call `Purchase(id, price)`; the service rejects invalid IDs, negative costs, duplicates and unaffordable purchases. Shop code must not accept arbitrary user-entered prices or IDs. Free parts are already owned.

Create a unique stable match ID (e.g. a GUID) when beginning the match. After a valid completed offline match, use the report-aware overload for scenario tracking, including fifth-pass compound objectives:

```csharp
profile.RecordMatch(matchId, launchQuality, mode, match.Report, stadium.Id);
```

Use `MatchMode.Career` for career battles and `MatchMode.SinglePlayer` for local single-player. The mode-aware overload rejects practice and online. The older overloads remain compatible (the four-argument overload is for offline single-player only), but do not track report-only scenario metrics. The report-aware overload derives the local side A result, burst finish and average stability from the completed match report; a draw counts as a non-win when recorded. A repeat match ID cannot generate another reward, even after restarting.

A successful purchase, reward, equipped configuration or settings update is persisted immediately. On false, do not display a success message or grant the part/reward. Check `LastError` for storage failures. The local profile is not a trusted online inventory or authoritative currency source. Any future online rewards require authenticated server-side transactions.

Version 2 introduced the ledger; version 3 extends it with tournament and challenge rewards. All entries retain a unique ID, reason, UTC timestamp, signed amount and previous/new balances. Statistics exposes the newest 30 entries; the full ledger remains in the save. Six once-only achievements grant the configurable AchievementCoins reward, default 50. Perfect launch requires 95% quality, Circuit contender three career wins, Burst specialist five burst wins, Stability master a win with at least 95% average stability. Equipped owned parts and spin direction are restored at startup.

## Tournaments, challenges and cosmetic content

The fourth pass expanded the default catalog to five three-round elimination cups (15 round definitions). The fifth pass retains their IDs, tier gates and championship rewards while revising the round definitions for new runs:

| Cup (stable ID) | Minimum tier | Championship SUPI | XP |
| --- | ---: | ---: | ---: |
| Rookie (`rookie_cup`) | 1 | 200 | 150 |
| Rift (`rift_cup`) | 1 | 240 | 180 |
| Elite (`elite_cup`) | 2 | 400 | 300 |
| Endurance (`endurance_cup`) | 2 | 360 | 280 |
| Masters (`masters_cup`) | 3 | 650 | 450 |

Round definitions prescribe the stadium, opponent blade and AI difficulty, varying Circuit, Rift and Vortex and all four catalog blades. Fifth-pass rounds also specify opponent ratchet, tip, spin direction and a tactical brief (`OpponentRatchetId`, `OpponentTipId`, `OpponentDirection`, `RivalDirection`, `Brief`). Rivals can use paid catalog parts without granting them to the player. Legacy snapshots retain their original round definitions, with missing loadout fields allowing the earlier free-part selection fallback and missing spin direction resolving to right spin. The active run snapshots its rules, survives reload and advances only from an actual completed local match. A non-win eliminates the player. Championship bonuses and round rewards are applied atomically; stale run/round IDs and duplicate match IDs are rejected. The UI allows entering, continuing or abandoning an active run. Record a tournament round through `RecordTournamentRound(runId, roundIndex, matchId, launchQuality, match.Report, stadium.Id)` rather than also calling `RecordMatch`; the report-aware overload verifies that the stadium matches the current round.

The five original challenges and ten fourth-pass additions retain their IDs and rewards. The fifth pass adds eight compound report objectives for a total of 23 default challenges. Defaults are configurable through the `RewardRules.Tournaments` and `RewardRules.Challenges` arrays (null or empty arrays fall back to built-in definitions).

| Challenge | Qualifying objective | SUPI | XP |
| --- | --- | ---: | ---: |
| Rising star | Five offline wins | 120 | 100 |
| Precision launcher | Three launches at 95% quality or higher | 100 | 75 |
| Burst hunter | Three burst wins | 150 | 100 |
| Steady spinner | Three wins with average stability at least 95% | 120 | 100 |
| Cup champion | One championship | 200 | 150 |
| Circuit veteran | Nine career wins | 220 | 160 |
| Triple crown | Three championships | 300 | 220 |
| Rim rider | Three ring-out wins | 150 | 100 |
| Last spinner | Three spin-out wins | 120 | 100 |
| Long game | Two wins lasting at least 15 seconds | 140 | 110 |
| Clean run | Three wins lasting at least 3 seconds with at most 0.25 seconds of scraping | 160 | 120 |
| Precision victor | Three wins with launch quality at least 90% | 120 | 100 |
| Circuit specialist | Two wins in Circuit | 100 | 75 |
| Rift specialist | Two wins in Rift | 100 | 75 |
| Vortex specialist | Two wins in Vortex | 100 | 75 |
| Contact control | Two wins with at least three player contacts and 80% average stability | 160 | 120 |
| Rim precision | One Rift win with at least 90% launch quality and at most 0.25 seconds scraping | 150 | 100 |
| Spin reserve | Two wins lasting at least 15 seconds with at least 300 final RPM | 180 | 130 |
| Vortex marathon | One Vortex win lasting at least 25 seconds with at least 75% average stability | 160 | 120 |
| Career pressure | Two career wins with player peak impact at least 0.05 N·s | 180 | 130 |
| Last lap | One timeout victory with at least 300 final RPM | 160 | 120 |
| Clean duelist | One win with at least two top-to-top contacts and zero wall contacts | 150 | 110 |
| Energy conserver | Two wins lasting at least 10 seconds with control-adjusted efficiency at least 30% | 180 | 130 |

Scenario progress is committed with the match, and explicit `ClaimChallenge(id)` rewards are once-only per stable challenge ID. For `ChallengeMetric.ReportObjective`, a configurable `MatchObjective` combines enabled criteria in a single qualifying local victory: stadium, career mode, finish reason, launch quality, duration, stability, scraping, total player contacts (including walls), top contacts, wall contact cap, peak impulse, distance, RPM, efficiency and control energy cap. Efficiency is the report's final energy divided by initial energy plus steering expenditure, not thermodynamic efficiency. Zero minimums disable those minimum requirements; maximum limits have explicit enable flags. Predicate signatures prevent progress earned under different criteria from being counted toward the current definition; a previously claimed ID cannot be claimed again even after its criteria change. Legacy match overloads can count precision wins but cannot reconstruct report-only metrics. New scenario counters start at zero for older saves; existing run snapshots, claims and ledger are retained. The original four cosmetic ScriptableObjects define Ion trace, Ember trace, Nova ignition and Champion flare. Purchases require SUPI and the specified level, and cosmetics never change simulation statistics. One owned cosmetic can be equipped at a time.

## Fifth-pass entry championship route

For a new Rookie Cup run, select the free starter parts Zephyr Halo / Core 60 / Glide Needle, left spin, 95% launch quality (1,220 RPM with the ordinary charge formula), default tilt 8°, aim 0°, and neutral steering. No purchases, altered stats or forced results are needed for the following managed simulation observation:

| Round | Stadium | Rival | Difficulty | Observed result |
| --- | --- | --- | --- | --- |
| Quarter-final | Circuit | Ember / Core / Flat, right | Easy | Spin-out win, 3.04 s |
| Semi-final | Rift | Aegis / Core / Ball, left | Easy | Spin-out win, 22.61 s |
| Final | Vortex | Nova / Core / Ball, right | Normal | Spin-out win, 22.56 s |

The same input was probed across all 15 configured rounds: 12 wins and three draws. These measurements came from a temporary managed-only harness running the then-current physics, match and adaptive AI source with catalog values read from imported assets. They establish a feasible input route for that simulation revision, not guaranteed wins for different input timing, future balance revisions or legacy cup snapshots. The championship reward contract remains 200 SUPI and 150 XP once per completed Rookie run, separate from normal match rewards and the one-time Cup champion challenge claim.

## Fourth-pass verification

Earlier isolated Editor UI testing exercised a purchase, equip and Rookie Cup loss (see TestingReport.md). The fresh fourth-pass native Unity EditMode run passed all 66 cases, including the career scenario and accessibility settings contract tests. This verifies the tested profile contracts in the Editor; it is not a fourth-pass standalone gameplay or complete tournament campaign validation.

## Fifth-pass verification

Progression source and the new/updated career NUnit sources compiled against the installed Unity/NUnit managed assemblies. All five new career tests subsequently passed within the native 100/100 EditMode suite: resolve all 15 configured rounds using the imported catalog and adaptive AI; play and persist three actual Rookie wins with reload and once-only championship rewards; compound objective eligibility and claim idempotency; changed predicate isolation; and legacy snapshot migration. Windows5UIVerified completed its real UI-driven Rookie championship in three SpinOut victories (3.04/22.70/22.51 s), passed the objective and reward assertions, and purchased/equipped/cleared all three new cosmetics through ordinary gameplay. A read-only inspection of its final isolated profile confirmed one completed tournament, three career wins, one 200-SUPI Tournament reward transaction, 28 distinct ledger IDs, 2033 SUPI and 1868 XP. See TestingReport.md. Higher-cup championship playthroughs and exhaustive loadout balancing remain separate requirements; earlier fourth-pass results are historical.

Windows5FlowVerified repeated the genuine Rookie championship (same three winning durations), then completed ordinary Career through its separate setup and launch route. The ordinary Career draw correctly granted no progression and did not modify the completed cup. Locked shop inspections now show the exact missing level or SUPI and passed nonmutation checks. All three new cosmetics were legitimately purchased; final isolated profile readback after replay found 1922 SUPI, 1797 XP, one championship, three career wins, 28 unique ledger IDs and one 200-SUPI championship transaction (1042 to 1242). Native 100/100 EditMode and 899 offline assertions passed; no save schema or reward formula changes in this follow-up.

## Sixth-pass career history and legitimate routes

`TournamentChampionshipHistory`, `ChampionshipCount(cupId)` and `UnattributedChampionshipCount` distinguish titles earned in each cup from older totals without evidence of cup identity. New title records, match progression and configured reward are committed together; legacy latest champion is attributed only when uniquely supported by its reward ledger entry. Existing reward rules, stable cup IDs, opponent stats and 23 challenges remain unchanged. A free Zephyr Halo/Core 60/Glide Needle route at tilt 8°, aim 0°, neutral steering, high quality .95–1.00 won all 90 sampled managed cases: Rookie L/L/L, Rift R/L/L, Elite L/R/L, Endurance L/R/L, Masters L/L/L. Native career tests also completed actual solver rounds with owned parts, legitimate tier unlocks and fresh profile reload; purchased Anchor/Feather steering alternatives passed. This is not yet a claim about the standalone campaign; its results are tracked separately in TestingReport.md. The three lab slots are isolated from currency, ownership, equipped parts, achievements and competitive match history.

Sixth-pass actual Windows6 standalone acceptance supersedes the provisional managed-only status: all five cups won legitimately through ordinary UI (15 SpinOut wins), 5873 SUPI/4438 XP, 46 unique ledger entries, five distinct title records, all equipped parts owned, Triple crown claimed once for 300 SUPI; reload and all three lab slots verified. See TestingReport.md.

## Seventh-pass replayable career milestones

Five existing cups/15 rounds and all original 23 challenges/IDs/rewards/AI routes are preserved. Seven additive title challenges distinguish repeat known titles from breadth across the explicit five original cup IDs: titles_three (Circuit collector, 3 distinct, 200 SUPI/150 XP), titles_all_five (Complete circuit, 5 distinct, 350/250), rookie_defence (2 Rookie titles, 100/75), rift_defence (120/90), elite_defence (150/110), endurance_defence (140/100), masters_defence (200/150). Two additional real-report Career objectives: neutral_endurance (Patient contender, two Career wins at least 20 s with zero control expenditure, 140/100), career_marathon (one Career win at least 40 s, 180/130). 32 default challenges total. Unknown/unattributed old championships cannot manufacture distinct titles; explicit valid cup scopes required. Previously claimed stable IDs remain visibly complete despite target/predicate changes. Exact classified per-top contact counts are required for compound objective evidence; legacy summary match progression remains supported. Existing transaction idempotency, ownership and local earnable-only SUPI remain. Native actual 30-round repeat campaign tests exercise original five twice, legal earned Anchor purchase and opening steering in higher-cup repeats, nine new milestone claims and reload. No unproven sixth cup or opponent/stat/reward nerf was introduced.

Corrected seventh-pass graphical acceptance completed all original five cups and a second Rookie championship (18/18 tournament round wins). Exact six title run IDs and unique rewards persisted, 54 ledger transactions/54 unique IDs, 17 actual claims including Circuit collector, Complete circuit, Rookie defence and Patient contender. Four other repeat defence goals remained locked in the graphical test; all repeat cups and nine new milestones are covered by the passing native career fixture. No forced results or injected SUPI.


## Eighth integrated pass - implementation and initial native evidence

Four optional fixed career encounters supplement (not replace) the five cups and 32 existing challenges. Circuit Guard (circuit_guard, tier 1, Easy Circuit Aegis/Core/Ball R): win with >=2 top contacts; 110 SUPI/80 XP. Rift Pursuit (rift_pursuit, tier 1, Normal Rift Aegis/Feather/Needle L): win >=8 s and quality >=.90; 130/95. Vortex Reserve (vortex_reserve, tier 2, Normal Vortex Zephyr/Core/Needle R): win with >=500 RPM; 150/110. Prism Trial (prism_trial, tier 3, Hard Circuit Nova/Anchor/Ball L): win >=15 s, steering expenditure <=.006 J; 190/140. Each first clear commits normal match rewards, objective progress and a stable encounter record/bonus in one existing profile transaction. Repeat qualifying wins and nonqualifying wins/losses receive ordinary career accounting; draws do not receive progression. Tier is checked before the match can raise it; the active cup is untouched. Native balance tests exercise two legal builds across six quality samples for each encounter (48 qualifying wins), actual poor-launch losses for all four and an actual Rift low-quality win missing the goal. Free Zephyr/Core/Needle, same spin as rival, tilt 8, aim 0, neutral and q=.95-1; purchased Anchor replacement with +Y first .5 s then neutral is a second tested route. These are native simulation cases, not standalone GUI results. No solver, original cups, part stats, challenge IDs, reward rules or catalog digest changes.


## Eighth-pass actual offline evidence

Windows8 actual graphical campaign passed all five cups plus repeat Rookie (18 legitimate round wins, six title records), four encounter first clears and one repeat Rift victory. Rift poor timing quality .2388028 produced genuine defeat at 24.604 s with ordinary reward and no bonus; its first clear at quality .9876083 and repeat .9882617 both won in 12.029 s, with only the first receiving 130 bonus SUPI. Circuit clear 33.258 s, Vortex 12.325 s, Prism 20.642 s. Final independently checked isolated profile: 8635 SUPI, 6383 XP, 24 wins/2 losses, 23 career wins/1 loss, 64 unique ledger entries, 26 processed matches, 17 claims, 5 achievements, 6 unique title runs, 4 unique encounter clear IDs, exactly one bonus per ID. No injected currency or forced outcomes; draws excluded from ordinary progression. Native balance tests cover alternative owned purchased builds and nonqualifying wins; GUI campaign uses the free route.


## Eighth integrated pass - final accepted release

Final eighth-pass acceptance on Windows8 retains all four once-only encounter bonuses and all six tournament run rewards in actual offline profile. The independent cloud acceptance also passed with no online progression changes across six isolated roles; only host completed-match archives, never SUPI. No real-money monetization, guest archive or online inventory restrictions were introduced.

## Ninth integrated pass - paid blade variants and initial candidate evidence

The Prestige catalog expands from four to ten blades, retaining all three ratchets, three tips and the original seven starter-owned IDs. Six new level-1 blades are available for ordinary earnable SUPI purchases using the existing catalog-driven shop and atomic profile ledger. Each has original presentation geometry but exactly matches an existing physical archetype; paying for a variant does not buy a stronger combat specification.

| New blade (stable ID) | SUPI | Physical archetype |
| --- | ---: | --- |
| Inferno Vex (`blade_inferno`) | 220 | Ember Talon |
| Tempest Fang (`blade_tempest`) | 250 | Nova Prism |
| Obsidian Bastion (`blade_obsidian`) | 260 | Aegis Ring |
| Solaris Crest (`blade_solaris`) | 300 | Nova Prism |
| Frostbite Alloy (`blade_frostbite`) | 240 | Aegis Ring |
| Venom Coil (`blade_venom`) | 230 | Zephyr Halo |

The existing 500 SUPI starter grant, seven free parts, original part prices, reward rules, cups, challenges and encounters are retained. The six variants are not automatically granted to new or existing profiles. The shop can preview an unowned blade without purchasing or equipping it; confirmed affordable purchases persist through the established transaction and offline equipment still requires ownership. Laboratory previews and online loadouts expose the published catalog without inventory gating or new offline grants. Online battles remain nonrewarded; no real-money monetization is introduced.

Initial native suites passed 190/190 EditMode and 36/36 PlayMode before later standalone QA refinements. `PrestigeCatalogTests` verifies the original ten indices and catalog prices, exact physical parity for the six variants across all ratchet/tip/spin combinations, unchanged starter ownership, rejection of unowned equipment and duplicate purchases, and successful purchase/equip/reload for all six using SUPI funded by ordinary offline reward transactions in an isolated native test profile. A retained Windows8 schema-3 fixture read without rewriting or losing its old state and purchased Inferno normally. This is native contract coverage rather than six actual graphical purchases.

Initial 1000×600 standalone VisualQA evidence (exit 0, 603 assertions, 32 PNGs, independent disk/log PASS) proves two actual shop purchases and their persisted ledger: opening 500 SUPI → 280 after Inferno (220) → 100 after Anchor (180). Only those two items were added to the seven starter IDs; the saved loadout is Inferno/Anchor/Ball, left spin. Preview-only inspection and all ten laboratory blade previews did not alter the profile. The real practice draw and replay playback, plus a real laboratory burst, produced no XP, win/loss counters, career progress, processed match IDs, claims, achievements or additional ledger entries. Exactly one practice replay was archived; the laboratory produced no competitive recording. Evidence: `QA/Evidence/Windows9Prestige/Visual1000x600.validation.json`, `.log`, `.exit.txt`, and the preserved primary/backup/replay files in `Visual1000x600-IsolatedData/` under the same evidence directory. These results concern the initial candidate, not final ninth-pass acceptance. Actual ninth-pass cloud verification of unowned Solaris/Frostbite selections and no online progression remains pending; the prior Windows8 cloud pass is historical evidence only.

## Ninth-pass refined final candidate - visual economy evidence, acceptance pending

The refined final candidate is `Builds/Windows9PrestigeRefined/BeybladeCombatSimulator.exe` (StandaloneWindows64, successful build `build_8c78b35da849`, 128,500,399 reported bytes, zero build warnings/errors), executable SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`, managed `BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll` SHA-256 `20227BEC77E5BC839242F6F0D272D54B836295995118859A6CE6319AADD21519`. Correction native results: 190/190 EditMode and 38/38 PlayMode. Both actual refined standalone runs at 1000×600 and 1920×1080 independently passed 691 assertions and 32 captures each, exited 0 and passed independent disk/completion-log validation.

Each run repeated the actual shop purchases from a separate fresh profile: 500 SUPI → 280 (Inferno, 220) → 100 (Anchor, 180). The three-entry ledger, exact nine owned part IDs, and equipped Inferno/Anchor/Ball with left spin survived reload. Each isolated save had zero XP, wins, losses, career progression, processed match IDs, claims, achievements, titles, encounter clears and saved lab presets. Shop inspection remained preview-only. Actual practice and replay playback plus the laboratory's real contact/burst generated no additional ledger entries or rewards; exactly one practice draw recording with six contacts was retained per run. No new starter grants or online rewards are established by this visual evidence.

Both sets of logs, exit records, independent validation JSON and 32 captures per resolution are under `QA/Evidence/Windows9PrestigeRefined/`; the respective `Visual1000x600-IsolatedData/` and `Visual1920x1080-IsolatedData/` contain byte-identical copies of the primary profile, backup and practice recording (three files per run; all source/copy hashes and lengths matched). The full strict offline campaign and actual ninth-pass online equal-access/recovery regression are still underway at this update. The refined build is a final candidate, not an accepted release; these visual runs do not establish career championship or online acceptance.

## Ninth-pass refined full offline progression - passed, cloud pending

The same refined final candidate completed the actual strict standalone campaign with exit 0, 3023 assertions, 30 match markers (2 Practice, 3 SinglePlayer, 25 Career) and 25 captures. Independent disk/completion-log validation passed. The direct count of 30 anchored match lines differs from the retained validation JSON's `Log.Matches=1` reporting field; the original JSON is preserved and 26 processed reward-eligible matches are independently verified in the profile. All five cups plus a repeat Rookie championship were completed through actual round wins (18 championship round wins, six distinct title runs and six once-only title rewards). Four optional encounter first clears and the repeat Rift victory survived reload. Rift's poor-quality launch (.237907) lost at 24.579 s; its first clear (.987568) and repeat (.987642) won at 12.029 s, with only the first receiving the 130 SUPI first-clear bonus. Circuit, Vortex and Prism first clears took 33.258 s, 12.325 s and 20.654 s respectively; their once-only bonuses remain 110, 150 and 190 SUPI.

The independently checked isolated schema-3 profile ends with 8635 SUPI, 6383 XP, 24 wins/2 losses, Career 23 wins/1 loss, 26 processed matches, 64 unique continuous ledger entries, 17 claimed challenges, 5 achievements, 6 distinct championship run IDs, 4 unique encounter clear IDs and 3 saved lab presets. The ledger contains one opening grant, five purchases, 26 match rewards, five achievement rewards, six tournament rewards, 17 challenge rewards and four encounter rewards. The five purchases are Feather (160), Ion (120), Comet (260), Prism (280) and Aurora (380); only those five IDs were added to the original seven starter parts. Inferno purchase evidence remains in the separate refined visual runs. No extra starter grants were recorded. Exactly 20 retained local recordings, including all six encounter recordings, independently passed disk validation.

Evidence under `QA/Evidence/Windows9PrestigeRefined/`: `OfflineQA9Refined.log`, `.exit.txt`, `.validation.json`, `OfflineScreenshots/`, and `IsolatedOfflineData/` (exact OfflineQA GUID `5a96b600e8714e6fa83c498831f7eb9f`, 29 copied files totaling 4,372,210 bytes, all source/copy hashes and sizes verified). The offline campaign and refined visual economy evidence now pass; actual ninth-pass cloud equal-access/recovery and no-online-reward verification remain pending. This is not final integrated release acceptance.


## Final ninth-pass economy acceptance

The full offline profile and both isolated visual ledgers passed independent validation on the same exact refined binary; corrected reports retain actual counts. Actual Photon retry additionally verified unowned Solaris/Frostbite selection, no local rewards, no offline ownership grants, no persisted offline profile mutation. Scoped release accepted; SUPI remains earnable-only, no monetization changes. See TestingReport.md.


## Tenth-pass final Career acceptance

Final tenth-pass standalone isolated profile: 8635 SUPI, 6383 XP, 64 unique reconciled transactions, 26 processed matches, 17 claims, five achievements, six titles and four unique encounter clears. Actual zero-reward draw and no duplicate champion prize through replay. Native measured Elite loss and blocked real backup write prove rollback/no title award, successful retry, and abandoned run no extra progression. Independent primary and backup integrity PASS. See QA/Evidence/Windows10Career/Acceptance.md.

