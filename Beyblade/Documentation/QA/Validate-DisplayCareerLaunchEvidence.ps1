[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$RunDirectory,
    [Parameter(Mandatory=$true)][string]$BuildIdentityPath
)
$ErrorActionPreference='Stop'
# Supplemental log-only audit of the C9 forecast contract. This does not replace
# Validate-DisplayOfflineEvidence.ps1, and never opens an isolated data root.
function Require([bool]$ok,[string]$why){if(!$ok){throw $why}}
function Number([string]$value){[double]::Parse($value,[Globalization.CultureInfo]::InvariantCulture)}
function Parse-Plan([string]$line){
    $m=[regex]::Match($line,'^OFFLINE_QA CHAMPIONSHIP PLAN round=([^=]+) build=(blade_[a-z0-9_]+/ratchet_[a-z0-9_]+/tip_[a-z0-9_]+) direction=(Right|Left) forecastWins=([0-8])/8 worstRpmMargin=(-?\d+\.\d) chargeWindow=0\.790-0\.820 alternateAfterLoss=(True|False)$')
    Require $m.Success 'Malformed or pre-C9 championship plan (requires /8 and exact charge-window/alternate suffix).'
    [pscustomobject]@{Round=$m.Groups[1].Value;Build=$m.Groups[2].Value;Direction=$m.Groups[3].Value;ForecastWins=[int]$m.Groups[4].Value;Samples=8;WorstRpmMargin=(Number $m.Groups[5].Value);AlternateAfterLoss=($m.Groups[6].Value -ceq 'True')}
}
function Parse-Launch([string]$line){
    $m=[regex]::Match($line,'^OFFLINE_QA LAUNCH displayedCharge=(\d+\.\d{5}) displayedTilt=(-?\d+\.\d{3}) displayedAim=(-?\d+\.\d{3}) actualQuality=(\d+\.\d{5}) actualRpm=(\d+\.\d{2}) actualTilt=(-?\d+\.\d{3}) actualAim=(-?\d+\.\d{3})$')
    Require $m.Success 'Missing exact invariant launch diagnostics.'
    $charge=Number $m.Groups[1].Value;$tilt=Number $m.Groups[2].Value;$aim=Number $m.Groups[3].Value
    $quality=Number $m.Groups[4].Value;$rpm=Number $m.Groups[5].Value
    $actualTilt=Number $m.Groups[6].Value;$actualAim=Number $m.Groups[7].Value
    $expected=[Math]::Max(0.0,[Math]::Min(1.0,1.0-[Math]::Abs($charge-.8)/.8))
    # Runtime uses 0.0001 tolerance; printed F5 charge/quality adds at most
    # 0.00001125, F3 poses add at most 0.001. Do not claim raw-float equality.
    Require ($charge -ge .790 -and $charge -le .820 -and $quality -ge .95 -and $quality -le 1 -and $rpm -gt 0 -and
        [Math]::Abs($quality-$expected) -le .000112 -and
        [Math]::Abs($actualTilt-$tilt) -le .0011 -and [Math]::Abs($actualAim-$aim) -le .0011 -and
        $tilt -ge -.001 -and $tilt -le .001 -and [Math]::Abs($actualTilt) -le .010 -and [Math]::Abs($actualAim) -le .010) 'Actual championship charge/quality or committed upright pose differs from C9 contract.'
    [pscustomobject]@{DisplayedCharge=$charge;DisplayedTilt=$tilt;DisplayedAim=$aim;ActualQuality=$quality;ExpectedPrintedQuality=$expected;ActualRpm=$rpm;ActualTilt=$actualTilt;ActualAim=$actualAim}
}
function Count-Line($lines,[string]$marker,[int]$count=1){
    Require (@($lines|Where-Object {$_ -ceq $marker}).Count -eq $count) "Missing/duplicate marker: $marker (expected $count)."
}
function Audit-Route([string[]]$lines){
    $matchesList=@(for($i=0;$i -lt $lines.Count;$i++){
        if($lines[$i] -cnotmatch '^OFFLINE_QA MATCH '){continue}
        $m=[regex]::Match($lines[$i],'^OFFLINE_QA MATCH mode=(Practice|SinglePlayer|Career) difficulty=(Easy|Normal|Hard) winner=(-?\d+) reason=(SpinOut|RingOut|Burst|Timeout|Draw|Disconnect) simulationSeconds=\d+\.\d{2} frames=[1-9]\d* meanFps=[\d.]+ meanFrameMs=[\d.]+ p95FrameMs=[\d.]+ substeps=[1-9]\d* meanSubstepUs=[\d.]+ peakCallMs=[\d.]+ competitors=(\d+)$')
        Require $m.Success "Malformed MATCH line $($i+1)."
        $n=[int]$m.Groups[5].Value;$winner=[int]$m.Groups[3].Value
        Require ($n -ge 2 -and $n -le 8 -and $winner -ge -1 -and $winner -lt $n -and ($winner -eq -1) -eq ($m.Groups[4].Value -ceq 'Draw') -and $m.Groups[4].Value -cne 'Disconnect') 'Invalid offline terminal outcome.'
        [pscustomobject]@{Line=$i;Mode=$m.Groups[1].Value;Difficulty=$m.Groups[2].Value;Winner=$winner;Reason=$m.Groups[4].Value;Count=$n}
    })
    Require ($matchesList.Count -ge 30 -and $matchesList.Count -le 48) 'Unexpected total actual match count.'
    $order=@('rookie_cup','rift_cup','elite_cup','endurance_cup','masters_cup','rookie_cup')
    $defs=@{
        rookie_cup=@{Names=@('Quarter-final','Semi-final','Final');Counts=@(4,4,4);Difficulties=@('Easy','Easy','Normal')}
        rift_cup=@{Names=@('Opening clash','Rift duel','Banked showdown');Counts=@(4,4,5);Difficulties=@('Easy','Normal','Normal')}
        elite_cup=@{Names=@('Quarter-final','Semi-final','Final');Counts=@(4,5,6);Difficulties=@('Normal','Hard','Hard')}
        endurance_cup=@{Names=@('Long game','Guard test','Stamina final');Counts=@(4,5,6);Difficulties=@('Normal','Normal','Hard')}
        masters_cup=@{Names=@('Rift trial','Vortex trial','Masters final');Counts=@(6,7,8);Difficulties=@('Hard','Hard','Hard')}
    }
    $cursor=5;$extra=0;$retryAlternates=0;$records=New-Object 'System.Collections.Generic.List[object]'
    for($cupIndex=0;$cupIndex -lt $order.Count;$cupIndex++){
        $cup=$order[$cupIndex];$def=$defs[$cup];$lost=$null;$lostRound=-1;$champion=$false
        for($attempt=1;$attempt -le 2;$attempt++){
            $first=$cursor
            for($round=0;$round -lt 3;$round++){
                Require ($cursor -lt $matchesList.Count) 'Missing actual championship match.'
                $match=$matchesList[$cursor]
                Require ($match.Mode -ceq 'Career' -and $match.Count -eq $def.Counts[$round] -and $match.Difficulty -ceq $def.Difficulties[$round] -and $match.Winner -ge 0) 'Unexpected actual championship outcome/roster.'
                $start=$matchesList[$cursor-1].Line+1;$end=$match.Line-1
                Require ($start -le $end) 'Missing pre-match evidence.'
                $before=@($lines[$start..$end])
                Count-Line $before 'OFFLINE_QA PASS career cup started' $(if($round -eq 0){1}else{0})
                $planLines=@($before|Where-Object {$_ -cmatch '^OFFLINE_QA CHAMPIONSHIP PLAN '})
                $launchLines=@($before|Where-Object {$_ -cmatch '^OFFLINE_QA LAUNCH '})
                Require ($planLines.Count -eq 1 -and $launchLines.Count -eq 1) 'Expected one plan and one actual launch for each round.'
                $plan=Parse-Plan $planLines[0];$launch=Parse-Launch $launchLines[0]
                Require ($plan.Round -ceq $def.Names[$round]) 'Wrong actual planned round.'
                $alternate=($attempt -eq 2 -and $round -eq $lostRound)
                Require ($plan.AlternateAfterLoss -eq $alternate) 'alternateAfterLoss must identify the same failed round only.'
                if($alternate){
                    Require ($lost -and ($plan.Build -cne $lost.Build -or $plan.Direction -cne $lost.Direction)) 'Retry reused failed-round build and direction.'
                    $retryAlternates++
                }
                $planAt=[array]::IndexOf($before,$planLines[0]);$launchAt=[array]::IndexOf($before,$launchLines[0])
                Require ($planAt -lt $launchAt) 'Plan must precede the actual UI launch.'
                $selection=@($before[$planAt..$launchAt])
                foreach($part in $plan.Build.Split('/')){Count-Line $selection ('OFFLINE_QA PASS championship uses owned part: '+$part)}
                Count-Line $selection 'OFFLINE_QA PASS championship part selected through UI' 3
                Count-Line $selection 'OFFLINE_QA PASS championship spin selected through UI'
                Count-Line $selection 'OFFLINE_QA PASS upright launch reached by held tilt key'
                $committed=@($before[$launchAt..($before.Count-1)])
                Count-Line $committed 'OFFLINE_QA PASS keyboard commits the displayed launch charge and pose'
                Count-Line $committed 'OFFLINE_QA PASS championship launch uses real high-quality timing and planned tilt'
                $records.Add([pscustomobject]@{Cup=$cup;CupIndex=$cupIndex+1;Attempt=$attempt;Round=$round+1;MatchNumber=$cursor+1;PlanLine=$start+$planAt+1;LaunchLine=$start+$launchAt+1;MatchLine=$match.Line+1;Plan=$plan;Launch=$launch;ActualWinner=$match.Winner;ActualReason=$match.Reason})
                $cursor++
                if($match.Winner -ne 0){$lost=$plan;$lostRound=$round;break}
                if($round -eq 2){$champion=$true;break}
            }
            $afterStart=$match.Line+1;$afterEnd=if($cursor -lt $matchesList.Count){$matchesList[$cursor].Line-1}else{$lines.Count-1}
            Require ($afterStart -le $afterEnd) 'Missing terminal cup markers.'
            $after=@($lines[$afterStart..$afterEnd])
            Count-Line $after 'OFFLINE_QA PASS tournament reached terminal outcome'
            if($champion){Count-Line $after 'OFFLINE_QA PASS championship reward granted exactly once';break}
            Count-Line $after 'OFFLINE_QA PASS elimination grants no championship reward'
            Require ($attempt -eq 1) 'Cup not won within two actual attempts.'
            $extra+=$cursor-$first
        }
        Require $champion 'Missing actual championship.'
        if($cupIndex -eq 0){Require ($matchesList[$cursor].Mode -ceq 'Career') 'Missing ordinary Career match after first Rookie.';$cursor++}
    }
    Require ($cursor+6 -eq $matchesList.Count -and $matchesList.Count -eq 30+$extra -and $records.Count -eq 18+$extra) 'Actual round count does not reconcile.'
    Require (@($lines|Where-Object {$_ -cmatch '^OFFLINE_QA CHAMPIONSHIP PLAN '}).Count -eq $records.Count) 'Unmatched/duplicate championship plan.'
    [pscustomobject]@{ActualMatches=$matchesList.Count;EliminatedAttemptRounds=$extra;AlternateRetryRounds=$retryAlternates;Rounds=@($records.ToArray())}
}

# First operation after resolving the report directory is the status gate.
# In particular, do not resolve the identity path or inspect Player.log on an
# active/failed run; never resolve/open status.root.
$run=(Resolve-Path -LiteralPath $RunDirectory).Path
$s=Get-Content -LiteralPath (Join-Path $run 'Status.json') -Raw -Encoding UTF8|ConvertFrom-Json
Require ($s.status -ceq 'Passed' -and $null -ne $s.exitCode -and $s.exitCode -eq 0 -and !$s.error -and $s.finishedUtc -and $s.terminalMarker -and $s.root) 'Run is not a completed successful standalone result.'
Require ($s.mode -ceq 'offline' -and $s.resolution -cin @('1920x1080','1000x600')) 'Wrong standalone mode/resolution.'
Require ((Get-Content -LiteralPath (Join-Path $run 'Exit.txt') -Raw).Trim() -ceq '0') 'Nonzero/missing recorded exit.'
$identity=Get-Content -LiteralPath $BuildIdentityPath -Raw -Encoding UTF8|ConvertFrom-Json
$exe=(Resolve-Path -LiteralPath $identity.exe).Path;$assembly=(Resolve-Path -LiteralPath $identity.assembly).Path
Require ((Resolve-Path -LiteralPath $s.executable).Path -ieq $exe -and $assembly -ieq (Resolve-Path -LiteralPath (Join-Path (Split-Path $exe) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll')).Path -and
    $identity.sourceCommit -cmatch '^[a-f0-9]{40}$' -and $identity.buildGuid -cmatch '^[a-f0-9]{32}$' -and
    $s.exeSha256 -ceq $identity.exeSha256 -and $s.assemblySha256 -ceq $identity.assemblySha256 -and
    (Get-FileHash -LiteralPath $exe).Hash -ceq $identity.exeSha256 -and (Get-FileHash -LiteralPath $assembly).Hash -ceq $identity.assemblySha256) 'Exact artifact identity mismatch.'
$boot=Get-Content -LiteralPath (Join-Path (Split-Path (Split-Path $assembly -Parent) -Parent) 'boot.config')
Count-Line $boot ('build-guid='+$identity.buildGuid)
$log=Join-Path $run 'Player.log'
Require ((Get-Item -LiteralPath $log).Length -le 8MB) 'Offline log exceeds bounded inspection size.'
$lines=@(Get-Content -LiteralPath $log -Encoding UTF8)
$begins=@($lines|Where-Object {$_ -match '^(OFFLINE|VISUAL|CAREER_OUTCOME|MULTIBEY|DISPLAY_STATE|DISPLAY_LAYOUT)_QA BEGIN root='})
Require ($begins.Count -eq 1 -and $begins[0] -cmatch '^OFFLINE_QA BEGIN root=' -and
    ($begins[0].Substring('OFFLINE_QA BEGIN root='.Length).Replace('/','\') -ieq $s.root.Replace('/','\'))) 'Wrong or duplicate isolated BEGIN marker.'
$terminal=@($lines|Where-Object {$_ -match '^(OFFLINE|VISUAL|CAREER_OUTCOME|MULTIBEY|DISPLAY_STATE|DISPLAY_LAYOUT)_QA (SUCCESS|FAILURE)\b'})
Require ($terminal.Count -eq 1 -and $terminal[0] -ceq $s.terminalMarker -and $terminal[0] -cmatch '^OFFLINE_QA SUCCESS assertions=(\d+) phase=eighth-pass encounters and lab persistence All assertions passed$') 'Missing or mismatched full-route terminal.'
$assertions=[int]$Matches[1]
Require ($assertions -ge 3023 -and @($lines|Where-Object {$_ -cmatch '^OFFLINE_QA PASS '}).Count -eq $assertions -and
    !@($lines|Where-Object {$_ -match '^OFFLINE_QA (FAILURE|UNEXPECTED_QUIT)\b|^\s*(?:Unhandled Exception:\s*)?(?:[\w.]+\.)?\w*Exception\s*:|^Crash!!!|^Unrecoverable D3D12 device error'}).Count) 'Actual PASS count or terminal failure mismatch.'
$hardware=@($lines|Where-Object {$_ -cmatch '^OFFLINE_QA HARDWARE '})
Require ($hardware.Count -eq 1 -and $hardware[0] -cmatch ('^OFFLINE_QA HARDWARE screen='+[regex]::Escape($s.resolution)+' ')) 'Actual startup screen differs from wrapper resolution.'
$audit=Audit-Route $lines
[pscustomobject]@{Status='PASS';Scope='Supplemental C9 Career plan and actual committed launch log evidence only; not full offline acceptance';Run=$run;SourceCommit=$identity.sourceCommit;BuildGuid=$identity.buildGuid;
    ExeSHA256=$identity.exeSha256;AssemblySHA256=$identity.assemblySha256;LogSHA256=(Get-FileHash -LiteralPath $log).Hash;Assertions=$assertions;
    ActualMatches=$audit.ActualMatches;EliminatedAttemptRounds=$audit.EliminatedAttemptRounds;AlternateRetryRounds=$audit.AlternateRetryRounds;Rounds=$audit.Rounds;
    Limitations=@('Log records aggregate forecast wins/8 and charge-window endpoints, not individual sampled charge values or simulated results; exact eight source samples are not independently observable.',
        'Selection PASS markers confirm UI assertions; actual launch diagnostics do not independently identify parts/direction or prove exact RPM formula without catalog inputs.',
        'Rounded charge and pose diagnostics compared with runtime tolerance plus print rounding; forecast wins need not match actual outcomes.',
        'No profile, replay, screenshot or isolated root accessed; run the existing strict offline validator separately.') }|ConvertTo-Json -Depth 9
