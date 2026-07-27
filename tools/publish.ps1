# Builds the distributable: one self-contained executable plus its runtime assets, zipped.
#
# Self-contained on purpose - the target machine needs nothing installed, which matters when
# the point is to hand it to someone else and have it work. That costs about 60 MB of bundled
# .NET runtime; single-file compression roughly halves it.
#
#   pwsh tools\publish.ps1            -> dist\Fool-2.0-win64.zip
#
param(
    [string]$Version = "2.0",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$stage = Join-Path $root "dist\Fool"
$zip = Join-Path $root ("dist\Fool-$Version-$Runtime.zip")

Write-Host "publishing..." -ForegroundColor Cyan
if (Test-Path (Join-Path $root "dist")) { Remove-Item (Join-Path $root "dist") -Recurse -Force }

& dotnet publish (Join-Path $root "Fool_WPF\Fool_WPF.csproj") `
    -c Release -r $Runtime --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -o $stage
if ($LASTEXITCODE -ne 0) { throw "publish failed" }

Copy-Item (Join-Path $root "packaging\README.txt") $stage -Force

# Settings / scores / saves are written next to the executable; never ship a previous run's.
Remove-Item (Join-Path $stage "Settings.dat"), (Join-Path $stage "Records.dat") -ErrorAction SilentlyContinue
Remove-Item (Join-Path $stage "Saves") -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "zipping..." -ForegroundColor Cyan
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -CompressionLevel Optimal

$mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "$zip  ($mb MB)" -ForegroundColor Green
