# Windows10Career — tenth integrated pass acceptance

**Accepted for the documented tested scope, 1 December 2026.** The release is the refined Windows x64 standalone, not an earlier candidate. All four final player gates have an actual zero process exit, a unique terminal success marker, matching assembly identity, and an independent disk/role validator PASS. Native affected tests passed. Remaining scope limitations below are not represented as tested features.

## Build and preservation

- Unity 6000.3.8f1; `Builds/Windows10Career/BeybladeCombatSimulator.exe` with its adjacent Data, UnityPlayer, MonoBleedingEdge, D3D12 and crash-handler files. Build GUID `7ee56801dbc348d38a397f798b0ecc44`, 128,538,319 reported build bytes, 20.900 s, zero errors, one Fusion editor import warning (dependency refresh deferred to OnPostprocessAllAssets). Build CLI exit 0. The complete directory currently has 197 files and 128,876,719 bytes including debug information.
- EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`; gameplay assembly SHA-256 `374BCBCCAD926D4CD9B147CFAE10840DADE849A5E6842B59C91AED23EEB2CCAC`. Both rechecked after testing. No production C# newer than the packaged assembly in final check; the additional test-only progression case was imported and tested afterward without changing player code.
- Ninth-pass rollback assembly `20227BEC77E5BC839242F6F0D272D54B836295995118859A6CE6319AADD21519` unchanged. Failed1, Interrupted2 and Candidate3 assemblies independently rechecked against their recorded hashes. The accepted rollback and historical evidence were not overwritten. Editor/player processes absent at final reconciliation.
- No additional FBX in this pass. 35 retained original and 17 required Prestige FBXs; original filename-sorted aggregate digest `d2e2638077c09de272a985323a073d076c284d11221dfe82aecae0eb7b1df06a` matches baseline. One optional unbound venue model remains separate. 48 catalog model references are the previous verified catalog scope; actual ten assembled models tested again. Online protocol 4, expanded catalog digest `21131dbe4f71c6c1441cf8947f6a258c845d249a8d7785a820b9f03039ca6a6f` confirmed in new cloud probe. No changes to simulation rules, published stats, network protocol or reward rules.

## Implemented changes and verification

Career/tournament dashboards use committed data, actual cup definitions and run snapshots; show eligibility, opponent equipment, active and terminal brackets, and preserve native navigation. Career briefing and rival reveal use the real catalog assembly, arena/difficulty/spin and a bounded synthesized cue. Refined reveal has stronger gold/cyan hierarchy and portrait-oriented framing. Championship debrief has its own gold title panel, shown only for a committed winning current tournament; the coordinator calls the existing pooled crown effect only on initial committed title completion. Replay return restores the presentation without another prize. The terminal bracket defaults to the actual last cup. The ordinary Career start shortcut remains direct-to-launch; tournament/encounter routes expose the full reveal. Results use actual saved coin/XP deltas and measured analytics; graph and existing inspection actions retained. High contrast and reduced motion are honored; setup, reveal and debrief cleanup is integrated into the existing HUD lifecycle.

QA-only device isolation retains the virtual keyboard, isolates eligible external keyboard/pointer/gamepad/joystick devices, handles hot plug/re-enable, and restores only previously enabled devices on disposal, including exceptional setup. Normal input and Escape behavior were not suppressed. Strict Battle-to-Results watchdog unchanged. Added quit/focus/transition diagnostics and durable native, graphical and cloud wrappers. Graphical QA now checks actual reveal/commit gating, generated non-silent audio samples, champion replay return, PageDown/PageUp results reachability, and reduced-motion preview pose. Independent validators check exact logged outcome counts, envelopes, UTF-8 payload SHA-256, continuous signed ledger, ownership, unique rewards, replay state and terminal consistency, backup prefix, migration and PNG integrity.

## Native tests

| Evidence | Passed | Failed | Notes |
| --- | ---: | ---: | --- |
| EditMode.xml | 29 | 0 | Initial six targeted classes; run ce9de662-0498-4404-9644-150a46607575 |
| PlayMode.xml | 2 | 0 | Initial Career HUD; run 262d662b-ee29-474f-9a41-c658a9f5524c |
| PlayModeIsolation.xml | 4 | 0 | Actual InputSystem devices; run f47144f1-cd68-4d04-af49-ace85b391789 |
| RefinedNative/PlayMode.xml | 3 | 0 | Both affected HUD tests rerun plus RivalAndChampionshipRevealRespectCommittedOutcomeAndClearOnNavigation; native exit 0 |
| RefinedProgressionNative/EditMode.xml | 5 | 0 | Four snapshot tests rerun plus ActualEliteLossAndAbandonmentPreserveCommittedRookieTitleAndFailedWriteIsAtomic; native exit 0 |

The last test plays three legitimate fixed-step Rookie rounds with published starter parts, commits actual reports to an isolated profile, unlocks Elite, and produces an actual Elite loss (SpinOut at 49.175 s). It blocks the real backup replacement, verifies failure and unchanged primary/backup/balance/XP/active bracket, removes the lock, commits the loss exactly once, reloads Eliminated and proves a fresh Abandoned run has no reward or late progression. This is native detached simulation plus real ProfileService, not an additional standalone UI Elite-loss run. Native HUD tests separately verify the eliminated bracket, no champion banner when uncommitted, and cleanup at both scales. The final standalone Elite run succeeded on its first attempt and did not eliminate; no fabricated elimination is claimed. No new production assembly was required for the added native test.

## Exact final graphical evidence

| Run | Assertions | Actual matches | PNGs | Exit | Independent |
| --- | ---: | ---: | ---: | ---: | --- |
| RefinedOffline | 3145 | 30 | 29 (25 baseline + 4 Career) | 0 | PASS |
| RefinedVisual1000 | 913 | 4 | 43 | 0 | PASS |
| RefinedVisual1920 | 913 | 4 | 43 | 0 | PASS |
| Total | 4971 | 38 | 115 | | |

Each directory has `Status.json`, `Exit.txt`, `Player.log`, `IndependentValidation.json`, `IsolatedData/` and `ArchiveIntegrity.json`; offline has a per-file `ArchiveManifest.json`. Visual runs used distinct isolated roots, 49 files each copied with matching hashes. Offline root `OfflineQA/68f0afa619cf49cfb23a8599885ebd49`: 58 files, 9,569,276 bytes copied and hash verified. Full log SHA-256 `C61F9CB8C7899CBB270F9FA9A653E682BDD79BC2D1EA1846E12B919B5AB25BFA`. All six actual championships, including Elite first attempt and repeat Rookie, four first encounter clears, actual encounter defeat, ordinary Career draw with zero saved progression, Practice and Easy/Normal/Hard paths, customization, keyboard rebind, analytics, replay, lab comparison, migration and reload verified. No normal player profile was used.

Both visual roots reconcile to three actual Rookie wins, one 200 SUPI / 150 XP title award, 435 XP, 960 SUPI after two purchases, 11 ledger entries, four archives (580 total frames per run), no Practice/replay/lab progression, and correct 1000x600/1920x1080 PNG sizes. Direct pixel review included representative home/settings, Career and active bracket, rival, customization, live launch/impact, replay, graph, champion and reduced-motion views in the two sizes. The compact offline Career-specific files show actual Elite title, won bracket, ordinary draw and achievements; the 125% high-contrast encounter defeat/first clear and repeat Rookie result inspection/return were directly reviewed. Primary actions remain visible. The scroll viewport intentionally clips secondary report details; PageDown/PageUp accesses the chart with focus and profile unchanged. Gold champion text, cyan navigation, high contrast, real model and collision cues are visible; some compact text is small and live HUD obscures portions of arena, inspection removes it. Full HD has clearer details, no material overlap in reviewed screens. This is stylized art and a live equipment reveal, not a photorealistic scripted cutscene. No claim that all 115 PNGs were individually inspected.

### Measured performance

Windows 11, i7-14650HX, RTX 5060 Laptop 7899 MB, 15986 MB RAM, D3D12 PC quality, uncapped/vsync off. Each visual run was separate from other QA processes; rolling up to 8192 valid frame samples per match. Values are mean/p95 frame ms and mean fixed simulation substep microseconds.

| Actual match | 1000x600 frame ms | 1920x1080 frame ms | 1000x600 / 1920x1080 substep us |
| --- | --- | --- | --- |
| Rookie QF 3.04 s | 0.818 / 1.279 | 1.222 / 1.850 | 16.039 / 16.086 |
| Rookie SF 22.70 s | 0.793 / 1.197 | 1.449 / 2.037 | 5.014 / 4.707 |
| Rookie final 22.51 s | 0.803 / 1.268 | 1.262 / 1.902 | 5.238 / 4.980 |
| Practice 9.07 s | 0.847 / 1.406 | 1.248 / 1.908 | 5.805 / 5.148 |

Actual live impact at simulation time 0.27917 s, impulse approximately 0.07254 N s, capture age 0.0375 s; actual legal double-burst draw at one 240 Hz substep, capture age approximately 0.0355 s. Both slot effects visible. Full offline overlapped isolated headless online work; use the dedicated visual runs for comparable performance, not the concurrent offline run as a dedicated benchmark.

## Authoritative persistence

Final primary SHA-256 `035BDE25DAEC7A72E91FCB46C4101FBAB9217959892726DADC38B57BF4C108B2`, revision 105; backup `BB9F4052A86E806B4D4218025CD0ADB277FA3D114723629F1C357D83F000C440`, revision 104. Both valid, 8,635 SUPI, 6,383 XP, 64 reconciled transactions, 26 processed matches, 12 owned items, 24 wins / 2 losses (23/1 Career), 17 claimed challenges, five achievements, six title records and four encounter clears. 20 retained replays, 3,430 frames, 4,302,172 bytes; valid terminal metadata, timestamps, measured reports and collision tracks. Three lab slots, three migrated v3 fixtures, legacy backups and preserved v99 future fixture; checksums independently validated. Actual offline ordinary Career draw at 60 s displayed zero SUPI/XP; actual Elite final displayed +620 SUPI / +395 XP, including 400/300 cup prize. No unowned equipment or duplicate grants. Separate `HistoricalArchiveIntegrity.json` passes on five preserved roots (11, 12, 8, 4, 20 replays respectively); integrity of earlier incomplete runs does not promote their acceptance.

## Photon Fusion on exact final assembly

`RefinedOnlineExitVerified/Status.json` and `Exit.txt`: Passed, exit 0, terminal orchestrator success. Independent `IndependentValidation.json` PASS: six distinct isolated roles, catalog/protocol mismatch refused, third-peer capacity rejection, missing room recovery, stale/malformed ready/loadout/control rejection, launch timeout and return, voluntary guest launch departure and fresh join, rematch, interruption and rejoin, host loss and recovery to new room. Role logs prove no local rewards or offline ownership grants. Two completed peer-agreed results:

| Round | Actual loadout | Outcome | Duration |
| --- | --- | --- | ---: |
| 4 | Ember/Core/Ball/Right both, standard | slot 0 SpinOut | 40.171 s |
| 5 | Solaris/Anchor/Needle/Right vs Frostbite/Feather/Ball/Left, bank | Draw | 60.000 s |

Round 5 explicitly proves unowned equal-access loadouts. Round 6 interruption, fresh round 7, marker-gated abrupt host departure (orchestrator-owned host exit -1), recoverable guest failure to rejoin obsolete room and new-room recovery. Host-only authoritative archives IDs `1305a2212a774a79a0d561e1df09790e` (403 frames) and `b2a54e7be256442fbff31b440f902621` (601 frames); played copies byte-identical, zero guest archives. Four files/2,479,562 bytes archived and hash verified under `IsolatedData/Manifest.json`, six roles with no persisted profile files. Earlier refined online attempt independently passed all role evidence and printed terminal success, but the wrapper lost the child exit code and classified it FailedOrIncomplete; preserved separately. Corrected wrapper invokes PowerShell synchronously and records actual LASTEXITCODE. New full online run then passed, with no gameplay or network changes.

## Prior failures and limitations

Original candidate failed at 1,527 assertions with unexpected Battle-to-Menu transition. Cause not proved. Corrected candidate reached 1,586 then interrupted; another reached 1,170 and exited 0 with no terminal marker. Both inconclusive. QA input isolation and diagnostics were added, native isolation passed, Candidate3 then completed 3,024 assertions/30 matches and 870 compact visual assertions; independent validation passed. The final refined binary completed again without these failures. This does not prove that physical input caused the earlier failure. Initial stale-editor recovery was graceful; refined Editor reopen exited during import, so batch native validation and build were used, with genuine XML and build report. The deliberately failed native profile write emits the expected storage warning, not an unhandled test failure.

Scope limitations: same Windows computer, not remote physical devices or controlled network impairment; host topology, no seamless host migration/mid-round resume or server-side anti-cheat guarantee. Actual generated audio sample/voice selection tested, not human listening. Native real simulation/profile elimination and abandonment verified; no separate graphical standalone Elite-loss/abandonment session, and Elite-specific standalone screenshots are compact only (Rookie title inspected at both resolutions). Ordinary Career direct launch retained. No physical accessibility-device certification, exhaustive display/hardware testing, new trophy model integration, photorealistic reference matching, or verbatim original master-spec compliance asserted. The existing original Blender art and other functioning systems were retained. The documented acceptance is for this tested integrated Career release, not those unperformed extensions.
