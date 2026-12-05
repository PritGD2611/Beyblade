<#
.SYNOPSIS
    Read-only validation of retained recovery stages plus a separate replay-only run.
.DESCRIPTION
    Rechecks the final assertions of Invoke-OnlineRecoverySmoke.ps1 and retained
    pre-playback markers. Does not launch processes, change evidence, or turn the
    original failed orchestrator into a passing run. Process exit evidence is
    limited to the retained original Exit.txt and any supplied replay exit file.
#>
[CmdletBinding()]
param(
    [string]$EvidenceDir,
    [Parameter(Mandatory=$true)][string]$ReplayLog,
    [string]$ReplayExitFile,
    [string]$Room,
    [switch]$RequirePrestige = $true
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (!$EvidenceDir) { $EvidenceDir = Join-Path $PSScriptRoot '../../docs/multi-bey/QA/Final1Recovery' }
$EvidenceDir = (Resolve-Path -LiteralPath $EvidenceDir).Path
$ReplayLog = (Resolve-Path -LiteralPath $ReplayLog).Path

function Read-Evidence([string]$Path) {
    $s = [string](Get-Content -LiteralPath $Path -Raw)
    if ([string]::IsNullOrWhiteSpace($s)) { throw "Empty evidence: $Path" }
    return $s
}
function Need([string]$Content, [string]$Pattern, [string]$Label) {
    $m = [regex]::Match($Content, $Pattern)
    if (!$m.Success) { throw "${Label}: missing assertion $Pattern" }
    return $m
}
function Mark([string]$Content, [string]$Pattern, [string]$Label) {
    $null = Need $Content $Pattern $Label
}
function Clean([string]$Content, [string]$Label) {
    if ($Content -match 'BCS_SMOKE FAILED[^\r\n]*') { throw "${Label}: $($Matches[0])" }
}
function Root([string]$Content, [string]$Label) {
    $matches = [regex]::Matches($Content, '(?m)^BCS_SMOKE ISOLATED root=([^\r\n]*[\\/]OnlineQA[\\/]([a-f0-9]{32}))\r?$')
    if ($matches.Count -ne 1) { throw "${Label}: expected exactly one canonical isolated root" }
    return $matches[0].Groups[2].Value
}
function Line([string]$Content, [string]$Pattern, [string]$Label) {
    Mark $Content "(?m)^BCS_SMOKE $Pattern\r?$" $Label
}

$originalExit = (Read-Evidence (Join-Path $EvidenceDir 'Exit.txt')).Trim()
if ($originalExit -cne '1') { throw "Expected retained original orchestrator exit 1; got $originalExit" }
$originalReplayPath = Join-Path $EvidenceDir 'replay.log'
$originalReplay = Read-Evidence $originalReplayPath
Mark $originalReplay '(?m)^BCS_SMOKE FAILED System.InvalidOperationException: Playback does not use the authoritative recording\r?$' 'original replay'
if ($originalReplay -match 'BCS_SMOKE PASSED replay playback') { throw 'Original replay evidence is contradictory' }
$playback = Read-Evidence $ReplayLog
# The separate replay must really pass; in particular the original failed log
# must fail this check, not be accepted merely because host archive IDs exist.
Clean $playback 'separate replay'
Line $playback 'PASSED replay playback' 'separate replay'
if ($ReplayExitFile) {
    if ((Read-Evidence $ReplayExitFile).Trim() -cne '0') { throw 'Separate replay exit was not zero' }
}
if ([string]::Equals($ReplayLog, (Resolve-Path -LiteralPath $originalReplayPath).Path,
        [StringComparison]::OrdinalIgnoreCase)) { throw 'Separate replay must not be the original failed log' }

$hostLog = Read-Evidence (Join-Path $EvidenceDir 'host.log')
$probe = Read-Evidence (Join-Path $EvidenceDir 'incompatible.log')
$protocol = Read-Evidence (Join-Path $EvidenceDir 'protocol.log')
$third = Read-Evidence (Join-Path $EvidenceDir 'third.log')
$guestLog = Read-Evidence (Join-Path $EvidenceDir 'guest.log')
$failedGuests = @()
$retryPath = Join-Path $EvidenceDir 'guest-retry-2.log'
if (Test-Path -LiteralPath $retryPath) {
    $failures = [regex]::Matches($guestLog, '(?m)^BCS_SMOKE FAILED[^\r\n]*')
    if ($failures.Count -ne 1 -or
        $failures[0].Value.TrimEnd("`r") -cne 'BCS_SMOKE FAILED Connect: Room failed: GameIsFull Game full (ErrorCode: 32765)' -or
        $guestLog -match 'BCS_SMOKE CONNECTED|BCS_SMOKE SHARE CODE|BCS_SMOKE RUNNING') {
        throw 'Guest retry does not have the original orchestrator permitted pre-admission failure'
    }
    $failedGuests += $guestLog
    $guestLog = Read-Evidence $retryPath
}
$logs = [ordered]@{host=$hostLog; incompatible=$probe; protocol=$protocol; guest=$guestLog; third=$third; replay=$playback}
$roots = @()
foreach ($role in $logs.Keys) {
    Clean $logs[$role] $role
    $roots += Root $logs[$role] $role
    Line $logs[$role] 'NO LOCAL REWARDS' $role
}
foreach ($failed in $failedGuests) { $roots += Root $failed 'failed guest' }
$roots += Root $originalReplay 'original failed replay'
if (@($roots | Select-Object -Unique).Count -ne (7 + $failedGuests.Count)) {
    throw 'QA processes shared an isolated data root'
}

# Reconstruct rounds and room from the original logs, not from assumed numbers.
Mark $hostLog 'BCS_SMOKE CONNECTED host' 'host'
$share = Need $hostLog '(?m)^BCS_SMOKE SHARE CODE code=([a-z][a-z0-9]{0,14}@[A-Za-z0-9_-]{1,40}) room=([A-Za-z0-9_-]{1,40})\r?$' 'host'
$shareCode = $share.Groups[1].Value
$rawRoom = $share.Groups[2].Value
if ($shareCode.Split('@')[1] -cne $rawRoom -or ($Room -and $Room -cne $rawRoom)) {
    throw 'Host share code does not match raw/requested room'
}
$code = [regex]::Escape($shareCode)
$roomPattern = [regex]::Escape($rawRoom)
$region = [regex]::Escape($shareCode.Split('@')[0])
Line $guestLog "SHARE CODE code=$code room=$roomPattern" 'guest'
Line $probe "PROBE SHARE CODE code=$code" 'incompatible'
Mark $probe 'BCS_SMOKE INCOMPATIBLE REJECTED[^\r\n]*' 'incompatible'
$null = Need $probe '(?m)^BCS_SMOKE FINGERPRINT ALTERED original=([a-f0-9]{64}) probe=([a-f0-9]{64})\r?$' 'incompatible'
$protocolAltered = Need $protocol '(?m)^BCS_SMOKE PROTOCOL ALTERED current=(\d+) probe=(\d+) catalog=[a-f0-9]{64}\r?$' 'protocol'
if ($protocolAltered.Groups[1].Value -eq $protocolAltered.Groups[2].Value) { throw 'Protocol probe did not alter protocol' }
Line $protocol "PROBE SHARE CODE code=$code" 'protocol'
Line $protocol 'PROTOCOL REJECTED reason=(ConnectionRefused|IncompatibleConfiguration)' 'protocol'
$refusal = 'Online compatibility: refused missing or mismatched catalog/protocol connection token'
Mark $hostLog "(?s)$refusal.*?$refusal" 'host'
Line $guestLog "MISSING ROOM RETRY SUCCEEDED code=$code" 'guest'
Line $third "THIRD PEER REFUSED code=$code" 'third'
$pair = [int](Need $hostLog '(?m)^BCS_SMOKE THIRD PEER GATE READY slot=0 round=(\d+)\r?$' 'host').Groups[1].Value
$reset = $pair + 1
$battle = $reset + 2
$round = $battle + 2
$fresh = $round + 1
foreach ($slot in @(0,1)) {
    $role = if ($slot -eq 0) {'host'} else {'guest'}
    $content = $logs[$role]
    Line $content "THIRD PEER GATE READY slot=$slot round=$pair" $role
    Line $content "THIRD PEER PAIR INTACT slot=$slot round=$pair" $role
    Line $content "LAUNCH TIMEOUT ARMED slot=$slot round=$pair remaining=\d+[.,]\d+ launchedA=1 launchedB=0" $role
    Line $content "LAUNCH TIMEOUT RESET slot=$slot round=$reset previous=$pair waited=\d+[.,]\d+" $role
    Line $content "LAUNCH TIMEOUT NEGATIVES slot=$slot round=$reset previous=$pair" $role
    Line $content "LAUNCH TIMEOUT UI READY slot=$slot round=$reset" $role
    Line $content "LAUNCH LEAVE ARMED slot=$slot round=$reset remaining=\d+[.,]\d+ launchedA=1 launchedB=0" $role
    Line $content "LAUNCH LEAVE REJOIN READY slot=$slot round=$battle previous=$reset" $role
    Line $content "LAUNCH LEAVE UI READY slot=$slot round=$battle" $role
    Line $content "RUNNING iteration=1 round=$battle" $role
}
Line $guestLog "LAUNCH LEAVE CLEAN slot=1 round=$reset code=$code" 'guest'
Line $hostLog "LAUNCH LEAVE HOST RESET slot=0 round=$reset code=$code" 'host'
Line $guestLog "LAUNCH LEAVE FRESH JOIN slot=1 previous=$reset code=$code" 'guest'
Line $hostLog "DISCONNECTED iteration=3 round=$round elapsed=\d+[.,]\d+ winner=0 reason=Disconnect" 'host'
Line $guestLog "RECONNECT API SUCCEEDED room=$roomPattern code=$code" 'guest'
Line $guestLog "REJOIN FAILURE RECOVERABLE code=$code" 'guest'
Line $guestLog 'PASSED recovery' 'guest'
$running = Need $hostLog "(?m)^BCS_SMOKE REJOIN RUNNING slot=0 round=$fresh elapsed=\d+[.,]\d+\r?$" 'host'
$departure = Need $hostLog "(?m)^BCS_SMOKE HOST ABRUPT EXIT round=$fresh\r?$" 'host'
$rewardChecks = [regex]::Matches($hostLog, '(?m)^BCS_SMOKE NO LOCAL REWARDS\r?$')
if ($running.Index -ge $departure.Index -or $rewardChecks[$rewardChecks.Count - 1].Index -le $departure.Index) {
    throw 'Missing ordered host departure/no-reward evidence'
}

# Original final post-playback checks, retaining their cross-peer comparisons.
foreach ($slot in @(0,1)) {
    $role = if ($slot -eq 0) {'host'} else {'guest'}
    $content = $logs[$role]
    foreach ($marker in @('UI ROOM ENTERED','UI CUSTOMIZED','UI LAUNCH','UI CLICK Ready','UI CLICK Request rematch')) {
        Mark $content "BCS_SMOKE $marker" $role
    }
    foreach ($iteration in @(1,2)) {
        Mark $content "BCS_SMOKE RESULT[^\r\n]*iteration=$iteration\b" $role
        Mark $content "BCS_SMOKE REMATCH REQUEST iteration=$iteration\b" $role
    }
    foreach ($iteration in @(1,2,3)) {
        Mark $content "BCS_SMOKE SELECTIONS LOCKED iteration=$iteration\b" $role
    }
    if ($RequirePrestige) {
        $blade = if ($slot -eq 0) {'blade_solaris'} else {'blade_frostbite'}
        Mark $content "BCS_SMOKE EXPANDED EQUAL ACCESS slot=$slot round=\d+ blade=$blade\b" $role
        Mark $content 'BCS_SMOKE SELECTIONS iteration=2 round=\d+ a=blade_solaris/ratchet_anchor/tip_needle/Right b=blade_frostbite/ratchet_feather/tip_ball/Left stadium=bank' $role
    }
    foreach ($iteration in @(1,2,3,4)) { Mark $content "BCS_SMOKE CONTROL RESET slot=$slot iteration=$iteration\b" $role }
    foreach ($iteration in @(2,3,4)) { Mark $content "BCS_SMOKE CONTROL APPLIED slot=$slot iteration=$iteration\b" $role }
    Mark $content 'BCS_SMOKE CONTROL SENDER BOUNDED' $role
    Mark $content "BCS_SMOKE REJOIN READY slot=$slot round=$fresh previous=$round\b" $role
    Mark $content "BCS_SMOKE REJOIN RUNNING slot=$slot round=$fresh\b" $role
}
Line $guestLog "MISSING ROOM REJECTED code=$region@QA-missing-[a-f0-9]{20}" 'guest'
Line $guestLog 'UI CLICK LAUNCH' 'guest'
Mark $hostLog '(?m)^BCS_SMOKE KEYBOARD LAUNCH VERIFIED slot=0 round=\d+ key=J charge=' 'host'
foreach ($marker in @('CONTROL INVALID REJECTED','CONTROL RPC SPAM BOUNDED','CONTROL EXPIRED')) {
    Mark $guestLog "BCS_SMOKE $marker" 'guest'
}
Mark $hostLog "BCS_SMOKE CONTROL ABANDONED CLEARED round=$round\b" 'host'
Mark $guestLog "BCS_SMOKE CONTROL BEFORE LOSS round=$round\b" 'guest'
Mark $guestLog "BCS_SMOKE CONTROL REJOIN STALE REJECTED round=$fresh previous=$round\b" 'guest'
Line $guestLog "UI ROOM ENTERED $code" 'guest'
Line $guestLog "GUEST RECOVERABLE round=$round room=$roomPattern code=$code" 'guest'
Line $hostLog "UI ROOM ENTERED $roomPattern" 'host'
Mark $hostLog 'BCS_SMOKE UI CLICK Host room' 'host'
foreach ($marker in @('UI CLICK Rejoin previous room','UI CLICK Join room','UI CLICK Host room','UI CLICK Leave room',
        'INVALID REMOTE LOADOUT REJECTED','STALE READY REJECTED','HOST LOSS RECOVERED','RECOVERY ROOM HOSTED')) {
    Mark $guestLog "BCS_SMOKE $marker" 'guest'
}

$playedIds = @()
$allVerified = [regex]::Matches($hostLog, '(?m)^BCS_SMOKE HOST REPLAY VERIFIED iteration=\d+ round=\d+ id=[A-Za-z0-9_-]+ frames=\d+\r?$')
$allPlayed = [regex]::Matches($playback, '(?m)^BCS_SMOKE HOST REPLAY PLAYED id=[A-Za-z0-9_-]+ frames=\d+\r?$')
if ($allVerified.Count -ne 3 -or $allPlayed.Count -ne 3) { throw 'Expected exactly three verified and three played recordings' }
$success = Need $playback '(?m)^BCS_SMOKE PASSED replay playback\r?$' 'separate replay'
foreach ($iteration in @(1,2,3)) {
    $expectedRound = $battle + $iteration - 1
    $verified = Need $hostLog "(?m)^BCS_SMOKE HOST REPLAY VERIFIED iteration=$iteration round=$expectedRound id=([A-Za-z0-9_-]+) frames=(\d+)\r?$" 'host'
    $id = $verified.Groups[1].Value
    $frames = $verified.Groups[2].Value
    if ([int]$frames -lt 2) { throw "Invalid frame count for $id" }
    if ($iteration -lt 3) {
        Line $guestLog "GUEST NO REPLAY iteration=$iteration round=$expectedRound" 'guest'
        $pattern = "BCS_SMOKE RESULT winner=(-?\d+) reason=(\w+) elapsed=([\d.,]+) rpmA=([\d.,]+) rpmB=([\d.,]+) iteration=$iteration\b"
        $a = Need $hostLog $pattern 'host result'
        $b = Need $guestLog $pattern 'guest result'
        if ($a.Value -cne $b.Value) { throw "Peer result mismatch at iteration $iteration" }
        Write-Host "MATCHED $($a.Value)"
    }
    $played = Need $playback "(?m)^BCS_SMOKE HOST REPLAY PLAYED id=$([regex]::Escape($id)) frames=$frames\r?$" 'separate replay'
    if ($played.Index -ge $success.Index) { throw "Recording $id was not played before success" }
    $playedIds += $id
    Write-Host "VERIFIED HOST RECORDING iteration=$iteration round=$expectedRound id=$id frames=$frames"
}
if (@($playedIds | Select-Object -Unique).Count -ne 3) { throw 'Duplicate or missing host replay ID' }
Write-Host "ORIGINAL ORCHESTRATOR FAILED exit=$originalExit (retained replay assertion failure; not a passing orchestrator)"
Write-Host "SEPARATE REPLAY PASSED marker verified; exit=$(if ($ReplayExitFile) {'0 (retained exit file)'} else {'not supplied'})"
Write-Host "COMBINED STAGE EVIDENCE PASSED room=$rawRoom code=$shareCode roots=$($roots.Count) replays=$($playedIds.Count) prestigeRequired=$RequirePrestige"
Write-Host 'Read-only log validation; no new network execution or reconstruction of unrecorded process exit codes.'
