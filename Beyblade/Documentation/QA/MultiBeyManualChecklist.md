# Multi-Bey manual verification

Use the exact candidate executable on Windows. Preserve logs, screenshots, and profile copies in a new evidence directory; never reuse a historical release evidence folder. Record executable/managed assembly hashes, build GUID, resolution, VFX tier, GPU, CPU, graphics API, vsync and frame cap. Use a separate supported QA profile root or a backed-up test profile; do not erase a player's existing profile.

## Offline and visual

- [ ] Fresh Normal setup defaults to 4. Cycle every supported count 2–8, checking that every arena either supports that count or explains a cap. Launch 2, 4 and 8, let each finish naturally, check unique slots, remaining count, final placements, local reward only once, rematch and next arena.
- [ ] On each count compare HUD panels with actual telemetry (RPM in four digits, stability/stress, local highlight). Toggle F3 and inspect per-top decay, impulse and time-alive; eliminate local player and keep spectating until the actual finish. Check keyboard navigation, high contrast, reduced motion and 1000×600/1920×1080.
- [ ] Observe all alive tops in automatic camera; toggle local-follow then return; verify no invisible survivors and no departed/eliminated bodies receiving steering. On full 8-top collisions verify visuals distinguish wall, top contact, burst and ring-out, and hit-stop/shake do not corrupt simulation time.
- [ ] Run a high-quality Attack and Stamina launch on the same venue (record actual initial RPM), compare clean vs glancing hit, reciprocal knockback, RPM change and stability dip. Listen for impact variation. Confirm sustained steering for 30 simulation seconds consumes measured energy without an immediate forced spin-out in a no-contact control trial.
- [ ] Run Career standard 4-player and later 8-player rounds, verify placement reward breakdown and actual progression. Reload an old profile copy; confirm balance, ownership, processed IDs and archived replay unchanged until a legitimate result; retry/reopen result and verify no duplicate grant. Validate replays and profile checksum using existing archival checks where compatible.
- [ ] Run existing Practice/Lab (old preset reload, new default RPM, deterministic step/pin), all difficulty paths, shop, accessibility, VFX testbed and old 1v1 replay regressions. Do not replace real launch or result with injected outcomes.

## Independent online 2/4/8 players

Use independent accounts/clients supported by the existing Fusion flow and isolate each profile. Reuse the normal menu or extend the existing smoke orchestrator for genuine multi-client roles. Match exact build/protocol/catalog; preserve individual logs. Repeat for room maxima 2, 4, 8, launching actual connected clients; bots are not evidence of independent client replication.

- [ ] Host selects room maximum; default 4. Verify room code copy, join, names, ready indicators, empty slots, waiting state with only host, full-room refusal and incompatible-client refusal. Confirm the host can start with any count at least two, including a partially filled 8-slot room.
- [ ] Launch all admitted slots; verify clients agree on slot identities, initial RPM, elapsed time, position/velocity, stability, stress, and elimination state from authority. Compare snapshots at matching authoritative ticks rather than wall-clock frames. Verify only host can start and other clients cannot fabricate hit results.
- [ ] Play to completion (or intentionally disconnect one non-host mid-battle); all survivors continue, departed slot eliminates according to policy, final placements and winner agree on every connected client. Try reconnect and verify defined admission/recovery behavior; host departure must follow defined recovery or cancellation contract.
- [ ] Return to lobby, next arena, and rematch with changed membership. Verify no unauthorized SUPI/ownership changes, no guest-trusted replay writes, no stale launch/control acceptance, and no session left running after cleanup.
- [ ] For each count retain launch, live, elimination, and result evidence from host and at least one guest. Record actual connected count, region, protocol, catalog fingerprint, connection/recovery errors and terminal outcome; if any case was not executed, mark it pending.

## Performance comparison

Run 2/4/8 live presentations with the same venue, resolution, VFX quality, hardware, graphics API, frame cap and capture policy. Avoid concurrent processes and profile after loading; collect at least 30 seconds where viable and report actual sample duration/frames. Keep early finishes as separate outcomes instead of extending them artificially. At 1080p High, use mean frame ms/FPS and p95 frame ms; a useful local 60 FPS target is p95 ≤16.67 ms (not a universal hardware guarantee). Record measured physics substeps, mean µs/substep, peak call ms, GC allocations or recorder unavailable, and visible behavior under the maximum number of bodies. Repeat at 1000×600 for layout/capture parity. The historical Phase 8 two-body data is a separate reference with different match conditions; compare the candidate 2/4/8 directly.

## Reproduce automated verification on the final player

From the Unity project root in PowerShell, use a new output directory per invocation. The following commands exercise the real built player, not synthetic completion flags:

```powershell
$player = 'Builds/WindowsMultiBeyFinal2/BeybladeCombatSimulator.exe'
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-CareerStandalone.ps1 -PlayerExe $player -OutputDir docs/multi-bey/QA/Repeat1920 -Mode multi-bey -Resolution 1920x1080
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-CareerStandalone.ps1 -PlayerExe $player -OutputDir docs/multi-bey/QA/Repeat1000 -Mode multi-bey -Resolution 1000x600
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-IndexedOnlineSmoke.ps1 -PlayerExe $player -OutputDir docs/multi-bey/QA/RepeatIndexed -IncludeDeparture
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-IndexedOnlineSmoke.ps1 -PlayerExe $player -OutputDir docs/multi-bey/QA/RepeatPartial -PartialOnly
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Invoke-OnlineRecoverySmoke.ps1 -PlayerExe $player -OutputDir docs/multi-bey/QA/RepeatRecovery -RequirePrestige
```

Run graphical scenarios sequentially, with the foreground player focused for keyboard checks. For a controlled performance comparison do not run native tests or headless clients concurrently. Use actual terminal markers, exit codes, per-peer logs, screenshot inspection and archive/profile audit; see `docs/acceptance-report.md` for candidate-specific results. Automated contact/audio tests do not replace a person's subjective assessment of impact feel or listening to sounds.

Final1 supplied the graphical and live-network evidence; Final2 contains identical production gameplay code with a QA-only authoritative replay comparison correction. To reproduce only the affected playback stage of the retained recovery run on the original machine, use a fresh output directory and the actual retained host archive ID (do not fabricate an archive or substitute a different match):

```powershell
$player = (Resolve-Path 'Builds/WindowsMultiBeyFinal2/BeybladeCombatSimulator.exe').Path
$out = Join-Path (Get-Location) 'docs/multi-bey/QA/RepeatRetainedPlayback'
New-Item -ItemType Directory -Path $out -ErrorAction Stop | Out-Null
$proc = Start-Process -FilePath $player -ArgumentList @('-batchmode','-nographics','-logFile',('"'+(Join-Path $out 'Player.log')+'"'),'--bcs-online-qa','--bcs-smoke-replay','08445e75ea8b45569bd55080613a690b') -WorkingDirectory (Split-Path $player) -PassThru -Wait
$proc.ExitCode | Set-Content (Join-Path $out 'Exit.txt')
if ($proc.ExitCode -ne 0) { throw "Playback failed: $($proc.ExitCode)" }
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Validate-MultiBeyRecoveryEvidence.ps1 -EvidenceDir docs/multi-bey/QA/Final1Recovery -ReplayLog (Join-Path $out 'Player.log') -ReplayExitFile (Join-Path $out 'Exit.txt')
```

This read-only evidence validator does not relabel the original failed orchestrator; a fresh full recovery invocation on Final2 also passed (see `Final2Recovery`); use the preceding command to reproduce it in a new directory. Manual checks above remain a checklist for a human session, not claims of completed human playtesting.

To reconcile the retained release evidence on the original workstation without launching Unity or the network scenarios:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Documentation/QA/Validate-MultiBeyReleaseEvidence.ps1
```

The script requires the retained builds, Git history, QA evidence and isolated save/replay roots. It fails on inconsistent evidence and emits JSON only after its checks succeed. It does not replace a fresh test run after runtime changes, human playtesting or independent-device testing.
