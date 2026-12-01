param([Parameter(Mandatory=$true)][string]$LogDir)
$ErrorActionPreference='Stop'
# Read-only extension of the eighth-pass disk checks. Run after the orchestrator
# has exited successfully with -RequirePrestige; this does not launch a player.
$LogDir=(Resolve-Path -LiteralPath $LogDir).Path
function Require([bool]$condition,[string]$message){if(!$condition){throw $message}}
function One-Marker([string]$log,[string]$pattern,[string]$label){
    $found=[regex]::Matches($log,$pattern)
    Require ($found.Count -eq 1) "Expected one $label marker, found $($found.Count)"
    return $found[0]
}
function Read-Envelope([string]$path){
    $e=Get-Content -LiteralPath $path -Raw -Encoding UTF8|ConvertFrom-Json
    Require ($e.Version -eq 3 -and $e.Payload -is [string] -and $e.Checksum -match '^[a-f0-9]{64}$') "Invalid envelope: $path"
    $sha=[Security.Cryptography.SHA256]::Create()
    try {$hash=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([string]$e.Payload)))).Replace('-','')}
    finally {$sha.Dispose()}
    Require ($hash -ieq $e.Checksum) "Checksum mismatch: $path"
    return ($e.Payload|ConvertFrom-Json)
}
# Invoke in a separate script scope; preserve every original validation and let
# terminating errors propagate. Only emit PASS after all additional checks pass.
$baseline=(& (Join-Path $PSScriptRoot 'Validate-EighthOnlineEvidence.ps1') -LogDir $LogDir)|ConvertFrom-Json
Require ($baseline.Status -ceq 'PASS' -and $baseline.DistinctRoleRoots -eq 6 -and $baseline.GuestArchiveCount -eq 0) 'Eighth-pass evidence validation did not pass'
$guest=@(Get-ChildItem -LiteralPath $LogDir -File -Filter 'guest*.log'|Where-Object {(Get-Content -LiteralPath $_.FullName -Raw) -match 'BCS_SMOKE PASSED recovery'})
Require ($guest.Count -eq 1) 'Expected exactly one successful guest role'
$guestRole=$guest[0].BaseName
$roles=@('host',$guestRole,'incompatible','protocol','third','replay')
$logs=@{};$roots=@{};$profileEvidence=@()
$base=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData/LocalLow/DefaultCompany/Beyblade/OnlineQA'))
$starter=@('blade_ember','blade_aegis','blade_zephyr','ratchet_standard','tip_flat','tip_ball','tip_needle')
foreach($role in $roles){
    $log=Get-Content -LiteralPath (Join-Path $LogDir "$role.log") -Raw
    $m=One-Marker $log '(?m)^BCS_SMOKE ISOLATED root=([^\r\n]+)\r?$' "$role isolated root"
    $root=[IO.Path]::GetFullPath($m.Groups[1].Value.Trim())
    Require ((Split-Path $root -Parent) -ieq $base -and (Split-Path $root -Leaf) -match '^[a-f0-9]{32}$') "Unexpected data root: $role"
    $logs[$role]=$log;$roots[$role]=$root
    Require ($log -match '(?m)^BCS_SMOKE NO LOCAL REWARDS\r?$') "Missing runtime no-reward marker: $role"
    $saved=@()
    foreach($name in 'profile.json','profile.json.bak'){
        $path=Join-Path $root $name
        if(!(Test-Path -LiteralPath $path)){continue}
        $p=Read-Envelope $path
        Require ($p.Version -eq 3 -and $p.StarterItemsGranted -and @($p.Owned).Count -eq $starter.Count -and @($p.Owned|Sort-Object -Unique).Count -eq $starter.Count -and @($starter|Where-Object {$_ -cnotin $p.Owned}).Count -eq 0) "Unexpected offline ownership: $role/$name"
        Require ('blade_solaris' -cnotin $p.Owned -and 'blade_frostbite' -cnotin $p.Owned) "Online variant granted offline ownership: $role/$name"
        Require (@($p.Equipped).Count -eq 3 -and $p.Equipped[0] -ceq 'blade_ember' -and $p.Equipped[1] -ceq 'ratchet_standard' -and $p.Equipped[2] -ceq 'tip_flat' -and $p.EquippedDirection -eq 1 -and !$p.EquippedCosmetic) "Online selection mutated offline equipment: $role/$name"
        Require ($p.Experience -eq 0 -and $p.Wins -eq 0 -and $p.Losses -eq 0 -and $p.CareerWins -eq 0 -and $p.CareerLosses -eq 0 -and $p.CompletedTournaments -eq 0 -and @($p.History).Count -eq 0 -and @($p.ProcessedMatches).Count -eq 0 -and @($p.Achievements).Count -eq 0 -and @($p.ClaimedChallenges).Count -eq 0 -and @($p.TournamentChampionships).Count -eq 0 -and @($p.EncounterClears).Count -eq 0) "Unexpected offline progression: $role/$name"
        $tx=@($p.Transactions)
        Require ($tx.Count -eq 1 -and $tx[0].Type -ceq 'Opening balance' -and $tx[0].Reason -ceq 'Starter grant' -and $tx[0].PreviousBalance -eq 0 -and $tx[0].Amount -gt 0 -and $tx[0].Amount -eq $p.Balance -and $tx[0].NewBalance -eq $p.Balance) "Unexpected offline ledger: $role/$name"
        $saved+=[pscustomobject]@{Name=$name;Balance=$p.Balance;Owned=@($p.Owned);SHA256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
    }
    $unfinished=@(Get-ChildItem -LiteralPath $root -File -Filter 'profile.json.*.tmp' -ErrorAction SilentlyContinue)
    Require ($unfinished.Count -eq 0) "Unfinished profile transaction: $role"
    $profileEvidence+=[pscustomobject]@{Role=$role;Root=$root;ProfileFiles=$saved;Evidence=$(if($saved.Count){'Starter-only persisted profile verified'}else{'No profile file persisted; runtime no-reward marker present'})}
}
Require (@($roots.Values|Sort-Object -Unique).Count -eq 6) 'Shared role root'
Require ($logs.replay -match '(?m)^BCS_SMOKE PASSED replay playback\r?$') 'Missing successful replay playback completion'
$records=@();$previousRound=0
foreach($iteration in 1,2){
    $expected=if($iteration -eq 2){'a=blade_solaris/ratchet_anchor/tip_needle/Right b=blade_frostbite/ratchet_feather/tip_ball/Left stadium=bank'}else{'a=blade_ember/ratchet_standard/tip_ball/Right b=blade_ember/ratchet_standard/tip_ball/Right stadium=standard'}
    $pattern="(?m)^BCS_SMOKE SELECTIONS iteration=$iteration round=(\d+) $([regex]::Escape($expected))\r?$"
    $hostSelection=One-Marker $logs.host $pattern "host iteration $iteration exact loadout"
    $guestSelection=One-Marker $logs[$guestRole] $pattern "guest iteration $iteration exact loadout"
    $round=[int]$hostSelection.Groups[1].Value
    Require ($round -gt 0 -and $round -eq [int]$guestSelection.Groups[1].Value -and ($iteration -eq 1 -or $round -eq ($previousRound+1))) "Peer round ID mismatch at iteration $iteration"
    $previousRound=$round
    $outcomes=@{}
    foreach($role in @('host',$guestRole)){
        $slot=if($role -ceq 'host'){0}else{1}
        $selection=if($slot -eq 0){$hostSelection}else{$guestSelection}
        $lock=One-Marker $logs[$role] "(?m)^BCS_SMOKE SELECTIONS LOCKED iteration=$iteration round=$round\r?$" "$role selection lock"
        $result=One-Marker $logs[$role] "(?m)^BCS_SMOKE RESULT winner=(-?\d+) reason=(\w+) elapsed=([\d.]+) rpmA=([\d.]+) rpmB=([\d.]+) iteration=$iteration round=$round\r?$" "$role result"
        Require ($selection.Index -lt $lock.Index -and $lock.Index -lt $result.Index) "Unordered selection/lock/result: $role iteration $iteration"
        if($iteration -eq 2){
            $blade=if($slot -eq 0){'blade_solaris'}else{'blade_frostbite'}
            $equal=One-Marker $logs[$role] "(?m)^BCS_SMOKE EXPANDED EQUAL ACCESS slot=$slot round=$round blade=$blade\r?$" "$role unowned variant"
            Require ($selection.Index -lt $equal.Index -and $equal.Index -lt $lock.Index) "Unowned variant marker does not precede readiness lock: $role"
        }
        $outcomes[$role]=$result
    }
    Require ($outcomes.host.Value.TrimEnd() -ceq $outcomes[$guestRole].Value.TrimEnd()) "Unequal peer result or round: $iteration"
    $verified=One-Marker $logs.host "(?m)^BCS_SMOKE HOST REPLAY VERIFIED iteration=$iteration round=$round id=([a-f0-9]{32}) frames=(\d+)\r?$" 'host archive verification'
    $guestNone=One-Marker $logs[$guestRole] "(?m)^BCS_SMOKE GUEST NO REPLAY iteration=$iteration round=$round\r?$" 'guest archive absence'
    Require ($verified.Index -gt $outcomes.host.Index -and $guestNone.Index -gt $outcomes[$guestRole].Index) 'Archive evidence precedes terminal result'
    $id=$verified.Groups[1].Value;$frames=[int]$verified.Groups[2].Value
    Require ($frames -gt 1 -and $baseline.HostArchives[$iteration-1].Id -ceq $id) 'Archive ID differs from eighth-pass validation'
    $played=One-Marker $logs.replay "(?m)^BCS_SMOKE HOST REPLAY PLAYED id=$id frames=$frames\r?$" 'actual replay playback'
    $hostFile=Join-Path (Join-Path $roots.host 'Replays') "replay-$id.json"
    $playedFile=Join-Path (Join-Path $roots.replay 'Replays') "replay-$id.json"
    $hash=(Get-FileHash -LiteralPath $hostFile -Algorithm SHA256).Hash
    Require ($hash -ceq (Get-FileHash -LiteralPath $playedFile -Algorithm SHA256).Hash) 'Playback copy differs from host archive'
    foreach($file in @($hostFile,$playedFile)){
        $r=Read-Envelope $file;$md=$r.Metadata
        # Actual v3 schema stores ID strings in nested A/B configurations,
        # and serializes the spin-direction enum as numeric +1 or -1.
        Require ($md.Id -ceq $id -and $md.FrameCount -eq $frames -and $md.Mode -eq 3 -and $md.HostAuthoritative) "Unexpected replay identity: $file"
        if($iteration -eq 2){
            Require ($md.A.BladeId -ceq 'blade_solaris' -and $md.A.RatchetId -ceq 'ratchet_anchor' -and $md.A.TipId -ceq 'tip_needle' -and $md.A.Direction -eq 1 -and $md.B.BladeId -ceq 'blade_frostbite' -and $md.B.RatchetId -ceq 'ratchet_feather' -and $md.B.TipId -ceq 'tip_ball' -and $md.B.Direction -eq -1 -and $md.StadiumId -ceq 'bank') "Replay did not preserve Prestige variant identities: $file"
        }else{
            Require ($md.A.BladeId -ceq 'blade_ember' -and $md.B.BladeId -ceq 'blade_ember' -and $md.A.RatchetId -ceq 'ratchet_standard' -and $md.B.RatchetId -ceq 'ratchet_standard' -and $md.A.TipId -ceq 'tip_ball' -and $md.B.TipId -ceq 'tip_ball' -and $md.A.Direction -eq 1 -and $md.B.Direction -eq 1 -and $md.StadiumId -ceq 'standard') "Round-one replay loadout differs from replicated selection: $file"
        }
    }
    $records+=[pscustomobject]@{Iteration=$iteration;Round=$round;Selection=$expected;UnownedEqualAccessVerified=($iteration -eq 2);Id=$id;Frames=$frames;A=$md.A;B=$md.B;StadiumId=$md.StadiumId;Winner=$md.Winner;Reason=$baseline.HostArchives[$iteration-1].Reason;Duration=$md.Duration;RpmA=$baseline.HostArchives[$iteration-1].RpmA;RpmB=$baseline.HostArchives[$iteration-1].RpmB;SHA256=$hash;PlayedCopyVerified=$true}
}
[pscustomobject]@{Status='PASS';LogDir=$LogDir;GuestRole=$guestRole;EighthPassChecks=$baseline;ReplicatedRounds=$records;RoleProfileEvidence=$profileEvidence;NoOfflineOwnershipGrants=$true;NoLocalRewards=$true}|ConvertTo-Json -Depth 9
