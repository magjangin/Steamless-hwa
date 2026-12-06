<#
.SYNOPSIS
    Fast parallel build and test script for Steamless-hwa.
#>
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [switch]$Rebuild,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$sln = Join-Path $root 'Steamless.sln'

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vsPath = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -property installationPath
if (-not $vsPath) {
    throw 'Visual Studio MSBuild was not found.'
}

$msbuild = Join-Path $vsPath 'MSBuild\Current\Bin\MSBuild.exe'
$target = if ($Rebuild) { 'Rebuild' } else { 'Build' }

$sw = [System.Diagnostics.Stopwatch]::StartNew()
& $msbuild $sln "/p:Configuration=$Configuration" "/t:$target" /m /v:minimal /nr:true
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
$sw.Stop()
Write-Host "Build ($Configuration, $target) completed in $($sw.ElapsedMilliseconds) ms." -ForegroundColor Cyan

if ($Test) {
    $testExe = Join-Path $root "Steamless.Tests\bin\x86\$Configuration\Steamless.Tests.exe"
    & $testExe
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}
