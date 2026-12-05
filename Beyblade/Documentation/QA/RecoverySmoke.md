# Recovery smoke — QA handoff

## Protocol 5 / multi-competitor smoke (current source)

The historical protocol-4 evidence below is preserved. For a freshly built protocol-5 player, use a new output directory for each invocation:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-OnlineRecoverySmoke.ps1 -PlayerExe Builds/WindowsMultiBey/BeybladeCombatSimulator.exe -OutputDir Temp/QAOnline/Protocol5-Recovery -RequirePrestige
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-IndexedOnlineSmoke.ps1 -PlayerExe Builds/WindowsMultiBey/BeybladeCombatSimulator.exe -OutputDir Temp/QAOnline/Protocol5-Indexed -IncludeDeparture
```

Replace the example executable with the actual verified build. The recovery test selects a two-player room using the capacity UI, explicitly starts after readiness, checks the original rejection and timeout cases, and expects a launch departure to reset to a waiting lobby followed by a fresh join (two round increments). A live guest disconnect now produces the host's legitimate authoritative win with reason Disconnect. It must create a third host-only archive, independently played alongside the first two, before the surviving guest is allowed to reconnect. A host departure still abandons that live round because host migration is unsupported.

The indexed matrix launches independent Photon clients for complete 2-, 4-, and 8-player rooms, then optionally a separate four-player match with a gated mid-battle guest departure. It checks unique dense slots, explicit host start, each peer's actual steering input, authoritative final state equality for every slot, placements, host-only replay reload, rematch reset, isolated storage and clean exit. The departure case requires continued simulation with the departed slot eliminated and retained in the terminal roster. Use `-Counts 2`, `-Counts 4` or `-Counts 8` to execute a narrower matrix. The script writes role logs and a summary JSON under the specified output directory, and only terminates processes it starts. No live run is claimed until the fresh standalone player executes these checks.

## Run against a fresh Windows release or development player

From project root, after the lead builds the current source:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Compile-Runtime.ps1 -Release
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-OnlineRecoverySmoke.ps1 -PlayerExe Builds/Windows/BeybladeCombatSimulator.exe
```

Replace the executable path with the actual fresh standalone build. The driver is available in release and development players, but requires the exact `--bcs-online-qa` flag plus one valid smoke role and room. The orchestrator supplies these explicitly. Normal launches and legacy role flags without opt-in do not activate it. The driver is disabled in Editor and rejects conflicting offline QA arguments. The scripts do not launch or build Unity.

Each opted-in process receives its own GUID-named profile and replay paths beneath Application.persistentDataPath/OnlineQA and a distinct input preference key. CombatGame selects those paths at startup; the driver reads the actual service paths to verify isolation before any network or UI action. It checks the fresh profile and replay state, and asserts that online play leaves balance, XP, history and ledger unchanged. Only the authoritative host may archive completed matches (exactly one recording per completed round); the guest, compatibility probes and abandoned rounds do not create archives. The separate playback process copies only validated QA host recordings into its own isolated archive. No user data or shared clipboard is written by the smoke driver.

The compiler script uses the existing Windows player's Bee compiler response file for installed Unity/Fusion/package references and conditional defines. It enumerates all current project Scripts except Editor, creates a separate response file and DLL in Temp/QAFullCompile (development) or Temp/QAFullCompileRelease (release), and records exact diagnostics in diagnostics.txt. Omit -Release to compile with development defines. It does not run Unity's source generators or Fusion weaving. A successful result is a compile gate, not a substitute for a Unity player build.

## Real transport scenario

The orchestration script uses a unique raw room name and log directory and requires all markers, normal exit codes except the explicitly authorized abrupt host fault, and distinct data roots. At most two player processes are active simultaneously except during the sixth-pass third-peer capacity probe, when three independent processes briefly coexist. First it starts the host using the raw name, captures the canonical region@room share code from the host, and passes that exact code to both compatibility probes and the compatible guest. The catalog probe clones the local catalog and changes one part's mass by 10%, checks the fingerprint differs, and attempts real admission. The protocol probe uses a separate real Fusion client with the unchanged catalog and a digest for the previous protocol number; it requires ConnectionRefused or IncompatibleConfiguration rather than a generic connectivity error. Each probe requires rejection and a host mismatched-token warning (two distinct warnings overall); GameNotFound is not a successful compatibility rejection. The compatible guest's UI enters the full qualified code. Both peers verify the actual RoomName remains the raw name, the ShareCode matches the connected region, and reconnect preserves LastRoomName and LastShareCode.

The compatible host and guest enter Multiplayer from the real HUD, edit the room code with a synthetic keyboard and use the Host room / Join room buttons. They perform the historical two complete matches and two rematches. The customized second round uses active HUD button callbacks to cycle blade, ratchet, tip, spin direction and host stadium, then Ready, LAUNCH (using the live charge gauge), and Request rematch. Each selection change waits for authoritative replication. It retains direct invalid local selection checks, direct invalid RPC and stale readiness rejection, readiness locking, and compares both peers' final result logs. Round 1 and the controlled-loss rounds still use direct session actions to provide reproducible launch parameters. Button callbacks exercise the actual UI dispatch but do not assert mouse hit testing or visual rendering.

The fifth-pass scenario also holds each peer's configured battle-direction key in rounds 2–4 and requires a corresponding replicated direction, positive control sequence and increasing authoritative control energy. The normal sender is exercised with 64 calls in one frame (at most one accepted non-neutral intent). A guest injects stale-round and out-of-range/over-radius RPC values, then a burst of 32 valid messages: only bounded intent with a valid accepted sequence may survive. Sustained duplicate and older sequence messages with a conflicting direction must not renew the mailbox beyond the 0.35-second expiry or overwrite its direction. This tests the mailbox and normal sender, not a transport-level packet-rate guarantee.

In round 3 the compatible guest directly shuts down its transport runner, bypassing LeaveAsync so recovery can retain its room context. This is a controlled disconnect, not an OS process kill; the smoke without the recovery flag still uses abrupt guest exit. The host must report Disconnected, no winner, no active simulation, and unchanged elapsed time. The script releases a filesystem gate only after observing the host's abandonment marker. The same guest process clicks Rejoin previous room, which invokes the coordinator's ReconnectAsync flow; both peers must observe a fresh round number (exactly previous + 1), clean flags and a live simulation. The host then exits its process without graceful teardown. The guest waits until recovery completes, verifies the old room is retained and the old match is no longer accessible, then edits the new room code and clicks Host room. It verifies empty state and clicks Leave room for cleanup.

Before the guest's transport shutdown the driver ensures a non-neutral high-sequence remote intent is actually accepted. The abandoned match must clear both control vectors and sequences. After rejoin, the new round must start at zero control energy and clear controls; an injected old-round message must not consume energy or poison the new sequence. Both players then demonstrate fresh input. The orchestrator waits for the host's round-specific running -> abrupt exit -> final no-rewards markers, and the guest's same-round running marker, before allowing either natural exit 0 or explicit termination of the owned host process after two seconds. It still requires the guest's recovery markers and exit 0.

After each completed round, the driver requires the host-only CompletedHostMatch accessor and waits for the real coordinator to archive exactly one record. The disk-reloaded archive must have Online/HostAuthoritative/HasVerticalState metadata, correct loadouts/stadium/result and matching terminal RPM. The guest must have no replay. Following both peers' departure, a new standalone QA process accepts only the host run's GUID, opens the validated source recordings read-only, copies them into its fresh isolated archive, and exercises Replays -> Saved replay -> Play saved replay, advancing, pausing, restarting and returning for both recordings. It compares the playback terminal snapshot to the saved recording. The orchestrator checks that both unique replay IDs and frame counts match the host's actual archive markers; no aborted round is archived.

Key log markers:

- BCS_SMOKE ISOLATED / NO LOCAL REWARDS (all processes, distinct roots)
- BCS_SMOKE UI ROOM ENTERED / UI CLICK Host room or Join room
- BCS_SMOKE UI CUSTOMIZED / UI LAUNCH / UI CLICK Ready / UI CLICK Request rematch (both peers)
- BCS_SMOKE CONNECTED host
- BCS_SMOKE SHARE CODE code=region@room room=room (both peers)
- BCS_SMOKE PROBE SHARE CODE code=region@room
- BCS_SMOKE FINGERPRINT ALTERED
- Online compatibility: refused missing or mismatched catalog/protocol connection token
- BCS_SMOKE INCOMPATIBLE REJECTED
- BCS_SMOKE PROTOCOL ALTERED / PROTOCOL REJECTED
- BCS_SMOKE INVALID REMOTE LOADOUT REJECTED
- BCS_SMOKE STALE READY REJECTED
- BCS_SMOKE RESULT / REMATCH REQUEST (iterations 1 and 2)
- BCS_SMOKE SELECTIONS LOCKED (iterations 1–3)
- BCS_SMOKE CONTROL RESET (both peers, iterations 1–4)
- BCS_SMOKE CONTROL APPLIED (both peers, iterations 2–4)
- BCS_SMOKE CONTROL SENDER BOUNDED / CONTROL INVALID REJECTED / CONTROL RPC SPAM BOUNDED / CONTROL EXPIRED
- BCS_SMOKE CONTROL BEFORE LOSS / CONTROL ABANDONED CLEARED / CONTROL REJOIN STALE REJECTED
- BCS_SMOKE HOST REPLAY VERIFIED / GUEST NO REPLAY (iterations 1 and 2)
- BCS_SMOKE GUEST RECOVERABLE
- BCS_SMOKE DISCONNECTED iteration=3
- BCS_SMOKE RECONNECT API SUCCEEDED
- BCS_SMOKE REJOIN READY / REJOIN RUNNING (both peers)
- BCS_SMOKE HOST ABRUPT EXIT
- BCS_SMOKE ORCHESTRATOR HOST DEPARTURE
- BCS_SMOKE HOST LOSS RECOVERED
- BCS_SMOKE RECOVERY ROOM HOSTED
- BCS_SMOKE PASSED recovery
- BCS_SMOKE HOST REPLAY PLAYED (both host IDs) / PASSED replay playback
- BCS_SMOKE ORCHESTRATOR PASSED

For the historical abrupt guest-exit test, start the fresh standalone host with `--bcs-online-qa --bcs-smoke-host ROOM`, capture its SHARE CODE marker, then start the guest with `--bcs-online-qa --bcs-smoke-join REGION@ROOM` and separate `-logFile` paths, without the recovery flag.

The initial Windows4 release run (Temp/QAOnline/Windows4-Initial) created a host in region in, but the unqualified incompatible probe returned GameNotFound (32758) before admission. This was a failed smoke, not evidence of fingerprint enforcement. The region-aware revision compiled all 40 non-Editor sources in release and development configurations (exit 0, zero diagnostics). PowerShell syntax and multiline share-code marker extraction fixtures passed, including rejection of malformed markers. Subsequent Windows4Polished live release run passed all orchestrator checks and exited 0; see TestingReport.md and Temp/QAOnline/Windows4Polished. The revised script explicitly accounts for the expected abrupt host fault and the cloud actor reservation grace period.

The subsequent Windows4Final live release run proved region-qualified hosting and incompatible fingerprint rejection on both peers. Its compatible guest failed before admission with GameIsFull (32765). The orchestrator waits 20 seconds after each rejected probe exits and the host refusal is confirmed (installed PlayerTtl=15000 ms), then allows one fresh guest-process retry after another five seconds. Only the exact terminal pre-admission GameIsFull/32765 smoke failure with exit code 1 qualifies; timeouts, crashes, other failures and any post-admission failures are not retried. The first attempt keeps guest.log; the second uses guest-retry-2.log and a distinct QA data root. All normal successful guest assertions still apply, and the rejected attempt's root must be distinct too. The real failed log and eight negative classification fixtures passed. Windows4Retry completed the recovery after retry but the host exit hung, so the marker-gated explicit termination was introduced; Windows4Verified logs contain both identical results, both peers' round-5 running markers, and successful guest recovery. Those are fourth-pass evidence only. The fifth-pass script requires a fresh release executable with protocol/tactical/replay changes and a new output directory, not a previous Windows4 binary.

**Fifth-pass executed release:** `Builds/Windows5/BeybladeCombatSimulator.exe`, logs `Temp/QAOnline/Windows5`, orchestrator exit 0. Separate catalog and protocol-only probes explicitly refused; compatible guest joined without retry. Both peers matched round 2 (SpinOut, winner 0, 40.171 s, 364.60/0.00 RPM) and round 3 (draw, 60.000 s, 688.92/707.12 RPM). Adversarial input markers, neutral expiry, abandoned-round clearing at 0.279 s, fresh round 5 rejoin/stale rejection, expected host termination and successful guest new-room recovery all passed. The two host records (403 and 601 frames) passed separate actual replay UI playback; guest had no full archive and online granted no SUPI. See TestingReport.md. Re-run only into an unused output directory; no cross-machine/latency or seamless migration claims.

## Observed compile and audit evidence

Initial isolated runtime compile: 33 files, exit 0, no diagnostics. After compatibility/recovery sources appeared: 37 files, exit 0, no diagnostics. A subsequent concurrent edit to OnlineSession introduced this exact diagnostic (37 files, exit 1):

```
Assets\Project\Scripts\Networking\OnlineSession.cs(311,36): error CS1061: 'NetworkRunner' does not contain a definition for 'IsShutdownDeferred' and no accessible extension method 'IsShutdownDeferred' accepting a first argument of type 'NetworkRunner' could be found (are you missing a using directive or an assembly reference?)
```

The networking owner subsequently resolved the API error. Current isolated compilation of all 37 non-Editor sources passes with both real release and development reference/define sets (exit 0, zero diagnostics). The PowerShell orchestrator passes PowerShell parser syntax validation. The updated live smoke is not executed in this handoff: a fresh standalone build is needed and no editor or build commands are authorized.

The latest coordinator snapshot now calls ResetOnlinePresentation when Match is absent, hides the arena/debug view and stops spin audio, suppresses room actions during recovery, and exposes Rejoin previous room when CanReconnect is true. The lead also wired the QA storage paths and disabled QA screen resolution changes.

Fifth-pass validation: isolated Roslyn compilation of 44 current non-Editor sources passes with the real release and development Bee reference/define sets (exit 0, zero diagnostics). PowerShell parser validation passes. The extended fifth-pass live transport and archive-playback assertions still require a fresh Unity-built player; this isolated compilation does not execute Fusion weaving, network RPCs, simulation presentation, or saved playback.

**Windows5UIVerified follow-up:** Same protocol-4 smoke passed on the updated UI/launch release, exit 0. Logs: Temp/QAOnline/Windows5UIVerified. Both peer results matched (40.171 s SpinOut, 60.000 s Draw), guest rejoined a fresh round and recovered from intentional host loss; both host recordings (403/601 frames) played in a separate process. No online rewards or full guest archive. See TestingReport.md for exact build identity and reproduction.

**Windows5FlowVerified follow-up:** Same full orchestrator plus real rebound host J launch and authority-committed displayed charge/pose assertion passed, exit 0. Logs: Temp/QAOnline/Windows5FlowVerified. The guest retains the original launch button path. Look for mandatory in-driver KEYBOARD LAUNCH VERIFIED marker (charge .770045, quality .962556, RPM 1227.534, aim 2.759, tilt 9.003). Both completed results matched, tactical rejection/expiry and fresh-round recovery passed, guest recovered from intentional host loss and both 403/601-frame host records played independently. No online SUPI or full guest archive. Use the exact new executable and unused output directory for reproduction; see TestingReport.md.

## Sixth-pass adversarial extension (source verification)

With the orchestrator-supplied third-peer gate, the compatible guest first enters a random nonexistent room in the advertised region via the real room UI. It requires the GameNotFound-specific status, no session/runner/match or reconnect context, and restored Host room / Join room actions. The same process then edits the correct share code and joins successfully. Both legitimate peers wait in Ready, capturing their round, local slot and player references. A third independently started, isolated compatible client attempts the exact same room via the UI and must receive explicit GameIsFull / 32765, return to a usable lobby and exit 0. Only then does the orchestrator release the pair gate; both original peers must report their unchanged pair/round and execute the existing battle, rematch, signature, control and archive assertions. This is a capacity-refusal test, not evidence of network flooding resistance.

After the intentional host loss, the surviving guest waits 25 seconds for the departed room reservation to expire and invokes the actual Rejoin previous room action. It must fail with a recognized unavailable-room outcome, clean up its runner, preserve the prior qualified code, and expose rejoin/host/join again before hosting and leaving the existing fresh recovery room. A generic failure, successful admission, or timeout of the QA wait itself does not pass. The existing successful same-host rejoin still runs earlier. The new missing-room/retry, third-peer refusal/intact-pair and failed-rejoin markers are mandatory in the orchestrator; it also requires the existing host keyboard-launch and guest launch-button markers.

The new third process has its own log and QA root; the six successful processes plus any bounded failed guest attempt must have distinct roots. The pair-ready wait is bounded at 260 seconds from host admission; the capacity probe gate at 80 seconds from readiness, with a 45-second cleanup wait per failed join and a five-second UI recovery wait. There is no additional launch-timeout round in this revision: the existing strict round progression and two completed archive records are preserved. Prior Windows5FlowVerified artifacts are not rewritten. The new transport cases require a fresh build and unused output directory; isolated compilation and script parsing alone are not live evidence.

## Sixth-pass actual acceptance

The expanded script ran successfully against Builds/Windows6/BeybladeCombatSimulator.exe, output Temp/QAOnline/Windows6, orchestrator exit 0. Both mismatch probes refused; same guest rejected missing room and retried successfully; third peer refused and pair stayed intact; both results matched; guest rejoined a fresh round after transport loss; expected marker-gated host fault injection exit -1; failed rejoin preserved recovery and guest hosted a fresh room. Host archives of 403/601 frames independently played; guest had none, all roles no rewards. Incompatible/protocol/third/guest/playback exit 0. Host/guest same physical machine, real independent Photon clients; no remote-device, controlled impairment, or launch timeout/reset validation. See ../TestingReport.md for exact evidence.

## Seventh-pass launch-timeout extension

The six-role orchestrator now adds a timeout preflight on the original legitimate pair after the third-peer refusal and before the first completed battle. Both clients use Ready; the host alone uses the live LAUNCH button while the guest deliberately withholds its launch. Each client must observe both ready flags, the actual 30-second network deadline, and exactly one committed launch (A=true, B=false). The host additionally reads its tick-committed signature and verifies the guest signature is still default. No timer, tick, phase, or signature is set by QA. The pair, loadout indices/directions/revisions and stadium must stay unchanged; no battle, result, impact, control or nondefault snapshot may appear while waiting.

The driver waits for natural expiry (bounded by launch timeout + 15 seconds from observing Launching). Both clients must see Ready in precisely the next round with both ready/launch/rematch flags, deadline, snapshots, terminal result, impacts and controls cleared. The host checks the captured original TickTimer really expired, both committed signatures and simulation were cleared, and no completed match was retained or dropped. The normal isolated progression/archive check must still pass. Both clients require actual active Ready, selection and Leave room controls, no active launch button, and the timeout notice in the menu body. The UI recovery wait is bounded at five seconds. A separate filesystem gate (30-second wait) prevents either peer from readying the fresh round before both have verified the reset. The orchestrator checks:

- `BCS_SMOKE LAUNCH TIMEOUT ARMED slot=<0|1> round=<old> remaining=<seconds> launchedA=1 launchedB=0`
- `BCS_SMOKE LAUNCH TIMEOUT RESET slot=<0|1> round=<old+1> previous=<old> waited=<seconds>`
- `BCS_SMOKE LAUNCH TIMEOUT NEGATIVES slot=<0|1> round=<old+1> previous=<old>` (both reject wrong-direction and out-of-phase local launches; host rejects duplicate after commitment, guest injects invalid/old-round launch RPCs, then stale ready revision and old launch after reset)
- `BCS_SMOKE LAUNCH TIMEOUT UI READY slot=<0|1> round=<old+1>`
- Existing `BCS_SMOKE RUNNING iteration=1 round=<old+1>` on both peers; abandonment remains exactly two rounds later.

The original pair then runs the unchanged two completed matches, keyboard/pointer signature assertions, tactical controls, rematches, transport loss/rejoin, host departure, failed rejoin and replay playback. The timed-out round is not counted as a match or archive. Round numbers advance by one relative to the previous six-role run; exact relative progression remains mandatory. No additional process or wire/protocol change is needed by this QA extension. Use the actual new release executable and an unused output directory. Source compilation and PowerShell parser validation are not live timeout evidence; the new preflight must pass on the fresh build.

## Eighth-pass voluntary launch departure (source extension)

The additional preflight runs after the seventh-pass timeout reset (and both timeout UI-ready markers), before the two original completed battles. Both legitimate clients select left spin via the real lobby controls, wait for authoritative replication, and click Ready. The host submits a real LAUNCH button action; the guest does not submit a launch. Each process requires the same original player references and round, both ready flags, exactly A committed/B uncommitted, an active launch deadline, and empty battle snapshots, controls, impacts and results. The host reads its committed signature and the default guest signature; the guest confirms its launch remains available. The orchestrator waits for both armed markers before opening a separate departure gate.

The guest uses the actual Escape key while Launching, with more than five seconds still remaining. The active launch screen has no Leave room button; Escape reaches the production main-menu path, which invokes graceful LeaveAsync. The guest must return to the actual main menu, fully release runner/match/session, report Offline, clear both retained room identifiers and have no reconnect option. The original host must observe same-round Disconnected (not timeout-reset Ready), absent guest, cleared launch/ready/rematch flags, timer, snapshots, impacts, controls and no result, simulation or retained completion. Its original selection and room remain intact, and the actual abandoned-room lobby must expose Copy room code and Leave room. No rewards or archive may be created. Only after both departure markers does the orchestrator wait a 20-second actor-reservation grace and permit fresh admission. The guest returns through Multiplayer, enters the original qualified share code and clicks Join room, not Rejoin previous room; it must acquire a new runner. There is no extra process or new wire field. PlayerRef reuse is permitted; the test does not claim a new physical device or identity.

The host additionally checks the captured original deadline has not expired when it observes abandonment, and that both committed signatures and pending launch requests have cleared immediately (the eighth-pass networking owner clears round requests on departure). Both peers then require exactly the next round in Ready, clean flags/snapshots/deadline/control/result, preserved host loadout and revisions, stock guest loadout (right spin, not the previous left spin), and guest loadout revision incremented exactly once. The host checks both committed signatures and simulation are clear, with no completion retained/dropped. Both actual Ready/selection/Leave controls must return. A final gate releases the original match sequence only after both peers report ready. The host's captured round advances by one beyond the seventh-pass timeout reset; the first completed battle must use that new round, with iteration-3 abandonment exactly two rounds later. Subsequent original selection checks still restore the historical battle configurations.

Mandatory additional markers (alongside all seventh-pass markers):

- `BCS_SMOKE LAUNCH LEAVE ARMED slot=<0|1> round=<timeout-reset> remaining=<seconds> launchedA=1 launchedB=0`
- `BCS_SMOKE LAUNCH LEAVE CLEAN slot=1 round=<timeout-reset> code=<share-code>`
- `BCS_SMOKE LAUNCH LEAVE HOST RESET slot=0 round=<timeout-reset> code=<share-code>`
- `BCS_SMOKE LAUNCH LEAVE FRESH JOIN slot=1 previous=<timeout-reset> code=<share-code>`
- `BCS_SMOKE LAUNCH LEAVE REJOIN READY slot=<0|1> round=<timeout-reset+1> previous=<timeout-reset>`
- `BCS_SMOKE LAUNCH LEAVE UI READY slot=<0|1> round=<timeout-reset+1>`

All waits are bounded (15 seconds for selection/ready transitions, five seconds for host launch UI, eight seconds for replicated submission, ten seconds for armed gate, 30/35 seconds for guest cleanup/host departure, 60 seconds for admission gate and fresh Ready, 40 seconds for explicit fresh join, 30 seconds for final ready gate). The existing initial GameIsFull retry classifier and shutdown, recovery, archive and isolation gates are unchanged; a failure during the new explicit Join is not retried or misclassified as initial admission. Seventh-pass Windows7ContextVerified artifacts remain untouched. This is source-only work; no editor, native build or live execution was performed for this eighth-pass extension. A fresh player run is required to establish actual behavior.

## Corrected seventh-pass accepted cloud run

Run from project root:
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-OnlineRecoverySmoke.ps1 -PlayerExe Builds/Windows7ContextVerified/BeybladeCombatSimulator.exe -OutputDir Temp/QAOnline/Windows7ContextVerified
```
Use a new output directory for each repetition. Actual accepted run returned ORCHESTRATOR PASSED and exit 0, room asia@BCS-20d6e91d293c, assembly D0698EE66AACC80AE8EC4E786ED360FA3CBEEAA4A9FF3639646608D817098C41 (also passed full graphical QA). Both peers report round 2 ARMED with only A launched, natural reset round 3 waited 29.984/29.986s, negatives and UI READY, then genuine Running. Results equal 40.171 s SpinOut / 60.000 s Draw, round 5 abandonment, fresh round 6 rejoin, expected forced host departure exit -1 after marker, failed rejoin usable and new room, two host archives played by separate process. All prior markers and strict cross-peer gates passed. Same machine independent real cloud clients, no cross-machine or impairment claim. Retain all role logs and gate files. See ../TestingReport.md.


## Eighth integrated pass - final accepted release

FINAL eighth-pass actual live acceptance: exact Windows8 assembly 51C9324E44B6159094DA34125E749769359929805FF6675847C56322ECEFFDB5, orchestrator exit0 and PASSED, after graphical offline exit0. Room asia@BCS-9b94c6b874c7. Natural timeout round2->3 waited29.989/29.987s; all negatives/UI-ready. Voluntary launch leave round3: armed host/guest remaining29.094/29.063s, guest CLEAN, host RESET, fresh same-room Join with exact next Ready round4 and both UI READY; real Running round4. Equal results SpinOut40.171s, Draw60.000s in rounds4/5. Running abandonment round6 elapsed.375, fresh round7, stale rejection, intentional marker-gated forced host exit -1, guest recoverable old-room failure and fresh hosted room, guest recovery pass and replay playback pass. All five normal roles Wait-Exit0, six distinct roots. Two host records c7e146ee73994575864bb6aa71444b70/403 and b01ddd022c7a44aea33b4d5c3950f1d4/601, independently verified checksums and byte-identical playback copies, guest no archive, no online reward. Evidence Documentation/QA/Evidence/Windows8/Online, OnlineOrchestrator.log, OnlineExit.txt, OnlineDiskValidation.json. Reproduce with powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-OnlineRecoverySmoke.ps1 -PlayerExe Builds/Windows8/BeybladeCombatSimulator.exe -OutputDir Temp/QAOnline/Windows8-repro (unused output dir; no offline player active). Then powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Validate-EighthOnlineEvidence.ps1 -LogDir Temp/QAOnline/Windows8-repro. Validator read-only; existing orchestrator remains actual exit/transition gate. No separate physical hardware, imposed impairment, host migration or TTL guarantee.

## Ninth integrated pass — Prestige extension

After both graphical visual checks and full offline QA have exited, run the real six-role Photon smoke on the same refined assembly, using a fresh output directory. The expanded-catalog gate is mandatory for ninth-pass evidence:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-OnlineRecoverySmoke.ps1 -PlayerExe Builds/Windows9PrestigeRefined/BeybladeCombatSimulator.exe -OutputDir Temp/QAOnline/Windows9PrestigeRefined-repro -RequirePrestige
# After exit 0 and ORCHESTRATOR PASSED:
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Validate-PrestigeOnlineEvidence.ps1 -LogDir Temp/QAOnline/Windows9PrestigeRefined-repro
```

The varied second actual match requires host Solaris/Anchor/Needle/Right and guest Frostbite/Feather/Ball/Left, Bank stadium. These are two new paid offline blade identities available without offline ownership or transaction in online equal-access selection. Both peers must emit the exact `BCS_SMOKE EXPANDED EQUAL ACCESS slot=<0|1> round=<id> blade=<id>` markers, match the authoritative selections, retain them at rematch, and produce matching results. Independent playback must retain the new IDs in the second host archive. The independent Prestige validator preserves the eighth-pass checks and adds strict exact marker, selection, archive, isolated-role and no-offline-ownership checks; it is not a substitute for actual orchestrator exit 0. The protocol remains 4 but full catalog digest changes to `21131dbe4f71c6c1441cf8947f6a258c845d249a8d7785a820b9f03039ca6a6f`. Catalog mismatch must be refused. Use exact assembly `20227BEC77E5BC839242F6F0D272D54B836295995118859A6CE6319AADD21519` for the refined candidate. Live results are recorded in TestingReport.md only after execution.


## Final refined live result

The mandatory -RequirePrestige run passed on Windows9PrestigeRefined in fresh room asia@BCS-723004743b1f, orchestrator exit 0; independent Prestige validator PASS. Initial DNS failure was retained separately and resolved before retry without changes to source/configuration. Actual equal Solaris/Frostbite round 5 selection, recovery stages and playback all verified; see ../TestingReport.md and Evidence/Windows9PrestigeRefined/OnlineRetry1.validation.json. Use a fresh output directory for reproduction.


## Tenth-pass final Career acceptance

Tenth-pass actual final assembly cloud PASS, RefinedOnlineExitVerified, orchestrator exit 0 and six distinct roles independent PASS. Two actual peer-agreed results: SpinOut slot0 40.171s and Draw 60s; second verifies unowned equal-access equipment. Catalog/protocol mismatch, third peer, malformed/stale requests, launch timeout, departure, rematch, recovery and host loss passed; host-only archives, no local rewards, no guest archive. Earlier refined run had all markers/validator PASS but no captured process exit and remains incomplete; corrected wrapper obtained actual exit0. See Evidence/Windows10Career/Acceptance.md.

