param(
    [Parameter(Mandatory=$true)][string]$PlayerExe,
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [ValidateSet('offline','visual','career-outcome','multi-bey')][string]$Mode = 'offline',
    [ValidateSet('1000x600','1920x1080')][string]$Resolution = '1000x600',
    [switch]$Fast
)
$ErrorActionPreference='Stop'
$PlayerExe=(Resolve-Path -LiteralPath $PlayerExe).Path
if (Test-Path -LiteralPath $OutputDir) { throw 'Use a fresh evidence directory.' }
New-Item -ItemType Directory -Path $OutputDir | Out-Null
$OutputDir=(Resolve-Path -LiteralPath $OutputDir).Path
$log=Join-Path $OutputDir 'Player.log'
$assembly=Join-Path (Split-Path $PlayerExe) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'
$state=[ordered]@{ status='Starting'; startedUtc=[DateTime]::UtcNow.ToString('o'); wrapperPid=$PID; playerPid=$null; executable=$PlayerExe; exeSha256=(Get-FileHash $PlayerExe).Hash; assemblySha256=(Get-FileHash $assembly).Hash; mode=$Mode; resolution=$Resolution; exitCode=$null; terminalMarker=$null; root=$null; error=$null }
function Write-State { $json=$state|ConvertTo-Json -Depth 4; $tmp=Join-Path $OutputDir 'Status.tmp'; [IO.File]::WriteAllText($tmp,$json); Move-Item -LiteralPath $tmp -Destination (Join-Path $OutputDir 'Status.json') -Force }
Write-State
try {
    if (Get-Process BeybladeCombatSimulator -ErrorAction SilentlyContinue) { throw 'Another player is active; refusing competing graphical QA.' }
    $width,$height=$Resolution.Split('x')
    $playerArgs=@("-$Mode-qa",'-screen-width',$width,'-screen-height',$height,'-screen-fullscreen','0','-logFile',('"'+$log+'"'))
    if($Mode -eq 'visual'){$playerArgs+='-vfxTestbed'}
    if($Fast){if($Mode -notin @('offline','multi-bey')){throw 'Fast mode is only for offline and multi-bey.'}; $playerArgs+='-fast-offline-qa'}
    $state['accelerated']=[bool]$Fast
    $p=Start-Process -FilePath $PlayerExe -WorkingDirectory (Split-Path $PlayerExe) -ArgumentList $playerArgs -PassThru
    $state.playerPid=$p.Id; $state.status='Running'; Write-State
    $p.WaitForExit(); $p.Refresh()
    $state.exitCode=$p.ExitCode
    Set-Content -LiteralPath (Join-Path $OutputDir 'Exit.txt') -Value $p.ExitCode -Encoding Ascii
    $lines=@(Get-Content -LiteralPath $log -Encoding UTF8)
    $terminal=@($lines | Where-Object {$_ -match '^(OFFLINE|VISUAL|CAREER_OUTCOME|MULTIBEY)_QA (SUCCESS|FAILURE) assertions='})
    if($terminal.Count -eq 1){$state.terminalMarker=[string]$terminal[0]}
    $begin=@($lines | Where-Object {$_ -match '^(OFFLINE|VISUAL|CAREER_OUTCOME|MULTIBEY)_QA BEGIN root='})
    if($begin.Count -eq 1){$state.root=$begin[0] -replace '^.* BEGIN root=',''}
    $state.status=if($p.ExitCode -eq 0 -and $terminal.Count -eq 1 -and $terminal[0] -match '_QA SUCCESS assertions='){ 'Passed' }else{'FailedOrIncomplete'}
} catch { $state.status='FailedOrIncomplete'; $state.error=$_.ToString() }
finally { $state.finishedUtc=[DateTime]::UtcNow.ToString('o'); Write-State }
if($state.status -ne 'Passed'){exit 1}
