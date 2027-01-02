# One-command Android local run: checks device, builds, starts Appium, runs the tests, stops Appium, prints the summary.
# Usage: .\Tools\Local\run_local.ps1                       (full My Profile regression)
#        .\Tools\Local\run_local.ps1 -Category household   (one section)
param(
    [string]$Category = 'my_profile',
    [string]$Name = '',
    [string]$Device = '',  # '' = first profile device that is connected
    [string]$Filter = '',
    # Separate build output (e.g. artifacts\build_and) so a run can go while another run holds bin\Debug.
    [string]$BuildDir = '',
    # Use the build already in -BuildDir (e.g. Tools\Sanity\run_sanity.ps1 builds once for parallel runs).
    [switch]$SkipBuild,
    # A video per scenario in the Allure report (~1-2 s a scenario; sanity scenarios always have one).
    [switch]$Video,
    # No Allure HTML / shareable report after the run (Tools\Sanity\run_sanity.ps1 makes its own).
    [switch]$NoReport,
    # Rewards runs go in 2 passes by account (rewards account, then @empty_account / @unconfirmed_account): tests run in
    # alphabetical order, so one pass switched accounts ~18 times (~24 s each, run fr_and_rw4). This keeps one pass.
    [switch]$OnePass,
    # Another local run already uses 4723 (other device): e.g. -Port 4725 gives this run its own Appium server and
    # UiAutomator2 host systemPort (8200 + 5 x (Port - 4723)), so the two runs do not touch each other.
    [int]$Port = 4723
)
$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
if (-not $Name) { $Name = "run_${Category}_" + (Get-Date -Format 'MMdd_HHmm') }
New-Item -ItemType Directory -Force artifacts\runs | Out-Null
$log = "artifacts\runs\$Name.log"
$appiumLog = "artifacts\runs\${Name}_appium.log"

$devices = adb devices
if (-not $Device) {
    $known = (Get-Content 'Configs\Profiles\stage.android.local.json' -Raw | ConvertFrom-Json).devices.udid
    $Device = $known | Where-Object { $devices -match "$_\s+device" } | Select-Object -First 1
    if (-not $Device) { throw "No profile device connected. adb devices:`n$($devices -join "`n")" }
}
$env:ANDROID_UDID = $Device
if (-not ($devices -match "$Device\s+device")) { throw "Device $Device not connected/authorised. adb devices:`n$($devices -join "`n")" }
Write-Host "Device $Device OK"

if (-not $SkipBuild) {
    if ($BuildDir) { dotnet build --nologo -v q -o $BuildDir } else { dotnet build --nologo -v q }
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
}

# Only this run's results go into its Allure report.
$results = if ($BuildDir) { "$BuildDir\allure-results" } else { 'bin\Debug\net10.0\allure-results' }
Remove-Item "$results\*" -Force -Recurse -ErrorAction SilentlyContinue
$env:TEST_VIDEO = if ($Video) { '1' } else { '0' }

$portBusy = $false
try { $portBusy = [bool](Invoke-RestMethod "http://127.0.0.1:$Port/status" -TimeoutSec 2).value.ready } catch { }
if ($portBusy) { throw "Appium already runs on port $Port (another run?). Use another -Port, e.g. -Port 4725." }
$env:APPIUM_SERVER = "http://127.0.0.1:$Port"
$env:ANDROID_SYSTEM_PORT = if ($Port -eq 4723) { '' } else { [string](8200 + 5 * ($Port - 4723)) }
$appium = Start-Process -FilePath 'cmd.exe' -ArgumentList "/c appium -p $Port --log $appiumLog --log-timestamp --local-timezone" -WindowStyle Hidden -PassThru
try {
    $ready = $false
    for ($i = 0; $i -lt 30 -and -not $ready; $i++) {
        Start-Sleep 1
        try { $ready = (Invoke-RestMethod "http://127.0.0.1:$Port/status" -TimeoutSec 2).value.ready } catch { }
    }
    if (-not $ready) { throw "Appium did not start on $Port" }
    if (-not $Filter) { $Filter = "TestCategory=$Category" }
    $passes = @($Filter)
    if (-not $OnePass -and $Filter -match 'TestCategory=(rewards|rewards_\w+|redeem\w*|vouchers|scratchcards\w*|store\w*|tokens_history\w*|prize_draw\w*|receipts|receipt_\w+|history_\w+|upload_\w+)\b' -and $Filter -notmatch '_account') {
        $other = 'TestCategory=empty_account|TestCategory=unconfirmed_account'
        $passes = @("($Filter)&TestCategory!=empty_account&TestCategory!=unconfirmed_account", "($Filter)&($other)")
    }
    Write-Host "Appium ready. Running $($passes -join '  THEN  ') -> $log"

    $start = Get-Date
    $env:RUN_PROFILE = 'stage.android.local'
    # Failed tests write to stderr: that must not stop the script before Appium is stopped and the summary printed.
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
}
finally {
    Get-CimInstance Win32_Process -Filter "ParentProcessId=$($appium.Id)" | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Stop-Process -Id $appium.Id -Force -ErrorAction SilentlyContinue
    Write-Host 'Appium stopped'
    # Rotation tests can leave auto-rotate ON (also when the run is stopped): always leave it OFF, in portrait.
    adb -s $Device shell settings put system accelerometer_rotation 0 2>$null | Out-Null
    adb -s $Device shell settings put system user_rotation 0 2>$null | Out-Null
    Write-Host 'Auto-rotate OFF'
    # The Facebook cancel checks disable the Facebook app for their time (Src\Core\FacebookApp.cs): always enable it again.
    adb -s $Device shell pm enable com.facebook.katana 2>$null | Out-Null
    # The run's Appium is gone: later commands in this window (disco.py, dotnet test) must not use its URL / port.
    Remove-Item env:APPIUM_SERVER, env:ANDROID_SYSTEM_PORT -ErrorAction SilentlyContinue
}

$text = [IO.File]::ReadAllText((Resolve-Path $log), [Text.Encoding]::Unicode)
Write-Host "`n===== RESULT ($([int]$took.TotalMinutes)m $($took.Seconds)s) ====="
($text -split "`n") | Where-Object { $_ -match '^\s*(Passed|Failed|Skipped) \w|Total tests|^\s*(Passed|Failed|Skipped):|Total time' } | ForEach-Object { $_.TrimEnd() }
Write-Host "`n===== SPEED AUDIT (python Tools\BrowserStack\audit.py $Name) ====="
python Tools\BrowserStack\audit.py $Name 12
if (-not $NoReport) {
    Write-Host "
===== REPORT ====="
    & .\Tools\Reports\publish_run.ps1 -Name $Name -Platform android -ResultsDir $results
}
& .\Tools\Cleanup\clean_artifacts.ps1 -SizeCheck
