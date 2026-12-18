# After a test run (called by Tools\Local\run_local.ps1 and Tools\BrowserStack\run_bs.ps1): builds the run's Allure single-file
# HTML, notes where the run's results are (artifacts\runs\<Name>.meta.json) and publishes the shareable report (PDF with
# screenshots, Teams message, HTML, Allure) to <repo parent>\Reports\Shoppix Test Reports (Tools\Reports\test_report.py).
# Usage (by hand, e.g. for an older run): .\Tools\Reports\publish_run.ps1 -Name set_and1 -Platform android -ResultsDir bin\Debug\net10.0\allure-results
param(
    [Parameter(Mandatory = $true)][string]$Name,
    [ValidateSet('android', 'ios', 'android_bs')][string]$Platform = 'android',
    [string]$ResultsDir = 'bin\Debug\net10.0\allure-results'
)
$ErrorActionPreference = 'Continue'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
$allureHtml = "artifacts\runs\${Name}_allure.html"
if ((Get-Command allure -ErrorAction SilentlyContinue) -and (Test-Path $ResultsDir)) {
    $out = "artifacts\runs\${Name}_allure"
    allure generate $ResultsDir -o $out --clean --single-file | Out-Null
    if (Test-Path "$out\index.html") { Move-Item "$out\index.html" $allureHtml -Force; Remove-Item $out -Recurse -Force }
}
@{ platform = $Platform; allure_results = (Resolve-Path $ResultsDir -ErrorAction SilentlyContinue).Path; allure_html = $allureHtml } |
    ConvertTo-Json | Set-Content -Encoding utf8 "artifacts\runs\$Name.meta.json"
python Tools\Reports\test_report.py $Name "$Platform=$Name" 2>&1 | ForEach-Object { "$_" }
