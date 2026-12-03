[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$RunDirectory,
    [Parameter(Mandatory=$true)][string]$BuildIdentityPath,
    [string]$DataRoot
)
$ErrorActionPreference='Stop'
# Read-only validation of the current standalone multi-bey route, not the
# historical full Career or multi-bey release acceptance totals.
function Require([bool]$ok,[string]$why){if(!$ok){throw $why}}
function Json([string]$path){Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json}
function Hash([string]$path){(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
function Full([string]$path){(Resolve-Path -LiteralPath $path).Path}
$run=Full $RunDirectory
$s=Json (Join-Path $run 'Status.json')
Require ($s.status -ceq 'Passed' -and $null -ne $s.exitCode -and $s.exitCode -eq 0 -and !$s.error) 'Run is not a completed successful standalone result.'
Require ($s.mode -ceq 'multi-bey' -and $s.resolution -in @('1000x600','1920x1080')) 'Wrong QA mode or resolution.'
Require ((Get-Content -LiteralPath (Join-Path $run 'Exit.txt') -Raw).Trim() -ceq '0') 'Nonzero/missing recorded exit.'
$width,$height=$s.resolution.Split('x') | ForEach-Object {[int]$_}
$identity=Json (Full $BuildIdentityPath)
$exe=Full $identity.exe
$assembly=Full $identity.assembly
Require ((Full $s.executable) -ieq $exe -and $assembly -ieq (Full (Join-Path (Split-Path $exe) 'BeybladeCombatSimulator_Data/Managed/Assembly-CSharp.dll'))) 'Executable/assembly path differs from build identity.'
Require ($identity.sourceCommit -match '^[0-9a-f]{40}$' -and $identity.buildGuid -match '^[0-9a-f]{32}$' -and $identity.exeSha256 -match '^[0-9a-f]{64}$' -and $identity.assemblySha256 -match '^[0-9a-f]{64}$') 'Incomplete exact build identity.'
Require ($s.exeSha256 -ceq $identity.exeSha256 -and $s.assemblySha256 -ceq $identity.assemblySha256 -and (Hash $exe) -ceq $identity.exeSha256 -and (Hash $assembly) -ceq $identity.assemblySha256) 'Exact artifact hash mismatch.'
$boot=Get-Content -LiteralPath (Join-Path (Split-Path $assembly -Parent | Split-Path -Parent) 'boot.config')
Require (@($boot | Where-Object {$_ -ceq ('build-guid='+$identity.buildGuid)}).Count -eq 1) 'Build GUID does not match installed artifact.'
$lines=@(Get-Content -LiteralPath (Join-Path $run 'Player.log') -Encoding UTF8)
$begins=@($lines | Where-Object {$_ -match '^(OFFLINE|VISUAL|CAREER_OUTCOME|MULTIBEY|DISPLAY_STATE|DISPLAY_LAYOUT)_QA BEGIN root='})
$terminals=@($lines | Where-Object {$_ -match '^(OFFLINE|VISUAL|CAREER_OUTCOME|MULTIBEY|DISPLAY_STATE|DISPLAY_LAYOUT)_QA (SUCCESS|FAILURE)\b'})
Require ($begins.Count -eq 1 -and $begins[0] -match '^MULTIBEY_QA BEGIN root=(.+)$') 'Missing/duplicate/wrong-mode BEGIN.'
$source=Full ($begins[0] -replace '^MULTIBEY_QA BEGIN root=','')
Require ((Full $s.root) -ieq $source -and (Split-Path $source -Parent) -ieq [IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData/LocalLow/DefaultCompany/Beyblade/MultiBeyQA')) -and (Split-Path $source -Leaf) -match '^[0-9a-f]{32}$') 'Unexpected isolated data root.'
Require ($terminals.Count -eq 1 -and $terminals[0] -ceq $s.terminalMarker -and $terminals[0] -match '^MULTIBEY_QA SUCCESS assertions=(\d+)\b') 'Missing/duplicate/mismatched actual terminal.'
$assertions=[int]([regex]::Match($terminals[0],'assertions=(\d+)').Groups[1].Value)
$passes=@($lines | Where-Object {$_ -cmatch '^MULTIBEY_QA PASS '})
Require ($assertions -gt 0 -and $passes.Count -eq $assertions) 'Terminal assertion count differs from actual PASS markers.'
Require (!@($lines | Where-Object {$_ -match '^MULTIBEY_QA (FAILURE|UNEXPECTED_QUIT)\b|^\s*(?:Unhandled Exception:\s*)?(?:[\w.]+\.)?\w*Exception\s*:'}).Count) 'Failure/exception in actual player log.'
function Pass([string]$marker,[int]$count=1){Require (@($passes | Where-Object {$_ -ceq ('MULTIBEY_QA PASS '+$marker)}).Count -eq $count) "Missing or duplicated assertion: $marker"}
Pass ('actual multi-bey resolution '+$s.resolution)
foreach($count in @(2,4,8)){
    Pass ('actual indexed physics and assembled visuals '+$count)
    foreach($kind in @('PERF','PERF30')){
        $pattern='^MULTIBEY_QA '+$kind+' count='+$count+' elapsed=\d+(?:\.\d+)? alive=\d+ frames=[1-9]\d* fps=\d+(?:\.\d+)? meanMs=\d+(?:\.\d+)? p95Ms=\d+(?:\.\d+)? width='+$width+' height='+$height+'$'
        Require (@($lines | Where-Object {$_ -cmatch $pattern}).Count -eq 1) "Missing/duplicate actual $kind sample for $count competitors."
    }
}
foreach($marker in @('next arena creates a fresh indexed match','rematch creates new match identity and roster','rematch independently archived','actual Career roster at least four','Career indexed archive reload','indexed accessibility settings persist','actual eight-top battle applies high contrast, 125% and reduced motion','completed actual eight-top accessible result ready for inspection','inspection actual indexed presentation matches finished roster','inspection retains all distinct actual competitor roots','actual result arena ready for inspection at requested scale','local inspection hides modal and backdrop and activates terminal arena camera','inspection uses all-slot indexed framing','indexed inspection preserves every authoritative terminal state','inspection retains actual arena rim in view','return restores original results title, telemetry and all actions','inspection never advances or replaces authoritative finished match','indexed inspection and return preserve every authoritative terminal state','inspection and return leave rewards, profile and archive untouched','indexed progression reload','unique ledger transactions','normal keyboard preference untouched','display and quality unchanged')){Pass $marker}
for($slot=0;$slot -lt 8;$slot++){Pass ('inspection camera frames actual indexed final top root '+$slot)}
Pass 'indexed replay archive reload' 3
Pass 'indexed measured replay report roundtrip' 3

# Optional copied archive must be complete and byte-identical to original data.
$data=$source
if($DataRoot){
    $data=Full $DataRoot
    Require ($data -ine $source) 'Archive recheck requires a distinct copy.'
    $original=@(Get-ChildItem -LiteralPath $source -Recurse -File -Force)
    $copy=@(Get-ChildItem -LiteralPath $data -Recurse -File -Force)
    Require ($original.Count -eq $copy.Count) 'Archive file count mismatch.'
    foreach($file in $original){$relative=$file.FullName.Substring($source.Length+1);$target=Join-Path $data $relative;Require ((Test-Path -LiteralPath $target -PathType Leaf) -and (Get-Item -LiteralPath $target).Length -eq $file.Length -and (Hash $target) -ceq (Hash $file.FullName)) "Archive differs: $relative"}
}
$audit=(& (Join-Path $PSScriptRoot 'Validate-CareerArchiveIntegrity.ps1') -Roots @($data)) | ConvertFrom-Json
Require ($audit.Status -ceq 'PASS' -and @($audit.Roots).Count -eq 1 -and $audit.Roots[0].ReplayCount -eq 7 -and @($audit.Roots[0].MigrationFixtures).Count -eq 7) 'Independent archive integrity or route coverage failed.'

# Match the seven measured terminal outcomes one-to-one to real replay metadata.
# MATCH duration is rounded to two decimal places; compare within that rounding.
$matchLines=@($lines | Where-Object {$_ -cmatch '^MULTIBEY_QA MATCH '})
Require ($matchLines.Count -eq 7) 'Expected seven completed matches in the multi-bey route.'
$modes=@(1,1,1,1,1,2,1);$counts=@(2,4,4,4,8,0,8)
$reasons=@('None','SpinOut','RingOut','Burst','Timeout','Draw','Disconnect')
$remaining=New-Object 'System.Collections.Generic.List[object]'
foreach($f in Get-ChildItem -LiteralPath (Join-Path $data 'Replays') -File -Filter 'replay-*.json'){
    $r=(Json $f.FullName).Payload | ConvertFrom-Json
    $remaining.Add([pscustomobject]@{Id=$r.Metadata.Id;Mode=[int]$r.Metadata.Mode;Count=2+@($r.Metadata.ExtraCompetitors|Where-Object {$null -ne $_}).Count;Winner=[int]$r.Metadata.Winner;Reason=[int]$r.Metadata.Reason;Duration=[double]$r.Metadata.Duration})
}
$outcomes=@(for($i=0;$i -lt $matchLines.Count;$i++){
    $m=[regex]::Match($matchLines[$i],'^MULTIBEY_QA MATCH mode=(SinglePlayer|Career) difficulty=(Easy|Normal|Hard) winner=(-?\d+) reason=(SpinOut|RingOut|Burst|Timeout|Draw|Disconnect) simulationSeconds=(\d+\.\d{2}) frames=([1-9]\d*) meanFps=([\d.]+) meanFrameMs=([\d.]+) p95FrameMs=([\d.]+) substeps=([1-9]\d*) meanSubstepUs=([\d.]+) peakCallMs=([\d.]+) competitors=(\d+)$')
    Require $m.Success "Malformed actual match marker: $($matchLines[$i])"
    $mode=if($m.Groups[1].Value -ceq 'Career'){2}else{1};$count=[int]$m.Groups[13].Value;$winner=[int]$m.Groups[3].Value;$reason=[array]::IndexOf($reasons,$m.Groups[4].Value);$duration=[double]::Parse($m.Groups[5].Value,[Globalization.CultureInfo]::InvariantCulture)
    Require ($mode -eq $modes[$i] -and (($counts[$i] -eq 0 -and $count -ge 4 -and $count -le 8) -or $count -eq $counts[$i]) -and ($mode -eq 2 -or $m.Groups[2].Value -ceq 'Normal') -and $winner -ge -1 -and $winner -lt $count -and $duration -gt 0) "Unexpected route outcome at match $($i+1)."
    $candidates=@($remaining | Where-Object {$_.Mode -eq $mode -and $_.Count -eq $count -and $_.Winner -eq $winner -and $_.Reason -eq $reason -and [Math]::Abs($_.Duration-$duration) -le 0.0051} | Sort-Object {[Math]::Abs($_.Duration-$duration)})
    Require ($candidates.Count -gt 0) "No corresponding measured replay for match $($i+1)."
    [void]$remaining.Remove($candidates[0]);$candidates[0]
})
Require ($remaining.Count -eq 0 -and @($outcomes.Id|Sort-Object -Unique).Count -eq 7) 'Unmatched or duplicate replay identity.'
Require ($audit.Roots[0].Primary.Processed -eq @($outcomes|Where-Object Winner -ge 0).Count) 'Reward history differs from actual non-draw outcomes.'

Add-Type -AssemblyName System.Drawing
$requests=@($lines | Where-Object {$_ -cmatch '^MULTIBEY_QA SCREENSHOT requested '})
$captures=@(foreach($request in $requests){
    $original=Full ($request -replace '^MULTIBEY_QA SCREENSHOT requested ','')
    Require ((Split-Path $original -Parent) -ieq (Join-Path $source 'Screenshots') -and [IO.Path]::GetExtension($original) -ieq '.png') "Unexpected screenshot path: $original"
    $label=Split-Path $original -Leaf;$file=Join-Path (Join-Path $data 'Screenshots') $label
    $png=[System.Drawing.Image]::FromFile($file)
    try{Require ($png.RawFormat.Guid -eq [System.Drawing.Imaging.ImageFormat]::Png.Guid -and $png.Width -eq $width -and $png.Height -eq $height) "Wrong screenshot format/dimensions: $label"}finally{$png.Dispose()}
    $length=(Get-Item -LiteralPath $file).Length
    Require (@($lines | Where-Object {$_ -cmatch ('^MULTIBEY_QA SCREENSHOT bytes='+$length+' path='+[regex]::Escape(($request -replace '^MULTIBEY_QA SCREENSHOT requested ',''))+'$')}).Count -eq 1) "Missing screenshot write evidence: $label"
    [pscustomobject]@{Name=$label;Bytes=$length;SHA256=(Hash $file)}
})
Require (@($captures.Name|Sort-Object -Unique).Count -eq $captures.Count -and @(Get-ChildItem -LiteralPath (Join-Path $data 'Screenshots') -File -Filter '*.png').Count -eq $captures.Count) 'Missing/extra/duplicate screenshot files.'
$required=@('normal-8-launch','career-live','career-result','accessibility-125','normal-8-accessible-setup','normal-8-accessible-telemetry','normal-8-accessible-result','normal-8-accessible-inspect','normal-8-accessible-restored')
foreach($i in @(0,1,4)){$count=$counts[$i];$required+=@("normal-$count-result","normal-$count-replay");if($outcomes[$i].Duration -gt 10.005){$required+=@("normal-$count-live","normal-$count-telemetry","normal-$count-follow")}}
foreach($label in $required){Require (($label+'.png') -cin $captures.Name) "Required capture missing: $label"}
[pscustomobject]@{Status='PASS';Run=$run;SourceRoot=$source;DataRoot=$data;Resolution=$s.resolution;Assertions=$assertions;Terminal=$s.terminalMarker;SourceCommit=$identity.sourceCommit;BuildGuid=$identity.buildGuid;ExeSHA256=$identity.exeSha256;AssemblySHA256=$identity.assemblySha256;Matches=$outcomes;Screenshots=$captures;ArchiveIntegrity=$audit}|ConvertTo-Json -Depth 12
