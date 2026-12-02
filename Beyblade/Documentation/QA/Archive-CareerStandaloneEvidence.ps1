param(
    [Parameter(Mandatory=$true)][string]$RunDirectory,
    [Parameter(Mandatory=$true)][string]$PlayerExe,
    [Parameter(Mandatory=$true)][string]$IdentityPath
)
$ErrorActionPreference='Stop'
# Run only after the actual wrapper has observed player exit. Never rerun or
# rewrite a prior run; a failed gate must remain a separate evidence directory.
$run=(Resolve-Path -LiteralPath $RunDirectory).Path
$exe=(Resolve-Path -LiteralPath $PlayerExe).Path
$identity=Get-Content -LiteralPath $IdentityPath -Raw -Encoding UTF8|ConvertFrom-Json
$s=Get-Content -LiteralPath (Join-Path $run 'Status.json') -Raw -Encoding UTF8|ConvertFrom-Json
if($s.status -cne 'Passed' -or $s.exitCode -ne 0 -or [int](Get-Content (Join-Path $run 'Exit.txt') -Raw) -ne 0){throw 'Actual player did not pass'}
$assembly=Join-Path (Split-Path $exe) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'
if($s.exeSha256 -cne $identity.ExecutableSHA256 -or $s.assemblySha256 -cne $identity.AssemblySHA256 -or (Get-FileHash $exe).Hash -cne $s.exeSha256 -or (Get-FileHash $assembly).Hash -cne $s.assemblySha256){throw 'Exact binary mismatch'}
foreach($f in @('IndependentValidation.json','CareerOutcomeValidation.json','ArchiveIntegrity.json','ArchiveManifest.json','IsolatedData')){if(Test-Path (Join-Path $run $f)){throw "Refuse to overwrite $f"}}
$source=(Resolve-Path -LiteralPath $s.root).Path
$expected= switch($s.mode){'offline'{'OfflineQA'};'visual'{'VisualQA'};'career-outcome'{'CareerOutcomeQA'};default{throw 'Unsupported mode'}}
$base=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE ('AppData/LocalLow/DefaultCompany/Beyblade/'+$expected)))
if((Split-Path $source -Parent) -ine $base -or (Split-Path $source -Leaf) -notmatch '^[0-9a-f]{32}$'){throw 'Unexpected isolated root'}
$log=Join-Path $run 'Player.log'
if($s.mode -ceq 'career-outcome'){
    $json=& (Join-Path $PSScriptRoot 'Validate-CareerOutcomeRetry.ps1') -RunDirectory $run -PlayerExe $exe -Resolution $s.resolution
}else{
    $json=& (Join-Path $PSScriptRoot 'Validate-PrestigeOfflineEvidence.ps1') -Root $source -LogPath $log -VisualVariant CareerRefined
}
$validation=$json|ConvertFrom-Json
if($validation.Status -cne 'PASS'){throw 'Independent evidence validation did not pass'}
$json|Set-Content -LiteralPath (Join-Path $run 'IndependentValidation.json') -Encoding UTF8
if($s.mode -ceq 'offline'){
    $json=& (Join-Path $PSScriptRoot 'Validate-CareerOutcomeEvidence.ps1') -RunDirectory $run -Resolution $s.resolution -IdentityPath $IdentityPath
    if(($json|ConvertFrom-Json).Status -cne 'PASS'){throw 'Supplemental outcome provenance failed'}
    $json|Set-Content -LiteralPath (Join-Path $run 'CareerOutcomeValidation.json') -Encoding UTF8
}
$dest=Join-Path $run 'IsolatedData'; New-Item -ItemType Directory -Path $dest|Out-Null
$manifest=@(foreach($f in Get-ChildItem -LiteralPath $source -Recurse -File){
    $relative=$f.FullName.Substring($source.Length+1);$target=Join-Path $dest $relative
    New-Item -ItemType Directory -Force (Split-Path $target)|Out-Null
    Copy-Item -LiteralPath $f.FullName -Destination $target
    $hash=(Get-FileHash -LiteralPath $f.FullName).Hash
    if((Get-FileHash -LiteralPath $target).Hash -cne $hash){throw "Archive hash mismatch $relative"}
    [pscustomobject]@{Path=$relative;Bytes=$f.Length;SHA256=$hash}
})
$manifest|ConvertTo-Json -Depth 4|Set-Content -LiteralPath (Join-Path $run 'ArchiveManifest.json') -Encoding UTF8
$json=& (Join-Path $PSScriptRoot 'Validate-CareerArchiveIntegrity.ps1') -Roots @($dest)
if(($json|ConvertFrom-Json).Status -cne 'PASS'){throw 'Copied archive integrity failed'}
$json|Set-Content -LiteralPath (Join-Path $run 'ArchiveIntegrity.json') -Encoding UTF8
[pscustomobject]@{Status='PASS';Mode=$s.mode;Resolution=$s.resolution;Terminal=$s.terminalMarker;Run=$run;Files=$manifest.Count;Bytes=($manifest|Measure-Object Bytes -Sum).Sum;AssemblySHA256=$s.assemblySha256}|ConvertTo-Json
