param(
    [Parameter(Mandatory=$true)][string]$Root,
    [string]$LogPath,
    [string]$VisualRoot,
    [string]$VisualLogPath,
    [ValidateSet('Prestige','Career','CareerRefined')][string]$VisualVariant='Prestige'
)
$ErrorActionPreference='Stop'
# Read-only. Root may be an OfflineQA or VisualQA GUID directory; VisualRoot is
# an optional separate VisualQA run. Pass the corresponding logs for independent
# completion/30-match verification; without logs this checks disk evidence only.
function Require([bool]$condition,[string]$message) { if(!$condition){throw $message} }
function Read-Envelope([string]$path,[int]$version) {
    $e=Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
    Require ($e.Version -eq $version -and $e.Payload -is [string] -and $e.Checksum -match '^[0-9a-f]{64}$') "Invalid envelope: $path"
    $sha=[System.Security.Cryptography.SHA256]::Create()
    try { $hash=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([string]$e.Payload)))).Replace('-','') }
    finally { $sha.Dispose() }
    Require ($hash -ieq $e.Checksum) "Checksum mismatch: $path"
    return ($e.Payload | ConvertFrom-Json)
}
$prices=@{blade_ember=0;blade_aegis=0;blade_zephyr=0;blade_nova=320;blade_inferno=220;blade_tempest=250;blade_obsidian=260;blade_solaris=300;blade_frostbite=240;blade_venom=230;ratchet_standard=0;ratchet_anchor=180;ratchet_feather=160;tip_flat=0;tip_ball=0;tip_needle=0;cosmetic_ion=120;cosmetic_ember=180;cosmetic_launch=150;cosmetic_victory=220;cosmetic_comet=260;cosmetic_prism=280;cosmetic_aurora=380}
$starter=@('blade_ember','blade_aegis','blade_zephyr','ratchet_standard','tip_flat','tip_ball','tip_needle')
$blades=@($prices.Keys | Where-Object {$_ -clike 'blade_*'})
$ratchets=@($prices.Keys | Where-Object {$_ -clike 'ratchet_*'})
$tips=@($prices.Keys | Where-Object {$_ -clike 'tip_*'})
$cosmetics=@($prices.Keys | Where-Object {$_ -clike 'cosmetic_*'})
$bonuses=@{circuit_guard=110;rift_pursuit=130;vortex_reserve=150;prism_trial=190}
$offlinePngs=@('01-launch','02-battle','03-results','04-high-contrast-125','05-setup-high-contrast','06-lab-setup','07-lab-inspect','08-lab-setup-125','09-lab-inspect-125','10-five-championships','11-results-inspect-100','12-results-restored-100','13-lab-launch-inputs-100','14-lab-launch-inputs-125','15-replay-inspection','16-results-inspect-125','17-results-restored-125','18-lab-comparison-100','19-encounter-setup-100','20-encounter-clear-100','21-lab-comparison-125','22-encounter-setup-125','23-encounter-objective-miss-125','24-encounter-first-clear-125','25-encounter-repeat-clear-125')
$visualPngs=@('01-home-100','02-customize-original-100','03-shop-100','04-shop-inspect-blade_inferno','04-shop-inspect-ratchet_anchor','05-customize-purchased-100','06-settings-100','07-accessibility-125-hc','08-home-125-hc','09-customize-125-hc','10-shop-125-hc','11-launch-125-hc','12-live-launch-125-hc','13-live-impact-125-hc','14-results-125-hc','15-arena-inspection-125-hc','16-replay-inspection-125-hc','17-burst-lab-setup-100','18-live-lab-impact-100','19-authoritative-burst-100','20-career-100','21-tournaments-100') + @($blades | ForEach-Object {'blade-'+$_})
if($VisualVariant -ne 'Prestige'){
    $visualPngs+=@('14a-results-graph-paged-125-hc','22-career-setup-100','23-active-bracket-100','24-rival-equipment-100','25-career-battle-100','26-career-debrief-100','27-career-debrief-graph-100','28-champion-debrief-100','29-champion-bracket-100')
    if($VisualVariant -eq 'CareerRefined'){$visualPngs+=@('30-reduced-motion-settings','31-reduced-motion-home')}
}
function Check-Top([object]$top,[string]$label) {
    Require ($top.BladeId -cin $blades -and $top.RatchetId -cin $ratchets -and $top.TipId -cin $tips -and $top.Direction -in 1,-1 -and (!$top.CosmeticId -or $top.CosmeticId -cin $cosmetics)) "Invalid published loadout: $label"
}
function Check-Pngs([string]$directory,[string[]]$names,[bool]$visual) {
    $files=@(Get-ChildItem -LiteralPath $directory -File -Filter '*.png')
    Require ($files.Count -eq $names.Count) "Unexpected PNG count in $directory"
    $items=@(foreach($name in $names){
        $f=Get-Item -LiteralPath (Join-Path $directory ($name+'.png'))
        Require (!$f.PSIsContainer -and $f.Length -ge 45) "Missing or incomplete PNG: $name"
        $data=[IO.File]::ReadAllBytes($f.FullName)
        Require (([BitConverter]::ToString($data[0..15])) -ceq '89-50-4E-47-0D-0A-1A-0A-00-00-00-0D-49-48-44-52') "Invalid PNG header: $name"
        Require (([BitConverter]::ToString($data[($data.Length-12)..($data.Length-1)])) -ceq '00-00-00-00-49-45-4E-44-AE-42-60-82') "Incomplete PNG ending: $name"
        $w=([long]$data[16]*16777216)+([long]$data[17]*65536)+([long]$data[18]*256)+$data[19]
        $h=([long]$data[20]*16777216)+([long]$data[21]*65536)+([long]$data[22]*256)+$data[23]
        Require ($w -gt 0 -and $h -gt 0) "Invalid PNG dimensions: $name"
        [pscustomobject]@{Name=$f.Name;Width=$w;Height=$h;Bytes=$f.Length;SHA256=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash}
    })
    if($visual){
        $sizes=@($items | ForEach-Object {"$($_.Width)x$($_.Height)"} | Sort-Object -Unique)
        Require ($sizes.Count -eq 1 -and $sizes[0] -in '1000x600','1920x1080') 'Visual captures do not share one supported exact resolution'
    }
    return $items
}
function Check-Log([string]$path,[string]$rootPath,[bool]$visual,[object]$profile) {
    if(!$path){return $null}
    $lines=@(Get-Content -LiteralPath $path -Encoding UTF8)
    $prefix=if($visual){'VISUAL_QA'}else{'OFFLINE_QA'}
    $begin=@($lines | Where-Object {$_ -match "^$prefix BEGIN root="})
    Require ($begin.Count -eq 1) 'Missing or duplicate QA BEGIN marker'
    $loggedRoot=[IO.Path]::GetFullPath($begin[0].Substring(($prefix+' BEGIN root=').Length))
    Require ($loggedRoot -ieq $rootPath) 'QA log root does not match evidence root'
    $success=@($lines | Where-Object {$_ -match "^$prefix SUCCESS assertions=\d+ "})
    Require ($success.Count -eq 1 -and @($lines | Where-Object {$_ -match "^$prefix FAILURE"}).Count -eq 0) 'QA log lacks a unique successful completion'
    $assertions=[int]([regex]::Match($success[0],'assertions=(\d+)').Groups[1].Value)
    $matchRecords=@($lines | Where-Object {$_ -match "^$prefix MATCH mode="})
    if($visual){
        if($VisualVariant -eq 'Prestige'){
            Require ($assertions -gt 0 -and $matchRecords.Count -eq 1 -and $matchRecords[0] -match 'mode=Practice ') 'Visual log must record one actual practice match'
        }else{
            Require ($assertions -ge 870 -and $matchRecords.Count -eq 4 -and @($matchRecords|Where-Object {$_ -match 'mode=Career .*winner=0 '}).Count -eq 3 -and @($matchRecords|Where-Object {$_ -match 'mode=Practice '}).Count -eq 1) 'Career visual log must record three actual Career victories and one Practice match'
            Require (@($lines|Where-Object {$_ -match '^VISUAL_QA PASS real championship grants exactly one cup reward$'}).Count -eq 1) 'Missing real championship assertion'
            if($VisualVariant -eq 'CareerRefined'){
                Require (@($lines|Where-Object {$_ -match '^VISUAL_QA PASS reduced motion holds actual preview pose$'}).Count -eq 1) 'Missing actual reduced-motion assertion'
                Require (@($lines|Where-Object {$_ -match '^VISUAL_QA PASS championship celebration matches committed tournament outcome: Rookie Cup$'}).Count -ge 2) 'Missing saved champion presentation and replay-return assertions'
            }
        }
        Require (@($lines | Where-Object {$_ -match '^VISUAL_QA IMPACT .*impulse='}).Count -eq 1) 'Missing actual visual impact log'
        Require (@($lines | Where-Object {$_ -match '^VISUAL_QA BURST actual .* (A=True|B=True)\b'}).Count -eq 1) 'Missing actual visual burst log'
    }else{
        Require ($assertions -ge 3023 -and $matchRecords.Count -eq 30) 'Full offline log requires 30 matches and at least 3023 assertions'
        $rewarded=@($matchRecords | Where-Object {$_ -match 'mode=(SinglePlayer|Career) .*winner=[01] '})
        Require ($rewarded.Count -eq @($profile.ProcessedMatches).Count) 'Log rewarded match count differs from persisted profile'
        Require (@($rewarded | Where-Object {$_ -match 'winner=0 '}).Count -eq $profile.Wins -and @($rewarded | Where-Object {$_ -match 'winner=1 '}).Count -eq $profile.Losses) 'Log outcome totals differ from profile'
        Require (@($rewarded | Where-Object {$_ -match 'mode=Career .*winner=0 '}).Count -eq $profile.CareerWins -and @($rewarded | Where-Object {$_ -match 'mode=Career .*winner=1 '}).Count -eq $profile.CareerLosses) 'Log career outcome totals differ from profile'
    }
    return [pscustomobject]@{Path=(Resolve-Path -LiteralPath $path).Path;Assertions=$assertions;Matches=$matchRecords.Count;SHA256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
}
function Check-Run([string]$path,[string]$log,[bool]$visualOnly=$false) {
    $path=(Resolve-Path -LiteralPath $path).Path
    $kind=Split-Path (Split-Path $path -Parent) -Leaf
    Require ($kind -cin 'OfflineQA','VisualQA' -and (Split-Path $path -Leaf) -match '^[0-9a-f]{32}$' -and (Test-Path -LiteralPath $path -PathType Container)) 'An isolated OfflineQA or VisualQA GUID directory is required.'
    $visual=$kind -ceq 'VisualQA'
    Require (!$visualOnly -or $visual) 'VisualRoot must be a separate VisualQA GUID directory'
    $profilePath=Join-Path $path 'profile.json'
    $p=Read-Envelope $profilePath 3
    Require ($p.Version -eq 3) 'Profile schema mismatch'
    $tx=@($p.Transactions)
    Require ($tx.Count -gt 0 -and @($tx.Id | Sort-Object -Unique).Count -eq $tx.Count -and @($tx | Where-Object {!$_.Id -or !$_.Type -or !$_.Reason}).Count -eq 0) 'Missing or duplicate ledger ID/type/reason'
    Require ($tx[0].Type -ceq 'Opening balance' -and $tx[0].Reason -ceq 'Starter grant' -and $tx[0].Amount -gt 0 -and @($tx|Where-Object {$_.Type -ceq 'Opening balance'}).Count -eq 1) 'Invalid fresh opening ledger'
    $last=0L
    foreach($t in $tx){
        Require ($t.PreviousBalance -eq $last -and ([long]$t.PreviousBalance+[long]$t.Amount) -eq [long]$t.NewBalance -and $t.NewBalance -ge 0) "Broken ledger: $($t.Id)"
        $last=[long]$t.NewBalance
    }
    Require ($last -eq $p.Balance) 'Ledger does not reconcile to profile'
    $purchases=@($tx|Where-Object {$_.Type -ceq 'Purchase'})
    Require (@($purchases.Reason|Sort-Object -Unique).Count -eq $purchases.Count) 'Duplicate purchase'
    foreach($t in $purchases){Require ($prices.ContainsKey([string]$t.Reason) -and $t.Reason -cin @($prices.Keys) -and $t.Reason -cnotin $starter -and $t.Amount -eq -$prices[$t.Reason] -and $t.Reason -cin $p.Owned) "Incorrect catalog purchase: $($t.Reason)"}
    $expectedOwned=@($starter)+@($purchases|ForEach-Object {$_.Reason})
    Require ($p.StarterItemsGranted -and @($p.Owned).Count -eq $expectedOwned.Count -and @($p.Owned|Sort-Object -Unique).Count -eq $expectedOwned.Count -and @($expectedOwned|Where-Object {$_ -cnotin $p.Owned}).Count -eq 0) 'Inventory must reconcile to starter grant and purchases'
    Require (@($p.Equipped).Count -eq 3 -and @($p.Equipped|Where-Object {$_ -cnotin $p.Owned}).Count -eq 0 -and $p.Equipped[0] -cin $blades -and $p.Equipped[1] -cin $ratchets -and $p.Equipped[2] -cin $tips -and $p.EquippedDirection -in 1,-1) 'Invalid or unowned equipped parts'
    Require (!$p.EquippedCosmetic -or ($p.EquippedCosmetic -cin $p.Owned -and $p.EquippedCosmetic -cin $cosmetics)) 'Invalid or unowned equipped cosmetic'
    $history=@($p.History); $processed=@($p.ProcessedMatches)
    Require (@($processed|Sort-Object -Unique).Count -eq $processed.Count -and $history.Count -eq $processed.Count -and @($history|ForEach-Object {$_.MatchId}|Sort-Object -Unique).Count -eq $history.Count) 'Missing or duplicate processed match/history'
    Require ($p.Wins -eq @($history|Where-Object {$_.Win}).Count -and $p.Losses -eq @($history|Where-Object {!$_.Win}).Count -and $p.CareerWins -eq @($history|Where-Object {$_.Mode -eq 2 -and $_.Win}).Count -and $p.CareerLosses -eq @($history|Where-Object {$_.Mode -eq 2 -and !$_.Win}).Count) 'Profile win/loss totals do not reconcile'
    foreach($h in $history){
        Require ($h.MatchId -cin $processed -and $h.Mode -in 1,2) 'Unprocessed or nonrewarded mode in history'
        $matching=@($tx|Where-Object {$_.Type -ceq 'Match reward' -and $_.Reason -ceq $h.MatchId})
        Require ($matching.Count -eq 1) "Missing/duplicate match reward: $($h.MatchId)"
        # RecordMatchCore includes immediately following achievement grants in
        # History.Coins, but excludes subsequent tournament/encounter rewards.
        $index=[Array]::IndexOf($tx,$matching[0]); $credited=[long]$matching[0].Amount
        for($i=$index+1;$i -lt $tx.Count -and $tx[$i].Type -ceq 'Achievement reward';$i++){$credited+=[long]$tx[$i].Amount}
        Require ($credited -eq $h.Coins) "Match history coin total differs from ledger: $($h.MatchId)"
    }
    foreach($id in $processed){Require (@($tx|Where-Object {$_.Type -ceq 'Match reward' -and $_.Reason -ceq $id}).Count -eq 1) "Missing/duplicate match reward: $id"}
    Require (@($tx|Where-Object {$_.Type -ceq 'Match reward'}).Count -eq $processed.Count) 'Extra match reward'
    $titles=@($p.TournamentChampionships); $clears=@($p.EncounterClears)
    if($visual){
        Require ($purchases.Count -eq 2 -and 'blade_inferno' -cin $purchases.Reason -and 'ratchet_anchor' -cin $purchases.Reason) 'Visual QA must contain only the two legitimate purchases'
        # Career's legal championship recipe changes the starting tip and spin
        # before the same UI customization sequence cycles each of them once.
        $expectedTip=if($VisualVariant -eq 'Prestige'){'tip_ball'}else{'tip_flat'}
        $expectedSpin=if($VisualVariant -eq 'Prestige'){-1}else{1}
        Require ($p.Equipped[0] -ceq 'blade_inferno' -and $p.Equipped[1] -ceq 'ratchet_anchor' -and $p.Equipped[2] -ceq $expectedTip -and $p.EquippedDirection -eq $expectedSpin) 'Visual customization did not persist all changed slots and spin'
        if($VisualVariant -eq 'Prestige'){
            Require ($tx.Count -eq 3 -and $processed.Count -eq 0 -and $p.Experience -eq 0 -and $p.CompletedTournaments -eq 0 -and $titles.Count -eq 0 -and $clears.Count -eq 0 -and @($p.ClaimedChallenges).Count -eq 0 -and @($p.Achievements).Count -eq 0) 'Visual practice/lab granted progression'
        }else{
            Require ($processed.Count -eq 3 -and $p.CareerWins -eq 3 -and $p.CareerLosses -eq 0 -and $p.CompletedTournaments -eq 1 -and $titles.Count -eq 1 -and $titles[0].TournamentId -ceq 'rookie_cup' -and $clears.Count -eq 0 -and @($p.ClaimedChallenges).Count -eq 0) 'Career visual progression must contain exactly one actual Rookie title and three wins'
            Require (@($tx|Where-Object {$_.Type -ceq 'Tournament reward' -and $_.Reason -ceq $titles[0].RunId -and $_.Amount -eq 200}).Count -eq 1 -and @($tx|Where-Object {$_.Type -ceq 'Tournament reward'}).Count -eq 1) 'Career visual championship reward mismatch'
            Require ($p.Experience -eq (($history|Measure-Object Experience -Sum).Sum+150)) 'Career visual XP does not reconcile to matches plus title'
            Require (@($tx|Where-Object {$_.Type -cnotin @('Opening balance','Match reward','Achievement reward','Tournament reward','Purchase')}).Count -eq 0) 'Unexpected Career visual transaction type'
            Require (@($p.Achievements|Sort-Object -Unique).Count -eq @($p.Achievements).Count -and @($tx|Where-Object {$_.Type -ceq 'Achievement reward'}).Count -eq @($p.Achievements).Count) 'Career visual achievement ledger count mismatch'
            foreach($a in $p.Achievements){Require (@($tx|Where-Object {$_.Type -ceq 'Achievement reward' -and $_.Reason -ceq $a -and $_.Amount -eq 50}).Count -eq 1) "Missing/duplicate achievement reward: $a"}
        }
        Require (@($p.LabPresets).Count -eq 0 -and !(Test-Path -LiteralPath (Join-Path $path 'MigrationFixtures'))) 'Visual root contains unexpected lab saves or offline migration fixtures'
    }else{
        Require (@($p.LabPresets).Count -eq 3 -and @($p.LabPresets|Where-Object {$null -eq $_ -or !$_.BladeA -or !$_.BladeB}).Count -eq 0) 'Incomplete lab slots'
        foreach($preset in $p.LabPresets){Require ($preset.BladeA -cin $blades -and $preset.BladeB -cin $blades -and $preset.RatchetA -cin $ratchets -and $preset.RatchetB -cin $ratchets -and $preset.TipA -cin $tips -and $preset.TipB -cin $tips) 'Unknown part in saved lab preset'}
        $cups=@{rookie_cup=2;rift_cup=1;elite_cup=1;endurance_cup=1;masters_cup=1}
        Require ($p.CompletedTournaments -eq 6 -and $titles.Count -eq 6 -and @($titles.RunId|Sort-Object -Unique).Count -eq 6) 'Invalid title history'
        foreach($id in $cups.Keys){Require (@($titles|Where-Object {$_.TournamentId -ceq $id}).Count -eq $cups[$id]) "Title count: $id"}
        foreach($t in $titles){Require (@($tx|Where-Object {$_.Type -ceq 'Tournament reward' -and $_.Reason -ceq $t.RunId}).Count -eq 1) "Missing/duplicate title reward: $($t.RunId)"}
        Require (@($tx|Where-Object {$_.Type -ceq 'Tournament reward'}).Count -eq 6) 'Extra title reward'
        Require ($clears.Count -eq 4 -and @($clears.EncounterId|Sort-Object -Unique).Count -eq 4 -and @($clears.MatchId|Sort-Object -Unique).Count -eq 4) 'Invalid encounter clear history'
        foreach($c in $clears){
            Require ($bonuses.ContainsKey([string]$c.EncounterId) -and $c.MatchId -cin $processed) 'Unknown encounter or unprocessed match'
            Require (@($history|Where-Object {$_.MatchId -ceq $c.MatchId -and $_.Mode -eq 2 -and $_.Win}).Count -eq 1) "Missing qualifying career win: $($c.EncounterId)"
            Require (@($tx|Where-Object {$_.Type -ceq 'Encounter reward' -and $_.Reason -ceq $c.EncounterId -and $_.Amount -eq $bonuses[$c.EncounterId]}).Count -eq 1) "Incorrect first-clear reward: $($c.EncounterId)"
        }
        Require (@($tx|Where-Object {$_.Type -ceq 'Encounter reward'}).Count -eq 4) 'Extra encounter reward'
    }
    $files=@(Get-ChildItem -LiteralPath (Join-Path $path 'Replays') -File -Filter 'replay-*.json')
    $bytes=($files|Measure-Object Length -Sum).Sum
    $expectedReplays=if($visual){if($VisualVariant -eq 'Prestige'){1}else{4}}else{20}
    Require ($files.Count -eq $expectedReplays -and $bytes -le 32MB) 'Replay retention limits failed'
    $contexts=@();$archives=@()
    foreach($f in $files){
        Require ($f.Length -le 2MB) "Oversized replay: $($f.Name)"
        $r=Read-Envelope $f.FullName 3; $m=$r.Metadata; $final=$r.Frames[-1]
        Require ($f.Name -ceq ('replay-'+$m.Id+'.json') -and $m.FrameCount -eq @($r.Frames).Count -and $m.FrameCount -gt 0 -and $m.CollisionCount -eq @($r.Collisions).Count -and $m.CollisionCount -le 2048) "Archive identity/count mismatch: $($f.Name)"
        Require ($m.HasMeasuredReport -and $m.HasVerticalState -and $m.CollisionTrackStatus -eq 1 -and $m.HasLaunchInputs -and !$m.HostAuthoritative -and $m.Mode -in 0,1,2) "Missing measured local provenance: $($f.Name)"
        Require ($m.Winner -eq $final.Winner -and $m.Reason -eq $final.Reason -and $m.Duration -eq $final.Time -and $r.MeasuredReport.Winner -eq $m.Winner -and $r.MeasuredReport.Reason -eq $m.Reason -and $r.MeasuredReport.Duration -eq $m.Duration) "Terminal evidence mismatch: $($f.Name)"
        Check-Top $m.A $f.Name; Check-Top $m.B $f.Name
        Require ($m.StadiumId -cin 'standard','attack','bank' -and $m.LaunchA.Direction -eq $m.A.Direction -and $m.LaunchB.Direction -eq $m.B.Direction) "Stadium or launch direction mismatch: $($f.Name)"
        if($m.Mode -in 1,2 -and $m.Winner -in 0,1){Require (@($history|Where-Object {$_.MatchId -ceq $m.Id -and $_.Mode -eq $m.Mode -and $_.Win -eq ($m.Winner -eq 0)}).Count -eq 1) "Replay outcome does not match history: $($f.Name)"}
        if($m.Mode -eq 0 -or $m.Winner -eq -1){Require ($m.Id -cnotin $processed) "Practice/draw replay granted progression: $($f.Name)"}
        if($m.EncounterId){
            Require ($m.Mode -eq 2 -and $bonuses.ContainsKey([string]$m.EncounterId)) "Invalid encounter context: $($f.Name)"
            $contexts+=[pscustomobject]@{EncounterId=$m.EncounterId;MatchId=$m.Id;Winner=$m.Winner;Reason=$m.Reason;Duration=$m.Duration;Quality=$m.LaunchA.Quality}
        }
        if($visual){
            if($m.Mode -eq 0 -or $VisualVariant -eq 'Prestige'){Require ($m.Mode -eq 0 -and !$m.EncounterId -and $m.CollisionCount -gt 0 -and $m.A.BladeId -ceq $p.Equipped[0] -and $m.A.RatchetId -ceq $p.Equipped[1] -and $m.A.TipId -ceq $p.Equipped[2] -and $m.A.Direction -eq $p.EquippedDirection) 'Visual replay must be actual practice with persisted customized loadout and collision'}
            else{Require ($m.Mode -eq 2 -and $m.Winner -eq 0 -and !$m.EncounterId -and $m.Id -cin $processed) 'Unexpected Career visual replay'}
        }
        $archives+=[pscustomobject]@{Name=$f.Name;Mode=$m.Mode;Winner=$m.Winner;Collisions=$m.CollisionCount;SHA256=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash}
    }
    if($visual -and $VisualVariant -ne 'Prestige'){
        Require (@($archives|Where-Object {$_.Mode -eq 2}).Count -eq 3 -and @($archives|Where-Object {$_.Mode -eq 0}).Count -eq 1) 'Career visual archive match mode counts mismatch'
        foreach($id in $processed){Require (Test-Path -LiteralPath (Join-Path $path "Replays/replay-$id.json")) "Career visual history missing replay: $id"}
    }
    $migrations=@();$futureVersion=$null
    if(!$visual){
        Require ($contexts.Count -eq 6) 'Expected all six encounter recordings within retained archive'
        foreach($c in $clears){Require (@($contexts|Where-Object {$_.MatchId -ceq $c.MatchId -and $_.EncounterId -ceq $c.EncounterId -and $_.Winner -eq 0}).Count -eq 1) "First-clear archive missing: $($c.EncounterId)"}
        foreach($name in 'v1','v2','v3'){
            $f=Read-Envelope (Join-Path $path "MigrationFixtures/$name.json") 3
            Require ($f.Version -eq 3) "Migrated payload schema: $name"
            $migrations+=$name
        }
        $future=Get-Content -LiteralPath (Join-Path $path 'MigrationFixtures/future.json') -Raw -Encoding UTF8 | ConvertFrom-Json
        Require ($future.Version -eq 99) 'Future fixture not preserved'
        $futureVersion=$future.Version
    }
    $names=if($visual){$visualPngs}else{$offlinePngs}
    $pngs=@(Check-Pngs (Join-Path $path 'Screenshots') $names $visual)
    $logEvidence=Check-Log $log $path $visual $p
    [pscustomobject]@{Status='PASS';Kind=$kind;Root=$path;Log=$logEvidence;Scope=$(if($logEvidence){'Disk and completion log'}else{'Disk only; process completion not checked'});ProfileSHA256=(Get-FileHash -LiteralPath $profilePath -Algorithm SHA256).Hash;Balance=$p.Balance;Experience=$p.Experience;Wins=$p.Wins;Losses=$p.Losses;CareerWins=$p.CareerWins;CareerLosses=$p.CareerLosses;Transactions=$tx.Count;Purchases=$purchases;ProcessedMatches=$processed.Count;Claims=@($p.ClaimedChallenges).Count;Achievements=@($p.Achievements).Count;Titles=$titles;EncounterClears=$clears;LabSlots=@($p.LabPresets).Count;Replays=$files.Count;ReplayBytes=$bytes;Archives=$archives;EncounterReplays=$contexts;MigratedFixtures=$migrations;FutureFixtureVersion=$futureVersion;Screenshots=$pngs.Count;Pngs=$pngs}
}
Require (!$VisualLogPath -or $VisualRoot) 'VisualLogPath requires VisualRoot'
$result=Check-Run $Root $LogPath
if($VisualRoot){
    Require ($result.Kind -ceq 'OfflineQA') 'When VisualRoot is supplied, Root must be OfflineQA'
    $visualResult=Check-Run $VisualRoot $VisualLogPath $true
    [pscustomobject]@{Status='PASS';Offline=$result;Visual=$visualResult}|ConvertTo-Json -Depth 8
}else{$result|ConvertTo-Json -Depth 8}
