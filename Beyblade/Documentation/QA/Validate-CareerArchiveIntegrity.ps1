param([Parameter(Mandatory=$true)][string[]]$Roots)
$ErrorActionPreference='Stop'
# Independent read-only audit of completed or interrupted isolated evidence. An
# interrupted run is NOT promoted to acceptance by passing this integrity audit.
function Require([bool]$ok,[string]$message){if(!$ok){throw $message}}
function Envelope([string]$path){
    $e=Get-Content -LiteralPath $path -Raw -Encoding UTF8|ConvertFrom-Json
    Require ($e.Payload -is [string] -and $e.Checksum -match '^[0-9a-f]{64}$') "Invalid envelope: $path"
    $sha=[Security.Cryptography.SHA256]::Create()
    try{$hash=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($e.Payload)))).Replace('-','')}
    finally{$sha.Dispose()}
    Require ($hash -ieq $e.Checksum) "Payload checksum mismatch: $path"
    [pscustomobject]@{Version=$e.Version;Payload=($e.Payload|ConvertFrom-Json);SHA256=(Get-FileHash -LiteralPath $path).Hash}
}
function Profile([string]$path){
    $e=Envelope $path; $p=$e.Payload
    Require ($e.Version -eq 3 -and $p.Version -eq 3) "Profile schema: $path"
    $tx=@($p.Transactions)
    Require ($tx.Count -gt 0 -and @($tx.Id|Sort-Object -Unique).Count -eq $tx.Count) "Ledger identifiers: $path"
    $balance=0L
    foreach($t in $tx){
        Require ($t.Id -and $t.Type -and $t.Reason -and $t.TimestampUtc -and $t.PreviousBalance -eq $balance -and ([long]$t.PreviousBalance+[long]$t.Amount) -eq [long]$t.NewBalance -and $t.NewBalance -ge 0) "Ledger row invalid: $path $($t.Id)"
        $balance=[long]$t.NewBalance
    }
    Require ($balance -eq $p.Balance) "Ledger balance: $path"
    Require (@($p.Owned|Sort-Object -Unique).Count -eq @($p.Owned).Count -and @($p.Equipped).Count -eq 3 -and @($p.Equipped|Where-Object {$_ -cnotin $p.Owned}).Count -eq 0 -and (!$p.EquippedCosmetic -or $p.EquippedCosmetic -cin $p.Owned)) "Ownership: $path"
    $ids=@($p.ProcessedMatches); $history=@($p.History)
    Require (@($ids|Sort-Object -Unique).Count -eq $ids.Count -and $ids.Count -eq $history.Count -and @($history.MatchId|Sort-Object -Unique).Count -eq $history.Count) "History identifiers: $path"
    foreach($h in $history){
        Require ($h.MatchId -cin $ids -and $h.Mode -in 1,2 -and @($tx|Where-Object {$_.Type -ceq 'Match reward' -and $_.Reason -ceq $h.MatchId}).Count -eq 1) "History reward: $path $($h.MatchId)"
    }
    Require ($p.Wins -eq @($history|Where-Object {$_.Win}).Count -and $p.Losses -eq @($history|Where-Object {!$_.Win}).Count -and $p.CareerWins -eq @($history|Where-Object {$_.Win -and $_.Mode -eq 2}).Count -and $p.CareerLosses -eq @($history|Where-Object {!$_.Win -and $_.Mode -eq 2}).Count) "History outcome counts: $path"
    foreach($group in @(@{Type='Achievement reward';Ids=@($p.Achievements)},@{Type='Challenge reward';Ids=@($p.ClaimedChallenges)},@{Type='Tournament reward';Ids=@($p.TournamentChampionships|ForEach-Object {$_.RunId})},@{Type='Encounter reward';Ids=@($p.EncounterClears|ForEach-Object {$_.EncounterId})})){
        Require (@($group.Ids|Sort-Object -Unique).Count -eq $group.Ids.Count) "Duplicate grant: $path $($group.Type)"
        foreach($id in $group.Ids){Require (@($tx|Where-Object {$_.Type -ceq $group.Type -and $_.Reason -ceq $id}).Count -eq 1) "Missing/duplicate grant: $path $id"}
        Require (@($tx|Where-Object {$_.Type -ceq $group.Type}).Count -eq $group.Ids.Count) "Extra grant: $path $($group.Type)"
    }
    [pscustomobject]@{Name=(Split-Path $path -Leaf);SHA256=$e.SHA256;Revision=$p.Revision;Balance=$p.Balance;Experience=$p.Experience;Transactions=$tx.Count;Processed=$ids.Count;Titles=@($p.TournamentChampionships).Count;Achievements=@($p.Achievements).Count;Owned=@($p.Owned).Count;Data=$p}
}
$results=@(foreach($root in $Roots){
    $root=(Resolve-Path -LiteralPath $root).Path
    $p=Profile (Join-Path $root 'profile.json'); $b=Profile (Join-Path $root 'profile.json.bak')
    Require ($b.Revision -le $p.Revision -and $b.Transactions -le $p.Transactions) "Backup ahead of primary: $root"
    for($i=0;$i -lt $b.Transactions;$i++){Require ($b.Data.Transactions[$i].Id -ceq $p.Data.Transactions[$i].Id) "Backup is not prior ledger prefix: $root"}
    $replays=@(foreach($f in Get-ChildItem -LiteralPath (Join-Path $root 'Replays') -File -Filter 'replay-*.json'){
        $e=Envelope $f.FullName; $r=$e.Payload; $m=$r.Metadata; $frames=@($r.Frames); $last=$frames[-1]
        $count=2+@($m.ExtraCompetitors|Where-Object {$null -ne $_}).Count
        Require ($count -ge 2 -and $count -le 8 -and (($e.Version -eq 3 -and $count -eq 2) -or ($e.Version -eq 4 -and $count -gt 2)) -and $f.Name -ceq ('replay-'+$m.Id+'.json') -and $m.FrameCount -eq $frames.Count -and $frames.Count -gt 0 -and $m.CollisionCount -eq @($r.Collisions).Count -and $m.HasMeasuredReport -and $m.HasVerticalState -and $m.HasLaunchInputs -and !$m.HostAuthoritative) "Replay provenance: $($f.Name)"
        Require ($m.Winner -eq $last.Winner -and $m.Reason -eq $last.Reason -and $m.Duration -eq $last.Time -and $r.MeasuredReport.Winner -eq $m.Winner -and $r.MeasuredReport.Reason -eq $m.Reason -and $r.MeasuredReport.Duration -eq $m.Duration) "Replay terminal mismatch: $($f.Name)"
        Require ($m.Winner -ge -1 -and $m.Winner -lt $count) "Replay winner outside roster: $($f.Name)"
        Require (@($m.ExtraLaunchInputs|Where-Object {$null -ne $_}).Count -eq ($count-2) -and @($r.MeasuredReport.ExtraAnalytics|Where-Object {$null -ne $_}).Count -eq ($count-2)) "Indexed launch/report roster: $($f.Name)"
        $placements=@($r.MeasuredReport.Placements|Where-Object {$null -ne $_}); $knockouts=@($r.MeasuredReport.Knockouts|Where-Object {$null -ne $_})
        if($count -gt 2 -or $placements.Count -gt 0){
            Require ($placements.Count -eq $count -and $knockouts.Count -eq $count -and @($r.MeasuredReport.EliminationReasons).Count -eq $count -and @($placements|Where-Object {$_ -lt 1 -or $_ -gt $count}).Count -eq 0 -and @($knockouts|Where-Object {$_ -lt 0 -or $_ -ge $count}).Count -eq 0) "Indexed placement/KO evidence: $($f.Name)"
            if($m.Winner -ge 0){Require ($placements[$m.Winner] -eq 1 -and @($placements|Where-Object {$_ -eq 1}).Count -eq 1) "Winner rank mismatch: $($f.Name)"}
        }
        $time=-1.0
        foreach($frame in $frames){
            $states=@($frame.A,$frame.B)+@($frame.ExtraStates|Where-Object {$null -ne $_})
            Require ($frame.Time -ge $time -and $frame.Time -ge 0 -and $frame.Time -le $m.Duration -and $states.Count -eq $count -and @($states|Where-Object {$_.Rpm -lt 0 -or $_.Energy -lt 0 -or [double]::IsNaN($_.Rpm) -or [double]::IsInfinity($_.Rpm) -or [double]::IsNaN($_.Energy) -or [double]::IsInfinity($_.Energy)}).Count -eq 0) "Invalid replay state: $($f.Name)"
            $time=$frame.Time
        }
        $time=-1.0
        foreach($c in $r.Collisions){Require ($c.Time -ge $time -and $c.Time -ge 0 -and $c.Time -le $m.Duration -and $c.Impulse -ge 0 -and $c.A -ge 0 -and $c.A -lt $count -and ($c.B -eq -1 -or ($c.B -ge 0 -and $c.B -lt $count -and $c.B -ne $c.A))) "Invalid collision track: $($f.Name)"; $time=$c.Time}
        if($m.Mode -in 1,2 -and $m.Winner -ge 0){
            $history=@($p.Data.History|Where-Object {$_.MatchId -ceq $m.Id -and $_.Mode -eq $m.Mode -and $_.Win -eq ($m.Winner -eq 0)})
            Require ($history.Count -eq 1) "Replay reward history: $($f.Name)"
            if($placements.Count -eq $count){Require ($history[0].CompetitorCount -eq $count -and $history[0].Placement -eq $placements[0] -and $history[0].Knockouts -eq $knockouts[0]) "Indexed reward evidence: $($f.Name)"}
        }
        if($m.Mode -eq 0 -or $m.Winner -eq -1){Require ($m.Id -cnotin $p.Data.ProcessedMatches) "Practice/draw rewarded: $($f.Name)"}
        [pscustomobject]@{Name=$f.Name;Competitors=$count;Winner=$m.Winner;Duration=$m.Duration;Placements=$placements;Knockouts=$knockouts;Frames=$frames.Count;Collisions=$m.CollisionCount;SHA256=$e.SHA256}
    })
    $migrationDir=Join-Path $root 'MigrationFixtures'
    $migrations=@(if(Test-Path -LiteralPath $migrationDir){foreach($f in Get-ChildItem -LiteralPath $migrationDir -File){
        $e=Envelope $f.FullName
        $expected=switch($f.Name){'future.json'{99};'v1.json.bak'{1};'v2.json.bak'{2};default{3}}
        Require ($e.Version -eq $expected) "Unexpected fixture envelope: $($f.Name)"
        if($expected -eq 3){Require ($e.Payload.Version -eq 3) "Migrated schema: $($f.Name)"}
        [pscustomobject]@{Name=$f.Name;Version=$e.Version;SHA256=$e.SHA256}
    }})
    [pscustomobject]@{Root=$root;Primary=($p|Select-Object * -ExcludeProperty Data);Backup=($b|Select-Object * -ExcludeProperty Data);ReplayCount=$replays.Count;ReplayFrames=($replays|Measure-Object Frames -Sum).Sum;Replays=$replays;MigrationFixtures=$migrations}
})
[pscustomobject]@{Status='PASS';Scope='Envelope, ledger, ownership, grant uniqueness, history, replay terminal/state and migration integrity only';Roots=$results}|ConvertTo-Json -Depth 8
