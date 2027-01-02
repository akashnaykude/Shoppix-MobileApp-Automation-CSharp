<#
.SYNOPSIS
  Pre-flight of a regression / long run: finds the data and setup problems that broke the A-Z run of 31/12/2026 -
  01/01/2027 before any test starts (no app is opened). -Fix repairs the safe ones.

.DESCRIPTION
  Checks (each line OK / WARN / FIX):
    1. Stage DB reachable (SQL firewall: -Fix runs Tools\Azure\whitelist_ip.ps1).
    2. The per-target login accounts are not linked to Facebook (a Facebook app that logs in at once linked
       akashtesting@test.com; Settings then hides "Continue with Facebook"). -Fix: the user's unlink statement.
    3. No Continue with email swap left half way (artifacts\state\fb_email_swap.json).
    4. The passive scan inboxes have no backlog of old "Passive Testing" mails (fx4_L_passive: 7 min were not enough).
       -Fix: passive_tool.py clean-mails --apply (Trash).
    5. ATS hours (Mon-Fri 9:00-21:00 IST): ATS-dependent tests are only verifiable inside them.
    6. The local device is connected (adb) and artifacts\ is below 7 GB.

.EXAMPLE
  .\Tools\Regression\preflight.ps1          # report only
  .\Tools\Regression\preflight.ps1 -Fix     # repair the safe ones
#>
param([switch]$Fix, [string]$Device = 'OZ4L75ORKZ5DH6ZL')
$ErrorActionPreference = 'Continue'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
$env:PYTHONIOENCODING = 'utf-8'
$envFile = @{}
Get-Content .env | Where-Object { $_ -match '^\s*[A-Za-z0-9_]+=' } | ForEach-Object { $k, $v = $_.Split('=', 2); $envFile[$k.Trim()] = $v.Trim().Trim('"') }
$problems = 0
function Say($state, $text) { if ($state -ne 'OK') { $script:problems++ }; Write-Host ("{0,-5} {1}" -f $state, $text) }

function Sql([string]$query, [switch]$Update) {
    $a = @('-S', $envFile.STAGE_DB_SERVER, '-d', 'stage-shoppix-p-db', '-U', $envFile.PROFILE_DB_USER, '-P', $envFile.PROFILE_DB_PASSWORD, '-W', '-h', '-1', '-s', '|', '-Q', "SET NOCOUNT ON; $query")
    if ($Update) { $a = @('-I') + $a }
    & sqlcmd @a 2>&1
}

# 1. DB
$probe = Sql "SELECT 1"
if ("$probe" -match 'not allowed|firewall') {
    if ($Fix) { & .\Tools\Azure\whitelist_ip.ps1 | Out-Host; $probe = Sql "SELECT 1" }
}
if ("$probe".Trim() -eq '1') { Say OK 'Stage Profile DB reachable' } else { Say WARN "Stage Profile DB not reachable: $probe" }

# 2. Facebook links of the login accounts
$logins = @($envFile.SHOPPIX_LOGIN_EMAIL, $envFile.SHOPPIX_LOGIN_EMAIL__STAGE_IOS_BROWSERSTACK, $envFile.SHOPPIX_LOGIN_EMAIL__STAGE_ANDROID_BROWSERSTACK) | Where-Object { $_ }
foreach ($email in $logins) {
    $id = (Sql "SELECT CAST(Id AS varchar(36)) FROM AppUser WHERE Email='$email' AND FaceBookId IS NOT NULL AND AccountStatus <> 1" | Where-Object { $_ -match '^[0-9A-F-]{36}$' } | Select-Object -First 1)
    if (-not $id) { Say OK "$email is not linked to Facebook"; continue }
    if ($Fix) {
        Sql "UPDATE AppUser SET FacebookEmail=NULL, FaceBookId=NULL WHERE Id='$id'" -Update | Out-Null
        Say FIX "$email ($id) was linked to Facebook: unlinked (user's statement)"
    }
    else { Say WARN "$email ($id) is linked to Facebook: Settings hides 'Continue with Facebook' (-Fix unlinks)" }
}

# 3. Continue with email swap
if (Test-Path artifacts\state\fb_email_swap.json) { Say WARN "A Continue with email swap is pending (artifacts\state\fb_email_swap.json): the next Facebook run restores it" }
else { Say OK 'No Continue with email swap pending' }

# 4. Passive scan inbox backlog
$inboxes = Get-ChildItem artifacts\state\passive_accounts.*.json | ForEach-Object {
    $j = Get-Content $_.FullName -Raw | ConvertFrom-Json; if ($j.ScanInbox) { $j.ScanInbox.email } elseif ($j.scanInbox) { $j.scanInbox.email } } | Sort-Object -Unique
foreach ($inbox in $inboxes) {
    $args2 = @('Tools\Passive\passive_tool.py', 'clean-mails', '--inbox', $inbox, '--older-than', '60')
    if ($Fix) { $args2 += '--apply' }
    $r = $null
    try { $r = (& python @args2 2>&1 | Select-Object -Last 1) | ConvertFrom-Json } catch { $r = $null }
    if (-not $r) { Say WARN "$inbox could not be read (IMAP)"; continue }
    if ($r.oldMails -le 3) { Say OK "$inbox has $($r.oldMails) old 'Passive Testing' mails" }
    elseif ($Fix) { Say FIX "$inbox had $($r.oldMails) old 'Passive Testing' mails: moved to Trash" }
    else { Say WARN "$inbox has $($r.oldMails) old 'Passive Testing' mails: this run's mails will be scanned late (-Fix moves them to Trash)" }
}

# 5. ATS hours
$ist = [TimeZoneInfo]::ConvertTimeBySystemTimeZoneId([DateTime]::UtcNow, 'India Standard Time')
$inAts = $ist.DayOfWeek -notin 'Saturday', 'Sunday' -and $ist.Hour -ge 9 -and $ist.Hour -lt 21
if ($inAts) { Say OK ("ATS is running now ({0:ddd HH:mm} IST, until 21:00)" -f $ist) }
else { Say WARN ("ATS is off now ({0:ddd HH:mm} IST): passive approval, email forward and the email challenge card are not verifiable; run them Mon-Fri 9:00-21:00" -f $ist) }

# 6. Device and disk
if ((adb devices 2>$null) -match "^$Device\s+device") {
    Say OK "Local device $Device connected"
    if ((adb -s $Device shell pm list packages -d 2>$null) -match 'com\.facebook\.katana') {
        if ($Fix) { adb -s $Device shell pm enable com.facebook.katana 2>$null | Out-Null; Say FIX 'The Facebook app was left disabled: enabled again' }
        else { Say WARN 'The Facebook app is disabled (a killed run?): -Fix enables it' }
    }
}
else { Say WARN "Local device $Device is not connected (adb devices)" }
$gb = [math]::Round(((Get-ChildItem artifacts -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum / 1GB), 1)
if ($gb -lt 7) { Say OK "artifacts\ is $gb GB" } else { Say WARN "artifacts\ is $gb GB: run .\Tools\Cleanup\clean_artifacts.ps1 (dry run) and ask the user" }

Write-Host ''
Write-Host $(if ($problems -eq 0) { 'Pre-flight: all OK' } else { "Pre-flight: $problems item(s) to look at" })
