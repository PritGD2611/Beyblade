param(
    [Parameter(Mandatory=$true)][string]$RunDirectory,
    [Parameter(Mandatory=$true)][ValidateSet('1000x600','1920x1080')][string]$Resolution,
    [Parameter(Mandatory=$true)][string]$IdentityPath
)
$ErrorActionPreference='Stop'
# Supplemental read-only validator for actual Elite and defeat capture provenance.
# The full offline and archive validators remain independent mandatory gates.
function Require([bool]$condition,[string]$message){if(!$condition){throw $message}}
$run=(Resolve-Path -LiteralPath $RunDirectory).Path
$id=Get-Content -LiteralPath $IdentityPath -Raw -Encoding UTF8|ConvertFrom-Json
$status=Get-Content -LiteralPath (Join-Path $run 'Status.json') -Raw -Encoding UTF8|ConvertFrom-Json
$disk=Get-Content -LiteralPath (Join-Path $run 'IndependentValidation.json') -Raw -Encoding UTF8|ConvertFrom-Json
$log=Join-Path $run 'Player.log'
$lines=@(Get-Content -LiteralPath $log -Encoding UTF8)
$exit=[int](Get-Content -LiteralPath (Join-Path $run 'Exit.txt') -Raw)
Require ($status.status -ceq 'Passed' -and $status.exitCode -eq 0 -and $exit -eq 0 -and $status.mode -ceq 'offline' -and $status.resolution -ceq $Resolution) 'Offline exit or requested resolution not verified'
Require ($status.assemblySHA256 -ceq $id.AssemblySHA256 -and $status.exeSHA256 -ceq $id.ExecutableSHA256) 'Run binary differs from accepted identity'
Require ($disk.Status -ceq 'PASS' -and $disk.Log.SHA256 -ceq (Get-FileHash -LiteralPath $log).Hash) 'Full independent disk/log validation missing or stale'
$terminal=@($lines|Where-Object {$_ -match '^OFFLINE_QA (SUCCESS|FAILURE) assertions='})
$pass=@($lines|Where-Object {$_ -match '^OFFLINE_QA PASS '}).Count
Require ($terminal.Count -eq 1 -and $terminal[0] -ceq $status.terminalMarker -and $terminal[0] -match '^OFFLINE_QA SUCCESS assertions=(\d+) ' -and [int]$Matches[1] -eq $pass -and $pass -eq $disk.Log.Assertions) 'Terminal assertion reconciliation failed'
Require (@($lines|Where-Object {$_ -match '^OFFLINE_QA (UNEXPECTED_QUIT|FAILURE)' }).Count -eq 0) 'Unexpected quit or failure marker'
Require (@($lines|Where-Object {$_ -match ('^OFFLINE_QA HARDWARE screen='+$Resolution+' ')}).Count -eq 1) 'Actual rendered resolution does not match requested'
$matchRecords=@($lines|Where-Object {$_ -match '^OFFLINE_QA MATCH '})
Require ($matchRecords.Count -eq $disk.Log.Matches -and $matchRecords.Count -eq 30) 'Expected complete 30-match offline scenario'
$root=(Resolve-Path -LiteralPath $status.root).Path
Require ((Split-Path (Split-Path $root -Parent) -Leaf) -ceq 'OfflineQA' -and (Split-Path $root -Leaf) -match '^[0-9a-f]{32}$' -and $disk.Root -ieq $root) 'Expected isolated audited offline root'
$width,$height=$Resolution.Split('x')|ForEach-Object {[int]$_}
$captureNames=@('ordinary-career-debrief','achievements','elite-champion-bracket')
$elite=@($lines|Where-Object {$_ -match '^OFFLINE_QA PASS unique Career capture: elite-champion-attempt-[12]$'})
Require ($elite.Count -eq 1) 'Unique actual Elite championship capture missing'
$eliteName=$elite[0] -replace '^OFFLINE_QA PASS unique Career capture: ',''
$captureNames+=$eliteName
$elimination=@($lines|Where-Object {$_ -match '^OFFLINE_QA PASS unique Career capture: elite-eliminated-attempt-[12]$'})
foreach($line in $elimination){$captureNames+=($line -replace '^OFFLINE_QA PASS unique Career capture: ','')}
Require (@($lines|Where-Object {$_ -ceq 'OFFLINE_QA PASS championship celebration matches committed tournament outcome: Elite Cup'}).Count -eq 1) 'Committed Elite championship presentation assertion missing'
Require (@($lines|Where-Object {$_ -ceq 'OFFLINE_QA PASS Elite terminal bracket displayed on return'}).Count -eq 1) 'Actual Elite terminal bracket assertion missing'
$champIndex=[array]::IndexOf($lines,$elite[0]); $previousMatch=@($lines[0..($champIndex-1)]|Where-Object {$_ -match '^OFFLINE_QA MATCH '})[-1]
Require ($previousMatch -match '^OFFLINE_QA MATCH mode=Career .*winner=0 reason=') 'Elite championship capture not preceded by real victory'
$ordinary=@($lines|Where-Object {$_ -ceq 'OFFLINE_QA PASS unique Career capture: ordinary-career-debrief'})
Require ($ordinary.Count -eq 1) 'Ordinary career capture missing'
$ordinaryIndex=[array]::IndexOf($lines,$ordinary[0]);$ordinaryMatch=@($lines[0..($ordinaryIndex-1)]|Where-Object {$_ -match '^OFFLINE_QA MATCH '})[-1]
Require ($ordinaryMatch -match '^OFFLINE_QA MATCH mode=Career ') 'Ordinary career capture has no measured Career result'
$defeat=@($lines|Where-Object {$_ -match '^OFFLINE_QA ENCOUNTER id=rift_pursuit match=[0-9a-f]{32} objective=False firstClear=False winner=1 '})
Require ($defeat.Count -eq 1) 'Actual Career defeat/failed objective evidence missing'
$defeatId=[regex]::Match($defeat[0],'match=([0-9a-f]{32})').Groups[1].Value
$defeatReplay=@($disk.EncounterReplays|Where-Object {$_.MatchId -ceq $defeatId -and $_.EncounterId -ceq 'rift_pursuit' -and $_.Winner -eq 1})
Require ($defeatReplay.Count -eq 1) 'Actual defeated encounter not reconciled to independent replay evidence'
$title=@($disk.Titles|Where-Object {$_.TournamentId -ceq 'elite_cup'})
Require ($title.Count -eq 1) 'Persisted Elite title missing or duplicated'
$profileEnvelope=Get-Content -LiteralPath (Join-Path $root 'profile.json') -Raw -Encoding UTF8|ConvertFrom-Json
$profile=$profileEnvelope.Payload|ConvertFrom-Json
Require ((Get-FileHash -LiteralPath (Join-Path $root 'profile.json')).Hash -ceq $disk.ProfileSHA256) 'Audited primary bytes changed'
Require (@($profile.Transactions|Where-Object {$_.Type -ceq 'Tournament reward' -and $_.Reason -ceq $title[0].RunId -and $_.Amount -eq 400}).Count -eq 1) 'Elite award not independently reconciled'
Require (@($profile.History|Where-Object {$_.MatchId -ceq $defeatId -and $_.Mode -eq 2 -and !$_.Win}).Count -eq 1) 'Defeat missing from committed history'
function Png([string]$path){
    $f=Get-Item -LiteralPath $path;$bytes=[IO.File]::ReadAllBytes($f.FullName)
    Require ($bytes.Length -ge 45 -and [BitConverter]::ToString($bytes[0..15]) -ceq '89-50-4E-47-0D-0A-1A-0A-00-00-00-0D-49-48-44-52' -and [BitConverter]::ToString($bytes[($bytes.Length-12)..($bytes.Length-1)]) -ceq '00-00-00-00-49-45-4E-44-AE-42-60-82') "Incomplete PNG $path"
    $w=([long]$bytes[16]*16777216)+([long]$bytes[17]*65536)+([long]$bytes[18]*256)+$bytes[19]
    $h=([long]$bytes[20]*16777216)+([long]$bytes[21]*65536)+([long]$bytes[22]*256)+$bytes[23]
    Require ($w -eq $width -and $h -eq $height) "Wrong actual pixel dimensions $path ($w x $h)"
    [pscustomobject]@{Path=$f.FullName;Name=$f.Name;Width=$w;Height=$h;Bytes=$f.Length;SHA256=(Get-FileHash -LiteralPath $path).Hash}
}
$careerDir=Join-Path $root 'CareerScreenshots'
Require (@(Get-ChildItem -LiteralPath $careerDir -File -Filter '*.png').Count -eq $captureNames.Count) 'Unexpected Career screenshot count'
$careerPngs=@(foreach($name in $captureNames){Png (Join-Path $careerDir ($name+'.png'))})
$baseline=@(foreach($item in $disk.Pngs){$p=Png (Join-Path (Join-Path $root 'Screenshots') $item.Name);Require ($p.SHA256 -ceq $item.SHA256) 'Baseline PNG hash differs from independent validation';$p})
Require ($baseline.Count -eq 25) 'Baseline screenshot coverage incomplete'
[pscustomobject]@{Status='PASS';Scope='Supplemental exact-binary offline outcome screenshot provenance, not human pixel-quality certification';AssemblySHA256=$status.assemblySHA256;Resolution=$Resolution;Root=$root;Assertions=$pass;Matches=$matchRecords.Count;EliteChampionMatch=[string]$previousMatch;EliteTitleRunId=$title[0].RunId;EliteReward=400;EliteEliminationCaptures=$elimination.Count;OrdinaryCareerMatch=[string]$ordinaryMatch;ActualEncounterDefeat=$defeatReplay[0];CareerPngs=$careerPngs;BaselinePngs=$baseline;TotalPngs=$careerPngs.Count+$baseline.Count;LogSHA256=$disk.Log.SHA256}|ConvertTo-Json -Depth 6
