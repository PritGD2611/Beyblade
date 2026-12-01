param([Parameter(Mandatory=$true)][string]$LogDir)
$ErrorActionPreference='Stop'
# Independent, read-only post-run archive verification. The orchestrator remains
# the authority for process exits, ordered live transitions and negative requests.
$LogDir=(Resolve-Path -LiteralPath $LogDir).Path
function Require([bool]$condition,[string]$message){if(!$condition){throw $message}}
function Read-Envelope([string]$path) {
    $e=Get-Content -LiteralPath $path -Raw -Encoding UTF8|ConvertFrom-Json
    Require ($e.Version -eq 3) "Unexpected schema: $path"
    $sha=[Security.Cryptography.SHA256]::Create()
    try {$hash=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([string]$e.Payload)))).Replace('-','')}
    finally {$sha.Dispose()}
    Require ($hash -ieq $e.Checksum) "Checksum mismatch: $path"
    return ($e.Payload|ConvertFrom-Json)
}
$roles=@('host','incompatible','protocol','third','replay')
$guest=@(Get-ChildItem -LiteralPath $LogDir -File -Filter 'guest*.log'|Where-Object {
    (Get-Content -LiteralPath $_.FullName -Raw) -match 'BCS_SMOKE PASSED recovery'
})
Require ($guest.Count -eq 1) 'Expected exactly one successful guest role'
$roles+=($guest[0].BaseName)
$logs=@{};$roots=@{};$counts=@{}
$base=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData/LocalLow/DefaultCompany/Beyblade/OnlineQA'))
foreach($role in $roles) {
    $log=Get-Content -LiteralPath (Join-Path $LogDir "$role.log") -Raw
    Require ($log -notmatch 'BCS_SMOKE FAILED' -and $log -match 'BCS_SMOKE NO LOCAL REWARDS') "Role assertion failure or missing no-reward evidence: $role"
    $m=[regex]::Match($log,'(?m)^BCS_SMOKE ISOLATED root=([^\r\n]+)')
    Require ($m.Success) "Missing isolated root: $role"
    $root=[IO.Path]::GetFullPath($m.Groups[1].Value.Trim())
    Require ((Split-Path $root -Parent) -ieq $base -and (Split-Path $root -Leaf) -match '^[a-f0-9]{32}$') "Unexpected data root: $role"
    $logs[$role]=$log;$roots[$role]=$root
    $path=Join-Path $root 'profile.json'
    if(Test-Path -LiteralPath $path) {
        $profile=Read-Envelope $path
        Require ($profile.Experience -eq 0 -and @($profile.History).Count -eq 0 -and
            @($profile.ProcessedMatches).Count -eq 0 -and @($profile.Transactions|Where-Object {$_.Type -ne 'Opening balance'}).Count -eq 0) "Unexpected online progression on disk: $role"
    }
    $files=@(Get-ChildItem -LiteralPath (Join-Path $root 'Replays') -File -Filter 'replay-*.json' -ErrorAction SilentlyContinue)
    $counts[$role]=$files.Count
    $expected=if($role -in 'host','replay'){2}else{0}
    Require ($files.Count -eq $expected) "Unexpected replay count: $role"
}
Require (@($roots.Values|Sort-Object -Unique).Count -eq 6) 'Shared isolated root'
$records=@()
foreach($iteration in 1,2) {
    $pattern="BCS_SMOKE RESULT winner=(-?\d+) reason=(\w+) elapsed=([\d.]+) rpmA=([\d.]+) rpmB=([\d.]+) iteration=$iteration\b"
    $a=[regex]::Match($logs.host,$pattern);$b=[regex]::Match($logs[$guest[0].BaseName],$pattern)
    Require ($a.Success -and $b.Success -and $a.Value -ceq $b.Value) "Unequal peer outcomes: $iteration"
    $m=[regex]::Match($logs.host,"BCS_SMOKE HOST REPLAY VERIFIED iteration=$iteration round=\d+ id=([a-f0-9]{32}) frames=(\d+)")
    Require ($m.Success) "Missing host replay marker: $iteration"
    $id=$m.Groups[1].Value;$frames=[int]$m.Groups[2].Value
    $name="replay-$id.json"
    $hostFile=Join-Path (Join-Path $roots.host 'Replays') $name
    $playedFile=Join-Path (Join-Path $roots.replay 'Replays') $name
    $r=Read-Envelope $hostFile;$md=$r.Metadata;$final=$r.Frames[-1]
    $copy=Read-Envelope $playedFile
    $reason=@{'SpinOut'=1;'RingOut'=2;'Burst'=3;'Timeout'=4;'Draw'=5}[$a.Groups[2].Value]
    Require ($md.Id -ceq $id -and $md.Mode -eq 3 -and $md.HostAuthoritative -and $md.HasVerticalState -and
        $md.HasMeasuredReport -and $md.CollisionTrackStatus -eq 1 -and !$md.HasLaunchInputs -and !$md.EncounterId) "Invalid host provenance: $id"
    Require ($md.FrameCount -eq $frames -and @($r.Frames).Count -eq $frames -and $md.CollisionCount -eq @($r.Collisions).Count -and $md.CollisionCount -le 2048) "Host frame/contact counts: $id"
    Require ($md.Winner -eq [int]$a.Groups[1].Value -and $md.Reason -eq $reason -and
        [Math]::Abs($md.Duration-[double]$a.Groups[3].Value) -lt .002 -and
        [Math]::Abs($final.A.Rpm-[double]$a.Groups[4].Value) -lt .02 -and [Math]::Abs($final.B.Rpm-[double]$a.Groups[5].Value) -lt .02 -and
        $final.Winner -eq $md.Winner -and $final.Reason -eq $md.Reason -and $final.Time -eq $md.Duration -and
        $r.MeasuredReport.Winner -eq $md.Winner -and $r.MeasuredReport.Reason -eq $md.Reason -and $r.MeasuredReport.Duration -eq $md.Duration) "Host result/report mismatch: $id"
    Require ($logs.replay -match "BCS_SMOKE HOST REPLAY PLAYED id=$id frames=$frames" -and
        (Get-FileHash -LiteralPath $hostFile).Hash -ceq (Get-FileHash -LiteralPath $playedFile).Hash) "Playback copy mismatch: $id"
    $records+=[pscustomobject]@{Id=$id;Frames=$frames;Winner=$md.Winner;Reason=$a.Groups[2].Value;Duration=$md.Duration;RpmA=$final.A.Rpm;RpmB=$final.B.Rpm;SHA256=(Get-FileHash -LiteralPath $hostFile).Hash}
}
Require (@($records.Id|Sort-Object -Unique).Count -eq 2) 'Duplicate authoritative archive ID'
[pscustomobject]@{Status='PASS';RoleReplayCounts=$counts;DistinctRoleRoots=$roots.Count;HostArchives=$records;NoRewardMarkers=$true;GuestArchiveCount=0}|ConvertTo-Json -Depth 5
