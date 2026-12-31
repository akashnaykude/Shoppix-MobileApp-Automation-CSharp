# Sanity suite (Features\Sanity\Sanity.feature): builds once, runs Android local and/or iOS BrowserStack (in parallel with
# -Platform both), then writes the manager report (Markdown) and an Allure single-file HTML report per platform.
# Usage: .\Tools\Sanity\run_sanity.ps1                      (Android local)
#        .\Tools\Sanity\run_sanity.ps1 -Platform both       (Android local + iOS BrowserStack in parallel)
#        .\Tools\Sanity\run_sanity.ps1 -Platform ios -Name sanity_ios1
# Report: artifacts\sanity\<Name>.md, Allure: artifacts\sanity\<Name>_<platform>_allure.html
param(
    [ValidateSet('android', 'ios', 'both', 'android_bs')][string]$Platform = 'android',
    [string]$Name = '',
    [string]$Device = '',
    # Another uploaded BrowserStack build (bs://...).
    [string]$App = '',
    # Only some steps, e.g. 'TestCategory=sanity_new_user' (S01-S13), 'sanity_existing_user' (S14-S15) or 'sanity_connected_user'
    # (S16-S19) after a fix; the report can merge it with an earlier run.
    [string]$Filter = 'TestCategory=sanity',
    # Android local Appium port when another local run already uses 4723 (e.g. -Port 4725).
    [int]$Port = 4723
)
$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
if (-not $Name) { $Name = 'sanity_' + (Get-Date -Format 'MMdd_HHmm') }
$filter = $Filter
$targets = switch ($Platform) { 'both' { @('android', 'ios') } default { @($Platform) } }

dotnet build Shoppix.MobileApp.Automation.csproj --nologo -v q -o artifacts\build_sanity
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

$jobs = @()
$runs = @{}
foreach ($t in $targets) {
    # One copy of the build per platform: parallel runs must not share bin, TestResults or allure-results.
    $dir = "artifacts\build_sanity_$t"
    robocopy artifacts\build_sanity $dir /MIR /NFL /NDL /NJH /NJS /NP /XD allure-results | Out-Null
    Remove-Item "$dir\allure-results\*" -Force -Recurse -ErrorAction SilentlyContinue
    $run = "${Name}_$t"
    $runs[$t] = $run
    $root = (Get-Location).Path
    $script = switch ($t) {
        'android' { { param($r, $run, $f, $d, $dev, $app, $port) Set-Location $r; & .\Tools\Local\run_local.ps1 -Filter $f -Name $run -BuildDir $d -SkipBuild -NoReport -Device $dev -Port $port } }
        'ios' { { param($r, $run, $f, $d, $dev, $app) Set-Location $r; & .\Tools\BrowserStack\run_bs.ps1 -Filter $f -Name $run -BuildDir $d -SkipBuild -NoReport -Platform ios -App $app } }
        'android_bs' { { param($r, $run, $f, $d, $dev, $app) Set-Location $r; & .\Tools\BrowserStack\run_bs.ps1 -Filter $f -Name $run -BuildDir $d -SkipBuild -NoReport -Platform android -App $app } }
    }
    Write-Host "Starting $t sanity -> artifacts\runs\$run.log"
    $jobs += Start-Job -Name $t -ScriptBlock $script -ArgumentList $root, $run, $filter, $dir, $Device, $App, $Port
}

$start = Get-Date
$jobs | Wait-Job | Out-Null
# A run's stderr (e.g. a failed test, the audit) must not stop the reports below.
$ErrorActionPreference = 'Continue'
foreach ($j in $jobs) {
    Write-Host "`n########## $($j.Name) ##########"
    Receive-Job $j | Out-Host
    Remove-Job $j
}
Write-Host "Wall clock: $([int]((Get-Date) - $start).TotalMinutes) min"

foreach ($t in $targets) {
    $results = "artifacts\build_sanity_$t\allure-results"
    if ((Get-Command allure -ErrorAction SilentlyContinue) -and (Test-Path $results)) {
        $out = "artifacts\sanity\${Name}_${t}_allure"
        allure generate $results -o $out --clean --single-file | Out-Null
        if (Test-Path "$out\index.html") { Copy-Item "$out\index.html" "artifacts\sanity\${Name}_${t}_allure.html" -Force; Remove-Item $out -Recurse -Force }
        Write-Host "Allure ($t): artifacts\sanity\${Name}_${t}_allure.html"
    }
}

$pairs = @($targets | ForEach-Object { "$_=$($runs[$_])" })
# Native stderr must not stop the script (Windows PowerShell turns it into an error); it is kept and shown instead.
$ErrorActionPreference = 'Continue'
$err = "artifacts\sanity\${Name}_report_error.txt"
python Tools\Sanity\sanity_report.py $Name @pairs 2> $err
if ((Test-Path $err) -and (Get-Item $err).Length -gt 0) { Write-Warning "Report script error:"; Get-Content $err | Out-Host }
else { Remove-Item $err -ErrorAction SilentlyContinue }
