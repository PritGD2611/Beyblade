param(
    [Parameter(Mandatory=$true)][string]$PlayerExe,
    [Parameter(Mandatory=$true)][string]$OutputDir
)
$ErrorActionPreference='Stop'
$player=(Resolve-Path -LiteralPath $PlayerExe).Path
if(Test-Path -LiteralPath $OutputDir){throw 'Online evidence already exists'}
New-Item -ItemType Directory $OutputDir|Out-Null
$out=(Resolve-Path -LiteralPath $OutputDir).Path
$assembly=Join-Path (Split-Path $player) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'
$state=[ordered]@{status='Running';wrapperPid=$PID;orchestratorPid=$null;startUtc=[DateTime]::UtcNow.ToString('o');finishUtc=$null;exeSHA256=(Get-FileHash $player).Hash;assemblySHA256=(Get-FileHash $assembly).Hash;exitCode=$null;terminalMarker=$null;error=$null}
function Save-Status {$state|ConvertTo-Json|Set-Content -LiteralPath "$out/Status.tmp" -Encoding UTF8; Move-Item -LiteralPath "$out/Status.tmp" -Destination "$out/Status.json" -Force}
try{
    Save-Status
    $script=Join-Path $PSScriptRoot 'Invoke-OnlineRecoverySmoke.ps1'
    $args=@('-NoProfile','-ExecutionPolicy','RemoteSigned','-File',('"'+$script+'"'),'-PlayerExe',('"'+$player+'"'),'-OutputDir',('"'+$out+'"'),'-RequirePrestige')
    # The detached wrapper already owns a hidden console. Invoke the native
    # executable synchronously so PowerShell retains its actual exit status;
    # Start-Process WaitForExit previously lost the ExitCode on this host.
    & powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File $script -PlayerExe $player -OutputDir $out -RequirePrestige 1> "$out/orchestrator.stdout.txt" 2> "$out/orchestrator.stderr.txt"
    $state.exitCode=$LASTEXITCODE
    Set-Content -LiteralPath "$out/Exit.txt" -Value $state.exitCode -Encoding Ascii
    $markers=@(Get-Content -LiteralPath "$out/orchestrator.stdout.txt" | Where-Object {$_ -match '^BCS_SMOKE ORCHESTRATOR PASSED '})
    if($markers.Count -eq 1){$state.terminalMarker=[string]$markers[0]}
    $state.status=if($state.exitCode -eq 0 -and $markers.Count -eq 1){'Passed'}else{'FailedOrIncomplete'}
}catch{$state.error=$_.Exception.Message; $state.status='FailedOrIncomplete'}
finally{$state.finishUtc=[DateTime]::UtcNow.ToString('o');Save-Status}
if($state.status -ne 'Passed'){exit 1}; exit 0
