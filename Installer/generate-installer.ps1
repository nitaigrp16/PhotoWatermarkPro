# End-to-end Windows build, test, EXE installer, and MSIX generator
param(
    [switch]$SelfContained = $false
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

Write-Host "=== Restoring & Testing Photo Watermark Pro ===" -ForegroundColor Cyan
dotnet test Tests\PhotoWatermarkPro.Tests\PhotoWatermarkPro.Tests.csproj -c Release

Write-Host "=== Publishing Release x64 ===" -ForegroundColor Cyan
$scFlag = if ($SelfContained) { "true" } else { "false" }
dotnet publish src\PhotoWatermarkPro\PhotoWatermarkPro.csproj -c Release -r win-x64 --self-contained $scFlag -o publish\win-x64

Write-Host "=== Building MSIX ===" -ForegroundColor Cyan
& "$root\Installer\build-msix.ps1" -PublishDir "..\publish\win-x64"

if (Get-Command ISCC.exe -ErrorAction SilentlyContinue) {
    Write-Host "=== Building Inno Setup EXE ===" -ForegroundColor Cyan
    & ISCC.exe "$root\Installer\PhotoWatermarkPro.iss"
} elseif (Get-Command makensis.exe -ErrorAction SilentlyContinue) {
    Write-Host "=== Building NSIS EXE ===" -ForegroundColor Cyan
    & makensis.exe "$root\Installer\PhotoWatermarkPro.nsi"
} else {
    Write-Host "Install Inno Setup or NSIS to compile the standalone EXE installer." -ForegroundColor Yellow
}
