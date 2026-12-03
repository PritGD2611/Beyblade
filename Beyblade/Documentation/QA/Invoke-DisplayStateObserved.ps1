[CmdletBinding(DefaultParameterSetName='Run')]
param(
    [Parameter(Mandatory=$true,ParameterSetName='Run')][string]$PlayerExe,
    [Parameter(Mandatory=$true,ParameterSetName='Run')][string]$OutputDir,
    [Parameter(ParameterSetName='Run')][ValidateRange(60,900)][int]$TimeoutSeconds=240,
    [Parameter(Mandatory=$true,ParameterSetName='Compile')][switch]$CompileOnly
)
$ErrorActionPreference='Stop'
$native=Join-Path $PSScriptRoot 'Invoke-WindowsNativeDisplayQA.ps1'
$observer=Join-Path $PSScriptRoot 'Observe-WindowsPlayerWindow.ps1'
& $native -CompileOnly
if($CompileOnly){return}
$PlayerExe=(Resolve-Path -LiteralPath $PlayerExe).Path
$name=[IO.Path]::GetFileNameWithoutExtension($PlayerExe)
if([IO.Path]::GetExtension($PlayerExe) -ne '.exe'){throw 'Expected Windows standalone player.'}
$assembly=(Resolve-Path -LiteralPath (Join-Path (Split-Path $PlayerExe) ($name+'_Data\Managed\Assembly-CSharp.dll'))).Path
if(Get-Process -Name $name -ErrorAction SilentlyContinue){throw 'Close existing player processes and finish graphical Editor QA before state observation.'}
if(Test-Path -LiteralPath $OutputDir){throw 'Use a new evidence directory.'}
$callerDesktop=[BcsNativeQaInput]::CurrentDesktop()
if(!$callerDesktop -or $callerDesktop -ne [BcsNativeQaInput]::InputDesktop()){throw 'State observation requires the unlocked interactive desktop.'}
New-Item -ItemType Directory -Path $OutputDir | Out-Null
$OutputDir=(Resolve-Path -LiteralPath $OutputDir).Path
$log=Join-Path $OutputDir 'player.log'
$trace=Join-Path $OutputDir 'LogWaitTrace.log'
$id=[Guid]::NewGuid().ToString('N')
$observations=New-Object 'System.Collections.Generic.List[object]'
$state=[ordered]@{status='Running';qaId=$id;exe=$PlayerExe;exeSha256=(Get-FileHash -LiteralPath $PlayerExe).Hash;assembly=$assembly;assemblySha256=(Get-FileHash -LiteralPath $assembly).Hash;startedUtc=[DateTime]::UtcNow.ToString('o');observeExclusive=$true;observations=$observations;exitCode=$null;error=$null}
$p=$null
$handle=[IntPtr]::Zero
function Save-State {
    $errorText=[BcsNativeQaInput]::WriteStatus((Join-Path $OutputDir 'Status.json'),(ConvertTo-Json -InputObject $state -Depth 12),3000)
    if($errorText){throw $errorText}
}
function Require([bool]$condition,[string]$message){if(!$condition){throw $message}}
function Phase([string]$name){$state['phase']=$name;$state['phaseUtc']=[DateTime]::UtcNow.ToString('o');Save-State}
function Read-Preferences {
    # Read-only: custom isolation and Unity-owned Screenmanager are separate.
    $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\DefaultCompany\Beyblade')
    try {
        $values=@();if($key){$values=@($key.GetValueNames() | Where-Object {$_ -match '^(?:Screenmanager(?:\s|$)|display\.v2\.confirmed(?:_h\d+)?$|display\.v2\.qa\.'+[regex]::Escape($id)+'(?:_h\d+)?$)'} | Sort-Object | ForEach-Object {[ordered]@{name=$_;kind=[string]$key.GetValueKind($_);value=$key.GetValue($_)}})}
        return [ordered]@{utc=[DateTime]::UtcNow.ToString('o');custom=@($values | Where-Object name -match '^display\.v2\.confirmed');isolated=@($values | Where-Object name -match '^display\.v2\.qa\.');engine=@($values | Where-Object name -match '^Screenmanager')}
    } finally {if($key){$key.Dispose()}}
}
function Read-Event([int]$from,[string]$pattern,[int]$milliseconds,[IntPtr]$liveHandle=$handle){
    $r=[BcsNativeQaInput]::ReadLog($log,$trace,$liveHandle,$from,$pattern,$milliseconds)
    if($r.Kind -in @('exception','error')){throw "Log $($r.Kind) at line $($r.LineNumber) ($($r.Stage)): $($r.Text)"}
    return $r
}
function Invoke-BoundedRead([string]$source,[object[]]$arguments,[int]$milliseconds){
    # Dedicated runspace prevents an observer/file read from blocking the controller.
    # Do not synchronously dispose a timed-out pipeline; no further observation is attempted.
    $ps=[PowerShell]::Create()
    [void]$ps.AddScript($source)
    foreach($arg in $arguments){[void]$ps.AddArgument($arg)}
    $async=$ps.BeginInvoke()
    if(!$async.AsyncWaitHandle.WaitOne($milliseconds)){
        $state['observerOrReadTimedOut']=$true
        throw 'Bounded read-only observation timed out.'
    }
    try {
        $result=@($ps.EndInvoke($async))
        if($ps.HadErrors){throw ($ps.Streams.Error | Out-String)}
        return $result
    } finally {$ps.Dispose()}
}
function Observe-Applied($event){
    $m=[regex]::Match($event.Text,'^DISPLAY_STATE_QA EXCLUSIVE_APPLIED experiment=(native-nearest|lower-enumerated) actual=(\d+)x(\d+) @ (\d+/\d+)$')
    Require $m.Success "Malformed actual exclusive marker: $($event.Text)"
    $experiment=$m.Groups[1].Value
    $entry=[ordered]@{experiment=$experiment;marker=$event.Text;line=$event.LineNumber;receivedUtc=[DateTime]::UtcNow.ToString('o');status='Unverified';reason=$null}
    $observations.Add($entry)
    try {
        if($state.observerOrReadTimedOut){throw 'Previous observer timed out; further observations disabled.'}
        if(![BcsNativeQaInput]::Alive($handle)){throw 'Player already exited.'}
        $entry['observationStartedUtc']=[DateTime]::UtcNow.ToString('o')
        $raw=Invoke-BoundedRead 'param($script,$pidValue) $ErrorActionPreference="Stop"; & $script -PlayerPid $pidValue -Expected Observe' @($observer,$p.Id) 1500
        $entry['observationFinishedUtc']=[DateTime]::UtcNow.ToString('o')
        $json=$raw -join [Environment]::NewLine
        $snapshot=$json | ConvertFrom-Json
        $path=Join-Path $OutputDir ('exclusive-'+$experiment+'.json')
        $json | Set-Content -LiteralPath $path -Encoding UTF8
        $entry['path']=$path
        # A Revert marker already present after observation makes ordering ambiguous.
        # Be conservative; a later borderless snapshot is never exclusive evidence.
        $post=Read-Event $event.LineNumber '^DISPLAY Reverting to previously confirmed display settings\.|^DISPLAY_STATE_QA EXCLUSIVE_ROLLBACK' 150
        if($post.Kind -ne 'timeout'){throw 'Exclusive candidate may have reverted before/during observation.'}
        if($post.Stage -notmatch 'marker scan exit no match'){throw 'Could not establish a completed post-observation log scan.'}
        Require ($snapshot.pid -eq $p.Id -and $snapshot.assertionsPassed -and $snapshot.visible -and !$snapshot.minimized -and $snapshot.client.width -eq [int]$m.Groups[2].Value -and $snapshot.client.height -eq [int]$m.Groups[3].Value) 'Native snapshot does not match actual exclusive client dimensions/owner.'
        $entry.status='Observed';$entry.reason='Win32 geometry correlated before observed rollback; engine marker supplies mode/refresh.'
    } catch {$entry.reason=$_.ToString()}
    Save-State
}
try {
    $state['preferencesBefore']=Read-Preferences
    Require ($state.preferencesBefore.isolated.Count -eq 0) 'Fresh isolated GUID already exists.'
    Phase 'launch'
    # Recheck immediately before launch; this runner never closes another process.
    Require (!(Get-Process -Name $name -ErrorAction SilentlyContinue)) 'Competing player detected.'
    $argv=@('-display-state-qa','-display-observe-exclusive','-display-native-qa','-display-native-qa-id',$id,'-screen-width','1280','-screen-height','720','-screen-fullscreen','0','-logFile',('"'+$log+'"'))
    $p=Start-Process -FilePath $PlayerExe -WorkingDirectory (Split-Path $PlayerExe) -ArgumentList $argv -PassThru
    $handle=$p.Handle
    $state['pid']=$p.Id
    $clock=[Diagnostics.Stopwatch]::StartNew()
    Phase 'acquire owned foreground'
    $hwnd=[IntPtr](Invoke-BoundedRead 'param($pidValue) $ErrorActionPreference="Stop"; $proc=Get-Process -Id $pidValue; $timer=[Diagnostics.Stopwatch]::StartNew(); while($timer.Elapsed.TotalSeconds -lt 19){$proc.Refresh(); if($proc.HasExited){break}; $window=$proc.MainWindowHandle; if($window -ne [IntPtr]::Zero){return $window}; Start-Sleep -Milliseconds 50}; return [IntPtr]::Zero' @($p.Id) 20000)
    Require ($hwnd -ne [IntPtr]::Zero -and [BcsNativeQaInput]::Owner($hwnd) -eq $p.Id -and $p.SessionId -eq (Get-Process -Id $PID).SessionId) 'No owned interactive player HWND.'
    Require ($callerDesktop -eq [BcsNativeQaInput]::InputDesktop()) 'Input desktop changed.'
    $method=[BcsNativeQaInput]::ActivateOwned($hwnd,[uint32]$p.Id,5000)
    $state['focus']=[ordered]@{method=$method;hwnd=('0x{0:X}' -f $hwnd.ToInt64());verified=$false;utc=[DateTime]::UtcNow.ToString('o')};Save-State
    Require ($method -in @('already-foreground','direct','attached-foreground','activation-denied')) "Owned activation failed: $method"
    $focusClock=[Diagnostics.Stopwatch]::StartNew()
    while($focusClock.Elapsed.TotalSeconds -lt 15 -and [BcsNativeQaInput]::Alive($handle)){
        if([BcsNativeQaInput]::GetForegroundWindow() -eq $hwnd -and [BcsNativeQaInput]::Owner($hwnd) -eq $p.Id){$state.focus.verified=$true;break}
        Start-Sleep -Milliseconds 50
    }
    Require $state.focus.verified 'Owned foreground unavailable; exclusive experiment inconclusive.'
    Phase 'observe actual exclusive events'
    $offset=0
    while($clock.Elapsed.TotalSeconds -lt $TimeoutSeconds -and [BcsNativeQaInput]::Alive($handle)){
        $event=Read-Event $offset '^DISPLAY_STATE_QA EXCLUSIVE_APPLIED experiment=' 350
        if($event.Kind -eq 'matched'){$offset=$event.LineNumber;Observe-Applied $event}
        elseif($event.Kind -eq 'exited'){break}
    }
    Require (!$([BcsNativeQaInput]::Alive($handle))) 'State scenario exceeded process deadline.'
    Require ($p.WaitForExit(1000)) 'State process did not finish.'
    $state.exitCode=$p.ExitCode
    $state['preferencesAfter']=Read-Preferences
    Phase 'validate terminal state evidence'
    # Read the complete final log only after actual process exit. No fabricated success.
    $lines=@(Invoke-BoundedRead 'param($path) $ErrorActionPreference="Stop"; [IO.File]::ReadAllLines($path)' @($log) 3000)
    $content=$lines -join "`n"
    Require ($content -notmatch '(?m)^\s*(?:Unhandled Exception:\s*)?(?:[\w.]+\.)?\w*Exception\s*:') 'Engine exception in terminal state log.'
    Require ($state.exitCode -eq 0 -and $content -notmatch '(?m)^DISPLAY_STATE_QA (?:FAILURE|EXCLUSIVE_INCONCLUSIVE)\b') 'State process failed or exclusive focus was inconclusive.'
    $success=[regex]::Matches($content,'(?m)^DISPLAY_STATE_QA SUCCESS assertions=(\d+)\b[^\r\n]*$')
    $passes=[regex]::Matches($content,'(?m)^DISPLAY_STATE_QA PASS\b').Count
    Require ($success.Count -eq 1 -and $passes -gt 0 -and [int]$success[0].Groups[1].Value -eq $passes) 'Missing or inconsistent terminal state assertion count.'
    Require ($content -match ('(?m)^DISPLAY_STATE_QA STATE_COMPLETE key=display\.v2\.qa\.'+[regex]::Escape($id)+'\b')) 'Missing exact isolated state completion marker.'
    $plan=[regex]::Match($content,'(?m)^DISPLAY_STATE_QA EXCLUSIVE_PLAN native-nearest=(\d+/\d+) lower-enumerated=(\d+/\d+|unavailable) size=\d+x\d+$')
    $experiments=@()
    if($plan.Success){
        $experiments=@('native-nearest');if($plan.Groups[2].Value -ne 'unavailable'){$experiments+='lower-enumerated'}
    } else {Require ($content -match 'DISPLAY_STATE_QA UNVERIFIED exclusive fullscreen: no enumerated modes') 'Missing exclusive experiment plan.'}
    $outcomes=@()
    foreach($experiment in $experiments){
        $e=[regex]::Escape($experiment)
        $attempt=[regex]::Matches($content,"(?m)^DISPLAY_STATE_QA EXCLUSIVE_ATTEMPT experiment=$e .* focus=True graphics=\S+\s*$")
        $applied=[regex]::Matches($content,"(?m)^DISPLAY_STATE_QA EXCLUSIVE_APPLIED experiment=$e actual=\d+x\d+ @ \d+/\d+$")
        $rejected=[regex]::Matches($content,"(?m)^DISPLAY_STATE_QA EXCLUSIVE_REJECTED experiment=$e rollback=verified actual=[^\r\n]+$")
        Require ($attempt.Count -eq 1 -and ($applied.Count+$rejected.Count) -eq 1) "Missing/duplicate actual focused exclusive outcome: $experiment"
        if($applied.Count){
            $begin=[regex]::Matches($content,"(?m)^DISPLAY_STATE_QA EXCLUSIVE_OBSERVE_BEGIN experiment=$e seconds=2 remaining=[^\r\n]+$")
            $end=[regex]::Matches($content,"(?m)^DISPLAY_STATE_QA EXCLUSIVE_OBSERVE_END experiment=$e elapsed=[^\r\n]+$")
            Require ($content -match "(?m)^DISPLAY_STATE_QA EXCLUSIVE_ROLLBACK experiment=$e result=verified$") "Missing applied rollback: $experiment"
            Require ($begin.Count -eq 1 -and $end.Count -eq 1 -and $applied[0].Index -lt $begin[0].Index -and $begin[0].Index -lt $end[0].Index) "Missing/invalid exclusive observation hold: $experiment"
            if(!@($observations | Where-Object experiment -eq $experiment).Count){$observations.Add([ordered]@{experiment=$experiment;marker=$applied[0].Value;status='Unverified';reason='Applied interval ended before external observation.'})}
            $outcomes+=[ordered]@{experiment=$experiment;result='AppliedAndReverted';marker=$applied[0].Value}
        }else{$outcomes+=[ordered]@{experiment=$experiment;result='RejectedAndRecovered';marker=$rejected[0].Value}}
    }
    Require ((ConvertTo-Json -InputObject $state.preferencesBefore.custom -Depth 8 -Compress) -ceq (ConvertTo-Json -InputObject $state.preferencesAfter.custom -Depth 8 -Compress)) 'Production custom display preference changed.'
    Require ($state.preferencesAfter.isolated.Count -gt 0) 'Isolated preference missing after state run.'
    Require ((Get-FileHash -LiteralPath $PlayerExe).Hash -ceq $state.exeSha256 -and (Get-FileHash -LiteralPath $assembly).Hash -ceq $state.assemblySha256) 'Player identity changed during state run.'
    $state['assertions']=$passes;$state['exclusiveOutcomes']=$outcomes
    $state.status='Passed';$state.phase='Completed'
} catch {$state.status='Failed';$state.error=$_.ToString();throw}
finally {
    if($p){
        # Only the process this runner started. No other process is touched.
        try {
            if($handle -ne [IntPtr]::Zero -and [BcsNativeQaInput]::Alive($handle)){
                $state['cleanupRequested']=$p.CloseMainWindow()
                if(!$p.WaitForExit(10000)){$state['cleanupError']='Owned player remains alive; manual cleanup required.'}
            }
            if($p.HasExited){$state.exitCode=$p.ExitCode}
        } catch {$state['cleanupError']=$_.ToString()}
    }
    if(!$state.Contains('preferencesAfter')){try{$state['preferencesAfter']=Read-Preferences}catch{$state['preferenceReadError']=$_.ToString()}}
    if($state.status -eq 'Failed' -and $state.Contains('preferencesBefore') -and $state.Contains('preferencesAfter')){
        $state['productionCustomUnchangedAfterFailureCleanup']=((ConvertTo-Json -InputObject $state.preferencesBefore.custom -Depth 8 -Compress) -ceq (ConvertTo-Json -InputObject $state.preferencesAfter.custom -Depth 8 -Compress))
    }
    $state.finishedUtc=[DateTime]::UtcNow.ToString('o')
    Save-State
}
