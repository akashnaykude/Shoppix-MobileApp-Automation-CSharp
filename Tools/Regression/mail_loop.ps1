<#
.SYNOPSIS
  Mails the regression status (Tools\Regression\status.py) every -EveryMinutes and once more when every lane is done.
.EXAMPLE
  .\Tools\Regression\mail_loop.ps1 -RunId rg1231
#>
param([Parameter(Mandatory)][string]$RunId, [int]$EveryMinutes = 120)
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
$root = "artifacts\regression\$RunId"
$next = (Get-Date).AddMinutes($EveryMinutes)
while ($true) {
    Start-Sleep 60
    $s = python Tools\Regression\status.py $RunId | Select-Object -Last 1 | ConvertFrom-Json
    if ($s.all_done) {
        & .\Tools\Mail\send_mail.ps1 -Subject "Shoppix A-Z regression $RunId - all lanes finished (auto status)" -HtmlFile "$root\status.html" -Attach "$root\results.csv"
        break
    }
    if ((Get-Date) -ge $next) {
        & .\Tools\Mail\send_mail.ps1 -Subject "Shoppix A-Z regression $RunId - status $(Get-Date -Format 'HH:mm') ($($s.tests) tests done, $($s.failed) failed)" -HtmlFile "$root\status.html" -Attach "$root\results.csv"
        $next = (Get-Date).AddMinutes($EveryMinutes)
    }
}
