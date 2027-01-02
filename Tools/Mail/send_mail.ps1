<#
.SYNOPSIS
  Sends a status mail to the user through the classic Outlook profile on this machine (COM, Windows SSO, no password).

.EXAMPLE
  .\Tools\Mail\send_mail.ps1 -Subject "Regression started" -Body "Lanes: ..."
  .\Tools\Mail\send_mail.ps1 -Subject "Regression status" -HtmlFile artifacts\regression\reg1\status.html -Attach a.csv
#>
param(
    [Parameter(Mandatory)] [string] $Subject,
    [string] $Body = "",
    [string] $HtmlFile = "",
    [string[]] $Attach = @(),
    [string] $To = "akash.naykude@wp.numerator.com",
    [string] $From = "akash.naykude@wp.numerator.com"
)
$ErrorActionPreference = 'Stop'

function Get-Outlook {
    try { return [Runtime.InteropServices.Marshal]::GetActiveObject('Outlook.Application') } catch { }
    if (Get-Process OUTLOOK -ErrorAction SilentlyContinue) {
        try { $o = New-Object -ComObject Outlook.Application; if ($o.Session.Accounts.Count -gt 0) { return $o } } catch { }
    }
    $exe = (Get-ItemProperty 'Registry::HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\OUTLOOK.EXE').'(default)'
    Start-Process $exe -ArgumentList '/profile "Outlook"' | Out-Null
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep 3
        try { return [Runtime.InteropServices.Marshal]::GetActiveObject('Outlook.Application') } catch { }
        try { $o = New-Object -ComObject Outlook.Application; if ($o.Session.Accounts.Count -gt 0) { return $o } } catch { }
    }
    throw "Classic Outlook did not start (profile of $From needed)."
}

$ol = Get-Outlook
$account = $ol.Session.Accounts | Where-Object { $_.SmtpAddress -eq $From } | Select-Object -First 1
$mail = $ol.CreateItem(0)
$mail.To = $To
$mail.Subject = $Subject
if ($HtmlFile) { $mail.HTMLBody = [IO.File]::ReadAllText((Resolve-Path $HtmlFile), [Text.Encoding]::UTF8) }
else { $mail.Body = $Body }
foreach ($f in $Attach) { if (Test-Path $f) { [void]$mail.Attachments.Add((Resolve-Path $f).Path) } }
if ($account) { $mail.SendUsingAccount = $account }
$mail.Send()
$ol.Session.SendAndReceive($false)
$outbox = $ol.Session.GetDefaultFolder(4)
for ($i = 0; $i -lt 30 -and $outbox.Items.Count -gt 0; $i++) { Start-Sleep 2 }
if ($outbox.Items.Count -gt 0) { Write-Warning "$($outbox.Items.Count) mail(s) still in the Outlook Outbox." }
Write-Host "Mail sent to $To : $Subject"
