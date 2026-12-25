# Builds and optionally signs the Microsoft Store MSIX package on Windows 10/11
# Requires Windows 10/11 SDK (makeappx.exe, signtool.exe) and .NET 10 SDK.
# Preserves exact official NitaiStudio identity from Section 1.

param(
    [string]$PublishDir = "..\publish\win-x64",
    [string]$OutputMsix = "Output\PhotoWatermarkPro-1.0.0-x64.msix",
    [string]$PfxPath = "",
    [string]$PfxPassword = ""
)

$ErrorActionPreference = "Stop"
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$staging = Join-Path $scriptRoot "Output\msix-staging"
$manifest = Join-Path $scriptRoot "Package\AppxManifest.xml"
$assets = Join-Path $scriptRoot "Package\Assets"
$absPublish = Resolve-Path (Join-Path $scriptRoot $PublishDir)
$absOutput = Join-Path $scriptRoot $OutputMsix

if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Path $staging -Force | Out-Null
New-Item -ItemType Directory -Path (Split-Path $absOutput -Parent) -Force | Out-Null

Copy-Item "$absPublish\*" $staging -Recurse -Force -Exclude "*.pdb"
Get-ChildItem $staging -Filter "*.pdb" -Recurse | Remove-Item -Force -ErrorAction SilentlyContinue
Copy-Item $manifest (Join-Path $staging "AppxManifest.xml") -Force
Copy-Item $assets (Join-Path $staging "Assets") -Recurse -Force

$makeAppx = Get-Command makeappx.exe -ErrorAction SilentlyContinue
if (-not $makeAppx) {
    $sdkBin = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Filter makeappx.exe -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -like "*\x64\*" } | Sort-Object FullName -Descending | Select-Object -First 1
    if ($sdkBin) { $makeAppx = $sdkBin.FullName }
}
if (-not $makeAppx) { throw "makeappx.exe not found. Install the Windows 10/11 SDK." }

& $makeAppx pack /d $staging /p $absOutput /o
if ($LASTEXITCODE -ne 0) {
    throw "makeappx.exe failed with exit code $LASTEXITCODE"
}
if (-not (Test-Path $absOutput)) {
    throw "Expected MSIX file was not created: $absOutput"
}
Write-Host "MSIX created: $absOutput" -ForegroundColor Green

if ($PfxPath -and (Test-Path $PfxPath)) {
    $signTool = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if (-not $signTool) {
        $st = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Filter signtool.exe -Recurse |
            Where-Object { $_.FullName -like "*\x64\*" } | Sort-Object FullName -Descending | Select-Object -First 1
        if ($st) { $signTool = $st.FullName }
    }
    if (-not $signTool) { throw "signtool.exe not found." }
    & $signTool sign /fd SHA256 /a /f $PfxPath /p $PfxPassword $absOutput
    if ($LASTEXITCODE -ne 0) {
        throw "signtool.exe failed with exit code $LASTEXITCODE"
    }
    Write-Host "MSIX signed successfully." -ForegroundColor Green
} else {
    Write-Host "NOTE: Unsigned MSIX ready for Microsoft Store upload (Store re-signs on submission). Provide -PfxPath for local sideload testing." -ForegroundColor Yellow
}
