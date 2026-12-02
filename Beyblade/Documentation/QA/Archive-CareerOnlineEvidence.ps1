param(
    [Parameter(Mandatory=$true)][string]$RunDirectory,
    [Parameter(Mandatory=$true)][string]$PlayerExe,
    [Parameter(Mandatory=$true)][string]$IdentityPath
)
$ErrorActionPreference='Stop'
$run=(Resolve-Path -LiteralPath $RunDirectory).Path
$exe=(Resolve-Path -LiteralPath $PlayerExe).Path
$identity=Get-Content -LiteralPath $IdentityPath -Raw -Encoding UTF8|ConvertFrom-Json
$s=Get-Content -LiteralPath (Join-Path $run 'Status.json') -Raw -Encoding UTF8|ConvertFrom-Json
$assembly=Join-Path (Split-Path $exe) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'
if($s.status -cne 'Passed' -or $s.exitCode -ne 0 -or [int](Get-Content -LiteralPath (Join-Path $run 'Exit.txt') -Raw) -ne 0 -or $s.terminalMarker -notmatch '^BCS_SMOKE ORCHESTRATOR PASSED '){throw 'Actual online orchestrator did not pass'}
if($s.exeSHA256 -cne $identity.ExecutableSHA256 -or $s.assemblySHA256 -cne $identity.AssemblySHA256 -or (Get-FileHash -LiteralPath $exe).Hash -cne $s.exeSHA256 -or (Get-FileHash -LiteralPath $assembly).Hash -cne $s.assemblySHA256){throw 'Exact binary mismatch'}
foreach($f in @('IndependentValidation.json','ArchiveManifest.json','IsolatedData')){if(Test-Path -LiteralPath (Join-Path $run $f)){throw "Refuse to overwrite $f"}}
$json=& (Join-Path $PSScriptRoot 'Validate-PrestigeOnlineEvidence.ps1') -LogDir $run
$v=$json|ConvertFrom-Json
if($v.Status -cne 'PASS' -or $v.EighthPassChecks.DistinctRoleRoots -ne 6 -or !$v.NoLocalRewards -or !$v.NoOfflineOwnershipGrants){throw 'Independent online evidence did not pass'}
$base=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData/LocalLow/DefaultCompany/Beyblade/OnlineQA'))
$dest=Join-Path $run 'IsolatedData'; New-Item -ItemType Directory -Path $dest|Out-Null
$manifest=@(foreach($role in $v.RoleProfileEvidence){
    if($role.Role -notmatch '^(host|guest[0-9]*|incompatible|protocol|third|replay)$'){throw 'Unexpected role name'}
    $source=[IO.Path]::GetFullPath($role.Root)
    if((Split-Path $source -Parent) -ine $base -or (Split-Path $source -Leaf) -notmatch '^[a-f0-9]{32}$'){throw 'Unexpected role root'}
    $roleDest=Join-Path $dest $role.Role; New-Item -ItemType Directory -Path $roleDest|Out-Null
    if(!(Test-Path -LiteralPath $source)){continue}
    foreach($f in Get-ChildItem -LiteralPath $source -Recurse -File){
        $relative=$f.FullName.Substring($source.Length+1);$target=Join-Path $roleDest $relative
        New-Item -ItemType Directory -Force (Split-Path $target)|Out-Null
        Copy-Item -LiteralPath $f.FullName -Destination $target
        $hash=(Get-FileHash -LiteralPath $f.FullName).Hash
        if((Get-FileHash -LiteralPath $target).Hash -cne $hash){throw "Archive hash mismatch $relative"}
        [pscustomobject]@{Role=$role.Role;Path=$relative;Bytes=$f.Length;SHA256=$hash}
    }
})
foreach($record in $v.ReplicatedRounds){
    foreach($role in @('host','replay')){
        $f=Join-Path (Join-Path (Join-Path $dest $role) 'Replays') ('replay-'+$record.Id+'.json')
        if((Get-FileHash -LiteralPath $f).Hash -cne $record.SHA256){throw 'Archived replay differs from independently validated source'}
    }
}
$json|Set-Content -LiteralPath (Join-Path $run 'IndependentValidation.json') -Encoding UTF8
$manifest|ConvertTo-Json -Depth 4|Set-Content -LiteralPath (Join-Path $run 'ArchiveManifest.json') -Encoding UTF8
[pscustomobject]@{Status='PASS';Terminal=$s.terminalMarker;Roles=6;Files=$manifest.Count;Bytes=($manifest|Measure-Object Bytes -Sum).Sum;AssemblySHA256=$s.assemblySHA256}|ConvertTo-Json
