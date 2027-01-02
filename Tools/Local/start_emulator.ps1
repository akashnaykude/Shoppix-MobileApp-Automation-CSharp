<#
.SYNOPSIS
  Starts the Android emulator as the second Android phone of a local run ("Android ka dusra phone") and puts the stage
  build on it.

.DESCRIPTION
  - Cold boot (-no-snapshot-load) with 4 GB RAM: with the AVD's 1 GB the Shoppix window got no touch input
    (InputDispatcher NO_INPUT_CHANNEL, 02/01/2027).
  - Installs the newest APK of the profile's APK folder when the emulator has another version. The AVD came with the
    Play Store (production) app: it is removed first, only on the emulator.
  - The emulator has no real camera and no Facebook app: run_lane.ps1 keeps the camera / Facebook chunks on the Redmi.

.EXAMPLE
  .\Tools\Local\start_emulator.ps1
  .\Tools\Regression\run_lane.ps1 -Lane L -Device emulator-5554 -Port 4725 -RunId <id> -BuildDir artifacts\build_rg_L2
#>
param(
    [string]$Avd = 'AndroidEmulator',
    [string]$Udid = 'emulator-5554',
    [int]$RamMb = 4096
)
$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
$sdk = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } elseif ($env:ANDROID_SDK_ROOT) { $env:ANDROID_SDK_ROOT } else { "$env:LOCALAPPDATA\Android\Sdk" }
$pkg = 'com.kantarworldpanel.shoppix'

function Adb([string]$a) { cmd /c "adb -s $Udid $a 2>&1" }

$running = (cmd /c 'adb devices 2>&1') -match "^$Udid\s+device"
if (-not $running) {
    $cfg = "$env:USERPROFILE\.android\avd\$Avd.avd\config.ini"
    if (-not (Test-Path $cfg)) { throw "AVD $Avd not found ($cfg)" }
    $lines = Get-Content $cfg
    if (-not ($lines -match "^hw.ramSize=$RamMb$")) {
        ($lines -replace '^hw.ramSize=.*', "hw.ramSize=$RamMb") | Set-Content $cfg -Encoding ASCII
        Write-Host "AVD RAM set to $RamMb MB"
    }
    Start-Process "$sdk\emulator\emulator.exe" -ArgumentList '-avd', $Avd, '-no-snapshot-load', '-no-boot-anim' -WindowStyle Minimized
    $t = 0
    while ($t -lt 300) {
        Start-Sleep 5; $t += 5
        if ("$(Adb 'shell getprop sys.boot_completed')".Trim() -eq '1') { break }
    }
    if ($t -ge 300) { throw "Emulator $Avd did not boot in 5 min" }
    Start-Sleep 15
    Write-Host "Emulator booted in $t s"
}

$prof = Get-Content Configs\Profiles\stage.android.local.json -Raw | ConvertFrom-Json
$dir = Get-ChildItem $prof.apk.base_folder -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$apk = Get-ChildItem $dir.FullName -Filter *.apk | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$want = if ($apk.Name -match '\((\d+)\)') { $Matches[1] } else { '' }
$have = ((Adb "shell dumpsys package $pkg") | Select-String 'versionCode=(\d+)' | Select-Object -First 1).Matches.Groups[1].Value
if ($have -ne $want) {
    if ($have) { Write-Host "Removing $pkg $have from the emulator"; Adb "uninstall $pkg" | Out-Null }
    Write-Host "Installing $($apk.Name)"
    $r = Adb "install -g `"$($apk.FullName)`""
    if (-not ($r -match 'Success')) { throw "Install failed: $r" }
}
Adb 'shell settings put system accelerometer_rotation 0' | Out-Null
Write-Host "Emulator $Udid ready with $pkg $want"
