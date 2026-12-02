param(
    [Parameter(Mandatory=$true)][string]$RunDirectory,
    [Parameter(Mandatory=$true)][string]$PlayerExe,
    [Parameter(Mandatory=$true)][ValidateSet('1000x600','1920x1080')][string]$Resolution
)
$ErrorActionPreference='Stop'
# Read-only independent checks; the separate archive-integrity validator must also pass.
function Require([bool]$ok,[string]$message){if(!$ok){throw $message}}
function Read-Profile([string]$file){
    $e=Get-Content -LiteralPath $file -Raw -Encoding UTF8|ConvertFrom-Json
    Require ($e.Version -eq 3 -and $e.Payload -is [string] -and $e.Checksum -match '^[0-9A-Fa-f]{64}$') "Invalid envelope: $file"
    $sha=[Security.Cryptography.SHA256]::Create()
    try{$hash=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($e.Payload))).Replace('-','')}
    finally{$sha.Dispose()}
    Require ($hash -ieq $e.Checksum) "Invalid payload checksum: $file"
    $p=$e.Payload|ConvertFrom-Json
    Require ($p.Version -eq 3) "Invalid schema: $file"
    $tx=@($p.Transactions); $balance=0L
    Require (@($tx.Id|Sort-Object -Unique).Count -eq $tx.Count) "Duplicate ledger IDs: $file"
    foreach($t in $tx){Require ($t.PreviousBalance -eq $balance -and ([long]$t.PreviousBalance+[long]$t.Amount) -eq [long]$t.NewBalance -and $t.NewBalance -ge 0) "Broken ledger: $file"; $balance=$t.NewBalance}
    Require ($balance -eq $p.Balance) "Balance mismatch: $file"
    return $p
}
$dir=(Resolve-Path -LiteralPath $RunDirectory).Path
$exe=(Resolve-Path -LiteralPath $PlayerExe).Path
$assembly=Join-Path (Split-Path $exe) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'
$s=Get-Content -LiteralPath (Join-Path $dir 'Status.json') -Raw -Encoding UTF8|ConvertFrom-Json
$log=Join-Path $dir 'Player.log'; $lines=@(Get-Content -LiteralPath $log -Encoding UTF8)
Require ($s.status -ceq 'Passed' -and $s.exitCode -eq 0 -and [int](Get-Content (Join-Path $dir 'Exit.txt') -Raw) -eq 0 -and $s.mode -ceq 'career-outcome' -and $s.resolution -ceq $Resolution) 'Actual exit or requested mode/resolution missing'
Require ($s.exeSha256 -ceq (Get-FileHash $exe).Hash -and $s.assemblySha256 -ceq (Get-FileHash $assembly).Hash) 'Binary identity mismatch'
$terminal=@($lines|Where-Object {$_ -match '^CAREER_OUTCOME_QA (SUCCESS|FAILURE) assertions='})
$count=@($lines|Where-Object {$_ -match '^CAREER_OUTCOME_QA PASS '}).Count
Require ($terminal.Count -eq 1 -and $terminal[0] -ceq $s.terminalMarker -and $terminal[0] -match '^CAREER_OUTCOME_QA SUCCESS assertions=(\d+) ' -and [int]$Matches[1] -eq $count) 'Missing or inconsistent terminal assertion marker'
Require (@($lines|Where-Object {$_ -match '^CAREER_OUTCOME_QA (UNEXPECTED_QUIT|FAILURE)|NullReferenceException|Unhandled Exception|Crash!!!'}).Count -eq 0) 'Unexpected failure marker'
$records=@($lines|Where-Object {$_ -match '^CAREER_OUTCOME_QA MATCH '})
Require ($records.Count -eq 4 -and @($records|Where-Object {$_ -match '^CAREER_OUTCOME_QA MATCH mode=Career .*winner=0 reason='}).Count -eq 3 -and $records[-1] -match '^CAREER_OUTCOME_QA MATCH mode=Career .*winner=1 reason=') 'Expected three Rookie wins and one real Elite loss'
Require (@($lines|Where-Object {$_ -match '^Profile save failed:'}).Count -ge 2) 'Expected real failed disk writes (initial and blocked retry)'
foreach($marker in @('actual Elite defeat completed but real profile write failed','failed write exposes retry instead of advancing bracket','retry commits original measured match without another battle','duplicate actual result rejected without disk mutation','legitimate Escape returns to menu without fabricated result or bracket advance','Escape and abandonment grant zero currency XP titles or replay','normal keyboard preference untouched')){
    Require (@($lines|Where-Object {$_ -ceq ('CAREER_OUTCOME_QA PASS '+$marker)}).Count -eq 1) "Missing explicit assertion: $marker"
}
$loss=@($lines|Where-Object {$_ -match '^CAREER_OUTCOME_QA ELIMINATED run=([0-9a-f]{32}) match=([0-9a-f]{32}) replaySHA256=([A-F0-9]{64})$'})
Require ($loss.Count -eq 1) 'Missing actual elimination identity'
$m=[regex]::Match($loss[0],'run=([0-9a-f]{32}) match=([0-9a-f]{32}) replaySHA256=([A-F0-9]{64})'); $eliteRun=$m.Groups[1].Value;$lossId=$m.Groups[2].Value;$replayHash=$m.Groups[3].Value
$abandon=@($lines|Where-Object {$_ -match '^CAREER_OUTCOME_QA ABANDONED run=([0-9a-f]{32}) unfinishedMatch=([0-9a-f]{32}) coins=\d+ xp=\d+$'})
Require ($abandon.Count -eq 1) 'Missing actual abandonment identity'
$m=[regex]::Match($abandon[0],'run=([0-9a-f]{32}) unfinishedMatch=([0-9a-f]{32})');$abandonId=$m.Groups[1].Value;$unfinishedId=$m.Groups[2].Value
Require ($eliteRun -cne $abandonId -and $lossId -cne $unfinishedId) 'Run or match identity reused'
$root=(Resolve-Path -LiteralPath $s.root).Path
Require ((Split-Path (Split-Path $root -Parent) -Leaf) -ceq 'CareerOutcomeQA' -and (Split-Path $root -Leaf) -match '^[0-9a-f]{32}$') 'Not an isolated outcome root'
$begin=@($lines|Where-Object {$_ -match '^CAREER_OUTCOME_QA BEGIN root='});Require ($begin.Count -eq 1 -and (Resolve-Path ($begin[0] -replace '^CAREER_OUTCOME_QA BEGIN root=','')).Path -ieq $root) 'Root provenance mismatch'
$c=Join-Path $root 'OutcomeCheckpoints';$a=Join-Path $c 'before-blocked-loss';$b=Join-Path $c 'after-blocked-retry';$e=Join-Path $c 'committed-elimination';$z=Join-Path $c 'committed-abandonment'
$checkpointHashes=@(foreach($path in @($a,$b,$e,$z,$root)){foreach($name in @('profile.json','profile.json.bak')){$f=Join-Path $path $name; $null=Read-Profile $f;[pscustomobject]@{Path=$f;SHA256=(Get-FileHash -LiteralPath $f).Hash}}})
foreach($name in @('profile.json','profile.json.bak')){Require ((Get-FileHash (Join-Path $a $name)).Hash -ceq (Get-FileHash (Join-Path $b $name)).Hash) "Blocked retry modified $name";Require ((Get-FileHash (Join-Path $z $name)).Hash -ceq (Get-FileHash (Join-Path $root $name)).Hash) "Final profile differs from committed abandonment $name"}
$before=Read-Profile (Join-Path $a 'profile.json');$eliminated=Read-Profile (Join-Path $e 'profile.json');$final=Read-Profile (Join-Path $root 'profile.json');$finalBackup=Read-Profile (Join-Path $root 'profile.json.bak')
Require ($before.Tournament.Status -eq 0 -and $before.Tournament.RunId -ceq $eliteRun -and $before.Tournament.TournamentId -ceq 'elite_cup' -and $before.Tournament.RoundIndex -eq 0 -and @($before.Tournament.MatchIds).Count -eq 0 -and $before.CareerWins -eq 3 -and $before.CareerLosses -eq 0) 'Invalid pre-loss snapshot'
Require ($eliminated.Tournament.Status -eq 1 -and $eliminated.Tournament.RunId -ceq $eliteRun -and $eliminated.Tournament.RoundIndex -eq 1 -and @($eliminated.Tournament.MatchIds).Count -eq 1 -and $eliminated.Tournament.MatchIds[0] -ceq $lossId -and $eliminated.CareerWins -eq 3 -and $eliminated.CareerLosses -eq 1) 'Invalid committed elimination snapshot'
Require ($eliminated.Revision -eq $before.Revision+1 -and @($eliminated.Transactions).Count -eq @($before.Transactions).Count+1 -and @($eliminated.ProcessedMatches).Count -eq @($before.ProcessedMatches).Count+1 -and $eliminated.ProcessedMatches[-1] -ceq $lossId) 'Retry must make exactly one commit'
Require ((Get-FileHash (Join-Path $e 'profile.json.bak')).Hash -ceq (Get-FileHash (Join-Path $a 'profile.json')).Hash) 'Successful retry backup does not equal prior primary'
$grant=@($eliminated.Transactions|Where-Object {$_.Type -ceq 'Match reward' -and $_.Reason -ceq $lossId});Require ($grant.Count -eq 1 -and $grant[0].PreviousBalance -eq $before.Balance -and $grant[0].NewBalance -eq $eliminated.Balance -and $grant[0].Amount -gt 0 -and $eliminated.Experience -gt $before.Experience) 'Ordinary loss reward does not reconcile'
Require ($final.Tournament.Status -eq 3 -and $final.Tournament.RunId -ceq $abandonId -and $final.Tournament.TournamentId -ceq 'elite_cup' -and $final.Tournament.RoundIndex -eq 0 -and @($final.Tournament.MatchIds).Count -eq 0) 'Invalid abandonment state'
Require ($finalBackup.Tournament.Status -eq 0 -and $finalBackup.Tournament.RunId -ceq $abandonId -and $finalBackup.Tournament.RoundIndex -eq 0 -and $finalBackup.Revision+1 -eq $final.Revision) 'Abandonment backup not the preceding active run'
Require ($final.Balance -eq $eliminated.Balance -and $final.Experience -eq $eliminated.Experience -and $final.Revision -eq $eliminated.Revision+2 -and @($final.History).Count -eq 4 -and @($final.Transactions).Count -eq @($eliminated.Transactions).Count -and $unfinishedId -cnotin $final.ProcessedMatches) 'Abandonment changed progression or invented a result'
Require (@($final.History|Where-Object {$_.MatchId -ceq $lossId -and $_.Mode -eq 2 -and !$_.Win}).Count -eq 1 -and $final.CompletedTournaments -eq 1 -and @($final.TournamentChampionships).Count -eq 1 -and $final.TournamentChampionships[0].TournamentId -ceq 'rookie_cup' -and @($final.Transactions|Where-Object {$_.Type -ceq 'Tournament reward' -and $_.Reason -cin @($eliteRun,$abandonId)}).Count -eq 0) 'Title/history integrity'
$rf=Join-Path (Join-Path $root 'Replays') ('replay-'+$lossId+'.json');Require ((Get-FileHash $rf).Hash -ceq $replayHash -and @(Get-ChildItem (Join-Path $root 'Replays') -Filter 'replay-*.json' -File).Count -eq 4 -and !(Test-Path (Join-Path (Join-Path $root 'Replays') ('replay-'+$unfinishedId+'.json')))) 'Replay integrity/count mismatch'
$r=((Get-Content -LiteralPath $rf -Raw -Encoding UTF8|ConvertFrom-Json).Payload|ConvertFrom-Json);Require ($r.Metadata.Winner -eq 1 -and $r.Metadata.Mode -eq 2 -and $r.Metadata.HasMeasuredReport -and $r.Metadata.LaunchA.Quality -ge .043 -and $r.Metadata.LaunchA.Quality -le .057 -and $r.Metadata.LaunchA.Angle -eq 25 -and $r.Metadata.A.BladeId -ceq 'blade_ember' -and $r.Metadata.A.TipId -ceq 'tip_flat') 'Actual low-quality legal launch provenance missing'
$w,$h=$Resolution.Split('x')|ForEach-Object {[int]$_};$pngDir=Join-Path $root 'CareerScreenshots';$names=@('01-rookie-earned','02-elite-rival','03-elite-loss-save-blocked','04-elite-loss-committed','05-elite-eliminated-bracket','06-elite-active-before-abandon','07-elite-abandoned-bracket','08-return-home')
Require (@(Get-ChildItem $pngDir -File -Filter '*.png').Count -eq $names.Count) 'Unexpected screenshot count'
$pngs=@(foreach($name in $names){$f=Join-Path $pngDir ($name+'.png');$bytes=[IO.File]::ReadAllBytes($f);Require ($bytes.Length -ge 45 -and [BitConverter]::ToString($bytes[0..15]) -ceq '89-50-4E-47-0D-0A-1A-0A-00-00-00-0D-49-48-44-52' -and [BitConverter]::ToString($bytes[($bytes.Length-12)..($bytes.Length-1)]) -ceq '00-00-00-00-49-45-4E-44-AE-42-60-82') "Incomplete PNG: $name"; $width=([long]$bytes[16]*16777216)+([long]$bytes[17]*65536)+([long]$bytes[18]*256)+$bytes[19];$height=([long]$bytes[20]*16777216)+([long]$bytes[21]*65536)+([long]$bytes[22]*256)+$bytes[23];Require ($width -eq $w -and $height -eq $h) "Wrong PNG size: $name";[pscustomobject]@{Name=$name;Width=$width;Height=$height;SHA256=(Get-FileHash $f).Hash}})
[pscustomobject]@{Status='PASS';Scope='Actual isolated standalone loss, blocked-save retry, elimination, Escape and abandonment; independent archive validator also required';Root=$root;Resolution=$Resolution;AssemblySHA256=$s.assemblySha256;Assertions=$count;Matches=$records.Count;LossMatch=[string]$records[-1];EliteRun=$eliteRun;LossId=$lossId;AbandonRun=$abandonId;UnfinishedMatch=$unfinishedId;ReplaySHA256=$replayHash;LossSUPI=$grant[0].Amount;LossXP=$eliminated.Experience-$before.Experience;Balance=$final.Balance;XP=$final.Experience;Screenshots=$pngs.Count;Pngs=$pngs;CheckpointHashes=$checkpointHashes;LogSHA256=(Get-FileHash $log).Hash}|ConvertTo-Json -Depth 6
