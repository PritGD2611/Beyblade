[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Player,
    [Parameter(Mandatory=$true)][string]$OutputRoot,
    [ValidateSet('Baseline','Final')][string]$Stage = 'Baseline',
    [string[]]$Sizes = @('1280x720','1366x768','1280x1024','1440x1080','1600x900','1680x1050',
        '1920x1080','1920x1200','2560x1080','2560x1440','3440x1440','3840x2160','1024x768',
        '800x600','900x1200','3840x1080','1024x576'),
    [ValidateRange(30,1800)][int]$TimeoutSeconds = 300,
    [switch]$RequireAccessibleIndexedLive
)
$ErrorActionPreference = 'Stop'
$playerPath = (Resolve-Path -LiteralPath $Player).Path
$assemblyPath = Join-Path (Split-Path -Parent $playerPath) (([IO.Path]::GetFileNameWithoutExtension($playerPath)) + '_Data/Managed/Assembly-CSharp.dll')
if (!(Test-Path -LiteralPath $assemblyPath -PathType Leaf)) { throw "Managed game assembly missing: $assemblyPath" }
if (Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($playerPath)) -ErrorAction SilentlyContinue) { throw 'Another player is active; refusing competing matrix QA.' }
$out = [IO.Path]::GetFullPath($OutputRoot)
if (Test-Path -LiteralPath $out) { throw "OutputRoot must be new to preserve previous evidence: $out" }
if (($Sizes | Select-Object -Unique).Count -ne $Sizes.Count) { throw 'Duplicate matrix sizes' }
foreach ($size in $Sizes) { if ($size -notmatch '^[1-9]\d*x[1-9]\d*$') { throw "Invalid matrix size $size" } }
New-Item -ItemType Directory -Path $out | Out-Null
$results = @()
# Frozen baseline capture names, taken from the original immutable 39-screen run.
$comparableScreens = @('home','settings','keyboard-controls','vfx-settings','accessibility','shop','inventory',
    'career','tournaments','statistics','lab-setup','online-capacity-8','setup-2','stadium','intro','launch',
    'battle-2','telemetry-2','result-2','analytics-2','replay-paused-2','setup-4','battle-4','telemetry-4',
    'result-4','analytics-4','replay-paused-4','setup-8','battle-8','telemetry-8','result-8','analytics-8',
    'replay-paused-8','replay-library','saved-replay-details','accessibility-125','settings-125','home-125','setup-125')
$supplementalScreens = @('display-settings','display-settings-125','extra-vfx-testbed','extra-surge-astral-wings',
    'extra-surge-fire-phoenix','extra-surge-storm-dragon','extra-locked-battle','extra-locked-replay')
if ($RequireAccessibleIndexedLive) {
    if ($Stage -ne 'Final') { throw 'Accessible indexed live gate requires Final stage.' }
    $supplementalScreens += @('extra-indexed-live-125-adaptive-go','extra-indexed-live-125-adaptive-telemetry-off',
        'extra-indexed-live-125-adaptive-telemetry-on','extra-indexed-live-125-locked-go',
        'extra-indexed-live-125-locked-telemetry-off','extra-indexed-live-125-locked-telemetry-on')
}
$identity = [ordered]@{ Stage=$Stage; Player=$playerPath; Sha256=(Get-FileHash -LiteralPath $playerPath -Algorithm SHA256).Hash;
    AssemblySha256=(Get-FileHash -LiteralPath $assemblyPath -Algorithm SHA256).Hash;
    StartedUtc=[DateTime]::UtcNow.ToString('o'); RequestedSizes=$Sizes; RequireAccessibleIndexedLive=[bool]$RequireAccessibleIndexedLive }
$identity | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $out 'identity.json') -Encoding UTF8

foreach ($size in $Sizes) {
    $parts = $size.Split('x')
    $cell = Join-Path $out $size
    New-Item -ItemType Directory -Path $cell | Out-Null
    $log = Join-Path $cell 'player.log'
    $arguments = @('-display-layout-qa','-screen-fullscreen','0','-screen-width',$parts[0],
        '-screen-height',$parts[1],'-logFile',('"' + $log + '"'))
    if ($Stage -eq 'Final') { $arguments += '-vfxTestbed' }
    Write-Host "DISPLAY MATRIX $Stage $size"
    $proc = Start-Process -FilePath $playerPath -ArgumentList $arguments -WorkingDirectory (Split-Path -Parent $playerPath) -PassThru
    $timedOut = -not $proc.WaitForExit($TimeoutSeconds * 1000)
    if ($timedOut) {
        if (-not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
    }
    $proc.Refresh()
    $exit = $proc.ExitCode
    $proc.Dispose()
    $lines = if (Test-Path -LiteralPath $log) { @(Get-Content -LiteralPath $log) } else { @() }
    $begin = @($lines | Where-Object { $_ -match 'DISPLAY_LAYOUT_QA BEGIN root=' })
    $complete = @($lines | Where-Object { $_ -match 'DISPLAY_LAYOUT_QA LAYOUT_COMPLETE screens=(\d+) issues=(\d+)' })
    $terminal = @($lines | Where-Object { $_ -match 'DISPLAY_LAYOUT_QA (SUCCESS|FAILURE) assertions=' })
    $screenCount = 0
    $issueCount = $null
    $source = $null
    $actual = $null
    $captures = 0
    $unverified = 0
    $rows = @()
    $imageLabels = @()
    if ($begin.Count -eq 1 -and $begin[0] -match 'DISPLAY_LAYOUT_QA BEGIN root=(.+)$') {
        $source = $Matches[1].Trim()
        $report = Join-Path $source 'layout.tsv'
        if (Test-Path -LiteralPath $report) {
            Copy-Item -LiteralPath $report -Destination (Join-Path $cell 'layout.tsv')
            $rows = @(Import-Csv -LiteralPath $report -Delimiter "`t")
            $actual = @($rows | Select-Object -ExpandProperty actual -Unique) -join ','
            $unverified = @($rows | Where-Object severity -eq 'UNVERIFIED').Count
            $imagePath = Join-Path $source ('screenshots\' + $size)
            if (Test-Path -LiteralPath $imagePath) {
                $images = @(Get-ChildItem -LiteralPath $imagePath -File -Filter '*.png')
                $imageLabels = @($images | Select-Object -ExpandProperty BaseName)
                if ($images.Count -gt 0) {
                    $dest = Join-Path $out ('screenshots\' + $size)
                    New-Item -ItemType Directory -Path $dest -Force | Out-Null
                    foreach ($image in $images) { Copy-Item -LiteralPath $image.FullName -Destination $dest }
                    $captures = $images.Count
                }
            }
        }
    }
    if ($complete.Count -eq 1 -and $complete[0] -match 'screens=(\d+) issues=(\d+)') {
        $screenCount = [int]$Matches[1]; $issueCount = [int]$Matches[2]
    }
    $rowScreenCount = @($rows | Where-Object check -eq 'screen-complete').Count
    $rowIssueCount = @($rows | Where-Object severity -eq 'FAIL').Count
    $completedLabels = @($rows | Where-Object check -eq 'screen-complete' | Select-Object -ExpandProperty screen)
    $comparableCount = @($completedLabels | Where-Object { $_ -in $comparableScreens } | Select-Object -Unique).Count
    $extraCount = @($completedLabels | Where-Object { $_ -notin $comparableScreens } | Select-Object -Unique).Count
    $comparableFindings = @($rows | Where-Object { $_.severity -eq 'FAIL' -and $_.screen -in $comparableScreens }).Count
    $extraFindings = $rowIssueCount - $comparableFindings
    $missing = @($comparableScreens | Where-Object { $_ -notin $completedLabels -or $_ -notin $imageLabels })
    if ($Stage -eq 'Final') { $missing += @($supplementalScreens | Where-Object { $_ -notin $completedLabels -or $_ -notin $imageLabels }) }
    $status = if ($timedOut) { 'TIMEOUT' }
        elseif ($actual -and $actual -ne $size) { 'ENGINE_SIZE_UNVERIFIED' }
        elseif ($complete.Count -ne 1 -or $terminal.Count -ne 1 -or $actual -ne $size -or
            $screenCount -le 0 -or $screenCount -ne $rowScreenCount -or $screenCount -ne $captures -or
            $issueCount -ne $rowIssueCount -or $missing.Count -ne 0 -or
            @($completedLabels | Select-Object -Unique).Count -ne $rowScreenCount) { 'INCOMPLETE' }
        elseif ($issueCount -eq 0 -and $exit -eq 0 -and $terminal[0] -match 'SUCCESS') { 'PASS' }
        elseif ($issueCount -gt 0 -and $exit -eq 1 -and $terminal[0] -match 'FAILURE') { 'LAYOUT_FINDINGS' }
        else { 'INCONSISTENT' }
    $result = [pscustomobject][ordered]@{ Requested=$size; Actual=$actual; Status=$status; Exit=$exit;
        Screens=$screenCount; Captures=$captures; Findings=$issueCount; Unverified=$unverified; Source=$source;
        ComparableScreens=$comparableCount; ComparableFindings=$comparableFindings; SupplementalScreens=$extraCount;
        SupplementalFindings=$extraFindings; MissingLabels=($missing -join ',') }
    $results += $result
    $result | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $cell 'result.json') -Encoding UTF8
    $results | Export-Csv -LiteralPath (Join-Path $out 'matrix.csv') -NoTypeInformation -Encoding UTF8
    $result | Format-Table -AutoSize
}
$results | Format-Table Requested,Actual,Status,Exit,Screens,Captures,Findings,Unverified -AutoSize
# Baseline findings are expected; incomplete or mismatched cells are never accepted.
$acceptable = if ($Stage -eq 'Baseline') { @('PASS','LAYOUT_FINDINGS') } else { @('PASS') }
if (@($results | Where-Object { $_.Status -notin $acceptable }).Count -gt 0) { exit 1 }
exit 0
