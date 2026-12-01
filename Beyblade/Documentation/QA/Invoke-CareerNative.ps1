param(
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [ValidateSet('PlayMode','EditMode','Build')][string]$Mode='PlayMode'
)
$ErrorActionPreference='Stop'
$project=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$unity='C:/Program Files/Unity/Hub/Editor/6000.3.8f1/Editor/Unity.exe'
if(Get-Process Unity,BeybladeCombatSimulator -ErrorAction SilentlyContinue){throw 'Unity or player already active'}
if(Test-Path (Join-Path $project 'Temp/UnityLockfile')){throw 'Project locked'}
if(Test-Path -LiteralPath $OutputDir){throw 'Evidence directory already exists'}
New-Item -ItemType Directory -Path $OutputDir | Out-Null
$out=(Resolve-Path -LiteralPath $OutputDir).Path
$args=@('-batchmode','-projectPath',('"'+$project+'"'),'-logFile',('"'+(Join-Path $out 'Unity.log')+'"'))
if($Mode -eq 'PlayMode'){
    $args+=@('-runTests','-testPlatform','PlayMode','-testFilter','BeybladeCombat.Tests.TenthPassCareerHudTests','-testResults',('"'+(Join-Path $out 'PlayMode.xml')+'"'))
}elseif($Mode -eq 'EditMode'){
    $args+=@('-runTests','-testPlatform','EditMode','-testFilter','BeybladeCombat.Tests.CareerPresentationProgressionTests','-testResults',('"'+(Join-Path $out 'EditMode.xml')+'"'))
}else{
    $args+=@('-executeMethod','TenthPassValidation.BuildFromCommandLine','-quit')
}
$p=Start-Process -FilePath $unity -ArgumentList $args -PassThru
@{mode=$Mode;pid=$p.Id;wrapperPid=$PID;startUtc=[DateTime]::UtcNow.ToString('o')}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $out 'Status.json') -Encoding UTF8
$p.WaitForExit()
Set-Content -LiteralPath (Join-Path $out 'Exit.txt') -Value $p.ExitCode -Encoding Ascii
exit $p.ExitCode
