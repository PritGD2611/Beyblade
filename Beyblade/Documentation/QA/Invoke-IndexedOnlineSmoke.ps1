param(
    [Parameter(Mandatory=$true)][string]$PlayerExe,
    [string]$OutputDir,
    [ValidateSet(2,4,8)][int[]]$Counts = @(2,4,8),
    [switch]$IncludeDeparture,
    [switch]$PartialOnly,
    [switch]$CaptureLobby,
    [int]$CaptureWidth = 0,
    [int]$CaptureHeight = 0
)
$ErrorActionPreference = 'Stop'
if ($CaptureLobby) {
    if ($CaptureWidth -le 0 -or $CaptureHeight -le 0) { throw 'CaptureLobby requires explicit positive CaptureWidth and CaptureHeight' }
} elseif ($CaptureWidth -ne 0 -or $CaptureHeight -ne 0) { throw 'Capture dimensions require CaptureLobby' }
$PlayerExe = (Resolve-Path -LiteralPath $PlayerExe).Path
if ($CaptureLobby) {
    $playerName = [IO.Path]::GetFileNameWithoutExtension($PlayerExe)
    if (Get-Process -Name $playerName -ErrorAction SilentlyContinue) {
        throw 'Close existing player processes before graphical lobby capture.'
    }
    $assembly = Join-Path (Split-Path $PlayerExe) ($playerName + '_Data\Managed\Assembly-CSharp.dll')
    $assembly = (Resolve-Path -LiteralPath $assembly).Path
    $identity = [ordered]@{
        PlayerExe=$PlayerExe; ExeSha256=(Get-FileHash -LiteralPath $PlayerExe -Algorithm SHA256).Hash
        Assembly=$assembly; AssemblySha256=(Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash
        CaptureWidth=$CaptureWidth; CaptureHeight=$CaptureHeight; CapturedUtc=[DateTime]::UtcNow.ToString('o')
    }
}
if (!$OutputDir) { $OutputDir = Join-Path $PSScriptRoot ("../../Temp/QAOnline/Indexed-" + [Guid]::NewGuid().ToString('N')) }
if (Test-Path -LiteralPath $OutputDir) { throw "Use a new output directory: $OutputDir" }
New-Item -ItemType Directory -Path $OutputDir | Out-Null
$OutputDir = (Resolve-Path -LiteralPath $OutputDir).Path
if ($CaptureLobby) {
    $identity | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $OutputDir 'build-identity.json') -Encoding UTF8
}
$children = @()
$summary = @()
function Start-Peer([string]$Role,[string]$Dir,[string[]]$Extra) {
    $log = Join-Path $Dir "$Role.log"
    if (Test-Path -LiteralPath $log) { throw "Log already exists: $log" }
    $argv = @('-logFile',('"' + $log + '"'),'--bcs-online-qa') + $Extra
    if ($CaptureLobby -and $Role -eq 'host') {
        $capturePath = Join-Path $Dir 'connected-lobby.png'
        $argv = @('-screen-fullscreen','0','-screen-width',"$CaptureWidth",'-screen-height',"$CaptureHeight",
            '--bcs-smoke-lobby-capture',('"' + $capturePath + '"')) + $argv
        $proc = Start-Process -FilePath $PlayerExe -ArgumentList $argv -WorkingDirectory (Split-Path $PlayerExe) -PassThru
    } else {
        $argv = @('-batchmode','-nographics') + $argv
        $proc = Start-Process -FilePath $PlayerExe -ArgumentList $argv -WorkingDirectory (Split-Path $PlayerExe) -WindowStyle Hidden -PassThru
    }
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
function Wait-Marker($entry,[string]$Pattern,[int]$Timeout) {
    $until = [DateTime]::UtcNow.AddSeconds($Timeout)
    do {
        $content = Read-Log $entry
        if ($content -match 'BCS_SMOKE FAILED[^\r\n]*') { throw "$($entry.Role): $($Matches[0]); $($entry.Log)" }
        $m = [regex]::Match($content,$Pattern)
        if ($m.Success) { Write-Host "$($entry.Role): $($m.Value)"; return $m }
        $entry.Process.Refresh()
        if ($entry.Process.HasExited) { throw "$($entry.Role) exited $($entry.Process.ExitCode) before $Pattern" }
        Start-Sleep -Milliseconds 200
    } while ([DateTime]::UtcNow -lt $until)
    throw "$($entry.Role) timed out waiting for $Pattern; $($entry.Log)"
}
function Wait-PeerExit($entry) {
    if (!$entry.Process.WaitForExit(30000)) { throw "$($entry.Role) did not exit" }
    if ($entry.Process.ExitCode -ne 0 -or (Read-Log $entry) -match 'BCS_SMOKE FAILED') {
        throw "$($entry.Role) failed; exit=$($entry.Process.ExitCode); $($entry.Log)"
    }
}
function Confirm-LobbyCapture($hostPeer,[string]$Dir,[int]$Count,[int]$Capacity) {
    $path = Join-Path $Dir 'connected-lobby.png'
    $empty = $Capacity - $Count
    $pattern = "(?m)^BCS_SMOKE INDEXED LOBBY CAPTURE count=$Count capacity=$Capacity empty=$empty round=(\d+) width=$CaptureWidth height=$CaptureHeight path=" +
        [regex]::Escape($path) + '\r?$'
    $capture = Wait-Marker $hostPeer $pattern 220
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Connected lobby PNG missing: $path" }
    # Decode the file, rather than trusting the engine's width/height marker.
    Add-Type -AssemblyName System.Drawing
    $png = [System.Drawing.Image]::FromFile($path)
    try {
        if ($png.RawFormat.Guid -ne [System.Drawing.Imaging.ImageFormat]::Png.Guid -or
            $png.Width -ne $CaptureWidth -or $png.Height -ne $CaptureHeight) {
            throw "Connected lobby image dimensions/format mismatch: $path"
        }
    } finally { $png.Dispose() }
    return [pscustomobject]@{
        Path=$path; Width=$CaptureWidth; Height=$CaptureHeight; Count=$Count; Capacity=$Capacity;
        Round=[int]$capture.Groups[1].Value; Sha256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    }
}
function Invoke-Scenario([int]$Count,[bool]$Departure,[int]$Capacity=$Count) {
    if ($CaptureLobby) {
        if ((Get-FileHash -LiteralPath $PlayerExe -Algorithm SHA256).Hash -cne $identity.ExeSha256 -or
            (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash -cne $identity.AssemblySha256) {
            throw 'Graphical capture binary identity changed since preflight.'
        }
    }
    $partial = $Count -lt $Capacity
    $label = if ($partial) { "$Capacity-capacity-$Count-present" } elseif ($Departure) { "$Count-departure" } else { "$Count-complete" }
    $dir = Join-Path $OutputDir $label
    New-Item -ItemType Directory -Path $dir | Out-Null
    $room = 'BCS-N' + $Count + '-' + [Guid]::NewGuid().ToString('N').Substring(0,12)
    $cleanupGate = Join-Path $dir 'cleanup.gate'
    $departGate = Join-Path $dir 'departure.gate'
    $common = @('--bcs-smoke-count',"$Count",'--bcs-smoke-cleanup-gate',('"' + $cleanupGate + '"'))
    if ($partial) {
        $startGate = Join-Path $dir 'start.gate'
        $common += @('--bcs-smoke-capacity',"$Capacity",'--bcs-smoke-start-gate',('"' + $startGate + '"'))
    }
    $hostExtra = @()
    if ($Departure) { $hostExtra += '--bcs-smoke-expect-departure' }
    $hostPeer = Start-Peer 'host' $dir (@('--bcs-smoke-host',$room) + $common + $hostExtra)
    $share = Wait-Marker $hostPeer '(?m)^BCS_SMOKE SHARE CODE code=([a-z][a-z0-9]{0,14}@[A-Za-z0-9_-]{1,40}) room=([A-Za-z0-9_-]{1,40})\r?$' 75
    $code = $share.Groups[1].Value
    if ($share.Groups[2].Value -cne $room -or $code.Split('@')[1] -cne $room) { throw 'Wrong host share code' }
    $empty = $Capacity - $Count
    if ($partial) {
        $soloEmpty = $Capacity - 1
        $null = Wait-Marker $hostPeer "(?m)^BCS_SMOKE PARTIAL SOLO capacity=$Capacity count=1 empty=$soloEmpty\r?$" 20
    }
    $peers = @($hostPeer)
    $lobbyCaptureEvidence = $null
    $departPeer = $null
    for ($n = 1; $n -lt $Count; $n++) {
        $extra = @()
        if ($Departure -and $n -eq ($Count-1)) {
            $extra = @('--bcs-smoke-depart','--bcs-smoke-depart-gate',('"' + $departGate + '"'))
        }
        $peer = Start-Peer ("guest-" + $n) $dir (@('--bcs-smoke-join',$code) + $common + $extra)
        $peers += $peer
        if ($extra.Count -gt 0) { $departPeer = $peer }
    }
    if ($partial) {
        $readySlots = @()
        $readyRound = -1
        foreach ($peer in $peers) {
            $ready = Wait-Marker $peer "(?m)^BCS_SMOKE PARTIAL ALL READY capacity=$Capacity count=$Count empty=$empty slot=(\d+) round=(\d+)\r?$" 240
            $readySlots += [int]$ready.Groups[1].Value
            if ($readyRound -lt 0) { $readyRound = [int]$ready.Groups[2].Value }
            if ($readyRound -ne [int]$ready.Groups[2].Value) { throw 'Partial lobby ready round mismatch' }
        }
        if (@($readySlots | Sort-Object -Unique).Count -ne $Count -or $readySlots[0] -ne 0) { throw 'Partial lobby ready slots mismatch' }
        if ($CaptureLobby) {
            $lobbyCaptureEvidence = Confirm-LobbyCapture $hostPeer $dir $Count $Capacity
            if ($lobbyCaptureEvidence.Round -ne $readyRound) { throw 'Partial lobby capture round mismatch' }
        }
        New-Item -ItemType File -Path $startGate | Out-Null
    }
    elseif ($CaptureLobby) { $lobbyCaptureEvidence = Confirm-LobbyCapture $hostPeer $dir $Count $Capacity }
    $slots = @()
    $round = -1
    foreach ($peer in $peers) {
        $null = Wait-Marker $peer ("(?m)^BCS_SMOKE SHARE CODE code=" + [regex]::Escape($code) + " room=" + [regex]::Escape($room) + "\r?$") 90
        $m = Wait-Marker $peer "(?m)^BCS_SMOKE INDEXED RUNNING count=$Count slot=(\d+) round=(\d+) elapsed=\d+[.,]\d+\r?$" 220
        $slot = [int]$m.Groups[1].Value
        if ($peer.Role -eq 'host' -and $slot -ne 0) { throw 'Host is not slot 0' }
        if ($round -lt 0) { $round = [int]$m.Groups[2].Value }
        if ($round -ne [int]$m.Groups[2].Value) { throw 'Peer round mismatch' }
        if ($partial -and ($round -ne $readyRound -or $slot -ne $readySlots[$slots.Count])) { throw 'Partial lobby changed roster or round at start' }
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE INDEXED CONTROL count=$Count slot=$slot round=$round sequence=[1-9]\d*\r?$" 10
        $slots += $slot
        Add-Member -InputObject $peer -NotePropertyName Slot -NotePropertyValue $slot
    }
    if (@($slots | Sort-Object -Unique).Count -ne $Count -or ($slots | Measure-Object -Minimum).Minimum -ne 0 -or ($slots | Measure-Object -Maximum).Maximum -ne ($Count-1)) {
        throw 'Roster slots not dense and unique'
    }
    if ($CaptureLobby -and $lobbyCaptureEvidence.Round -ne $round) { throw 'Connected lobby capture does not match authoritative battle round' }
    if ($Departure) {
        New-Item -ItemType File -Path $departGate | Out-Null
        $null = Wait-Marker $departPeer "(?m)^BCS_SMOKE INDEXED DEPARTED count=$Count slot=$($departPeer.Slot) round=$round\r?$" 45
        Wait-PeerExit $departPeer
        $null = Wait-Marker $hostPeer "(?m)^BCS_SMOKE INDEXED CONTINUED count=$Count departed=$($departPeer.Slot) elapsed=\d+[.,]\d+\r?$" 45
    }
    $survivors = @($peers | Where-Object { !$Departure -or $_.Role -ne $departPeer.Role })
    $baselineResult = $null
    $baselineTerminal = $null
    foreach ($peer in $survivors) {
        $m = Wait-Marker $peer "(?m)^BCS_SMOKE INDEXED RESULT count=$Count slot=$($peer.Slot) round=$round (winner=-?\d+ reason=\w+ elapsed=\d+[.,]\d+)\r?$" 380
        $terminal = Wait-Marker $peer '(?m)^BCS_SMOKE INDEXED TERMINAL ([^\r\n]+)\r?$' 10
        if ($null -eq $baselineResult) { $baselineResult = $m.Groups[1].Value; $baselineTerminal = $terminal.Groups[1].Value }
        elseif ($m.Groups[1].Value -cne $baselineResult -or $terminal.Groups[1].Value -cne $baselineTerminal) { throw "Authoritative result or indexed terminal state mismatch: $($peer.Role)" }
        if (($terminal.Groups[1].Value.Split(';')).Count -ne $Count) { throw 'Terminal state count mismatch' }
        if ($Departure -and $terminal.Groups[1].Value -notmatch "(^|;)$($departPeer.Slot):\d+:\d+:Disconnect:") { throw 'Departed slot lacks disconnect elimination' }
    }
    $nextRound = $round + 1
    $null = Wait-Marker $hostPeer "(?m)^BCS_SMOKE INDEXED HOST REPLAY VERIFIED count=$Count round=$round id=[A-Za-z0-9_-]+ frames=[1-9]\d*\r?$" 25
    foreach ($peer in $survivors) {
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE INDEXED REMATCH count=$Count slot=$($peer.Slot) round=$nextRound\r?$" 70
        if ($partial) {
            $null = Wait-Marker $peer "(?m)^BCS_SMOKE PARTIAL RESET capacity=$Capacity count=$Count empty=$empty slot=$($peer.Slot) round=$nextRound\r?$" 10
        }
    }
    New-Item -ItemType File -Path $cleanupGate | Out-Null
    foreach ($peer in $survivors) {
        $null = Wait-Marker $peer "(?m)^BCS_SMOKE INDEXED PASSED count=$Count slot=$($peer.Slot)\r?$" 60
        Wait-PeerExit $peer
    }
    $roots = @()
    foreach ($peer in $peers) {
        $content = Read-Log $peer
        $isolation = [regex]::Match($content,'(?m)^BCS_SMOKE ISOLATED root=([^\r\n]+)\r?$')
        if (!$isolation.Success -or $content -notmatch '(?m)^BCS_SMOKE NO LOCAL REWARDS\r?$') { throw "Missing isolation/no-rewards evidence: $($peer.Role)" }
        $roots += $isolation.Groups[1].Value
    }
    if (@($roots | Select-Object -Unique).Count -ne $Count) { throw 'Peers share data roots' }
    if ($CaptureLobby) {
        if ((Get-FileHash -LiteralPath $PlayerExe -Algorithm SHA256).Hash -cne $identity.ExeSha256 -or
            (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash -cne $identity.AssemblySha256) {
            throw 'Graphical capture binary identity changed during scenario.'
        }
    }
    $record = [pscustomobject]@{ Scenario=$label; Capacity=$Capacity; Room=$code; Round=$round; Slots=$slots; Result=$baselineResult; Terminal=$baselineTerminal; Logs=$dir; Exit=0 }
    if ($CaptureLobby) { Add-Member -InputObject $record -NotePropertyName LobbyCapture -NotePropertyValue $lobbyCaptureEvidence }
    if ($partial) { Add-Member -InputObject $record -NotePropertyName CompetitorCount -NotePropertyValue $Count }
    $script:summary += $record
    $script:summary | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $OutputDir 'summary.json') -Encoding UTF8
    Write-Host "BCS_SMOKE INDEXED ORCHESTRATOR PASSED scenario=$label code=$code $baselineResult"
}
try {
    if ($PartialOnly) {
        if ($IncludeDeparture) { throw 'PartialOnly and IncludeDeparture are separate scenarios' }
        Invoke-Scenario 2 $false 8
    }
    else {
        foreach ($count in ($Counts | Select-Object -Unique)) { Invoke-Scenario $count $false }
        if ($IncludeDeparture) { Invoke-Scenario 4 $true }
    }
    Write-Host "BCS_SMOKE INDEXED MATRIX PASSED logs=$OutputDir"
}
finally {
    foreach ($peer in $children) {
        $peer.Process.Refresh()
        if (!$peer.Process.HasExited) { $peer.Process.Kill(); $null = $peer.Process.WaitForExit(5000) }
        $peer.Process.Dispose()
    }
}
