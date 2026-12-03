[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$PriorNativeStatus,
    [Parameter(Mandatory=$true)][string]$BuildIdentity,
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [switch]$VerifiedWindowedSeedOnly
)
$ErrorActionPreference='Stop'

# Focused QA only. Consumes a previously verified LIVE isolated display key via
# the actual player's startup reset, never writes registry values itself.
function Require([bool]$ok,[string]$message) { if(!$ok){throw $message} }
function Fingerprint($values) {
    if(@($values).Count -eq 0){return 'absent'}
    $json=ConvertTo-Json -InputObject @($values) -Depth 8 -Compress
    $sha=[Security.Cryptography.SHA256]::Create()
    try { return [Convert]::ToBase64String($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($json))) }
    finally { $sha.Dispose() }
}
function Read-Preferences {
    $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\DefaultCompany\Beyblade')
    $custom=@(); $isolated=@(); $engine=@()
    if($key){
        try {
            $customPattern='^display\.v2\.confirmed(?:_h\d+)?$'
            $isolatedPattern='^'+[regex]::Escape('display.v2.qa.'+$qaId)+'(?:_h\d+)?$'
            foreach($name in @($key.GetValueNames()|Sort-Object)){
                if($name -notmatch $customPattern -and $name -notmatch $isolatedPattern -and $name -notmatch '^Screenmanager(?:\s|$)'){continue}
                $item=[ordered]@{name=$name;kind=[string]$key.GetValueKind($name);value=$key.GetValue($name)}
                if($name -match $customPattern){$custom+= $item}
                elseif($name -match $isolatedPattern){$isolated+= $item}
                else {$engine+= $item}
            }
        } finally {$key.Dispose()}
    }
    [ordered]@{utc=[DateTime]::UtcNow.ToString('o');custom=$custom;isolated=$isolated;engine=$engine;
        productionFingerprint=(Fingerprint $custom);isolatedFingerprint=(Fingerprint $isolated);engineFingerprint=(Fingerprint $engine)}
}
function Read-IsolatedRecord($snapshot) {
    Require (@($snapshot.isolated).Count -eq 1) 'Expected exactly one isolated display preference.'
    $raw=$snapshot.isolated[0].value
    if($raw -is [byte[]]){$raw=[Text.Encoding]::UTF8.GetString($raw).TrimEnd([char]0)}
    Require ($raw -is [string]) 'Isolated record is not a Unity JSON string.'
    $raw|ConvertFrom-Json
}
function Save-State {
    $state|ConvertTo-Json -Depth 12|Set-Content -LiteralPath (Join-Path $OutputDir 'Status.json') -Encoding UTF8
}
function Phase([string]$name) { $state.phase=$name; Save-State }
function Save-Preferences([string]$stage) {
    $snapshot=Read-Preferences
    $snapshot|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $OutputDir ('Preferences-'+$stage+'.json')) -Encoding UTF8
    $state.preferences[$stage]=[ordered]@{productionFingerprint=$snapshot.productionFingerprint;isolatedFingerprint=$snapshot.isolatedFingerprint;engineFingerprint=$snapshot.engineFingerprint}
    Save-State
    return $snapshot
}
function Read-LogBounded([string]$path) {
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){return ''}
    $stream=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
    try {
        # Startup is small. Refuse unbounded reads or silently truncated evidence.
        Require ($stream.Length -le 2097152) 'Startup log exceeded the 2 MiB inspection bound.'
        $buffer=New-Object byte[] ([int]$stream.Length)
        $offset=0
        while($offset -lt $buffer.Length){
            $n=$stream.Read($buffer,$offset,$buffer.Length-$offset)
            if($n -eq 0){break}
            $offset+=$n
        }
        return [Text.Encoding]::UTF8.GetString($buffer,0,$offset)
    } finally {$stream.Dispose()}
}
# Pure parser: accepts only an ordered prefix of the direct or single-recovery
# transaction. A recovery request is not a terminal success.
function Get-StartupObservation([string]$raw,[string]$id,[string]$description) {
    # Only complete lines may satisfy markers (including at end of a live read).
    $lines=@($raw -split '\r?\n'|Select-Object -SkipLast 1)
    Require (!($lines -match '^(DISPLAY (preference save failed|Launch display preserved|Headless launch display preserved)|Crash!!!|Unrecoverable D3D12 device error|[A-Za-z0-9_.]+Exception:)') -and
        !($lines -match 'Preferences could not be saved')) 'Startup reported exception, save failure, crash or preserved launch.'
    $markers=@($lines|Where-Object {$_ -cmatch '^DISPLAY (native QA persistence key=|Resetting display at startup|request |verified |Display settings verified|Display request failed)'})
    $expected=@(
        ('DISPLAY native QA persistence key=display.v2.qa.'+$id),
        'DISPLAY Resetting display at startup.',
        ('DISPLAY request '+$description),
        ('DISPLAY verified '+$description),
        'DISPLAY Display settings verified.'
    )
    $initialFailure=$null
    $outcome='DirectSuccess'
    if($markers.Count -gt 3 -and $markers[3] -cmatch '^DISPLAY request failed: (.+)$'){
        $initialFailure=$Matches[1]
        $outcome='RecoveredAfterInitialFailure'
        $expected=@(
            $expected[0], $expected[1], $expected[2], $markers[3],
            'DISPLAY Display request failed. Recovering to native borderless.',
            ('DISPLAY request '+$description),
            ('DISPLAY verified '+$description),
            ('DISPLAY Display request failed: '+$initialFailure+'. Native borderless restored.')
        )
    }
    Require ($markers.Count -le $expected.Count) 'Unexpected extra startup transaction marker.'
    for($i=0;$i -lt $markers.Count;$i++){
        Require ($markers[$i] -ceq $expected[$i]) "Unexpected startup marker at position ${i}: $($markers[$i])"
    }
    [pscustomobject]@{outcome=if($markers.Count -eq $expected.Count){$outcome}else{'Pending'};
        initialFailure=$initialFailure;markers=$markers}
}
function Wait-Startup {
    $clock=[Diagnostics.Stopwatch]::StartNew()
    while($clock.Elapsed.TotalSeconds -lt 30){
        Require (!$player.HasExited) 'Player exited before reset startup verification.'
        $raw=''
        try {$raw=Read-LogBounded $log} catch [IO.IOException] {Start-Sleep -Milliseconds 100; continue}
        $observation=Get-StartupObservation $raw $qaId $expectedDescription
        if($null -eq $state.engineObservation -or $state.engineObservation.markers.Count -ne $observation.markers.Count){
            $state.engineObservation=$observation
            Save-State
        }
        if($observation.outcome -ne 'Pending'){return $observation}
        Start-Sleep -Milliseconds 100
    }
    throw 'Timed out after 30 seconds waiting for verified startup reset or terminal recovery.'
}
function Verify-ResetRecord($snapshot) {
    Require ($snapshot.productionFingerprint -ceq $before.productionFingerprint) 'Production custom display preference changed.'
    Require ($snapshot.isolatedFingerprint -ne 'absent' -and $snapshot.isolatedFingerprint -cne $before.isolatedFingerprint) 'Isolated display record was not replaced.'
    $r=Read-IsolatedRecord $snapshot
    Require ($r.version -eq 2 -and $r.mode -eq 1 -and $r.width -eq $native.client.width -and $r.height -eq $native.client.height -and
        $r.monitorId -ceq $priorRecord.monitorId -and $r.refreshNumerator -eq $priorRecord.refreshNumerator -and
        $r.refreshDenominator -eq $priorRecord.refreshDenominator -and $r.fpsCap -eq -1 -and !$r.vSync -and !$r.lockAspect -and
        $r.renderScale -eq 1 -and $r.windowX -eq 0 -and $r.windowY -eq 0 -and $r.windowWidth -eq 0 -and $r.windowHeight -eq 0 -and
        [string]::IsNullOrEmpty($r.windowMonitorId)) 'Persisted isolated record is not verified native reset defaults.'
    return $r
}

# This exception to the full-run gate is deliberately limited to a completed
# real windowed Keep followed by the precise pre-mouse-down cursor failure.
function Get-SeedFingerprint($prior,[bool]$seedOnly) {
    Require ($prior.finishedUtc -and $prior.qaId -cmatch '^[a-f0-9]{32}$') 'Invalid terminal seed identity.'
    if(!$seedOnly){
        Require ($prior.status -ceq 'Passed' -and $prior.isolatedFingerprintAfterRestart -and
            $prior.isolatedFingerprintAfterRestart -ne 'absent' -and
            $prior.isolatedFingerprintAfterFirstRun -ceq $prior.isolatedFingerprintAfterRestart) 'Prior native evidence does not prove a persisted isolated restart.'
        return $prior.isolatedFingerprintAfterRestart
    }
    Require ($prior.status -ceq 'Failed' -and $prior.phase -ceq 'Resize: drag owned window' -and
        $prior.error -ceq 'Resize cursor did not reach verified point.' -and !$prior.engineException) 'Seed-only route requires the exact cursor-positioning failure.'
    Require (@($prior.steps).Count -eq 2 -and $prior.steps[0].passed -eq $true -and $prior.steps[1].passed -eq $true -and
        $prior.steps[0].name -ceq 'Fresh isolated native borderless startup' -and
        $prior.steps[1].name -ceq 'F11 enters windowed and Keep commits') 'Seed-only route requires exactly the two verified seed steps.'
    Require ($prior.cleanup.closeRequested -eq $true -and $prior.cleanup.exited -eq $true -and
        $null -ne $prior.cleanup.exitCode -and $prior.cleanup.exitCode -eq 0 -and !$prior.cleanup.error -and
        $prior.cleanup.pid -gt 0 -and $prior.cleanup.pid -eq $prior.inputReadiness.playerPid -and
        $prior.inputReadiness.foregroundVerified -eq $true) 'Seed-only route requires graceful owned-player cleanup.'
    Require ($prior.productionFingerprintUnchangedAfterFailureCleanup -eq $true -and $prior.productionFingerprintBefore -and
        $prior.productionFingerprintBefore -ceq $prior.productionFingerprintAfterFailureCleanup -and
        $prior.isolatedFingerprintBefore -ceq 'absent' -and $prior.isolatedFingerprintAfterFailureCleanup -cmatch '^[A-Za-z0-9+/]{43}=$') 'Seed-only preference isolation not established.'
    Require (@($prior.dragTrace).Count -eq 1 -and $prior.dragTrace[0].stage -ceq 'corner-probe' -and
        $prior.dragTrace[0].hit -eq 17) 'Seed-only route requires cursor failure before mouse-down.'
    return $prior.isolatedFingerprintAfterFailureCleanup
}
function Verify-WindowedSeedEvidence($prior,$native,$kept,$record,[string[]]$lines) {
    Require ($native.pid -eq $prior.cleanup.pid -and $kept.pid -eq $prior.cleanup.pid -and
        $native.hwnd -ceq $prior.ownedHwnd -and $kept.hwnd -ceq $prior.ownedHwnd -and
        $kept.visible -and $kept.caption -and $kept.resizable -and $kept.maximizeBox -and
        !$kept.maximized -and !$kept.minimized -and $kept.clientWithinWorkArea -and !$kept.clientCoversMonitor -and
        @($kept.errors).Count -eq 0 -and @($native.errors).Count -eq 0) 'Seed-only independent HWND/geometry evidence failed.'
    foreach($p in 'left','top','right','bottom','width','height'){
        Require ($native.window.$p -eq $native.monitor.$p -and $native.client.$p -eq $native.monitor.$p -and
            $kept.monitor.$p -eq $native.monitor.$p) "Seed monitor geometry mismatch: $p."
    }
    foreach($rect in @($kept.window,$kept.client,$kept.monitor,$kept.workArea)){
        Require ($rect.width -gt 0 -and $rect.height -gt 0 -and $rect.right-$rect.left -eq $rect.width -and
            $rect.bottom-$rect.top -eq $rect.height) 'Invalid seed rectangle.'
    }
    Require ($kept.window.left -ge $kept.workArea.left -and $kept.window.top -ge $kept.workArea.top -and
        $kept.window.right -le $kept.workArea.right -and $kept.window.bottom -le $kept.workArea.bottom -and
        $kept.client.left -ge $kept.window.left -and $kept.client.top -ge $kept.window.top -and
        $kept.client.right -le $kept.window.right -and $kept.client.bottom -le $kept.window.bottom) 'Seed window/client containment failed.'
    Require ($record.fpsCap -eq -1 -and $record.vSync -eq $false -and $record.lockAspect -eq $false -and
        $record.renderScale -eq 1) 'Seed timing or default options differ.'
    $rate=$record.refreshNumerator.ToString()+'/'+$record.refreshDenominator.ToString()+' monitor='+$record.monitorId
    $borderless='FullScreenWindow '+$native.client.width+'x'+$native.client.height+' @ '+$rate
    $windowed='Windowed '+$kept.client.width+'x'+$kept.client.height+' @ '+$rate
    Require (@($prior.f11Edges).Count -eq 1 -and $prior.f11Edges[0].name -ceq '02-f11-windowed-candidate' -and
        $prior.f11Edges[0].marker -cmatch ('^DISPLAY_NATIVE_QA F11_EDGE id='+[regex]::Escape($prior.qaId)+' .*focused=True .*current=True enabled=True held=True applying=False modal=False accepted=True$')) 'Actual accepted F11 edge missing.'
    $expected=@(('DISPLAY native QA persistence key=display.v2.qa.'+$prior.qaId),'DISPLAY Applying saved display settings.',
        ('DISPLAY request '+$borderless),('DISPLAY verified '+$borderless),'DISPLAY Display settings verified.',
        $prior.inputReadiness.marker,$prior.f11Edges[0].marker,'DISPLAY Toggling display mode.',('DISPLAY request '+$windowed),
        ('DISPLAY verified '+$windowed),'DISPLAY Keep these settings? Reverting in 15 s.','DISPLAY Display settings kept.')
    $actual=@($lines|Where-Object {$_ -cmatch '^DISPLAY (native QA persistence key=|Applying saved display settings|request |verified |Display settings verified|Toggling display mode|Keep these settings|Display settings kept)|^DISPLAY_NATIVE_QA (READY|F11_EDGE)'})
    Require ($actual.Count -eq $expected.Count) 'Missing or additional seed transaction markers.'
    for($i=0;$i -lt $expected.Count;$i++){Require ($actual[$i] -ceq $expected[$i]) "Seed transaction mismatch at $i."}
    Require ($prior.inputReadiness.marker -cmatch ('^DISPLAY_NATIVE_QA READY id='+[regex]::Escape($prior.qaId)+' .*focused=True .*enabled=True idle=True$') -and
        $prior.lastLogWait.kind -ceq 'matched' -and $prior.lastLogWait.message -ceq 'DISPLAY Display settings kept.' -and
        !($lines -match '^(DISPLAY (request failed|Display request failed|preference save failed|Launch display preserved)|Crash!!!|Unrecoverable D3D12 device error|[A-Za-z0-9_.]+Exception:)') -and
        !($lines -match 'Preferences could not be saved') -and
        @($lines|Where-Object {$_ -ceq '[Physics::Module] Cleanup current backend.'}).Count -eq 1 -and
        @($lines|Where-Object {$_ -ceq 'Input System module state changed to: Shutdown.'}).Count -eq 1) 'Seed log does not prove a clean committed windowed seed.'
}

# Resolve and protect historical input evidence before creating the new output.
$PriorNativeStatus=(Resolve-Path -LiteralPath $PriorNativeStatus).Path
$BuildIdentity=(Resolve-Path -LiteralPath $BuildIdentity).Path
$priorDir=Split-Path $PriorNativeStatus -Parent
$OutputDir=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)
Require (!(Test-Path -LiteralPath $OutputDir)) 'Use a fresh evidence directory; refusing overwrite.'
Require (!$OutputDir.StartsWith($priorDir.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)) 'Output must not be inside historical native evidence.'
$buildDir=Split-Path $BuildIdentity -Parent
Require (!$OutputDir.StartsWith($buildDir.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)) 'Output must not be inside historical build evidence.'
New-Item -ItemType Directory -Path $OutputDir|Out-Null
$state=[ordered]@{status='Running';phase='Preflight';startedUtc=[DateTime]::UtcNow.ToString('o');finishedUtc=$null;
    priorNativeStatus=$PriorNativeStatus;buildIdentity=$BuildIdentity;qaId=$null;playerPid=$null;exitCode=$null;
    error=$null;preferences=[ordered]@{};engineDisplayPreferencesChanged=$null;cleanup=$null}
$player=$null; $before=$null; $qaId=$null; $failure=$null
Save-State
try {
    $prior=Get-Content -LiteralPath $PriorNativeStatus -Raw|ConvertFrom-Json
    $build=Get-Content -LiteralPath $BuildIdentity -Raw|ConvertFrom-Json
    $seedFingerprint=Get-SeedFingerprint $prior ([bool]$VerifiedWindowedSeedOnly)
    $state.seedScope=if($VerifiedWindowedSeedOnly){'verified seed only; full native sequence failed'}else{'verified full native restart'}
    $state.seedSourceStatus=$prior.status
    $qaId=$prior.qaId; $state.qaId=$qaId
    $exe=(Resolve-Path -LiteralPath $build.exe).Path
    $assembly=(Resolve-Path -LiteralPath $build.assembly).Path
    Require ($exe -ieq $prior.exe -and $build.exeSha256 -ceq $prior.exeSha256 -and $build.assemblySha256 -ceq $prior.assemblySha256 -and
        (Get-FileHash -LiteralPath $exe).Hash -ceq $build.exeSha256 -and (Get-FileHash -LiteralPath $assembly).Hash -ceq $build.assemblySha256) 'Current executable or assembly differs from historical native build.'
    Require ($assembly -ieq (Join-Path (Split-Path $exe -Parent) (([IO.Path]::GetFileNameWithoutExtension($exe))+'_Data\Managed\Assembly-CSharp.dll'))) 'Assembly is not from the selected executable.'
    $state.exe=$exe; $state.exeSha256=$build.exeSha256; $state.assemblySha256=$build.assemblySha256
    $freshPath=Join-Path $priorDir '01-fresh-borderless.json'
    $restartPath=Join-Path $priorDir $(if($VerifiedWindowedSeedOnly){'03-kept-windowed.json'}else{'15-restart-windowed.json'})
    $native=Get-Content -LiteralPath $freshPath -Raw|ConvertFrom-Json
    $restart=Get-Content -LiteralPath $restartPath -Raw|ConvertFrom-Json
    Require ($native.expected -eq 'Borderless' -and $native.assertionsPassed -and $native.primaryMonitor -and $native.clientCoversMonitor -and
        $restart.expected -eq 'Windowed' -and $restart.assertionsPassed -and $restart.primaryMonitor) 'Historical native geometry evidence is not suitable.'
    $evidencePaths=@($PriorNativeStatus,$BuildIdentity,$freshPath,$restartPath,(Join-Path $priorDir 'Fresh.log'))
    if(!$VerifiedWindowedSeedOnly){$evidencePaths+=Join-Path $priorDir 'Restart.log'}
    $state.historicalEvidence=@(foreach($p in $evidencePaths){
        [ordered]@{path=$p;sha256=(Get-FileHash -LiteralPath $p).Hash}
    })
    $root=Join-Path $env:USERPROFILE ('AppData\LocalLow\DefaultCompany\Beyblade\DisplayNativeQA\'+$qaId)
    $state.isolatedRoot=$root
    Require (!(Test-Path -LiteralPath $root)) 'Historical isolated profile/replay root exists; refusing to consume it.'
    $before=Save-Preferences 'Before'
    Require ($before.isolatedFingerprint -ceq $seedFingerprint) 'Live isolated fingerprint differs from recorded seed.'
    $priorRecord=Read-IsolatedRecord $before
    Require ($priorRecord.version -eq 2 -and $priorRecord.mode -eq 3 -and $priorRecord.width -eq $restart.client.width -and
        $priorRecord.height -eq $restart.client.height -and $priorRecord.windowWidth -eq $restart.client.width -and
        $priorRecord.windowHeight -eq $restart.client.height -and
        $priorRecord.windowX -eq ($restart.window.left-$restart.monitor.left) -and
        $priorRecord.windowY -eq ($restart.window.top-$restart.monitor.top) -and
        $priorRecord.monitorId -and $priorRecord.windowMonitorId -ceq $priorRecord.monitorId -and
        $priorRecord.refreshNumerator -gt 0 -and $priorRecord.refreshDenominator -gt 0) 'Live isolated record is not the historical windowed geometry.'
    $expectedDescription='FullScreenWindow '+$native.client.width+'x'+$native.client.height+' @ '+$priorRecord.refreshNumerator+'/'+$priorRecord.refreshDenominator+' monitor='+$priorRecord.monitorId
    $freshLines=Get-Content -LiteralPath (Join-Path $priorDir 'Fresh.log')
    Require ($freshLines -ccontains ('DISPLAY verified '+$expectedDescription)) 'Native reset target does not match historical engine evidence.'
    if($VerifiedWindowedSeedOnly){
        Require ($before.productionFingerprint -ceq $prior.productionFingerprintBefore) 'Production preference differs from seed baseline.'
        Verify-WindowedSeedEvidence $prior $native $restart $priorRecord $freshLines
        $state.seedOnlyVerified=$true
        $state.seedOriginalFailure=$prior.error
    }
    $state.expectedDescription=$expectedDescription
    Require (@(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($exe)) -ErrorAction SilentlyContinue).Count -eq 0) 'Another player is active; do not run startup reset concurrently.'
    Phase 'Launch isolated startup reset'
    # No screen/window/monitor overrides: they bypass the actual startup reset.
    $log=Join-Path $OutputDir 'Reset.log'
    $argv=@('-display-native-qa','-display-native-qa-id',$qaId,'-reset-display','-logFile',('"'+$log+'"'))
    $state.arguments=$argv
    Save-State
    # Recheck immediately before consuming the live isolated record.
    Require (!(Test-Path -LiteralPath $root)) 'Isolated root appeared during preflight.'
    Require (@(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($exe)) -ErrorAction SilentlyContinue).Count -eq 0) 'Another player started during preflight.'
    $launchPreferences=Read-Preferences
    Require ($launchPreferences.isolatedFingerprint -ceq $before.isolatedFingerprint -and
        $launchPreferences.productionFingerprint -ceq $before.productionFingerprint -and
        $launchPreferences.engineFingerprint -ceq $before.engineFingerprint) 'Display preferences changed during preflight.'
    $player=Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe -Parent) -ArgumentList $argv -PassThru
    $state.playerPid=$player.Id
    Phase 'Await engine verification'
    $engineObservation=Wait-Startup
    $state.engineMarkers=@($engineObservation.markers)
    $state.startupOutcome=$engineObservation.outcome
    $state.initialFailure=$engineObservation.initialFailure
    $startup=Save-Preferences 'Startup'
    $state.resetRecord=Verify-ResetRecord $startup
    Phase 'Independent native geometry'
    $clock=[Diagnostics.Stopwatch]::StartNew()
    do {
        Require (!$player.HasExited) 'Player exited before native observation.'
        $player.Refresh()
        if($player.MainWindowHandle -ne [IntPtr]::Zero){break}
        Start-Sleep -Milliseconds 100
    } while($clock.Elapsed.TotalSeconds -lt 10)
    Require ($player.MainWindowHandle -ne [IntPtr]::Zero) 'Owned HWND unavailable after 10 seconds.'
    $observer=Join-Path $PSScriptRoot 'Observe-WindowsPlayerWindow.ps1'
    $raw=& $observer -PlayerPid $player.Id -Expected Borderless -ClientWidth $native.client.width -ClientHeight $native.client.height |
        Tee-Object -FilePath (Join-Path $OutputDir 'NativeBorderless.json')
    $observed=($raw -join [Environment]::NewLine)|ConvertFrom-Json
    Require ($observed.assertionsPassed -and $observed.pid -eq $player.Id -and $observed.primaryMonitor -and
        $observed.visible -and !$observed.minimized -and !$observed.maximized -and !$observed.caption -and !$observed.resizable -and
        $observed.clientCoversMonitor) 'Independent native borderless observation failed.'
    foreach($p in 'left','top','right','bottom','width','height'){
        Require ($observed.window.$p -eq $observed.monitor.$p -and $observed.client.$p -eq $observed.monitor.$p -and
            $observed.monitor.$p -eq $native.monitor.$p) "Native borderless rectangle differs in $p."
    }
    $state.ownedHwnd=$observed.hwnd
    Phase 'Graceful owned exit'
    Require (!$player.HasExited) 'Owned player exited before graceful close.'
    $state.gracefulCloseRequested=$player.CloseMainWindow()
    Require ($state.gracefulCloseRequested) 'Could not request graceful close of owned player.'
    Require ($player.WaitForExit(15000)) 'Owned player did not exit within 15 seconds.'
    $state.exitCode=$player.ExitCode
    Require ($player.ExitCode -eq 0) "Player exited with $($player.ExitCode)."
    # Re-read the closed log: later failure or an extra request cannot be
    # hidden by an earlier terminal marker.
    $terminalObservation=Get-StartupObservation (Read-LogBounded $log) $qaId $expectedDescription
    Require ($terminalObservation.outcome -ceq $engineObservation.outcome -and
        $terminalObservation.initialFailure -ceq $engineObservation.initialFailure) 'Terminal engine evidence changed after observation.'
    $after=Save-Preferences 'AfterClose'
    $state.resetRecordAfterClose=Verify-ResetRecord $after
    Require ($after.isolatedFingerprint -ceq $startup.isolatedFingerprint) 'Reset record changed between startup and shutdown.'
    $state.engineDisplayPreferencesChanged=($startup.engineFingerprint -cne $before.engineFingerprint -or $after.engineFingerprint -cne $before.engineFingerprint)
    foreach($f in $state.historicalEvidence){Require ((Get-FileHash -LiteralPath $f.path).Hash -ceq $f.sha256) 'Historical evidence changed.'}
    $state.status=if($engineObservation.outcome -ceq 'RecoveredAfterInitialFailure'){'RecoveredAfterInitialFailure'}else{'Passed'}
    $state.phase='Completed'
} catch {
    $failure=$_.ToString(); $state.status='Failed'; $state.error=$failure
    try {Save-State} catch {Write-Warning ('Failed status could not be saved before cleanup: '+$_.ToString())}
} finally {
    # Never terminate or manipulate another process. Preserve failure even if
    # the owned process cannot close; do not convert cleanup into a pass.
    if($player){
        $cleanup=[ordered]@{pid=$player.Id;closeRequested=$false;exited=$false;exitCode=$null;error=$null}
        try {
            $player.Refresh()
            if(!$player.HasExited){
                $cleanup.closeRequested=$player.CloseMainWindow()
                if(!$player.WaitForExit(15000)){$cleanup.error='Owned player did not exit; manual cleanup required.'}
            }
            $cleanup.exited=$player.HasExited
            if($cleanup.exited){
                $cleanup.exitCode=$player.ExitCode; $state.exitCode=$player.ExitCode
                Set-Content -LiteralPath (Join-Path $OutputDir 'Exit.txt') -Value $player.ExitCode -Encoding ASCII
            }
        } catch {$cleanup.error=$_.ToString()}
        $state.cleanup=$cleanup
        if($cleanup.error){$state.status='Failed'; if(!$failure){$failure=$cleanup.error; $state.error=$failure}}
    }
    if($state.status -eq 'Failed' -and $before -and $qaId){
        try {
            $last=Save-Preferences 'AfterFailureCleanup'
            $state.productionFingerprintUnchangedAfterFailure=($last.productionFingerprint -ceq $before.productionFingerprint)
            $state.engineDisplayPreferencesChanged=($last.engineFingerprint -cne $before.engineFingerprint -or
                ($state.preferences.Contains('Startup') -and $state.preferences.Startup.engineFingerprint -cne $before.engineFingerprint))
        } catch {$state.preferenceObservationError=$_.ToString()}
    }
    $state.evidenceStable=(!$player -or ($state.cleanup -and $state.cleanup.exited))
    $state.finishedUtc=[DateTime]::UtcNow.ToString('o')
    Save-State
    if($state.evidenceStable){
        $manifest=@(Get-ChildItem -LiteralPath $OutputDir -File|Sort-Object Name|ForEach-Object {
            [ordered]@{Path=$_.Name;Bytes=$_.Length;SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash}
        })
        ConvertTo-Json -InputObject $manifest -Depth 4|Set-Content -LiteralPath (Join-Path $OutputDir 'ArchiveManifest.json') -Encoding UTF8
    }
}
if($state.status -eq 'RecoveredAfterInitialFailure'){
    Write-Output 'RECOVERED AFTER INITIAL FAILURE: terminal native borderless recovery verified by engine, native window, persistence and graceful exit; not a clean initial startup pass.'
} elseif($state.status -eq 'Passed'){
    Write-Output 'PASS: isolated startup reset verified by engine, native window, persistence and graceful exit.'
} else {throw "Startup reset verification failed: $($state.error)"}
