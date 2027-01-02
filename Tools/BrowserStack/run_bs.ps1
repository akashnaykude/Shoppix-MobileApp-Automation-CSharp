# One-command BrowserStack run: builds, runs the filter on its own BrowserStack build, fetches the Appium log, audits.
# Usage: .\Tools\BrowserStack\run_bs.ps1 -Filter 'TestCategory=shopping_details' -Name dm_ios_sd1 [-Platform android] [-App bs://...]
param(
    [Parameter(Mandatory = $true)][string]$Filter,
    [Parameter(Mandatory = $true)][string]$Name,
    [string]$Platform = 'ios',
    # Separate build output so runs can go in parallel (bin\Debug is locked by a running test).
    [string]$BuildDir = '',
    # Another uploaded build (bs://...) instead of the profile's app.
    [string]$App = '',
    # Use the build already in -BuildDir (e.g. Tools\Sanity\run_sanity.ps1 builds once for parallel runs).
    [switch]$SkipBuild,
    # No Allure HTML / shareable report after the run (Tools\Sanity\run_sanity.ps1 makes its own).
    [switch]$NoReport,
    # Rewards runs go in 2 passes by account like run_local.ps1 (fewer account switches); -OnePass keeps one pass.
    [switch]$OnePass
)
$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
python Tools\BrowserStack\bsapp.py $Platform $App
# recent_apps lists recent uploads only, so a missing app is a warning (the usual cause of 'session was not created').
if ($LASTEXITCODE -ne 0) { Write-Warning 'BrowserStack app may be deleted (see above); the run will fail at session start if so.' }
$env:BROWSERSTACK_APP = $App
New-Item -ItemType Directory -Force artifacts\runs | Out-Null
$log = "artifacts\runs\$Name.log"
if (-not $SkipBuild) {
    if ($BuildDir) { dotnet build --nologo -v q -o $BuildDir } else { dotnet build --nologo -v q }
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
}

# Only this run's results go into its Allure report.
$results = if ($BuildDir) { "$BuildDir\allure-results" } else { 'bin\Debug\net10.0\allure-results' }
Remove-Item "$results\*" -Force -Recurse -ErrorAction SilentlyContinue

$env:RUN_PROFILE = "stage.$Platform.browserstack"
$env:BROWSERSTACK_BUILD_NAME = "Shoppix $(if ($Platform -eq 'ios') { 'iOS' } else { 'Android' }) - $Name"
# Receipts, Weekly challenge and the sanity (S06): new receipt images for the gallery (uploaded media) and the camera (camera image injection).
foreach ($v in 'BS_UPLOAD_MEDIA', 'BS_GALLERY_FILE', 'BS_CAMERA_MEDIA', 'BS_CAMERA_FILE') { Remove-Item "env:$v" -ErrorAction SilentlyContinue }
if ($Filter -match 'receipt|history_|upload_|weekly_challenge|wc_|sanity') {
    $media = python Tools\Receipts\bs_media.py | Select-Object -Last 1 | ConvertFrom-Json
    if ($media) {
        $env:BS_UPLOAD_MEDIA = $media.gallery.media; $env:BS_GALLERY_FILE = $media.gallery.path
        $env:BS_CAMERA_MEDIA = $media.camera.media; $env:BS_CAMERA_FILE = $media.camera.path
        Write-Host "Receipt media: gallery $($media.gallery.path), camera $($media.camera.path)"
    }
    else { Write-Warning 'No BrowserStack receipt media (Tools\Receipts\bs_media.py failed): upload scenarios will fail' }
}
$passes = @($Filter)
if (-not $OnePass -and $Filter -match 'TestCategory=(rewards|rewards_\w+|redeem\w*|vouchers|scratchcards\w*|store\w*|tokens_history\w*|prize_draw\w*|receipts|receipt_\w+|history_\w+|upload_\w+)\b' -and $Filter -notmatch '_account') {
    $passes = @("($Filter)&TestCategory!=empty_account&TestCategory!=unconfirmed_account",
        "($Filter)&(TestCategory=empty_account|TestCategory=unconfirmed_account)")
}
Write-Host "Running $($passes -join '  THEN  ') on $env:RUN_PROFILE (build '$env:BROWSERSTACK_BUILD_NAME') -> $log"
$start = Get-Date
$ErrorActionPreference = 'Continue'
$target = @(); if ($BuildDir) { $target = @("$BuildDir\Shoppix.MobileApp.Automation.dll") }
$trxFiles = @()
for ($p = 0; $p -lt $passes.Count; $p++) {
    $trx = if ($p -eq 0) { "$PWD\artifacts\runs\$Name.trx" } else { "$PWD\artifacts\runs\$Name.pass$($p + 1).trx" }
    Remove-Item $trx -ErrorAction SilentlyContinue
    if ($p -eq 0) {
        dotnet test @target --no-build --filter $passes[$p] --logger "console;verbosity=normal" --logger "trx;LogFileName=$trx" *> $log
    }
    else {
        dotnet test @target --no-build --filter $passes[$p] --logger "console;verbosity=normal" --logger "trx;LogFileName=$trx" *>> $log
    }
    if (Test-Path $trx) { $trxFiles += $trx }
}
if ($trxFiles.Count -gt 1) { python Tools\Local\merge_trx.py @trxFiles }
$took = (Get-Date) - $start

Write-Host "`n===== RESULT ($([int]$took.TotalMinutes)m $($took.Seconds)s) ====="
Get-Content $log | Select-String -Pattern '^\s+(Passed|Failed|Skipped) |Total tests|Passed:|Failed:|Skipped:|Total time' | ForEach-Object { $_.Line }
Write-Host "`n===== SPEED AUDIT ====="
# bslog first: it fetches the Appium log that audit.py reads.
python Tools\BrowserStack\bslog.py $Name $Platform
python Tools\BrowserStack\audit.py $Name 2>&1 | Select-Object -First 40
if (-not $NoReport) {
    Write-Host "
===== REPORT ====="
    & .\Tools\Reports\publish_run.ps1 -Name $Name -Platform $(if ($Platform -eq 'ios') { 'ios' } else { 'android_bs' }) -ResultsDir $results
}
& .\Tools\Cleanup\clean_artifacts.ps1 -SizeCheck
