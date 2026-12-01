param(
    [Parameter(Mandatory=$true)][string]$Root
)
$ErrorActionPreference='Stop'
# Read-only independent check of a completed isolated eighth-pass graphical run.
# Never pass the normal application profile directory.
$Root=(Resolve-Path -LiteralPath $Root).Path
if ((Split-Path (Split-Path $Root -Parent) -Leaf) -ne 'OfflineQA' -or
    (Split-Path $Root -Leaf) -notmatch '^[0-9a-f]{32}$') { throw 'An isolated OfflineQA GUID directory is required.' }
function Require([bool]$condition,[string]$message) { if(!$condition){throw $message} }
function Read-Envelope([string]$path,[int]$version) {
    $e=Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
    Require ($e.Version -eq $version) "Unexpected envelope version: $path"
    $sha=[System.Security.Cryptography.SHA256]::Create()
    try { $hash=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([string]$e.Payload)))).Replace('-','') }
    finally { $sha.Dispose() }
    Require ($hash -ieq $e.Checksum) "Checksum mismatch: $path"
    return ($e.Payload | ConvertFrom-Json)
}
$p=Read-Envelope (Join-Path $Root 'profile.json') 3
Require ($p.Version -eq 3) 'Profile schema mismatch'
$tx=@($p.Transactions)
Require ($tx.Count -gt 0 -and @($tx.Id | Sort-Object -Unique).Count -eq $tx.Count) 'Missing or duplicate ledger ID'
$last=0L
foreach($t in $tx) {
    Require ($t.PreviousBalance -eq $last -and ([long]$t.PreviousBalance+[long]$t.Amount) -eq [long]$t.NewBalance -and $t.NewBalance -ge 0) "Broken ledger: $($t.Id)"
    $last=[long]$t.NewBalance
}
Require ($last -eq $p.Balance) 'Ledger does not reconcile to profile'
Require (@($p.Equipped).Count -eq 3 -and @($p.Equipped | Where-Object {$_ -notin $p.Owned}).Count -eq 0) 'Unowned equipped part'
Require (!$p.EquippedCosmetic -or $p.EquippedCosmetic -in $p.Owned) 'Unowned equipped cosmetic'
Require (@($p.LabPresets).Count -eq 3 -and @($p.LabPresets | Where-Object {$null -eq $_ -or !$_.BladeA -or !$_.BladeB}).Count -eq 0) 'Incomplete lab slots'
Require (@($p.ProcessedMatches | Sort-Object -Unique).Count -eq @($p.ProcessedMatches).Count) 'Duplicate processed match'
$cups=@{rookie_cup=2;rift_cup=1;elite_cup=1;endurance_cup=1;masters_cup=1}
$titles=@($p.TournamentChampionships)
Require ($p.CompletedTournaments -eq 6 -and $titles.Count -eq 6 -and @($titles.RunId | Sort-Object -Unique).Count -eq 6) 'Invalid title history'
foreach($id in $cups.Keys){Require (@($titles|Where-Object {$_.TournamentId -ceq $id}).Count -eq $cups[$id]) "Title count: $id"}
foreach($t in $titles){Require (@($tx|Where-Object {$_.Type -ceq 'Tournament reward' -and $_.Reason -ceq $t.RunId}).Count -eq 1) "Missing/duplicate title reward: $($t.RunId)"}
Require (@($tx|Where-Object {$_.Type -ceq 'Tournament reward'}).Count -eq 6) 'Extra title reward'
$bonuses=@{circuit_guard=110;rift_pursuit=130;vortex_reserve=150;prism_trial=190}
$clears=@($p.EncounterClears)
Require ($clears.Count -eq 4 -and @($clears.EncounterId|Sort-Object -Unique).Count -eq 4 -and @($clears.MatchId|Sort-Object -Unique).Count -eq 4) 'Invalid encounter clear history'
foreach($c in $clears){
    Require ($bonuses.ContainsKey([string]$c.EncounterId) -and $c.MatchId -in $p.ProcessedMatches) 'Unknown encounter or unprocessed match'
    Require (@($p.History|Where-Object {$_.MatchId -ceq $c.MatchId -and $_.Mode -eq 2 -and $_.Win}).Count -eq 1) "Missing qualifying career win: $($c.EncounterId)"
    Require (@($tx|Where-Object {$_.Type -ceq 'Encounter reward' -and $_.Reason -ceq $c.EncounterId -and $_.Amount -eq $bonuses[$c.EncounterId]}).Count -eq 1) "Incorrect first-clear reward: $($c.EncounterId)"
}
Require (@($tx|Where-Object {$_.Type -ceq 'Encounter reward'}).Count -eq 4) 'Extra encounter reward'
foreach($id in $p.ProcessedMatches){Require (@($tx|Where-Object {$_.Type -ceq 'Match reward' -and $_.Reason -ceq $id}).Count -eq 1) "Missing/duplicate match reward: $id"}
$files=@(Get-ChildItem -LiteralPath (Join-Path $Root 'Replays') -File -Filter 'replay-*.json')
$bytes=($files|Measure-Object Length -Sum).Sum
Require ($files.Count -eq 20 -and $bytes -le 32MB) 'Replay retention limits failed'
$contexts=@()
foreach($f in $files){
    Require ($f.Length -le 2MB) "Oversized replay: $($f.Name)"
    $r=Read-Envelope $f.FullName 3
    $m=$r.Metadata
    $final=$r.Frames[-1]
    Require ($f.Name -ceq ('replay-'+$m.Id+'.json') -and $m.FrameCount -eq @($r.Frames).Count -and $m.CollisionCount -eq @($r.Collisions).Count -and $m.CollisionCount -le 2048) "Archive identity/count mismatch: $($f.Name)"
    Require ($m.HasMeasuredReport -and $m.CollisionTrackStatus -eq 1 -and $m.HasLaunchInputs -and !$m.HostAuthoritative -and $m.Mode -ne 3) "Missing measured local provenance: $($f.Name)"
    Require ($m.Winner -eq $final.Winner -and $m.Reason -eq $final.Reason -and $m.Duration -eq $final.Time -and $r.MeasuredReport.Winner -eq $m.Winner -and $r.MeasuredReport.Reason -eq $m.Reason -and $r.MeasuredReport.Duration -eq $m.Duration) "Terminal evidence mismatch: $($f.Name)"
    Require ($m.LaunchA.Direction -eq $m.A.Direction -and $m.LaunchB.Direction -eq $m.B.Direction) "Launch direction mismatch: $($f.Name)"
    if($m.EncounterId){
        Require ($m.Mode -eq 2 -and $bonuses.ContainsKey([string]$m.EncounterId)) "Invalid encounter context: $($f.Name)"
        $contexts+=[pscustomobject]@{EncounterId=$m.EncounterId;MatchId=$m.Id;Winner=$m.Winner;Reason=$m.Reason;Duration=$m.Duration;Quality=$m.LaunchA.Quality}
    }
}
Require ($contexts.Count -eq 6) 'Expected all six encounter recordings within retained archive'
foreach($c in $clears){Require (@($contexts|Where-Object {$_.MatchId -ceq $c.MatchId -and $_.EncounterId -ceq $c.EncounterId -and $_.Winner -eq 0}).Count -eq 1) "First-clear archive missing: $($c.EncounterId)"}
$migrations=@()
foreach($name in 'v1','v2','v3'){
    $f=Read-Envelope (Join-Path $Root "MigrationFixtures/$name.json") 3
    Require ($f.Version -eq 3) "Migrated payload schema: $name"
    $migrations+=$name
}
$future=Get-Content -LiteralPath (Join-Path $Root 'MigrationFixtures/future.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Require ($future.Version -eq 99) 'Future fixture not preserved'
[pscustomobject]@{
    Status='PASS';Root=$Root;Balance=$p.Balance;Experience=$p.Experience;
    Wins=$p.Wins;Losses=$p.Losses;CareerWins=$p.CareerWins;CareerLosses=$p.CareerLosses;
    Transactions=$tx.Count;ProcessedMatches=@($p.ProcessedMatches).Count;Claims=@($p.ClaimedChallenges).Count;
    Achievements=@($p.Achievements).Count;Titles=$titles;EncounterClears=$clears;
    LabSlots=@($p.LabPresets).Count;Replays=$files.Count;ReplayBytes=$bytes;
    EncounterReplays=$contexts;MigratedFixtures=$migrations;FutureFixtureVersion=$future.Version
}|ConvertTo-Json -Depth 7
