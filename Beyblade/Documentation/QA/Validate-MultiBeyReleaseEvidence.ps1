# Read-only reconciliation of retained release evidence on the original workstation.
# Does not execute Unity, matches or network tests, or modify saves.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$qa = Join-Path $root 'docs/multi-bey/QA'
function Require([bool]$ok,[string]$why) { if (!$ok) { throw $why } }
function Read-Text([string]$relative) { Get-Content -LiteralPath (Join-Path $qa $relative) -Raw }
function Read-Json([string]$relative) { Read-Text $relative | ConvertFrom-Json }
function Check-Identity($identity) {
    $exe = $identity.executable
    $dll = Join-Path (Split-Path $exe) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'
    Require ((Get-FileHash -LiteralPath $exe).Hash -ceq $identity.exeSha256) "EXE identity: $exe"
    Require ((Get-FileHash -LiteralPath $dll).Hash -ceq $identity.assemblySha256) "Assembly identity: $exe"
}
git -C $root merge-base --is-ancestor d151f39 HEAD
Require ($LASTEXITCODE -eq 0) 'Historical acceptance commit missing'
$delta = @(git -C $root diff --name-only 0fb8b60..HEAD -- Assets/Project/Scripts ProjectSettings Packages)
Require ($LASTEXITCODE -eq 0 -and $delta.Count -eq 1 -and $delta[0] -match '/Networking/OnlineSmokeDriver\.cs$') 'Unexpected runtime delta'
$drift = @(git -C $root diff --name-only 9aab88b..HEAD -- Assets ProjectSettings Packages)
Require ($LASTEXITCODE -eq 0 -and $drift.Count -eq 0) 'Committed runtime/test drift'
$dirty = @(git -C $root status --porcelain -- Assets ProjectSettings Packages)
Require ($LASTEXITCODE -eq 0 -and $dirty.Count -eq 0) 'Working runtime/test drift'
$identity = Read-Json 'Final2Recovery/Identity.json'
$build = Read-Json 'BuildFinal2.json'
Require ($build.status -eq 'completed' -and $build.result -eq 'Succeeded' -and $build.platform -eq 'StandaloneWindows64' -and $build.buildId -eq $identity.buildId -and $build.totalWarnings -eq 0 -and $build.totalErrors -eq 0) 'Final2 build result'
Check-Identity $identity
$native = Read-Json 'Native-Final2/status.json'
Require ($native.status -eq 'completed' -and $native.summary.total -eq 408 -and $native.summary.passed -eq 408 -and $native.summary.failed -eq 0) 'Native summary'
foreach ($mode in @('EditMode','PlayMode')) {
    [xml]$xml = Read-Text "Native-Final2/$mode.xml"
    $n = if ($mode -eq 'EditMode') {326} else {82}
    $r = $xml.'test-run'
    Require ($r.result -eq 'Passed' -and [int]$r.total -eq $n -and [int]$r.passed -eq $n -and [int]$r.failed -eq 0 -and @($xml.SelectNodes('//test-case[@result="Passed"]')).Count -eq $n) "Native XML: $mode"
}
Add-Type -AssemblyName System.Drawing
$standalone = @(foreach ($width in @(1920,1000)) {
    $folder = "Final1Standalone$width"
    $status = Read-Json "$folder/Status.json"
    $height = if ($width -eq 1920) {1080} else {600}
    Check-Identity $status
    Require ($status.executable -match 'WindowsMultiBeyFinal1[\\/]' -and $status.status -eq 'Passed' -and $status.exitCode -eq 0 -and $status.resolution -eq ("{0}x{1}" -f $width,$height) -and $status.terminalMarker -match '^MULTIBEY_QA SUCCESS assertions=362\b' -and (Read-Text "$folder/Exit.txt").Trim() -eq '0') "Standalone status: $folder"
    Require ((Read-Text "$folder/Player.log").Contains($status.terminalMarker)) "Raw terminal marker: $folder"
    $pngs = @(Get-ChildItem -LiteralPath (Join-Path $qa $folder) -Filter '*.png' -File)
    Require ($pngs.Count -eq 28) "Screenshot count: $folder"
    foreach ($png in $pngs) {
        $img = [System.Drawing.Image]::FromFile($png.FullName)
        try { Require ($img.Width -eq $width -and $img.Height -eq $height) "Screenshot dimensions: $($png.Name)" }
        finally { $img.Dispose() }
    }
    [pscustomobject]@{Resolution=$status.resolution;Assertions=362;Screenshots=$pngs.Count;AssemblySHA256=$status.assemblySha256;Root=$status.root}
})
Require (@($standalone.Root | Select-Object -Unique).Count -eq 2) 'Standalone roots overlap'
$audit = (& (Join-Path $PSScriptRoot 'Validate-CareerArchiveIntegrity.ps1') -Roots @($standalone.Root)) | ConvertFrom-Json
Require ($audit.Status -eq 'PASS' -and @($audit.Roots).Count -eq 2) 'Live archive integrity'
foreach ($r in $audit.Roots) {
    Require ($r.Primary.Processed -eq 7 -and $r.Primary.Transactions -eq 9 -and $r.ReplayCount -eq 7 -and @($r.MigrationFixtures).Count -eq 7 -and $r.Primary.Revision -eq 14 -and $r.Backup.Revision -eq 13) 'Standalone audit counts'
}
Require (($audit.Roots | Measure-Object ReplayFrames -Sum).Sum -eq 7757) 'Standalone frame count'
function Check-Indexed($scenario,[string]$folder,[int]$capacity,[int]$count,[bool]$departure) {
    Require ($scenario.Exit -eq 0 -and $scenario.Capacity -eq $capacity -and @($scenario.Slots | Select-Object -Unique).Count -eq $count -and @($scenario.Terminal -split ';').Count -eq $count) "Indexed summary: $folder"
    $logs = @(Get-ChildItem -LiteralPath (Join-Path $qa $folder) -Filter '*.log' -File)
    Require ($logs.Count -eq $count) "Indexed peer count: $folder"
    $departed = 0
    foreach ($file in $logs) {
        $log = Get-Content -LiteralPath $file.FullName -Raw
        Require ($log -notmatch 'BCS_SMOKE FAILED') "Failed indexed peer: $($file.Name)"
        if ($log -match 'BCS_SMOKE INDEXED DEPARTED') { $departed++; continue }
        Require ($log.Contains("BCS_SMOKE INDEXED TERMINAL $($scenario.Terminal)") -and $log.Contains($scenario.Result) -and $log -match 'BCS_SMOKE INDEXED PASSED' -and $log -match 'BCS_SMOKE NO LOCAL REWARDS') "Indexed terminal mismatch: $folder/$($file.Name)"
        if ($file.Name -eq 'host.log') { Require ($log -match 'BCS_SMOKE INDEXED HOST REPLAY VERIFIED') "Missing host archive: $folder" }
    }
    Require ($departed -eq [int]$departure) "Departure count: $folder"
}
$matrix = Read-Json 'IndexedOnline/summary.json'
Require ($matrix.Count -eq 4) 'Indexed matrix size'
foreach ($name in @('2-complete','4-complete','8-complete','4-departure')) {
    $s = @($matrix | Where-Object Scenario -eq $name)
    Require ($s.Count -eq 1) "Indexed scenario: $name"
    $count = [int]$name.Substring(0,1)
    Check-Indexed $s[0] "IndexedOnline/$name" $count $count ($name -eq '4-departure')
}
$partial = Read-Json 'Final1Partial/summary.json'
Require ($partial.Scenario -eq '8-capacity-2-present' -and $partial.CompetitorCount -eq 2) 'Partial room summary'
Check-Indexed $partial 'Final1Partial/8-capacity-2-present' 8 2 $false
$partialHost = Read-Text 'Final1Partial/8-capacity-2-present/host.log'
Require ($partialHost -match 'PARTIAL SOLO capacity=8 count=1 empty=7' -and $partialHost -match 'PARTIAL ALL READY capacity=8 count=2 empty=6' -and $partialHost -match 'PARTIAL RESET capacity=8 count=2 empty=6') 'Partial lobby markers'
Require ((Read-Text 'Final1Recovery/Exit.txt').Trim() -eq '1' -and (Read-Text 'Final1Recovery/replay.log') -match 'Playback does not use the authoritative recording') 'Original recovery failure not preserved'
$separate = Read-Json 'Final2Replay/Status.json'
Check-Identity $separate
Require ($separate.assemblySha256 -ceq $identity.assemblySha256 -and $separate.exitCode -eq 0 -and (Read-Text 'Final2Replay/Exit.txt').Trim() -eq '0') 'Separate replay identity/exit'
$combined = @(& (Join-Path $PSScriptRoot 'Validate-MultiBeyRecoveryEvidence.ps1') -EvidenceDir (Join-Path $qa 'Final1Recovery') -ReplayLog (Join-Path $qa 'Final2Replay/Player.log') -ReplayExitFile (Join-Path $qa 'Final2Replay/Exit.txt') 6>&1)
Require (($combined -join "\n") -match 'COMBINED STAGE EVIDENCE PASSED') 'Combined recovery evidence'
Require ((Read-Text 'Final2Recovery/Exit.txt').Trim() -eq '0' -and (Read-Text 'Final2Recovery/Orchestrator.txt') -match 'BCS_SMOKE ORCHESTRATOR PASSED') 'Continuous recovery exit'
$disk = Read-Json 'Final2Recovery/DiskAudit.json'
$replay = Read-Text 'Final2Recovery/replay.log'
Require ($disk.Status -eq 'PASS' -and @($disk.roles).Count -eq 6 -and @($disk.roles.root | Select-Object -Unique).Count -eq 6 -and @($disk.records).Count -eq 3 -and $replay -match 'BCS_SMOKE PASSED replay playback' -and $replay -match 'BCS_SMOKE NO LOCAL REWARDS' -and $replay -notmatch 'BCS_SMOKE FAILED') 'Continuous recovery disk/log evidence'
$hostRoot = ($disk.roles | Where-Object role -eq 'host').root
$replayRoot = ($disk.roles | Where-Object role -eq 'replay').root
foreach ($r in $disk.records) {
    Require ($r.copyIdentical -and $replay.Contains("HOST REPLAY CONTENT VERIFIED id=$($r.id) frames=$($r.frames)") -and $replay.Contains("HOST REPLAY PLAYED id=$($r.id) frames=$($r.frames)")) 'Authoritative playback evidence'
    foreach ($dir in @($hostRoot,$replayRoot)) {
        $archive = Join-Path $dir "Replays/replay-$($r.id).json"
        Require ((Get-FileHash -LiteralPath $archive).Hash -ceq $r.sha256) "Archive hash: $($r.id)"
    }
}
$report = Get-Content -LiteralPath (Join-Path $root 'docs/acceptance-report.md') -Raw
Require ([regex]::Matches($report,'(?m)^\| \[x\]').Count -eq 10 -and [regex]::Matches($report,'(?m)^\| \[ \]').Count -eq 0) 'Acceptance checklist'
[pscustomobject]@{
    Status='PASS'; Scope='Read-only evidence reconciliation, not new gameplay tests'
    BuildId=$build.buildId; ExeSHA256=$identity.exeSha256; AssemblySHA256=$identity.assemblySha256
    NativePassed=408; Standalone=$standalone
    StandaloneProcessed=14; StandaloneTransactions=18; StandaloneReplays=14; StandaloneReplayFrames=7757
    IndexedScenarios=$matrix.Scenario; PartialCapacity=8; PartialCompetitors=2
    OriginalRecoveryExit=1; SeparateReplayExit=0; CombinedStageEvidence='PASS'; ContinuousRecoveryExit=0
    AuthoritativeRecords=$disk.records | Select-Object id,frames,sha256
    AcceptanceRows=10
    Limitations='Final1 graphical/partial and earlier indexed matrix; Final2 QA-only runtime delta and continuous recovery; subjective feel/audio and multi-device coverage remain manual.'
} | ConvertTo-Json -Depth 5
