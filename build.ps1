<#
.SYNOPSIS
    Fast parallel build, clean, test, and clean output staging script for Steamless-hwa.
#>
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [switch]$Rebuild,
    [switch]$Clean,
    [switch]$Test,
    [switch]$Package
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$sln = Join-Path $root 'Steamless.sln'

if ($Clean) {
    Write-Host 'Cleaning bin, obj, and build directories...' -ForegroundColor Yellow
    Get-ChildItem $root -Recurse -Directory |
        Where-Object { $_.Name -in @('bin', 'obj', 'build') } |
        ForEach-Object { Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild -or -not (Test-Path $msbuild)) {
    throw 'Visual Studio MSBuild was not found.'
}
$target = if ($Rebuild -or $Clean) { 'Rebuild' } else { 'Build' }

$sw = [System.Diagnostics.Stopwatch]::StartNew()
& $msbuild $sln "/p:Configuration=$Configuration" "/t:$target" /m /v:minimal /nr:true
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
$sw.Stop()
Write-Host "Build ($Configuration, $target) completed in $($sw.ElapsedMilliseconds) ms." -ForegroundColor Cyan

# Stage clean runtime deliverables into build\<Configuration>\ so users have one unambiguous output folder
$rawOut = Join-Path $root "Steamless\bin\x86\$Configuration"
$distDir = Join-Path $root "build\$Configuration"
$distPlugins = Join-Path $distDir 'Plugins'

if (Test-Path $distDir) {
    Remove-Item $distDir -Recurse -Force
}
New-Item -ItemType Directory -Path $distPlugins -Force | Out-Null

foreach ($exe in @('Steamless.exe', 'Steamless.CLI.exe')) {
    $src = Join-Path $rawOut $exe
    if (Test-Path $src) {
        Copy-Item $src -Destination $distDir -Force
    }
}

$rawPlugins = Join-Path $rawOut 'Plugins'
if (Test-Path $rawPlugins) {
    Get-ChildItem $rawPlugins -Filter '*.dll' |
        Where-Object { $_.Name -ne 'ExamplePlugin.dll' } |
        Copy-Item -Destination $distPlugins -Force
}

foreach ($doc in @('LICENSE', 'README.md', 'CHANGELOG.md')) {
    $docSrc = Join-Path $root $doc
    if (Test-Path $docSrc) {
        Copy-Item $docSrc -Destination $distDir -Force
    }
}

Write-Host "Clean runnable bundle staged at: $distDir" -ForegroundColor Green

if ($Test) {
    $testExe = Join-Path $root "Steamless.Tests\bin\x86\$Configuration\Steamless.Tests.exe"
    & $testExe
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

if ($Package) {
    $asmInfo = Get-Content (Join-Path $root 'Steamless\Properties\AssemblyInfo.cs') -Raw
    $verMatch = [regex]::Match($asmInfo, 'AssemblyVersion\("([^"]+)"\)')
    $version = if ($verMatch.Success) { $verMatch.Groups[1].Value } else { '0.0.0.0' }
    $zipPath = Join-Path $root "build\Steamless-hwa-v$version.zip"
    if (Test-Path $zipPath) {
        Remove-Item $zipPath -Force
    }
    Compress-Archive -Path (Join-Path $distDir '*') -DestinationPath $zipPath -CompressionLevel Optimal
    $hash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash
    Write-Host "Release archive created: $zipPath (SHA256: $hash)" -ForegroundColor Green
}
