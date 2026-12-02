param(
    [Parameter(Mandatory=$true)][string]$EvidenceDirectory,
    [Parameter(Mandatory=$true)][string]$PlayerExe
)
$ErrorActionPreference='Stop'
function Require([bool]$ok,[string]$message){if(!$ok){throw $message}}
function Read-Json([string]$file){Get-Content -LiteralPath $file -Raw -Encoding UTF8|ConvertFrom-Json}
$root=(Resolve-Path -LiteralPath $EvidenceDirectory).Path
$exe=(Resolve-Path -LiteralPath $PlayerExe).Path
$package=Split-Path $exe
$id=Read-Json (Join-Path $root 'CandidateIdentity.json')
$assembly=Join-Path $package 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'
Require ((Get-FileHash -LiteralPath $exe).Hash -ceq $id.ExecutableSHA256 -and (Get-FileHash -LiteralPath $assembly).Hash -ceq $id.AssemblySHA256) 'Candidate identity mismatch'
Require ($id.BuildReport -match 'Build Succeeded .* errors=0 warnings=0 ') 'No clean actual build report'
$pm=Read-Json (Join-Path $root 'Windows10CareerOutcomeCandidate2-PackageManifest.json')
Require (@(Get-ChildItem -LiteralPath $package -Recurse -File).Count -eq $pm.Files -and $pm.Files -eq $id.Files -and $pm.Bytes -eq $id.Bytes) 'Package file/byte count mismatch'
foreach($entry in $pm.Entries){$f=Join-Path $package $entry.Path; Require ((Get-Item -LiteralPath $f).Length -eq $entry.Bytes -and (Get-FileHash -LiteralPath $f).Hash -ceq $entry.SHA256) "Changed package file: $($entry.Path)"}
$specs=@(
    @{Name='Outcome1000';Mode='career-outcome';Resolution='1000x600';Assertions=227;Matches=4;Pngs=8},
    @{Name='Outcome1920';Mode='career-outcome';Resolution='1920x1080';Assertions=227;Matches=4;Pngs=8},
    @{Name='FinalOffline';Mode='offline';Resolution='1920x1080';Assertions=3145;Matches=30;Pngs=29},
    @{Name='FinalVisual1000';Mode='visual';Resolution='1000x600';Assertions=913;Matches=4;Pngs=43},
    @{Name='FinalVisual1920';Mode='visual';Resolution='1920x1080';Assertions=913;Matches=4;Pngs=43},
    @{Name='FinalOnline';Mode='online';Resolution='headless';Assertions=0;Matches=0;Pngs=0}
)
$gates=@(foreach($g in $specs){
    $d=Join-Path $root $g.Name; $s=Read-Json (Join-Path $d 'Status.json'); $v=Read-Json (Join-Path $d 'IndependentValidation.json')
    Require ($s.status -ceq 'Passed' -and $s.exitCode -eq 0 -and [int](Get-Content -LiteralPath (Join-Path $d 'Exit.txt') -Raw) -eq 0 -and $v.Status -ceq 'PASS') "Failed gate: $($g.Name)"
    Require ($s.exeSha256 -ceq $id.ExecutableSHA256 -and $s.assemblySha256 -ceq $id.AssemblySHA256) "Wrong binary: $($g.Name)"
    $manifest=Read-Json (Join-Path $d 'ArchiveManifest.json'); $archive=Join-Path $d 'IsolatedData'
    Require (@(Get-ChildItem -LiteralPath $archive -Recurse -File).Count -eq $manifest.Count) "Archive file count: $($g.Name)"
    foreach($entry in $manifest){
        $f=if($g.Mode -ceq 'online'){Join-Path (Join-Path $archive $entry.Role) $entry.Path}else{Join-Path $archive $entry.Path}
        Require ((Get-Item -LiteralPath $f).Length -eq $entry.Bytes -and (Get-FileHash -LiteralPath $f).Hash -ceq $entry.SHA256) "Archive file hash: $f"
    }
    if($g.Mode -ceq 'online'){
        Require ($s.terminalMarker -match '^BCS_SMOKE ORCHESTRATOR PASSED ' -and $v.EighthPassChecks.DistinctRoleRoots -eq 6 -and $v.NoOfflineOwnershipGrants -and $v.NoLocalRewards -and @($v.ReplicatedRounds).Count -eq 2) 'Online role/reward/replay scope missing'
    }else{
        Require ($s.mode -ceq $g.Mode -and $s.resolution -ceq $g.Resolution -and $s.terminalMarker -match ('_QA SUCCESS assertions='+$g.Assertions+' ')) "Unexpected terminal scope: $($g.Name)"
        $a=Read-Json (Join-Path $d 'ArchiveIntegrity.json'); Require ($a.Status -ceq 'PASS') "Archive integrity: $($g.Name)"
        $actualPngs=@(Get-ChildItem -LiteralPath $archive -Recurse -File -Filter '*.png'); Require ($actualPngs.Count -eq $g.Pngs) "PNG count: $($g.Name)"
        if($g.Mode -ceq 'career-outcome'){
            Require ($v.Assertions -eq $g.Assertions -and $v.Matches -eq $g.Matches -and $v.Screenshots -eq $g.Pngs -and $v.LossSUPI -eq 27 -and $v.LossXP -eq 31) "Outcome scope mismatch: $($g.Name)"
        }else{
            Require ($v.Log.Assertions -eq $g.Assertions -and $v.Log.Matches -eq $g.Matches) "Full gate counts: $($g.Name)"
            if($g.Mode -ceq 'offline'){$ov=Read-Json (Join-Path $d 'CareerOutcomeValidation.json'); Require ($ov.Status -ceq 'PASS') 'Full offline Career-specific independent validation missing'}
        }
    }
    [pscustomobject]@{Name=$g.Name;Mode=$g.Mode;Resolution=$g.Resolution;ExitCode=$s.exitCode;Terminal=$s.terminalMarker;Assertions=$g.Assertions;Matches=$g.Matches;Pngs=$g.Pngs;ArchivedFiles=$manifest.Count;ArchivedBytes=($manifest|Measure-Object Bytes -Sum).Sum;StatusSHA256=(Get-FileHash -LiteralPath (Join-Path $d 'Status.json')).Hash;IndependentValidationSHA256=(Get-FileHash -LiteralPath (Join-Path $d 'IndependentValidation.json')).Hash;ArchiveManifestSHA256=(Get-FileHash -LiteralPath (Join-Path $d 'ArchiveManifest.json')).Hash}
})
[pscustomobject]@{Status='PASS';Scope='Exact candidate package, six actual wrapper exits, independent validators and archived file integrity; visual review and native evidence separate';BuildGuid=$id.BuildGuid;Executable=$exe;ExecutableSHA256=$id.ExecutableSHA256;AssemblySHA256=$id.AssemblySHA256;GraphicalAssertions=($gates|Measure-Object Assertions -Sum).Sum;GraphicalMatches=($gates|Measure-Object Matches -Sum).Sum;GraphicalScreenshots=($gates|Measure-Object Pngs -Sum).Sum;Gates=$gates}|ConvertTo-Json -Depth 6
