param(
    [Parameter(Mandatory=$true)][string]$PlayerExe,
    [string]$OutputDir,
    [string]$Room = ('BCS-' + [Guid]::NewGuid().ToString('N').Substring(0,12)),
    [switch]$RequirePrestige
)
$ErrorActionPreference = 'Stop'
$PlayerExe = (Resolve-Path -LiteralPath $PlayerExe).Path
if ($Room -notmatch '^[A-Za-z0-9_-]{1,31}$') { throw 'Room must contain 1-31 ASCII letters, digits, dashes or underscores.' }
if (!$OutputDir) { $OutputDir = Join-Path $PSScriptRoot "../../Temp/QAOnline/$Room" }
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
$OutputDir = (Resolve-Path -LiteralPath $OutputDir).Path
$children = @()
function Start-Player([string]$Role, [string[]]$Extra) {
    $log = Join-Path $OutputDir "$Role.log"
    if (Test-Path -LiteralPath $log) { throw "Log already exists: $log. Use a fresh output directory." }
    $argList = @('-batchmode','-nographics','-logFile',('"' + $log + '"'),'--bcs-online-qa') + $Extra
    $proc = Start-Process -FilePath $PlayerExe -ArgumentList $argList -WorkingDirectory (Split-Path $PlayerExe) -WindowStyle Hidden -PassThru
    $entry = [pscustomobject]@{ Role=$Role; Process=$proc; Log=$log }
    $script:children += $entry
    Write-Host "Started $Role PID=$($proc.Id) log=$log"
    return $entry
}
function Read-Log($entry) {
    if (Test-Path -LiteralPath $entry.Log) {
        try { return [string](Get-Content -LiteralPath $entry.Log -Raw -ErrorAction Stop) }
        catch [System.IO.IOException] { return '' }
    }
    return ''
}
function Wait-Marker($entry, [string]$Pattern, [int]$Timeout = 100) {
    $until = [DateTime]::UtcNow.AddSeconds($Timeout)
    do {
        $content = Read-Log $entry
        if ($content -match 'BCS_SMOKE FAILED[^\r\n]*') { throw "$($entry.Role): $($Matches[0])" }
        $found = [regex]::Match($content, $Pattern)
        if ($found.Success) { Write-Host "$($entry.Role): $($found.Value)"; return $found }
        $entry.Process.Refresh()
        if ($entry.Process.HasExited) { throw "$($entry.Role) exited before marker $Pattern (code $($entry.Process.ExitCode)); see $($entry.Log)" }
        Start-Sleep -Milliseconds 200
    } while ([DateTime]::UtcNow -lt $until)
    throw "$($entry.Role) timed out waiting for $Pattern; see $($entry.Log)"
}
function Wait-Exit($entry, [int]$Timeout = 20) {
    if (!$entry.Process.WaitForExit($Timeout * 1000)) { throw "$($entry.Role) did not exit" }
    if ($entry.Process.ExitCode -ne 0) { throw "$($entry.Role) exited $($entry.Process.ExitCode); see $($entry.Log)" }
    $content = Read-Log $entry
    if ($content -match 'BCS_SMOKE FAILED[^\r\n]*') { throw "$($entry.Role): $($Matches[0])" }
}
function Test-TransientFull([string]$Content, [int]$ExitCode) {
    # Only a terminal, pre-admission GameIsFull failure is eligible. Do not
    # retry any timeout, crash, compatibility failure or failed match assertion.
    if ($ExitCode -ne 1 -or $Content -match 'BCS_SMOKE CONNECTED|BCS_SMOKE SHARE CODE|BCS_SMOKE RUNNING') {
        return $false
    }
    $failures = [regex]::Matches($Content, '(?m)^BCS_SMOKE FAILED[^\r\n]*')
    return ($failures.Count -eq 1 -and
        $failures[0].Value -cmatch '^BCS_SMOKE FAILED Connect: Room failed: GameIsFull Game full \(ErrorCode: 32765\)$')
}
function Assert-HostAlive($entry) {
    $entry.Process.Refresh()
    $content = Read-Log $entry
    if ($content -match 'BCS_SMOKE FAILED[^\r\n]*') { throw "Host: $($Matches[0])" }
    if ($entry.Process.HasExited) { throw "Host exited prematurely ($($entry.Process.ExitCode)); see $($entry.Log)" }
}
function Assert-ExpectedHostDeparture([string]$Content, [int]$Round) {
    if ($Content -match 'BCS_SMOKE FAILED[^\r\n]*') { throw "Host: $($Matches[0])" }
    $running = [regex]::Match($Content, "(?m)^BCS_SMOKE REJOIN RUNNING slot=0 round=$Round elapsed=\d+[.,]\d+\r?$")
    $departure = [regex]::Match($Content, "(?m)^BCS_SMOKE HOST ABRUPT EXIT round=$Round\r?$")
    $rewardChecks = [regex]::Matches($Content, '(?m)^BCS_SMOKE NO LOCAL REWARDS\r?$')
    if (!$running.Success -or !$departure.Success -or $running.Index -ge $departure.Index -or
        $rewardChecks.Count -eq 0 -or $rewardChecks[$rewardChecks.Count - 1].Index -le $departure.Index) {
        throw "Host missing ordered fresh-round running, abrupt exit, and final no-rewards evidence for round $Round"
    }
}
function Complete-ExpectedHostDeparture($entry, [int]$Round) {
    if ($entry.Role -cne 'host' -or !($script:children | Where-Object {
        [object]::ReferenceEquals($_, $entry)
    })) { throw 'Refusing to terminate a process not owned by this smoke run as host' }
    # The driver logs its final reward check AFTER HOST ABRUPT EXIT and before
    # Environment.Exit(0). Require it before the orchestrator may kill anything.
    $null = Wait-Marker $entry "(?ms)^BCS_SMOKE HOST ABRUPT EXIT round=$Round\r?$.*?^BCS_SMOKE NO LOCAL REWARDS\r?$" 10
    Assert-ExpectedHostDeparture (Read-Log $entry) $Round
    $forced = $false
    if (!$entry.Process.WaitForExit(2000)) {
        Assert-ExpectedHostDeparture (Read-Log $entry) $Round
        $entry.Process.Refresh()
        if (!$entry.Process.HasExited) {
            try {
                $entry.Process.Kill()
                $forced = $true
            }
            catch {
                # A natural exit may race Kill; it still must be exit 0 below.
                $entry.Process.Refresh()
                if (!$entry.Process.HasExited) { throw }
            }
            if (!$entry.Process.WaitForExit(5000)) { throw 'Owned host did not terminate after expected abrupt-exit request' }
        }
    }
    Assert-ExpectedHostDeparture (Read-Log $entry) $Round
    if (!$forced -and $entry.Process.ExitCode -ne 0) {
        throw "Host exited unexpectedly with code $($entry.Process.ExitCode); see $($entry.Log)"
    }
    $mode = if ($forced) { 'orchestrator-forced' } else { 'self-exit' }
    Write-Host "BCS_SMOKE ORCHESTRATOR HOST DEPARTURE mode=$mode round=$Round exit=$($entry.Process.ExitCode) log=$($entry.Log)"
}
try {
    $adversarialGate = Join-Path $OutputDir 'third-peer-confirmed'
    if (Test-Path -LiteralPath $adversarialGate) { throw "Stale third-peer gate: $adversarialGate" }
    $launchResetGate = "$adversarialGate.launch-reset"
    if (Test-Path -LiteralPath $launchResetGate) { throw "Stale launch-reset gate: $launchResetGate" }
    $launchLeaveBase = "$adversarialGate.launch-leave"
    foreach ($suffix in @('armed','join','ready')) {
        if (Test-Path -LiteralPath "$launchLeaveBase.$suffix") { throw "Stale launch-leave gate: $launchLeaveBase.$suffix" }
    }
    $quotedAdversarialGate = '"' + $adversarialGate + '"'
    $hostPlayer = Start-Player 'host' @('--bcs-smoke-host',$Room,'--bcs-smoke-recovery','--bcs-smoke-adversarial-gate',$quotedAdversarialGate)
    $null = Wait-Marker $hostPlayer 'BCS_SMOKE CONNECTED host' 60
    $advertised = Wait-Marker $hostPlayer '(?m)^BCS_SMOKE SHARE CODE code=([a-z][a-z0-9]{0,14}@[A-Za-z0-9_-]{1,40}) room=([A-Za-z0-9_-]{1,40})\r?$' 15
    $shareCode = $advertised.Groups[1].Value
    if ($advertised.Groups[2].Value -cne $Room -or $shareCode.Split('@')[1] -cne $Room) {
        throw 'Host share code does not match requested raw room'
    }
    $escapedShareCode = [regex]::Escape($shareCode)
    $escapedRoom = [regex]::Escape($Room)
    $probe = Start-Player 'incompatible' @('--bcs-smoke-incompatible',$shareCode)
    $null = Wait-Marker $probe "(?m)^BCS_SMOKE PROBE SHARE CODE code=$escapedShareCode\r?$" 30
    $null = Wait-Marker $probe 'BCS_SMOKE INCOMPATIBLE REJECTED[^\r\n]*' 60
    Wait-Exit $probe
    $null = Wait-Marker $hostPlayer 'Online compatibility: refused missing or mismatched catalog/protocol connection token' 10
    # Photon may temporarily retain the rejected actor in its two-player room.
    # Installed Fusion PlayerTtl=15000 ms; allow five seconds of margin.
    Start-Sleep -Seconds 20
    Assert-HostAlive $hostPlayer
    $protocol = Start-Player 'protocol' @('--bcs-smoke-protocol',$shareCode)
    $null = Wait-Marker $protocol '(?m)^BCS_SMOKE PROTOCOL ALTERED current=\d+ probe=\d+ catalog=[a-f0-9]{64}\r?$' 30
    $null = Wait-Marker $protocol "(?m)^BCS_SMOKE PROBE SHARE CODE code=$escapedShareCode\r?$" 30
    $null = Wait-Marker $protocol '(?m)^BCS_SMOKE PROTOCOL REJECTED reason=(ConnectionRefused|IncompatibleConfiguration)\r?$' 60
    Wait-Exit $protocol
    $refusal = 'Online compatibility: refused missing or mismatched catalog/protocol connection token'
    $null = Wait-Marker $hostPlayer "(?s)$refusal.*?$refusal" 10
    Start-Sleep -Seconds 20
    Assert-HostAlive $hostPlayer
    $gate = Join-Path $OutputDir 'host-abandonment-confirmed'
    if (Test-Path -LiteralPath $gate) { throw "Stale reconnect gate: $gate" }
    $guestArgs = @('--bcs-smoke-join',$shareCode,'--bcs-smoke-recovery','--bcs-smoke-reconnect-gate',('"' + $gate + '"'),'--bcs-smoke-adversarial-gate',$quotedAdversarialGate)
    $guest = $null
    $failedGuests = @()
    # Two total attempts, with a bounded missing-room check before each join.
    # The host has a separate bounded pair-ready/third-peer gate watchdog.
    for ($attempt = 1; $attempt -le 2; $attempt++) {
        Assert-HostAlive $hostPlayer
        $role = if ($attempt -eq 1) { 'guest' } else { "guest-retry-$attempt" }
        $guest = Start-Player $role $guestArgs
        try {
            $null = Wait-Marker $guest "(?m)^BCS_SMOKE SHARE CODE code=$escapedShareCode room=$escapedRoom\r?$" 110
            break
        }
        catch {
            $joinError = $_
            $content = Read-Log $guest
            # Never turn a generic wait timeout into a retry.
            if ($content -notmatch '(?m)^BCS_SMOKE FAILED Connect: Room failed: GameIsFull Game full \(ErrorCode: 32765\)\r?$') { throw $joinError }
            if (!$guest.Process.WaitForExit(10000)) { throw $joinError }
            if (!(Test-TransientFull (Read-Log $guest) $guest.Process.ExitCode)) { throw $joinError }
            if ($attempt -ge 2) { throw "Guest still full after $attempt attempts; see $($guest.Log). Original failure: $joinError" }
            $failedGuests += $guest
            Write-Host "BCS_SMOKE ORCHESTRATOR RETRY guest attempt=$($attempt + 1) reason=GameIsFull/32765 previousLog=$($guest.Log)"
            Start-Sleep -Seconds 5
        }
    }
    $null = Wait-Marker $guest "(?m)^BCS_SMOKE MISSING ROOM RETRY SUCCEEDED code=$escapedShareCode\r?$" 15
    $pair = Wait-Marker $hostPlayer '(?m)^BCS_SMOKE THIRD PEER GATE READY slot=0 round=(\d+)\r?$' 20
    $pairRound = $pair.Groups[1].Value
    $null = Wait-Marker $guest "(?m)^BCS_SMOKE THIRD PEER GATE READY slot=1 round=$pairRound\r?$" 20
    $third = Start-Player 'third' @('--bcs-smoke-third',$shareCode)
    $null = Wait-Marker $third "(?m)^BCS_SMOKE THIRD PEER REFUSED code=$escapedShareCode\r?$" 65
    Wait-Exit $third
    New-Item -ItemType File -Path $adversarialGate | Out-Null
    $null = Wait-Marker $hostPlayer "(?m)^BCS_SMOKE THIRD PEER PAIR INTACT slot=0 round=$pairRound\r?$" 15
    $null = Wait-Marker $guest "(?m)^BCS_SMOKE THIRD PEER PAIR INTACT slot=1 round=$pairRound\r?$" 15
    $resetRound = [int]$pairRound + 1
    foreach ($peer in @($hostPlayer,$guest)) {
        $slot = if ($peer.Role -eq 'host') { 0 } else { 1 }
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE LAUNCH TIMEOUT ARMED slot=$slot round=$pairRound remaining=\d+[.,]\d+ launchedA=1 launchedB=0\r?$" 25
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE LAUNCH TIMEOUT RESET slot=$slot round=$resetRound previous=$pairRound waited=\d+[.,]\d+\r?$" 50
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE LAUNCH TIMEOUT NEGATIVES slot=$slot round=$resetRound previous=$pairRound\r?$" 10
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE LAUNCH TIMEOUT UI READY slot=$slot round=$resetRound\r?$" 10
    }
    New-Item -ItemType File -Path $launchResetGate | Out-Null
    # Both clients must see one real committed launch before the guest's ESC.
    foreach ($peer in @($hostPlayer,$guest)) {
        $slot = if ($peer.Role -eq 'host') { 0 } else { 1 }
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE LAUNCH LEAVE ARMED slot=$slot round=$resetRound remaining=\d+[.,]\d+ launchedA=1 launchedB=0\r?$" 45
    }
    New-Item -ItemType File -Path "$launchLeaveBase.armed" | Out-Null
    $null = Wait-Marker $guest "(?m)^BCS_SMOKE LAUNCH LEAVE CLEAN slot=1 round=$resetRound code=$escapedShareCode\r?$" 40
    $null = Wait-Marker $hostPlayer "(?m)^BCS_SMOKE LAUNCH LEAVE HOST RESET slot=0 round=$resetRound code=$escapedShareCode\r?$" 40
    # Keep the original host alive; allow the departed actor's cloud reservation
    # to expire before a fresh Join, without hiding any genuine admission failure.
    Start-Sleep -Seconds 20
    Assert-HostAlive $hostPlayer
    New-Item -ItemType File -Path "$launchLeaveBase.join" | Out-Null
    $null = Wait-Marker $guest "(?m)^BCS_SMOKE LAUNCH LEAVE FRESH JOIN slot=1 previous=$resetRound code=$escapedShareCode\r?$" 60
    # Launch departure resets to a waiting lobby; the fresh join starts another round.
    $battleRound = $resetRound + 2
    foreach ($peer in @($hostPlayer,$guest)) {
        $slot = if ($peer.Role -eq 'host') { 0 } else { 1 }
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE LAUNCH LEAVE REJOIN READY slot=$slot round=$battleRound previous=$resetRound\r?$" 30
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE LAUNCH LEAVE UI READY slot=$slot round=$battleRound\r?$" 10
    }
    New-Item -ItemType File -Path "$launchLeaveBase.ready" | Out-Null
    foreach ($peer in @($hostPlayer,$guest)) {
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE RUNNING iteration=1 round=$battleRound\r?$" 60
    }
    # Two complete long battles can run up to 300 simulation seconds apiece.
    $null = Wait-Marker $guest 'BCS_SMOKE GUEST RECOVERABLE[^\r\n]*' 750
    $abandoned = Wait-Marker $hostPlayer '(?m)^BCS_SMOKE DISCONNECTED iteration=3 round=(\d+) elapsed=\d+[.,]\d+ winner=0 reason=Disconnect\r?$' 80
    $round = $abandoned.Groups[1].Value
    if ([int]$round -ne ($battleRound + 2)) { throw 'Unexpected round progression after launch timeout and voluntary leave' }
    $fresh = [int]$round + 1
    New-Item -ItemType File -Path $gate | Out-Null
    $null = Wait-Marker $guest "(?m)^BCS_SMOKE RECONNECT API SUCCEEDED room=$escapedRoom code=$escapedShareCode\r?$" 60
    $null = Wait-Marker $hostPlayer "(?m)^BCS_SMOKE HOST ABRUPT EXIT round=$fresh\r?$" 100
    $null = Wait-Marker $guest "(?m)^BCS_SMOKE REJOIN RUNNING slot=1 round=$fresh elapsed=\d+[.,]\d+\r?$" 15
    Complete-ExpectedHostDeparture $hostPlayer $fresh
    $null = Wait-Marker $guest "(?m)^BCS_SMOKE REJOIN FAILURE RECOVERABLE code=$escapedShareCode\r?$" 145
    $null = Wait-Marker $guest 'BCS_SMOKE PASSED recovery' 80
    Wait-Exit $guest

    # After the host's intentional abrupt departure, a separate isolated
    # process opens copies of the host's actual disk recordings via the UI.
    $hostRoot = [regex]::Match((Read-Log $hostPlayer), '(?m)^BCS_SMOKE ISOLATED root=[^\r\n]*[\\/]OnlineQA[\\/]([a-f0-9]{32})\r?$')
    if (!$hostRoot.Success) { throw 'Missing canonical host QA run ID for playback' }
    $playback = Start-Player 'replay' @('--bcs-smoke-replay',$hostRoot.Groups[1].Value)
    $null = Wait-Marker $playback '(?m)^BCS_SMOKE PASSED replay playback\r?$' 120
    Wait-Exit $playback

    $isolatedRoots = @()
    foreach ($peer in @($hostPlayer,$probe,$protocol,$guest,$third,$playback)) {
        $content = Read-Log $peer
        $isolation = [regex]::Match($content,'BCS_SMOKE ISOLATED root=([^\r\n]+)')
        if (!$isolation.Success -or $content -notmatch 'BCS_SMOKE NO LOCAL REWARDS') {
            throw "$($peer.Role): missing isolation or no-rewards assertion"
        }
        $isolatedRoots += $isolation.Groups[1].Value.Trim()
    }
    foreach ($peer in $failedGuests) {
        $isolation = [regex]::Match((Read-Log $peer),'BCS_SMOKE ISOLATED root=([^\r\n]+)')
        if (!$isolation.Success) { throw "$($peer.Role): missing isolation assertion" }
        $isolatedRoots += $isolation.Groups[1].Value.Trim()
    }
    if (@($isolatedRoots | Select-Object -Unique).Count -ne (6 + $failedGuests.Count)) { throw 'QA processes shared a data root' }

    # Assert the historical assertions and the new cross-peer markers survived.
    foreach ($peer in @($hostPlayer,$guest)) {
        $content = Read-Log $peer
        foreach ($marker in @('UI ROOM ENTERED','UI CUSTOMIZED','UI LAUNCH','UI CLICK Ready','UI CLICK Request rematch')) {
            if ($content -notmatch "BCS_SMOKE $marker") { throw "$($peer.Role): missing $marker" }
        }
        foreach ($iteration in @(1,2)) {
            if ($content -notmatch "BCS_SMOKE RESULT[^\r\n]*iteration=$iteration\b" -or
                $content -notmatch "BCS_SMOKE REMATCH REQUEST iteration=$iteration\b") {
                throw "$($peer.Role): missing result/rematch marker for iteration $iteration"
            }
        }
        foreach ($iteration in @(1,2,3)) {
            if ($content -notmatch "BCS_SMOKE SELECTIONS LOCKED iteration=$iteration\b") {
                throw "$($peer.Role): missing selection lock marker for iteration $iteration"
            }
        }
        if ($RequirePrestige) {
            $slot = if ($peer.Role -eq 'host') { 0 } else { 1 }
            $blade = if ($slot -eq 0) { 'blade_solaris' } else { 'blade_frostbite' }
            if ($content -notmatch "BCS_SMOKE EXPANDED EQUAL ACCESS slot=$slot round=\d+ blade=$blade\b" -or
                $content -notmatch 'BCS_SMOKE SELECTIONS iteration=2 round=\d+ a=blade_solaris/ratchet_anchor/tip_needle/Right b=blade_frostbite/ratchet_feather/tip_ball/Left stadium=bank') {
                throw "$($peer.Role): missing replicated unowned Prestige loadout"
            }
        }
        foreach ($iteration in @(1,2,3,4)) {
            if ($content -notmatch "BCS_SMOKE CONTROL RESET slot=\d iteration=$iteration\b") {
                throw "$($peer.Role): missing tactical reset for iteration $iteration"
            }
        }
        foreach ($iteration in @(2,3,4)) {
            if ($content -notmatch "BCS_SMOKE CONTROL APPLIED slot=\d iteration=$iteration\b") {
                throw "$($peer.Role): missing authoritative tactical input for iteration $iteration"
            }
        }
        if ($content -notmatch 'BCS_SMOKE CONTROL SENDER BOUNDED') { throw "$($peer.Role): missing sender throttle assertion" }
    }
    $guestLog = Read-Log $guest
    $escapedRegion = [regex]::Escape($shareCode.Split('@')[0])
    if ($guestLog -cnotmatch "(?m)^BCS_SMOKE MISSING ROOM REJECTED code=$escapedRegion@QA-missing-[a-f0-9]{20}\r?$" -or
        $guestLog -notmatch '(?m)^BCS_SMOKE UI CLICK LAUNCH\r?$' -or
        (Read-Log $hostPlayer) -notmatch '(?m)^BCS_SMOKE KEYBOARD LAUNCH VERIFIED slot=0 round=\d+ key=J charge=' ) {
        throw 'Missing missing-room diagnostic or keyboard/pointer launch evidence'
    }
    foreach ($marker in @('CONTROL INVALID REJECTED','CONTROL RPC SPAM BOUNDED','CONTROL EXPIRED')) {
        if ($guestLog -notmatch "BCS_SMOKE $marker") { throw "Guest missing tactical negative assertion: $marker" }
    }
    if ((Read-Log $hostPlayer) -notmatch "BCS_SMOKE CONTROL ABANDONED CLEARED round=$round\b") {
        throw 'Host did not clear abandoned tactical state'
    }
    if ($guestLog -notmatch "BCS_SMOKE CONTROL BEFORE LOSS round=$round\b" -or
        $guestLog -notmatch "BCS_SMOKE CONTROL REJOIN STALE REJECTED round=$fresh previous=$round\b") {
        throw 'Missing live control at loss or stale abandoned-round rejection after rejoin'
    }
    $hostLog = Read-Log $hostPlayer
    $playbackLog = Read-Log $playback
    $playedIds = @()
    foreach ($iteration in @(1,2,3)) {
        $verified = [regex]::Match($hostLog,"BCS_SMOKE HOST REPLAY VERIFIED iteration=$iteration round=\d+ id=([A-Za-z0-9_-]+) frames=(\d+)")
        if (!$verified.Success -or [int]$verified.Groups[2].Value -lt 2 -or
            ($iteration -lt 3 -and $guestLog -notmatch "BCS_SMOKE GUEST NO REPLAY iteration=$iteration\b")) {
            throw "Missing authoritative replay archive assertions for iteration $iteration"
        }
        $id = $verified.Groups[1].Value
        $frames = $verified.Groups[2].Value
        if ($playbackLog -cnotmatch "(?m)^BCS_SMOKE HOST REPLAY PLAYED id=$([regex]::Escape($id)) frames=$frames\r?$") {
            throw "Host recording $id was not played from the isolated archive"
        }
        $playedIds += $id
    }
    if (@($playedIds | Select-Object -Unique).Count -ne 3) { throw 'Duplicate or missing host replay ID' }
    if ($guestLog -cnotmatch "(?m)^BCS_SMOKE UI ROOM ENTERED $escapedShareCode\r?$" -or
        $guestLog -cnotmatch "(?m)^BCS_SMOKE GUEST RECOVERABLE round=\d+ room=$escapedRoom code=$escapedShareCode\r?$" -or
        (Read-Log $hostPlayer) -cnotmatch "(?m)^BCS_SMOKE UI ROOM ENTERED $escapedRoom\r?$") {
        throw 'Missing raw host/qualified guest UI or retained share-code evidence'
    }
    if ($guestLog -notmatch 'BCS_SMOKE UI CLICK Rejoin previous room') { throw 'Guest did not exercise reconnect UI' }
    if ((Read-Log $hostPlayer) -notmatch 'BCS_SMOKE UI CLICK Host room' -or
        $guestLog -notmatch 'BCS_SMOKE UI CLICK Join room' -or
        $guestLog -notmatch 'BCS_SMOKE UI CLICK Host room' -or
        $guestLog -notmatch 'BCS_SMOKE UI CLICK Leave room') { throw 'Missing room lifecycle UI action' }
    foreach ($marker in @('INVALID REMOTE LOADOUT REJECTED','STALE READY REJECTED')) {
        if ($guestLog -notmatch "BCS_SMOKE $marker") { throw "Missing guest marker: $marker" }
    }
    foreach ($peer in @($hostPlayer,$guest)) {
        $content = Read-Log $peer
        if ($content -notmatch "BCS_SMOKE REJOIN READY slot=\d round=$fresh previous=$round\b" -or
            $content -notmatch "BCS_SMOKE REJOIN RUNNING slot=\d round=$fresh\b") {
            throw "$($peer.Role): missing fresh-round/rejoin marker"
        }
    }
    $rejoinLog = Read-Log $guest
    foreach ($marker in @('HOST LOSS RECOVERED','RECOVERY ROOM HOSTED')) {
        if ($rejoinLog -notmatch "BCS_SMOKE $marker") { throw "Missing recovery marker: $marker" }
    }
    # Compare authoritative outcomes, not just completion markers.
    foreach ($iteration in @(1,2)) {
        $pattern = "BCS_SMOKE RESULT winner=(-?\d+) reason=(\w+) elapsed=([\d.,]+) rpmA=([\d.,]+) rpmB=([\d.,]+) iteration=$iteration\b"
        $a = [regex]::Match((Read-Log $hostPlayer),$pattern)
        $b = [regex]::Match($guestLog,$pattern)
        if (!$a.Success -or !$b.Success -or $a.Value -ne $b.Value) { throw "Peer result mismatch at iteration $iteration" }
    }
    Write-Host "BCS_SMOKE ORCHESTRATOR PASSED room=$Room code=$shareCode logs=$OutputDir"
}
finally {
    foreach ($entry in $children) {
        $entry.Process.Refresh()
        if (!$entry.Process.HasExited) { $entry.Process.Kill(); $null = $entry.Process.WaitForExit(5000) }
        $entry.Process.Dispose()
    }
}
