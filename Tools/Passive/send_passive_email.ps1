<#
.SYNOPSIS
  Sends receipt PDFs to a connected passive inbox from the whitelisted sender (Outlook desktop, COM).

.DESCRIPTION
  Passive (inbox connection) only scans mails that match a row of UserInboxFilters (stage-shoppix-rl-db). The test row
  is: sender akash.naykude@wp.numerator.com, subject starting with "Passive Testing", shop Amazon. This script sends
  through the classic Outlook profile of that account on this machine (no password: Windows SSO), so the From is the
  whitelisted address. One mail per file unless -OneMail.

.EXAMPLE
  .\Tools\Passive\send_passive_email.ps1 -To akashshoppix@gmail.com -File C:\...\Amazon-2026-146.pdf
  .\Tools\Passive\send_passive_email.ps1 -To a@gmail.com -File x.pdf -Subject "Passive Testing amazon 20 dec 2026 run1"
#>
param(
    [Parameter(Mandatory)] [string] $To,
    [Parameter(Mandatory)] [string[]] $File,
    [string] $Subject = "",
    [string] $Body = "Please find my receipt attached.",
    [string] $From = "akash.naykude@wp.numerator.com",
    [switch] $OneMail
)
$ErrorActionPreference = 'Stop'

function Get-Outlook {
    try { return [Runtime.InteropServices.Marshal]::GetActiveObject('Outlook.Application') } catch { }
    # A running Outlook is not always in the Running Object Table (run pv_abs1): New-Object attaches to it (or starts it).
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
    throw "Classic Outlook did not start (profile of $From needed: run OUTLOOK.EXE once and add the account)."
}

$files = $File | ForEach-Object { (Resolve-Path $_).Path }
$ol = Get-Outlook
$account = $ol.Session.Accounts | Where-Object { $_.SmtpAddress -eq $From } | Select-Object -First 1
if (-not $account) { throw "Outlook has no account $From" }
$groups = @()
# An if-expression unrolls the array, so the one-mail group is built by assignment (run 21/12/2026 sent 5 mails).
if ($OneMail) { $groups = @(, $files) } else { $groups = @($files | ForEach-Object { , @($_) }) }
$n = 0
foreach ($g in $groups) {
    $n++
    $mail = $ol.CreateItem(0)
    $mail.To = $To
    $stamp = Get-Date -Format 'dd MMM yyyy HH:mm:ss'
    $subj = if ($Subject) { if ($groups.Count -gt 1) { "$Subject ($n)" } else { $Subject } } `
            else { "Passive Testing $([IO.Path]::GetFileNameWithoutExtension($g[0])) $stamp" }
    $mail.Subject = $subj
    $mail.Body = $Body
    foreach ($f in $g) { [void]$mail.Attachments.Add($f) }
    $mail.SendUsingAccount = $account
    $mail.Send()
    [pscustomobject]@{ to = $To; from = $From; subject = $subj; files = ($g | ForEach-Object { Split-Path $_ -Leaf }) -join ','
                       sent = (Get-Date -Format s) } | ConvertTo-Json -Compress
}
# Push the outbox now and wait until it is empty (a modal Outlook dialog, e.g. "What's new", blocks sending).
$ol.Session.SendAndReceive($false)
$outbox = $ol.Session.GetDefaultFolder(4)
for ($i = 0; $i -lt 30 -and $outbox.Items.Count -gt 0; $i++) { Start-Sleep 2 }
if ($outbox.Items.Count -gt 0) {
    Write-Warning "$($outbox.Items.Count) mail(s) still in the Outlook Outbox: close any open Outlook dialog."
}
