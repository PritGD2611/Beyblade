param([string]$Project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path,
    [switch]$Release)
$ErrorActionPreference = 'Stop'
Push-Location $Project
try {
    $output = Join-Path $Project $(if ($Release) {'Temp/QAFullCompileRelease'} else {'Temp/QAFullCompile'})
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    $pattern = if ($Release) {'*P.dag'} else {'*PDevDbg.dag'}
    $bee = Get-ChildItem Library/Bee/artifacts -Directory |
        Where-Object Name -Like $pattern |
        ForEach-Object { Join-Path $_.FullName 'Assembly-CSharp.rsp' } |
        Where-Object { Test-Path -LiteralPath $_ } |
        Get-Item | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$bee) { throw "No existing Windows player Bee response file matching $pattern found." }
    $flags = @(Get-Content -LiteralPath $bee.FullName | Where-Object {
        $_ -match '^(-r:|-define:|-langversion:|/unsafe|/nowarn|/RuntimeMetadataVersion|/deterministic)'
    })
    if (($flags -contains '-define:UNITY_EDITOR') -or
        (($flags -contains '-define:DEVELOPMENT_BUILD') -eq [bool]$Release)) {
        throw 'Selected response file has incorrect player defines.'
    }
    $sources = @(Get-ChildItem Assets/Project/Scripts -Recurse -Filter *.cs |
        Where-Object { $_.FullName -notmatch '[\\/]Editor[\\/]' } |
        ForEach-Object { '"' + $_.FullName + '"' })
    $rsp = Join-Path $output 'runtime.rsp'
    @('/nologo','/nostdlib','/target:library',('/out:"' + $output + '/Assembly-CSharp.dll"')) +
        $flags + $sources | Set-Content -LiteralPath $rsp -Encoding UTF8
    $sdk = (& dotnet --version).Trim()
    $compiler = Join-Path (Split-Path (Get-Command dotnet.exe).Source) "sdk/$sdk/Roslyn/bincore/csc.dll"
    if (!(Test-Path -LiteralPath $compiler)) { throw "Compiler missing: $compiler" }
    Write-Host "Compiling $($sources.Count) runtime sources from $($bee.FullName)"
    & dotnet $compiler "@$rsp" | Tee-Object -FilePath (Join-Path $output 'diagnostics.txt')
    $result = $LASTEXITCODE
    Write-Host "Compiler exit: $result"
    exit $result
}
finally { Pop-Location }
