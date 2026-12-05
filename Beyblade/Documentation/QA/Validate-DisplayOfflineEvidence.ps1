[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$RunDirectory,
    [Parameter(Mandatory=$true)][string]$BuildIdentityPath,
    [string]$DataRoot
)
$ErrorActionPreference='Stop'
# Current full indexed OfflineRegression route, not a legacy 30-match gate.
# All failed cup attempts are retained; each of six championship runs may
# use at most four attempts. A terminal success is mandatory before data access.
# ReplayLibrary now supports schema 4 for indexed rosters, 12 MiB/file and
# 64 MiB total (20 files), rather than legacy duel-only 2/32 MiB bounds.
function Require([bool]$ok,[string]$why){if(!$ok){throw $why}}
function Full([string]$path){(Resolve-Path -LiteralPath $path).Path}
function Hash([string]$path){(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
function Json([string]$path){Get-Content -LiteralPath $path -Raw -Encoding UTF8|ConvertFrom-Json}
function Envelope([string]$path){
    Require ((Get-Item -LiteralPath $path).Length -le 12MB) "Oversized envelope: $path"
    $e=Json $path
    Require ($e.Payload -is [string] -and $e.Checksum -match '^[a-f0-9]{64}$') "Invalid envelope: $path"
    $sha=[Security.Cryptography.SHA256]::Create()
    try{$h=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($e.Payload)))).Replace('-','')}
    finally{$sha.Dispose()}
    Require ($h -ieq $e.Checksum) "Invalid checksum: $path"
    [pscustomobject]@{Version=$e.Version;Payload=($e.Payload|ConvertFrom-Json)}
}
function Parse-Matches([string[]]$lines){
    $modes=@('Practice','SinglePlayer','Career')
    $reasons=@('None','SpinOut','RingOut','Burst','Timeout','Draw','Disconnect')
    for($i=0;$i -lt $lines.Count;$i++){
        if($lines[$i] -cnotmatch '^OFFLINE_QA MATCH '){continue}
        $m=[regex]::Match($lines[$i],'^OFFLINE_QA MATCH mode=(Practice|SinglePlayer|Career) difficulty=(Easy|Normal|Hard) winner=(-?\d+) reason=(SpinOut|RingOut|Burst|Timeout|Draw|Disconnect) simulationSeconds=(\d+\.\d{2}) frames=([1-9]\d*) meanFps=([\d.]+) meanFrameMs=([\d.]+) p95FrameMs=([\d.]+) substeps=([1-9]\d*) meanSubstepUs=([\d.]+) peakCallMs=([\d.]+) competitors=(\d+)$')
        Require $m.Success "Malformed actual match at line $i."
        $n=[int]$m.Groups[13].Value;$winner=[int]$m.Groups[3].Value
        $duration=[double]::Parse($m.Groups[5].Value,[Globalization.CultureInfo]::InvariantCulture)
        $reason=[array]::IndexOf($reasons,$m.Groups[4].Value)
        Require ($n -ge 2 -and $n -le 8 -and $winner -ge -1 -and $winner -lt $n -and $duration -gt 0 -and $reason -ne 6 -and
            ($winner -eq -1) -eq ($reason -eq 5)) "Invalid local terminal outcome at line $i."
        [pscustomobject]@{Line=$i;Mode=[array]::IndexOf($modes,$m.Groups[1].Value);Difficulty=$m.Groups[2].Value;Winner=$winner;Reason=$reason;Duration=$duration;Count=$n;HistoryId=$null;Cup=$null;Attempt=$null;Round=$null;Encounter=$null;Stadium=$null}
    }
}
function Pass([string]$marker,[int]$count=1){
    Require (@($passes|Where-Object {$_ -ceq ('OFFLINE_QA PASS '+$marker)}).Count -eq $count) "Missing or duplicated assertion: $marker (expected $count)."
}
function Match-At([int]$index,[int]$mode,[int]$count,[string]$difficulty){
    Require ($index -lt $routeMatches.Count) "Missing match $($index+1)."
    $m=$routeMatches[$index]
    Require ($m.Mode -eq $mode -and ($count -eq 0 -or $m.Count -eq $count) -and
        (!$difficulty -or $m.Difficulty -ceq $difficulty)) "Unexpected route match $($index+1)."
    return $m
}
function Between-Matches([int]$index,[bool]$before){
    if($before){$first=if($index -eq 0){0}else{$routeMatches[$index-1].Line+1};$last=$routeMatches[$index].Line-1}
    else{$first=$routeMatches[$index].Line+1;$last=if($index+1 -lt $routeMatches.Count){$routeMatches[$index+1].Line-1}else{$lines.Count-1}}
    if($first -le $last){return $lines[$first..$last]}
}
function Marker-In($segment,[string]$marker,[int]$count=1){
    Require (@($segment|Where-Object {$_ -ceq ('OFFLINE_QA PASS '+$marker)}).Count -eq $count) "Missing or duplicated per-match assertion: $marker."
}
function Expected-MatchReward($h,[int]$careerWinsBefore){
    # RewardRules.PlacementCoins/Experience use float math and Mathf.RoundToInt
    # (ties to even); achievements are separately credited in the ledger.
    $win=[bool]$h.Win;$quality=[single]$h.Quality
    Require ($quality -ge 0 -and $quality -le 1) 'Invalid match quality.'
    $coins=$(if($win){90}else{25})+[int][Math]::Round([single](30*$quality))
    $xp=$(if($win){75}else{30})+[int][Math]::Round([single](20*$quality))
    if($win -and $h.Burst){$coins+=25;$xp+=15}
    if($h.CompetitorCount -gt 2){
        $coins+=12*$h.Knockouts;$xp+=8*$h.Knockouts
        if(!$win -and $h.Placement -gt 1 -and $h.Placement -lt $h.CompetitorCount){
            $coins+=[int][Math]::Round([single](65*($h.CompetitorCount-$h.Placement)/[single]($h.CompetitorCount-1)))
            $xp+=[int][Math]::Round([single](45*($h.CompetitorCount-$h.Placement)/[single]($h.CompetitorCount-1)))
        }
    }
    if($win -and $h.Mode -eq 2 -and ($careerWinsBefore+1)%3 -eq 0){$coins+=100}
    [pscustomobject]@{Coins=$coins;XP=$xp}
}
function Check-Top($top,$catalog,[string]$label){
    Require ($top.BladeId -clike 'blade_*' -and $catalog.ContainsKey([string]$top.BladeId) -and
        $top.RatchetId -clike 'ratchet_*' -and $catalog.ContainsKey([string]$top.RatchetId) -and
        $top.TipId -clike 'tip_*' -and $catalog.ContainsKey([string]$top.TipId) -and $top.Direction -in 1,-1 -and
        (!$top.CosmeticId -or ($top.CosmeticId -clike 'cosmetic_*' -and $catalog.ContainsKey([string]$top.CosmeticId)))) "Invalid published loadout: $label."
}
function Check-PngBoundary([string]$path,[int]$width,[int]$height){
    $stream=[IO.File]::OpenRead($path)
    try{
        Require ($stream.Length -ge 45 -and $stream.Length -le 32MB) "Invalid PNG length: $path."
        $head=New-Object byte[] 24;$tail=New-Object byte[] 12
        Require ($stream.Read($head,0,24) -eq 24) "Incomplete PNG header: $path."
        [void]$stream.Seek(-12,[IO.SeekOrigin]::End)
        Require ($stream.Read($tail,0,12) -eq 12 -and
            [BitConverter]::ToString($head[0..15]) -ceq '89-50-4E-47-0D-0A-1A-0A-00-00-00-0D-49-48-44-52' -and
            [BitConverter]::ToString($tail) -ceq '00-00-00-00-49-45-4E-44-AE-42-60-82') "Invalid PNG boundary: $path."
        $w=([long]$head[16]*16777216)+([long]$head[17]*65536)+([long]$head[18]*256)+$head[19]
        $h=([long]$head[20]*16777216)+([long]$head[21]*65536)+([long]$head[22]*256)+$head[23]
        Require ($w -eq $width -and $h -eq $height) "PNG header resolution differs: $path."
    }finally{$stream.Dispose()}
}

$run=Full $RunDirectory
$s=Json (Join-Path $run 'Status.json')
# Deliberately first: active, crashed, failed or incomplete runs never reach
# build, root, profile, replay or screenshot inspection.
Require ($s.status -ceq 'Passed' -and $null -ne $s.exitCode -and $s.exitCode -eq 0 -and !$s.error -and
    $s.finishedUtc -and $s.root -and $s.terminalMarker) 'Run is not a completed successful standalone result.'
Require ($s.mode -ceq 'offline' -and $s.resolution -cin @('1920x1080','1000x600')) 'Wrong QA mode or resolution.'
Require ((Get-Content -LiteralPath (Join-Path $run 'Exit.txt') -Raw).Trim() -ceq '0') 'Nonzero/missing recorded exit.'
$width,$height=$s.resolution.Split('x')|ForEach-Object {[int]$_}
$identity=Json (Full $BuildIdentityPath)
$exe=Full $identity.exe;$assembly=Full $identity.assembly
Require ((Full $s.executable) -ieq $exe -and $assembly -ieq (Full (Join-Path (Split-Path $exe) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'))) 'Artifact path mismatch.'
Require ($identity.sourceCommit -match '^[a-f0-9]{40}$' -and $identity.buildGuid -match '^[a-f0-9]{32}$' -and
    $identity.exeSha256 -match '^[a-f0-9]{64}$' -and $identity.assemblySha256 -match '^[a-f0-9]{64}$') 'Incomplete build identity.'
Require ($s.exeSha256 -ceq $identity.exeSha256 -and $s.assemblySha256 -ceq $identity.assemblySha256 -and
    (Hash $exe) -ceq $identity.exeSha256 -and (Hash $assembly) -ceq $identity.assemblySha256) 'Exact build hash mismatch.'
$boot=Get-Content -LiteralPath (Join-Path (Split-Path (Split-Path $assembly -Parent) -Parent) 'boot.config')
Require (@($boot|Where-Object {$_ -ceq ('build-guid='+$identity.buildGuid)}).Count -eq 1) 'Build GUID mismatch.'
$log=Join-Path $run 'Player.log'
Require ((Get-Item -LiteralPath $log).Length -le 8MB) 'Offline log exceeds bounded inspection size.'
$lines=@(Get-Content -LiteralPath $log -Encoding UTF8)
Require (@($lines|Where-Object {$_ -cmatch ('^OFFLINE_QA HARDWARE screen='+[regex]::Escape($s.resolution)+' ')}).Count -eq 1 -and
    @($lines|Where-Object {$_ -cmatch '^OFFLINE_QA HARDWARE '}).Count -eq 1) 'Actual startup screen differs from wrapper resolution.'
$begins=@($lines|Where-Object {$_ -match '^(OFFLINE|VISUAL|CAREER_OUTCOME|MULTIBEY|DISPLAY_STATE|DISPLAY_LAYOUT)_QA BEGIN root='})
$terminals=@($lines|Where-Object {$_ -match '^(OFFLINE|VISUAL|CAREER_OUTCOME|MULTIBEY|DISPLAY_STATE|DISPLAY_LAYOUT)_QA (SUCCESS|FAILURE)\b'})
Require ($begins.Count -eq 1 -and $begins[0] -cmatch '^OFFLINE_QA BEGIN root=') 'Wrong or duplicate BEGIN marker.'
$source=Full ($begins[0] -replace '^OFFLINE_QA BEGIN root=','')
Require ((Full $s.root) -ieq $source -and (Split-Path $source -Parent) -ieq [IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData/LocalLow/DefaultCompany/Beyblade/OfflineQA')) -and
    (Split-Path $source -Leaf) -cmatch '^[a-f0-9]{32}$') 'Unexpected isolated OfflineQA root.'
Require ($terminals.Count -eq 1 -and $terminals[0] -ceq $s.terminalMarker -and
    $terminals[0] -cmatch '^OFFLINE_QA SUCCESS assertions=(\d+) phase=eighth-pass encounters and lab persistence All assertions passed$') 'Missing, mismatched or incomplete full-route terminal.'
$assertions=[int]$Matches[1]
$passes=@($lines|Where-Object {$_ -cmatch '^OFFLINE_QA PASS '})
Require ($assertions -ge 3023 -and $passes.Count -eq $assertions) 'Actual PASS count differs from terminal or below full-route baseline.'
Require (!@($lines|Where-Object {$_ -match '^OFFLINE_QA (FAILURE|UNEXPECTED_QUIT)\b|^\s*(?:Unhandled Exception:\s*)?(?:[\w.]+\.)?\w*Exception\s*:|^Crash!!!|^Unrecoverable D3D12 device error'}).Count) 'Actual player log includes a failure or exception.'
$routeMatches=@(Parse-Matches $lines)
Require ($routeMatches.Count -ge 30 -and $routeMatches.Count -le 48) 'Match count outside current bounded route.'

# Exact round definitions from TournamentDefinitions.Defaults; each cup has
# three rounds. Ordinary Career count depends on the earned tier.
$cupOrder=@('rookie_cup','rift_cup','elite_cup','endurance_cup','masters_cup','rookie_cup')
$cups=@{
    rookie_cup=@{Title='Rookie Cup';Names=@('Quarter-final','Semi-final','Final');Counts=@(4,4,4);Difficulties=@('Easy','Easy','Normal');Stadiums=@('standard','attack','bank');Coins=200;XP=150}
    rift_cup=@{Title='Rift Cup';Names=@('Opening clash','Rift duel','Banked showdown');Counts=@(4,4,5);Difficulties=@('Easy','Normal','Normal');Stadiums=@('attack','attack','bank');Coins=240;XP=180}
    elite_cup=@{Title='Elite Cup';Names=@('Quarter-final','Semi-final','Final');Counts=@(4,5,6);Difficulties=@('Normal','Hard','Hard');Stadiums=@('attack','bank','standard');Coins=400;XP=300}
    endurance_cup=@{Title='Endurance Cup';Names=@('Long game','Guard test','Stamina final');Counts=@(4,5,6);Difficulties=@('Normal','Normal','Hard');Stadiums=@('bank','standard','bank');Coins=360;XP=280}
    masters_cup=@{Title='Masters Cup';Names=@('Rift trial','Vortex trial','Masters final');Counts=@(6,7,8);Difficulties=@('Hard','Hard','Hard');Stadiums=@('attack','bank','standard');Coins=650;XP=450}
}
for($i=0;$i -lt 2;$i++){$null=Match-At $i 0 2 ''}
for($i=0;$i -lt 3;$i++){
    $ai=Match-At ($i+2) 1 (@(2,4,8)[$i]) (@('Easy','Normal','Hard')[$i])
    $segment=@(Between-Matches ($i+2) $false)
    if($ai.Winner -ge 0){
        Marker-In $segment ('completed AI match earned offline progression: '+$ai.Difficulty)
        Marker-In $segment 'AI result recorded with correct ID'
    }else{Marker-In $segment ('AI draw follows no-reward policy: '+$ai.Difficulty)}
}
$cursor=5;$extra=0;$eliminations=0;$attempts=New-Object 'System.Collections.Generic.List[object]'
$careerNames=@('ordinary-career-debrief','achievements','elite-champion-bracket')
$championshipAttemptLimit=4
for($cupIndex=0;$cupIndex -lt $cupOrder.Count;$cupIndex++){
    $cupId=$cupOrder[$cupIndex];$def=$cups[$cupId];$champion=$false
    $failedStrategies=@{}
    for($attempt=1;$attempt -le $championshipAttemptLimit;$attempt++){
        $first=$cursor
        for($round=0;$round -lt 3;$round++){
            $m=Match-At $cursor 2 $def.Counts[$round] $def.Difficulties[$round]
            # Tournament draws can be recorded by RecordTournamentRoundCore
            # as eliminated non-wins, unlike ordinary/encounter draw policy.
            # The unchanged generic audit prohibits rewarded draw replays;
            # do not silently normalize this policy conflict to acceptance.
            Require ($m.Winner -ge 0) 'Tournament draw requires separate reward-policy reconciliation; this gate cannot accept it.'
            $segment=@(Between-Matches $cursor $true)
            Marker-In $segment 'career cup started' $(if($round -eq 0){1}else{0})
            $plans=@($segment|Where-Object {$_ -cmatch '^OFFLINE_QA CHAMPIONSHIP PLAN '})
            Require ($plans.Count -eq 1 -and $plans[0] -cmatch ('^OFFLINE_QA CHAMPIONSHIP PLAN round='+[regex]::Escape($def.Names[$round])+' build=')) "Incorrect actual round plan: $cupId/$attempt/$round."
            $plan=[regex]::Match($plans[0], ' build=([^ ]+) direction=(Right|Left) forecastWins=([0-8])/8 worstRpmMargin=[^ ]+ chargeWindow=0\.790-0\.820 alternateAfterLoss=(True|False)$')
            Require $plan.Success "Malformed championship strategy: $cupId/$attempt/$round."
            $strategy=$plan.Groups[1].Value+' '+$plan.Groups[2].Value
            $previous=@($failedStrategies[$round]|Where-Object {$_})
            Require ($strategy -cnotin $previous -and ($plan.Groups[4].Value -ceq 'True') -eq ($previous.Count -gt 0)) "Repeated failed strategy or incorrect retry evidence: $cupId/$attempt/$round."
            if($m.Winner -ne 0){$failedStrategies[$round]=@($previous)+$strategy}
            $m.Cup=$cupId;$m.Attempt=$attempt;$m.Round=$round+1;$m.Stadium=$def.Stadiums[$round]
            $after=@(Between-Matches $cursor $false)
            foreach($marker in 'actual career round competitor count matches definition','round rival spin matches definition','same tournament run retained','tournament match recorded exactly once','actual championship round archived','tournament outcome follows actual simulation result'){Marker-In $after $marker}
            Marker-In $after ('championship celebration matches committed tournament outcome: '+$(if($m.Winner -eq 0 -and $round -eq 2){$def.Title}else{'no title'}))
            $cursor++
            if($m.Winner -ne 0 -or $round -eq 2){break}
        }
        $won=$m.Winner -eq 0 -and $round -eq 2
        Marker-In $after 'tournament reached terminal outcome'
        if($cupId -ceq 'elite_cup'){
            $label='elite-'+$(if($won){'champion'}else{'eliminated'})+'-attempt-'+$attempt
            Marker-In $after ('unique Career capture: '+$label)
            $careerNames+=$label
        }
        $attempts.Add([pscustomobject]@{Cup=$cupId;CupIndex=$cupIndex;Attempt=$attempt;FirstMatch=$first;LastMatch=$cursor-1;Rounds=$cursor-$first;Champion=$won})
        if($won){
            foreach($marker in 'complete championship earned by actual round victories','all championship victories recorded in actual career history','championship reward granted exactly once','championship survives profile reload'){Marker-In $after $marker}
            Marker-In $after 'elimination grants no championship reward' 0
            $champion=$true;break
        }
        Marker-In $after 'elimination grants no championship reward'
        Marker-In $after 'championship reward granted exactly once' 0
        Marker-In $after 'championship survives profile reload' 0
        Require ($attempt -lt $championshipAttemptLimit -and $m.Winner -ne 0) "Cup not won within bounded actual attempts: $cupId."
        $extra+=$cursor-$first;$eliminations++
    }
    Require $champion "Missing actual championship: $cupId."
    if($cupIndex -eq 0){
        $careerWinsBefore=@($routeMatches[0..($cursor-1)]|Where-Object {$_.Mode -eq 2 -and $_.Winner -eq 0}).Count
        $tier=1+[int][Math]::Floor($careerWinsBefore/3.0)
        $ordinary=Match-At $cursor 2 ([Math]::Min(8,[Math]::Max(4,3+$tier))) (@('Easy','Normal','Hard')[[Math]::Min(2,$tier-1)])
        $ordinaryAfter=@(Between-Matches $cursor $false)
        Marker-In $ordinaryAfter 'ordinary career leaves completed cup untouched'
        Marker-In $ordinaryAfter 'ordinary career archived actual result'
        Marker-In $ordinaryAfter 'unique Career capture: ordinary-career-debrief'
        Marker-In $ordinaryAfter 'championship celebration matches committed tournament outcome: no title'
        Marker-In $ordinaryAfter $(if($ordinary.Winner -ge 0){'ordinary career grants progression according to actual result'}else{'ordinary career draw grants no progression'})
        $cursor++
    }
}
$encounterOrder=@('circuit_guard','rift_pursuit','rift_pursuit','rift_pursuit','vortex_reserve','prism_trial')
$encounterDifficulty=@('Easy','Normal','Normal','Normal','Normal','Hard')
$encounterStadium=@('standard','attack','attack','attack','bank','standard')
$encounterEvents=New-Object 'System.Collections.Generic.List[object]'
# The old supplemental CareerOutcome validator demanded a slot-1 defeat in
# the poor-launch fixture. Current source explicitly does NOT assume its
# winner: require actual objective miss and reconcile the measured winner
# (including an ordinary draw or a win without the optional bonus).
for($i=0;$i -lt 6;$i++){
    $m=Match-At $cursor 2 2 $encounterDifficulty[$i];$id=$encounterOrder[$i];$m.Encounter=$id;$m.Stadium=$encounterStadium[$i]
    $after=@(Between-Matches $cursor $false)
    $events=@($after|Where-Object {$_ -cmatch '^OFFLINE_QA ENCOUNTER '})
    Require ($events.Count -eq 1) "Missing actual encounter event: $id."
    $e=[regex]::Match($events[0],'^OFFLINE_QA ENCOUNTER id=([a-z_]+) match=([a-f0-9]{32}) objective=(True|False) firstClear=(True|False) winner=(-?\d+) quality=([\d.]+)$')
    Require ($e.Success -and $e.Groups[1].Value -ceq $id -and [int]$e.Groups[5].Value -eq $m.Winner) 'Encounter event/result mismatch.'
    $objective=$e.Groups[3].Value -ceq 'True';$first=$e.Groups[4].Value -ceq 'True'
    Require ($objective -eq ($i -ne 1) -and $first -eq ($i -in @(0,2,4,5)) -and (!$objective -or $m.Winner -eq 0)) 'Encounter objective/first-clear outcome mismatch.'
    $quality=[double]::Parse($e.Groups[6].Value,[Globalization.CultureInfo]::InvariantCulture)
    Require ($quality -ge 0 -and $quality -le 1 -and ($i -ne 1 -or $quality -lt .9)) 'Encounter launch quality mismatch.'
    Marker-In $after ('real measured encounter outcome matches expected objective: '+$id)
    Marker-In $after 'first clear attributed to actual winning match' $(if($first){1}else{0})
    Marker-In $after 'encounter victory earned by actual simulation' $(if($objective){1}else{0})
    Marker-In $after 'actual low-quality launch misses encounter requirement' $(if(!$objective){1}else{0})
    Marker-In $after $(if($m.Winner -ge 0){'encounter records ordinary actual career result once'}else{'encounter draw has no progression'})
    foreach($marker in 'only qualifying first-clear changes encounter evidence','encounter bonus is exact and never repeated','encounter archives actual measured result','encounter archive retains actual launch inputs and stable encounter identity','encounter result and first-clear evidence persist immediately'){Marker-In $after $marker}
    $encounterEvents.Add([pscustomobject]@{Id=$id;MatchId=$e.Groups[2].Value;MatchIndex=$cursor;Objective=$objective;FirstClear=$first;Winner=$m.Winner;Quality=$quality})
    $cursor++
}
Require ($cursor -eq $routeMatches.Count -and $routeMatches.Count -eq 30+$extra -and @($encounterEvents.MatchId|Sort-Object -Unique).Count -eq 6) 'Actual route count does not reconcile to 30 plus eliminated-attempt rounds.'
Pass 'career cup started' (6+$eliminations)
Pass 'tournament reached terminal outcome' (6+$eliminations)
Pass 'actual career round competitor count matches definition' (18+$extra)
Pass 'championship reward granted exactly once' 6
Pass 'championship survives profile reload' 6
Pass 'complete championship earned by actual round victories' 6
Pass 'elimination grants no championship reward' $eliminations
Pass 'championship celebration matches committed tournament outcome: Rookie Cup' 2
foreach($id in 'rift_cup','elite_cup','endurance_cup','masters_cup'){Pass ('championship celebration matches committed tournament outcome: '+$cups[$id].Title)}
Pass 'championship celebration matches committed tournament outcome: no title' (13+$extra)
Require (@($lines|Where-Object {$_ -cmatch '^OFFLINE_QA CHAMPIONSHIP PLAN '}).Count -eq 18+$extra -and
    @($lines|Where-Object {$_ -cmatch '^OFFLINE_QA ENCOUNTER '}).Count -eq 6) 'Unexpected plan or encounter markers.'

foreach($marker in @('fresh isolated state','practice grants no SUPI, XP, history or ledger entry','completed practice rematch has no progression side effects',
    'archive deletion persisted','profile reload preserves economy, equipment, achievements, settings and tournament','ledger chain and unique transaction IDs reconcile',
    'all five legitimate championship victories persist','all five cups contain independent actual winning match IDs','all five newly earned titles are attributable',
    'actual second Rookie championship creates sixth distinct winning run','repeat Rookie earned three new actual recorded wins',
    'repeat championship and previous distinct titles survive reload','six championships and title milestone rewards reconcile after reload',
    'four first clears persist with unique actual career victories','optional encounters preserve all five cups and repeated Rookie championship evidence',
    'eighth-pass persisted ledger reconciles all ordinary and first-clear rewards','repeat encounter victory preserves original first-clear evidence',
    'actual low-quality launch misses encounter requirement','unsupported future schema preserved read-only',
    'all five visual checkpoints requested','all five sixth-pass visual checkpoints requested','all seven seventh-pass visual checkpoints requested',
    'all eight eighth-pass visual checkpoints requested','tenth-pass Career-specific screenshot checkpoints captured',
    'launch rebound through capture UI','binding persisted','tactical binding changed through capture UI and persisted',
    'high contrast persisted and applied','reduced motion persisted and applied','HUD scale upper clamp and live application','HUD scale lower clamp and live application',
    'repeat acceptance restores prior HUD scale','Elite terminal bracket displayed on return')){Pass $marker}
foreach($marker in 'inspection retains actual arena rim in view','inspection camera frames both actual final top roots','return restores original results title, telemetry and all actions',
    'actual result arena ready for inspection at requested scale','local inspection hides modal and backdrop and activates terminal arena camera',
    'hidden results actions are not interactable while inspecting','inspection never advances or replaces authoritative finished match','inspection and return leave rewards, profile and archive untouched'){Pass $marker 2}
foreach($marker in 'inspection actual indexed presentation matches finished roster','inspection retains all distinct actual competitor roots',
    'inspection uses all-slot indexed framing','indexed inspection preserves every authoritative terminal state','indexed inspection and return preserve every authoritative terminal state'){Pass $marker}
for($slot=0;$slot -lt 4;$slot++){Pass ('inspection camera frames actual indexed final top root '+$slot)}
Pass 'normal keyboard preference untouched' 4
Pass 'display and quality unchanged' 4
foreach($v in 1,2,3){foreach($suffix in 'legacy profile loads with original progression','ledger reconciles','accessibility defaults preserve prior settings','equipment migrated','migrated save committed','current schema round trip','duplicate legacy match remains rejected'){Pass ('v'+$v+' '+$suffix)}}
foreach($id in @('rookie_cup','rift_cup','elite_cup','endurance_cup','masters_cup')){Pass ('earned cup reward and wins retained: '+$id);Pass ('distinct championship history survives reload: '+$id)}
foreach($id in 'titles_three','titles_all_five','rookie_defence'){Pass ('new title has one exact ledger reward: '+$id);Pass ('one-time title claim persisted: '+$id)}
foreach($id in 'circuit_guard','rift_pursuit','vortex_reserve','prism_trial'){Pass ('exact encounter first-clear reward persists once: '+$id)}
for($slot=0;$slot -lt 3;$slot++){Pass ('lab preset survives original complete competitive flow: '+$slot);Pass ('lab comparison and encounter campaign leave saved preset unchanged: '+$slot)}

# Only now is data access allowed. Optional archive must be a distinct complete
# file-for-file copy of the original isolated root, not a substitute root.
$data=$source
Require (!((Get-Item -LiteralPath $source).Attributes -band [IO.FileAttributes]::ReparsePoint)) 'Linked original evidence root is not allowed.'
if($DataRoot){
    $data=Full $DataRoot
    Require ($data -ine $source -and !$data.StartsWith($source+'\',[StringComparison]::OrdinalIgnoreCase) -and !$source.StartsWith($data+'\',[StringComparison]::OrdinalIgnoreCase)) 'DataRoot must be a distinct copy.'
    Require (!((Get-Item -LiteralPath $data).Attributes -band [IO.FileAttributes]::ReparsePoint)) 'Linked copied evidence root is not allowed.'
    $original=@(Get-ChildItem -LiteralPath $source -Recurse -Force -File)
    $copied=@(Get-ChildItem -LiteralPath $data -Recurse -Force -File)
    Require ($original.Count -eq $copied.Count) 'Copied archive file count differs.'
    foreach($f in $original){$target=Join-Path $data $f.FullName.Substring($source.Length+1);Require ((Test-Path -LiteralPath $target -PathType Leaf) -and
        (Get-Item -LiteralPath $target).Length -eq $f.Length -and (Hash $target) -ceq (Hash $f.FullName)) "Copied archive differs: $target"}
}
$replayFiles=@(Get-ChildItem -LiteralPath (Join-Path $data 'Replays') -File -Filter 'replay-*.json')
$replayBytes=($replayFiles|Measure-Object Length -Sum).Sum
Require ($replayFiles.Count -eq 20 -and $replayBytes -le 64MB -and !@($replayFiles|Where-Object {$_.Length -le 0 -or $_.Length -gt 12MB}).Count) 'Current replay retention/size limits failed.'
$migrationNames=@('v1.json','v1.json.bak','v2.json','v2.json.bak','v3.json','v3.json.bak','future.json')
$migrationFiles=@(Get-ChildItem -LiteralPath (Join-Path $data 'MigrationFixtures') -File -Force)
Require ($migrationFiles.Count -eq 7 -and !@($migrationFiles|Where-Object {$_.Name -cnotin $migrationNames}).Count) 'Unexpected migration fixture files.'
foreach($name in @('profile.json','profile.json.bak')+@($migrationNames|ForEach-Object {'MigrationFixtures/'+$_})){
    Require ((Get-Item -LiteralPath (Join-Path $data $name)).Length -le 1MB) "Profile or migration fixture exceeds bounded size: $name."
}
# Generic audit only returns small projected records. Do not serialize raw replay
# payloads or retain parsed frames across files. Bound file sizes before calling.
$audit=(& (Join-Path $PSScriptRoot 'Validate-CareerArchiveIntegrity.ps1') -Roots @($data))|ConvertFrom-Json
Require ($audit.Status -ceq 'PASS' -and @($audit.Roots).Count -eq 1 -and $audit.Roots[0].ReplayCount -eq 20) 'Generic archive integrity failed.'
Require (@($audit.Roots[0].MigrationFixtures).Count -eq 7 -and !@($migrationNames|Where-Object {$_ -cnotin $audit.Roots[0].MigrationFixtures.Name}).Count) 'Missing migration fixtures.'
$profileEnvelope=Envelope (Join-Path $data 'profile.json');$p=$profileEnvelope.Payload;$tx=@($p.Transactions);$history=@($p.History)
$rewarded=@($routeMatches|Where-Object {$_.Mode -in 1,2 -and $_.Winner -ge 0})
Require ($history.Count -eq $rewarded.Count -and @($p.ProcessedMatches).Count -eq $rewarded.Count -and
    @($tx|Where-Object {$_.Type -ceq 'Match reward'}).Count -eq $rewarded.Count) 'All non-draw rewarded outcomes must match history and ledger.'
Require ($p.Wins -eq @($rewarded|Where-Object {$_.Winner -eq 0}).Count -and $p.Losses -eq @($rewarded|Where-Object {$_.Winner -gt 0}).Count -and
    $p.CareerWins -eq @($rewarded|Where-Object {$_.Mode -eq 2 -and $_.Winner -eq 0}).Count -and
    $p.CareerLosses -eq @($rewarded|Where-Object {$_.Mode -eq 2 -and $_.Winner -gt 0}).Count) 'Actual indexed win/loss totals differ from profile.'
$careerWinsBefore=0
for($i=0;$i -lt $history.Count;$i++){
    $h=$history[$i];$m=$rewarded[$i]
    Require ($h.Mode -eq $m.Mode -and $h.Win -eq ($m.Winner -eq 0) -and $h.CompetitorCount -eq $m.Count -and
        $h.Placement -ge 1 -and $h.Placement -le $m.Count -and ($h.Win -eq ($h.Placement -eq 1)) -and
        $h.Knockouts -ge 0 -and $h.Knockouts -lt $m.Count -and $h.CompletedUtc -and $h.MatchId -cmatch '^[a-f0-9]{32}$' -and
        $p.ProcessedMatches[$i] -ceq $h.MatchId) "Chronological history/actual outcome mismatch at match $i."
    if($i -gt 0){Require ([string]::CompareOrdinal($history[$i-1].CompletedUtc,$h.CompletedUtc) -le 0) 'History completion timestamps are out of order.'}
    $m.HistoryId=$h.MatchId
    $r=@($tx|Where-Object {$_.Type -ceq 'Match reward' -and $_.Reason -ceq $h.MatchId})
    Require ($h.Burst -eq ($m.Winner -eq 0 -and $m.Reason -eq 3)) 'Actual burst reward flag mismatch.'
    $expectedReward=Expected-MatchReward $h $careerWinsBefore
    Require ($r.Count -eq 1 -and $r[0].Amount -eq $expectedReward.Coins -and $h.Experience -eq $expectedReward.XP) 'Actual placement/quality/KO/tier reward differs from current rules.'
    if($h.Mode -eq 2 -and $h.Win){$careerWinsBefore++}
    $j=[array]::IndexOf($tx,$r[0]);$credited=[long]$r[0].Amount
    for($k=$j+1;$k -lt $tx.Count -and $tx[$k].Type -ceq 'Achievement reward';$k++){$credited+=[long]$tx[$k].Amount}
    Require ($credited -eq $h.Coins) 'History coin total differs from actual ledger.'
}
Require ($tx[0].Type -ceq 'Opening balance' -and $tx[0].Reason -ceq 'Starter grant' -and $tx[0].Amount -eq 500 -and
    @($tx|Where-Object {$_.Type -ceq 'Opening balance'}).Count -eq 1 -and
    !@($tx|Where-Object {$_.Type -cnotin @('Opening balance','Purchase','Match reward','Achievement reward','Challenge reward','Tournament reward','Encounter reward')}).Count) 'Invalid fresh-run ledger types.'
$prices=@{blade_ember=0;blade_aegis=0;blade_zephyr=0;blade_nova=320;blade_inferno=220;blade_tempest=250;blade_obsidian=260;blade_solaris=300;blade_frostbite=240;blade_venom=230;ratchet_standard=0;ratchet_anchor=180;ratchet_feather=160;tip_flat=0;tip_ball=0;tip_needle=0;cosmetic_ion=120;cosmetic_ember=180;cosmetic_launch=150;cosmetic_victory=220;cosmetic_comet=260;cosmetic_prism=280;cosmetic_aurora=380}
$starter=@('blade_ember','blade_aegis','blade_zephyr','ratchet_standard','tip_flat','tip_ball','tip_needle')
$purchases=@($tx|Where-Object {$_.Type -ceq 'Purchase'})
Require ($purchases.Count -gt 0 -and @($purchases.Reason|Sort-Object -Unique).Count -eq $purchases.Count) 'Missing or duplicate purchase.'
foreach($t in $purchases){Require ($prices.ContainsKey([string]$t.Reason) -and $prices[$t.Reason] -gt 0 -and $t.Amount -eq -$prices[$t.Reason] -and $t.Reason -cin $p.Owned) 'Catalog purchase mismatch.'}
$owned=@($starter)+@($purchases|ForEach-Object {$_.Reason})
Require ($p.StarterItemsGranted -and @($p.Owned).Count -eq $owned.Count -and !@($owned|Where-Object {$_ -cnotin $p.Owned}).Count -and
    $p.Equipped[0] -clike 'blade_*' -and $p.Equipped[1] -clike 'ratchet_*' -and $p.Equipped[2] -clike 'tip_*' -and $p.EquippedDirection -in 1,-1) 'Inventory/equipment reconciliation failed.'
foreach($t in @($tx|Where-Object {$_.Type -ceq 'Achievement reward'})){Require ($t.Amount -eq 50) 'Incorrect achievement amount.'}
Require (@($p.LabPresets).Count -eq 3 -and !@($p.LabPresets|Where-Object {!$_ -or !$_.BladeA -or !$_.BladeB}).Count) 'Missing persisted lab slots.'
foreach($preset in $p.LabPresets){foreach($part in 'BladeA','BladeB','RatchetA','RatchetB','TipA','TipB'){Require ($prices.ContainsKey([string]$preset.$part) -and $preset.$part -clike ($part.Substring(0,$part.Length-1).ToLowerInvariant()+'_*')) 'Invalid lab part.'}}
Require ($p.Settings.HighContrast -and $p.Settings.ReducedMotion -and !$p.Settings.CameraShake -and
    [Math]::Abs($p.Settings.HudScale-1.25) -lt .001 -and $p.Settings.DisplayMode -eq -1 -and $p.Settings.ResolutionWidth -eq 0 -and $p.Settings.ResolutionHeight -eq 0 -and
    $p.Settings.QualityLevel -eq -1 -and $p.Settings.Difficulty -eq 2 -and [Math]::Abs($p.Settings.MasterVolume-.9) -lt .001 -and
    [Math]::Abs($p.Settings.MusicVolume-.65) -lt .001 -and [Math]::Abs($p.Settings.EffectsVolume-.9) -lt .001) 'Final normal accessibility/display settings mismatch.'
$titles=@($p.TournamentChampionships)
Require ($titles.Count -eq 6 -and $p.CompletedTournaments -eq 6 -and @($titles.RunId|Sort-Object -Unique).Count -eq 6) 'Six unique title grants required.'
$champions=@($attempts|Where-Object Champion)
$titleXP=0
for($i=0;$i -lt 6;$i++){
    $title=$titles[$i];$cup=$cupOrder[$i];$a=$champions[$i];$def=$cups[$cup]
    Require ($title.TournamentId -ceq $cup -and $title.RunId -cmatch '^[a-f0-9]{32}$') 'Title order/identity mismatch.'
    $grant=@($tx|Where-Object {$_.Type -ceq 'Tournament reward' -and $_.Reason -ceq $title.RunId -and $_.Amount -eq $def.Coins})
    Require ($grant.Count -eq 1) "Incorrect title reward: $cup."
    $winIds=@($routeMatches[$a.FirstMatch..$a.LastMatch]|ForEach-Object {$_.HistoryId})
    Require ($winIds.Count -eq 3 -and !@($winIds|Where-Object {!$_}).Count) 'Champion lacks three actual rewarded victories.'
    $lastReward=@($tx|Where-Object {$_.Type -ceq 'Match reward' -and $_.Reason -ceq $winIds[-1]})
    $j=[array]::IndexOf($tx,$lastReward[0])+1
    while($j -lt $tx.Count -and $tx[$j].Type -ceq 'Achievement reward'){$j++}
    Require ($j -lt $tx.Count -and $tx[$j].Id -ceq $grant[0].Id) 'Title reward does not follow actual final victory.'
    $titleXP+=$def.XP
    if($i -eq 5){Require ($p.Tournament.Status -eq 2 -and $p.Tournament.TournamentId -ceq $cup -and $p.Tournament.RunId -ceq $title.RunId -and
        ($p.Tournament.MatchIds -join '|') -ceq ($winIds -join '|')) 'Repeat Rookie terminal run does not match actual winning history.'}
}
$bonuses=@{circuit_guard=@(110,80);rift_pursuit=@(130,95);vortex_reserve=@(150,110);prism_trial=@(190,140)}
$clears=@($p.EncounterClears)
Require ($clears.Count -eq 4 -and @($clears.MatchId|Sort-Object -Unique).Count -eq 4 -and @($clears.EncounterId|Sort-Object -Unique).Count -eq 4) 'Four unique first clears required.'
$encounterXP=0
foreach($e in $encounterEvents){
    $m=$routeMatches[$e.MatchIndex]
    if($m.Winner -ge 0){Require ($m.HistoryId -ceq $e.MatchId) 'Encounter ID differs from chronological match history.'}
    else{Require ($e.MatchId -cnotin $p.ProcessedMatches) 'Draw encounter was rewarded.'}
    if($e.FirstClear){
        Require (@($clears|Where-Object {$_.EncounterId -ceq $e.Id -and $_.MatchId -ceq $e.MatchId}).Count -eq 1) 'First clear not tied to actual qualifying match.'
        $grant=@($tx|Where-Object {$_.Type -ceq 'Encounter reward' -and $_.Reason -ceq $e.Id -and $_.Amount -eq $bonuses[$e.Id][0]})
        Require ($grant.Count -eq 1) 'Incorrect encounter reward.'
        $ordinaryReward=@($tx|Where-Object {$_.Type -ceq 'Match reward' -and $_.Reason -ceq $e.MatchId})
        $j=[array]::IndexOf($tx,$ordinaryReward[0])+1
        while($j -lt $tx.Count -and $tx[$j].Type -ceq 'Achievement reward'){$j++}
        Require ($j -lt $tx.Count -and $tx[$j].Id -ceq $grant[0].Id) 'First-clear bonus does not follow the qualifying actual match.'
        $encounterXP+=$bonuses[$e.Id][1]
    }else{Require ($e.MatchId -cnotin $clears.MatchId) 'Non-first-clear match replaced first-clear identity.'}
}
$challengeRewards=@{five_wins=@(120,100);perfect_three=@(100,75);burst_three=@(150,100);stable_three=@(120,100);cup_champion=@(200,150);career_nine=@(220,160);cup_three=@(300,220);ringout_three=@(150,100);spinout_three=@(120,100);endurance_two=@(140,110);clean_three=@(160,120);precision_wins=@(120,100);circuit_two=@(100,75);rift_two=@(100,75);vortex_two=@(100,75);contact_control=@(160,120);rim_precision=@(150,100);spin_reserve=@(180,130);vortex_marathon=@(160,120);career_pressure=@(180,130);timeout_master=@(160,120);clean_duelist=@(150,110);energy_conserver=@(180,130);titles_three=@(200,150);titles_all_five=@(350,250);rookie_defence=@(100,75);neutral_endurance=@(140,100);career_marathon=@(180,130)}
$claimXP=0
foreach($id in 'cup_champion','cup_three','titles_three','titles_all_five','rookie_defence'){Require ($id -cin $p.ClaimedChallenges) "Missing required claim $id."}
foreach($id in $p.ClaimedChallenges){
    Require ($challengeRewards.ContainsKey([string]$id) -and @($tx|Where-Object {$_.Type -ceq 'Challenge reward' -and $_.Reason -ceq $id -and $_.Amount -eq $challengeRewards[$id][0]}).Count -eq 1) "Incorrect challenge reward: $id."
    $claimXP+=$challengeRewards[$id][1]
}
Require ($p.Experience -eq (($history|Measure-Object Experience -Sum).Sum+$titleXP+$encounterXP+$claimXP)) 'XP does not reconcile to actual history, title, encounter and challenge rewards.'

# Only the last 20 matches survive: after explicit early replay deletion the
# route performs >=21 later matches, so chronological last-20 is exact even
# with a legitimate failed cup attempt. Keep only tiny per-file metadata.
$replays=@(foreach($f in $replayFiles){
    $envelope=Envelope $f.FullName;$r=$envelope.Payload;$m=$r.Metadata;$count=2+@($m.ExtraCompetitors|Where-Object {$null -ne $_}).Count
    Require ($m.CollisionTrackStatus -eq 1 -and $m.CollisionCount -le 2048 -and $m.FrameCount -le 1024 -and
        $m.Mode -in 0,1,2 -and $m.CreatedUtc -and $m.LaunchA.Direction -eq $m.A.Direction -and $m.LaunchB.Direction -eq $m.B.Direction) "Measured local replay provenance: $($f.Name)."
    Check-Top $m.A $prices $f.Name
    Check-Top $m.B $prices $f.Name
    Require ($m.StadiumId -cin 'standard','attack','bank') 'Invalid replay stadium.'
    for($slot=0;$slot -lt $count-2;$slot++){
        Check-Top $m.ExtraCompetitors[$slot] $prices $f.Name
        Require ($m.ExtraLaunchInputs[$slot].Direction -eq $m.ExtraCompetitors[$slot].Direction) 'Indexed launch direction mismatch.'
    }
    [pscustomobject]@{Id=$m.Id;CreatedUtc=$m.CreatedUtc;Mode=$m.Mode;Count=$count;Winner=$m.Winner;Reason=$m.Reason;Duration=$m.Duration;
        EncounterId=$m.EncounterId;Stadium=$m.StadiumId;Quality=$m.LaunchA.Quality;TopContacts=$r.MeasuredReport.A.TopContacts;FinalRpm=$r.MeasuredReport.A.FinalRpm;
        ControlEnergy=$r.MeasuredReport.A.ControlEnergySpent;Frames=$m.FrameCount;Bytes=$f.Length;SHA256=(Hash $f.FullName)}
    $r=$null;$envelope=$null;$m=$null
})
$ordered=@($replays|Sort-Object CreatedUtc)
Require (@($ordered.CreatedUtc|Sort-Object -Unique).Count -eq 20 -and @($ordered.Id|Sort-Object -Unique).Count -eq 20) 'Replay identity/timestamp ambiguity.'
$offset=$routeMatches.Count-20
for($i=0;$i -lt 20;$i++){
    $r=$ordered[$i];$m=$routeMatches[$offset+$i]
    Require ($r.Mode -eq $m.Mode -and $r.Count -eq $m.Count -and $r.Winner -eq $m.Winner -and $r.Reason -eq $m.Reason -and
        [Math]::Abs($r.Duration-$m.Duration) -le .0051 -and (!$m.HistoryId -or $r.Id -ceq $m.HistoryId) -and
        (!$m.Stadium -or $r.Stadium -ceq $m.Stadium)) 'Retained replay does not match chronological actual outcome.'
    if($m.HistoryId){
        $h=@($history|Where-Object {$_.MatchId -ceq $m.HistoryId})
        Require ($h.Count -eq 1 -and [Math]::Abs($h[0].Quality-$r.Quality) -lt .00001 -and
            [string]::CompareOrdinal($h[0].CompletedUtc,$r.CreatedUtc) -le 0) 'Retained replay launch/completion differs from profile.'
    }
    if($m.Encounter){Require ($r.EncounterId -ceq $m.Encounter) 'Encounter replay context mismatch.'}
    else{Require (!$r.EncounterId) 'Unexpected encounter replay context.'}
}
$encounterReplays=@($ordered|Where-Object EncounterId)
Require ($encounterReplays.Count -eq 6) 'All six encounter recordings must survive.'
foreach($e in $encounterEvents){
    $r=@($encounterReplays|Where-Object {$_.Id -ceq $e.MatchId})
    Require ($r.Count -eq 1 -and $r[0].EncounterId -ceq $e.Id -and $r[0].Winner -eq $e.Winner -and [Math]::Abs($r[0].Quality-$e.Quality) -lt .00001) 'Encounter replay ID/launch provenance mismatch.'
    $r=$r[0]
    $objective=($r.Winner -eq 0 -and $(switch($e.Id){
        'circuit_guard'{$r.Stadium -ceq 'standard' -and $r.TopContacts -ge 2}
        'rift_pursuit'{$r.Stadium -ceq 'attack' -and $r.Duration -ge 8 -and $r.Quality -ge .9}
        'vortex_reserve'{$r.Stadium -ceq 'bank' -and $r.FinalRpm -ge 500}
        'prism_trial'{$r.Stadium -ceq 'standard' -and $r.Duration -ge 15 -and $r.ControlEnergy -le .006}
    }))
    Require ($objective -eq $e.Objective) 'Measured replay objective differs from actual logged objective.'
}

# CaptureCareer records unique-name assertions rather than SCREENSHOT requested
# lines; both categories have actual write-byte markers at route completion.
$baseline=@('01-launch','02-battle','03-results','04-high-contrast-125','05-setup-high-contrast','06-lab-setup','07-lab-inspect','08-lab-setup-125','09-lab-inspect-125','10-five-championships','11-results-inspect-100','12-results-restored-100','13-lab-launch-inputs-100','14-lab-launch-inputs-125','15-replay-inspection','16-results-inspect-125','17-results-restored-125','18-lab-comparison-100','19-encounter-setup-100','20-encounter-clear-100','21-lab-comparison-125','22-encounter-setup-125','23-encounter-objective-miss-125','24-encounter-first-clear-125','25-encounter-repeat-clear-125')
$requested=@($lines|Where-Object {$_ -cmatch '^OFFLINE_QA SCREENSHOT requested '})
Require ($requested.Count -eq 25 -and @($passes|Where-Object {$_ -cmatch '^OFFLINE_QA PASS unique Career capture: '}).Count -eq $careerNames.Count) 'Screenshot request counts mismatch.'
Require (@($lines|Where-Object {$_ -cmatch '^OFFLINE_QA SCREENSHOT bytes='}).Count -eq 25+$careerNames.Count -and
    @($passes|Where-Object {$_ -cmatch '^OFFLINE_QA PASS screenshot written: '}).Count -eq 25+$careerNames.Count) 'Screenshot write counts mismatch.'
Add-Type -AssemblyName System.Drawing
$captures=@(foreach($folder in 'Screenshots','CareerScreenshots'){
    $names=if($folder -ceq 'Screenshots'){$baseline}else{$careerNames}
    $files=@(Get-ChildItem -LiteralPath (Join-Path $data $folder) -File -Filter '*.png')
    Require ($files.Count -eq $names.Count -and @($names|Sort-Object -Unique).Count -eq $names.Count) "Missing/extra capture: $folder."
    foreach($name in $names){
        $f=Get-Item -LiteralPath (Join-Path (Join-Path $data $folder) ($name+'.png'))
        $src=Join-Path (Join-Path $source $folder) $f.Name
        if($folder -ceq 'Screenshots'){
            $req=@($requested|Where-Object {[IO.Path]::GetFullPath(($_ -replace '^OFFLINE_QA SCREENSHOT requested ','')) -ieq $src})
            Require ($req.Count -eq 1) "Missing/duplicate capture request: $name."
        }else{Pass ('unique Career capture: '+$name)}
        $writes=@($lines|Where-Object {$_ -cmatch ('^OFFLINE_QA SCREENSHOT bytes='+$f.Length+' path=') -and
            [IO.Path]::GetFullPath(($_ -replace '^OFFLINE_QA SCREENSHOT bytes=\d+ path=','')) -ieq $src})
        Require ($writes.Count -eq 1) "Missing actual screenshot write: $name."
        $written=@($passes|Where-Object {$_ -cmatch '^OFFLINE_QA PASS screenshot written: ' -and
            [IO.Path]::GetFullPath(($_ -replace '^OFFLINE_QA PASS screenshot written: ','')) -ieq $src})
        Require ($written.Count -eq 1) "Missing actual screenshot assertion: $name."
        Check-PngBoundary $f.FullName $width $height
        $png=[Drawing.Image]::FromFile($f.FullName)
        try{Require ($png.RawFormat.Guid -eq [Drawing.Imaging.ImageFormat]::Png.Guid -and $png.Width -eq $width -and $png.Height -eq $height) "Invalid PNG format/dimensions: $name."}
        finally{$png.Dispose()}
        [pscustomobject]@{Path=($folder+'/'+$f.Name);Bytes=$f.Length;SHA256=(Hash $f.FullName)}
    }
})
[pscustomobject]@{Status='PASS';Scope='Current exact full offline route; not other release gates';Run=$run;SourceRoot=$source;DataRoot=$data;
    Resolution=$s.resolution;Assertions=$assertions;Terminal=$s.terminalMarker;SourceCommit=$identity.sourceCommit;BuildGuid=$identity.buildGuid;
    ExeSHA256=$identity.exeSha256;AssemblySHA256=$identity.assemblySha256;LogSHA256=(Hash $log);
    BaseMatches=30;EliminatedAttemptRounds=$extra;Matches=$routeMatches;CupAttempts=@($attempts.ToArray());
    Titles=$titles;EncounterEvents=@($encounterEvents.ToArray());Replays=$ordered;ReplayBytes=$replayBytes;Screenshots=$captures;
    ArchiveIntegrity=$audit}|ConvertTo-Json -Depth 12
