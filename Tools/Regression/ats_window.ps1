<#
.SYNOPSIS
  Runs the ATS-dependent checks of a regression inside the ATS hours (Mon-Fri 9:00-21:00 IST): Passive (approval),
  the forwarded e-receipt in History and the Weekly challenge email card, one platform after the other (they share
  accounts), records them as run <RunId>, then builds the final report and mails it.
.EXAMPLE
  .\Tools\Regression\ats_window.ps1 -RunId rr_ats -At '2027-01-01 09:05' -Runs 'rg1231,rr1231,rr2,rr3' -ReportDir ..\Reports\01-Jan-2027\Regression
#>
param(
    [Parameter(Mandatory)][string]$RunId,
    [Parameter(Mandatory)][datetime]$At,
    [Parameter(Mandatory)][string]$Runs,
    [Parameter(Mandatory)][string]$ReportDir
)
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
$root = "artifacts\regression\$RunId"
New-Item -ItemType Directory -Force $root | Out-Null
while ((Get-Date) -lt $At) { Start-Sleep 30 }
# Never run next to a regression lane (same accounts, same Redmi): wait until every run_lane.ps1 has ended.
while (Get-CimInstance Win32_Process -Filter "Name='powershell.exe' OR Name='pwsh.exe'" | Where-Object { $_.CommandLine -like '*run_lane.ps1*' }) {
    Start-Sleep 60
}

$jobs = @(
    @{ lane = 'L'; chunk = 'passive'; f = '(TestCategory=passive)&TestCategory!=ios' },
    @{ lane = 'L'; chunk = 'receipts'; f = '(FullyQualifiedName~EmailForward_AReceiptPDF)&TestCategory!=ios' },
    @{ lane = 'L'; chunk = 'home_wc'; f = '(FullyQualifiedName~EmailReceipt_TheFirstApproved)&TestCategory!=ios' },
    @{ lane = 'I'; chunk = 'passive'; f = '(TestCategory=passive)&TestCategory!=android&TestCategory!=local_only' },
    @{ lane = 'I'; chunk = 'receipts'; f = '(FullyQualifiedName~EmailForward_AReceiptPDF)&TestCategory!=android&TestCategory!=local_only' },
    @{ lane = 'I'; chunk = 'home_wc'; f = '(FullyQualifiedName~EmailReceipt_TheFirstApproved)&TestCategory!=android&TestCategory!=local_only' },
    @{ lane = 'B'; chunk = 'receipts'; f = '(FullyQualifiedName~EmailForward_AReceiptPDF)&TestCategory!=ios&TestCategory!=local_only' },
    @{ lane = 'B'; chunk = 'home_wc'; f = '(FullyQualifiedName~EmailReceipt_TheFirstApproved)&TestCategory!=ios&TestCategory!=local_only' }
)
foreach ($j in $jobs) {
    $name = "${RunId}_$($j.lane)_$($j.chunk)"
    $start = Get-Date
    if ($j.lane -eq 'L') {
        & .\Tools\Local\run_local.ps1 -Filter $j.f -Name $name -BuildDir artifacts\build_rr_L -SkipBuild -NoReport -Device OZ4L75ORKZ5DH6ZL *> "$root\$name.console.txt"
    }
    else {
        $plat = if ($j.lane -eq 'I') { 'ios' } else { 'android' }
        & .\Tools\BrowserStack\run_bs.ps1 -Filter $j.f -Name $name -Platform $plat -BuildDir "artifacts\build_rr_$($j.lane)" -SkipBuild -NoReport *> "$root\$name.console.txt"
    }
    $end = Get-Date
    @{ lane = $j.lane; chunk = $j.chunk; name = $name; filter = $j.f; groups = ''; start = $start.ToString('s'); end = $end.ToString('s')
       minutes = [math]::Round(($end - $start).TotalMinutes, 1); waitedMin = 0; timedOut = $false; exit = 0 } |
        ConvertTo-Json -Compress | Add-Content "$root\chunks.jsonl" -Encoding UTF8
}
foreach ($l in 'L', 'I', 'B') { "{""lane"":""$l"",""note"":""DONE""}" | Set-Content "$root\lane_$l.json" -Encoding UTF8 }

$all = ($Runs -split ',') + $RunId
python Tools\Regression\final_report.py $ReportDir @all
python Tools\Regression\status.py $RunId | Out-Null
$stamp = Get-Date -Format 'dd-MMM-yyyy'
$html = (Resolve-Path "$ReportDir\Regression_A-Z_${stamp}_Report.html").Path
$pdf = $html -replace '\.html$', '.pdf'
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($edge) { & $edge --headless --disable-gpu --no-pdf-header-footer "--print-to-pdf=$pdf" $html | Out-Null; Start-Sleep 5 }
& .\Tools\Mail\send_mail.ps1 -Subject "Shoppix A-Z regression - ATS window checks done ($(Get-Date -Format 'HH:mm')) + updated final report" `
    -HtmlFile "$root\status.html" -Attach $pdf, $html, "$ReportDir\Regression_A-Z_${stamp}_results.csv"
