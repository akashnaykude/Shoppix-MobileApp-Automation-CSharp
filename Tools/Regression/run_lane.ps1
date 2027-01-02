<#
.SYNOPSIS
  One platform lane of the A-Z regression: runs every feature chunk of the lane, one after another, through
  run_local.ps1 / run_bs.ps1 (-SkipBuild -NoReport) and takes the next chunk whose shared accounts are free.

.DESCRIPTION
  Lanes: L = Android local (Redmi), I = iOS BrowserStack, J = a second iOS BrowserStack lane, B = Android BrowserStack. Lanes run in parallel; a chunk that
  needs an account another lane is using waits (the lane takes another chunk meanwhile). Two lanes of one platform (I + J,
  or L + a second Android phone with -Device / -Port) share one chunk list: each chunk runs once, on the lane that claims it
  first (artifacts\regression\<RunId>\claim_*). DM = the platform's My Profile account, locked per platform (DM_L / DM_I /
  DM_B) so two lanes never change it at once. Account groups (from
  artifacts\state\*.json and .env, 31/12/2026):
    A   akashtesting@test.com (Android local login account, Online, local Passive / challenge, iOS rewards History, Surveys Old)
    A2  akashtesting2@test.com (iOS BrowserStack login account: auth, settings, menu; .env SHOPPIX_LOGIN_EMAIL__STAGE_IOS_BROWSERSTACK)
    A3  akashtesting3@test.com (Android BrowserStack login account; .env SHOPPIX_LOGIN_EMAIL__STAGE_ANDROID_BROWSERSTACK)
    P   passive@test.com (BS passive, Android BS rewards, local notification cards)
    R   rewards@test.com (Empty rewards account of all targets)
    W   akash.naykude@wp.numerator.com (Receipts of all targets, Android BS challenge) + the shared empty receipts account
    WC  wc@test.com (iOS challenge + iOS rewards)
    S   akashshoppix@gmail.com (local rewards account; Continue with email swaps its email)
    T   Tivian 5465 + the surveys fresh account
    PI  passive test inboxes (shared by all targets)
    NE  notifications empty account shared by iOS / Android BS
    F1  Facebook account 1 (Android local + iOS BrowserStack; 30 min between runs)
  Every chunk writes one line to artifacts\regression\<RunId>\chunks.jsonl; Tools\Regression\status.py reads them.

.EXAMPLE
  .\Tools\Regression\run_lane.ps1 -Lane L -RunId rg1231 -BuildDir artifacts\build_rg_L
#>
param(
    [Parameter(Mandatory)][ValidateSet('L', 'I', 'J', 'B')][string]$Lane,
    [Parameter(Mandatory)][string]$RunId,
    [Parameter(Mandatory)][string]$BuildDir,
    # Only these chunk ids (comma separated), e.g. for a rerun of failed chunks.
    [string]$Only = '',
    [int]$MaxChunkMinutes = 150,
    # Run name prefix (rg_<lane>_<chunk>); a rerun uses another one (e.g. rr) so the first run's logs stay.
    [string]$Prefix = 'rg',
    # Only these tests: JSON {"L": {"auth": ["TestMethodName", ...], ...}, "I": {...}} (a rerun of failed tests).
    [string]$TestsFile = '',
    # At the end, rerun once the failed tests (not known defects; not the chained chunks online / passive / surveys / sanity)
    # as <Prefix>rf_<lane>_<chunk>: a flaky or data-timing failure is told apart from a real one without a manual rerun.
    [switch]$RerunFailed,
    # Lane L only: the Android phone. A second Android phone (e.g. the emulator: -Device emulator-5554 -Port 4725) runs as
    # "Android ka dusra phone" and shares lane L's chunk list (files use the lane id L2).
    [string]$Device = 'OZ4L75ORKZ5DH6ZL',
    [int]$Port = 0
)
$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
$root = "artifacts\regression\$RunId"
$locks = "artifacts\regression\locks"
New-Item -ItemType Directory -Force $root, $locks | Out-Null

$featureNs = 'Shoppix.MobileApp.Automation.Features'
function Fqn([string[]]$classes) { '(' + (($classes | ForEach-Object { "FullyQualifiedName~$featureNs.$_." }) -join '|') + ')' }

# id, filter, groups per lane (L / I / B). Order = preferred order per lane (ATS-dependent features first: ATS runs
# Mon-Fri 9:00-21:00 IST).
$all = @{
    auth            = @{ f = Fqn 'WelcomeScreenFeature', 'RegistrationFlowWithWaitingListEnabledFeature', 'RegistrationScreenFeature', 'LoginScreenFeature', 'ForgotPasswordScreenFeature'; L = 'A'; I = 'A2'; B = 'A3' }
    # Waiting list / registration tests that never log in (a -TestsFile rerun): no shared account.
    waitlist        = @{ f = Fqn 'RegistrationFlowWithWaitingListEnabledFeature', 'RegistrationScreenFeature'; L = '-'; I = '-'; B = '-' }
    settings        = @{ f = '(TestCategory=settings&TestCategory!=continue_with_email)'; L = 'A'; I = 'A2'; B = 'A3' }
    cwe             = @{ f = '(TestCategory=continue_with_email)'; L = 'F1,S'; I = 'F1,S'; B = 'F2' }
    menu            = @{ f = '(TestCategory=menu)'; L = 'A'; I = 'A2'; B = 'A3' }
    your_details    = @{ f = '(TestCategory=your_details)'; L = 'DM'; I = 'DM'; B = 'DM' }
    household       = @{ f = '(TestCategory=household)'; L = 'DM'; I = 'DM'; B = 'DM' }
    employment      = @{ f = '(TestCategory=employment)'; L = 'DM'; I = 'DM'; B = 'DM' }
    pets            = @{ f = '(TestCategory=pets)'; L = 'DM'; I = 'DM'; B = 'DM' }
    shopping        = @{ f = '(TestCategory=shopping_details)'; L = 'DM'; I = 'DM'; B = 'DM' }
    myprofile       = @{ f = Fqn 'Demographics.MyProfileFeature'; L = 'DM'; I = 'DM'; B = 'DM' }
    update_reminder = @{ f = '(TestCategory=user_trigger)'; L = 'DM'; I = 'DM'; B = 'DM' }
    home_wc         = @{ f = '(TestCategory=home|TestCategory=weekly_challenge)'; L = 'A'; I = 'WC'; B = 'W' }
    notifications   = @{ f = '(TestCategory=notifications)'; L = 'P'; I = 'NE'; B = 'NE' }
    online          = @{ f = '(TestCategory=online)'; L = 'A'; I = 'A'; B = 'A' }
    passive         = @{ f = '(TestCategory=passive)'; L = 'A,PI'; I = 'P,PI'; B = 'P,PI' }
    receipts        = @{ f = '(TestCategory=receipts)'; L = 'W'; I = 'W'; B = 'W' }
    rewards         = @{ f = '(TestCategory=rewards)'; L = 'S,R'; I = 'WC,R,A'; B = 'P,R' }
    surveys         = @{ f = '(TestCategory=surveys)'; L = 'T,A'; I = 'T,A'; B = 'T,A3' }
    sanity          = @{ f = '(TestCategory=sanity)'; L = 'A,S,T,R'; I = 'A,WC,P,T,R'; B = 'A,P,T,W,R' }
}
# ATS-dependent chunks first, then the longest (times of run rg1231) so two lanes of one platform end close together.
$order = @{
    L = 'passive', 'receipts', 'home_wc', 'settings', 'rewards', 'household', 'auth', 'employment', 'online', 'your_details', 'notifications', 'menu', 'myprofile', 'pets', 'surveys', 'update_reminder', 'shopping', 'cwe', 'sanity'
    I = 'receipts', 'home_wc', 'passive', 'household', 'employment', 'auth', 'rewards', 'your_details', 'notifications', 'myprofile', 'settings', 'menu', 'pets', 'update_reminder', 'shopping', 'online', 'cwe', 'surveys', 'sanity'
    B = 'your_details', 'household', 'employment', 'pets', 'shopping', 'myprofile', 'update_reminder', 'notifications', 'passive', 'receipts', 'home_wc', 'rewards', 'auth', 'settings', 'menu', 'online', 'surveys', 'cwe', 'sanity'
}
# Platform-only scenarios of the other platform are N/A (Menu / Demographics / Notifications steps do not skip by tag).
$platformFilter = @{ L = '&TestCategory!=ios'; I = '&TestCategory!=android&TestCategory!=local_only'; B = '&TestCategory!=ios&TestCategory!=local_only' }
$cooldownMin = @{ F1 = 30; F2 = 30 }
# J = a second iOS BrowserStack lane (Android BrowserStack held, user 01/01/2027): same accounts / filters as I.
$cfg = if ($Lane -eq 'J') { 'I' } else { $Lane }
$LaneId = if ($Lane -eq 'L' -and $Device -ne 'OZ4L75ORKZ5DH6ZL') { 'L2' } else { $Lane }
# The emulator has no real camera and no Facebook app: camera / Facebook chunks stay on the real phone.
$phoneOnly = 'receipts', 'home_wc', 'cwe', 'sanity'

$pending = [System.Collections.Generic.List[string]]::new()
$tests = $null
if ($TestsFile) {
    $tf = Get-Content $TestsFile -Raw | ConvertFrom-Json
    $tests = if ($tf.$Lane) { $tf.$Lane } else { $tf.$cfg }
    if (-not $Only) { $Only = ($tests.PSObject.Properties.Name) -join ',' }
}
$wanted = if ($Only) { $Only -split ',' } else { $order[$cfg] }
foreach ($c in $wanted) { if ($LaneId -ne 'L2' -or $c.Trim() -notin $phoneOnly) { $pending.Add($c.Trim()) } }

# Account groups of a chunk on this platform. DM (the platform's My Profile account) is locked per platform, so two lanes of
# one platform never change the same My Profile account at once; '-' = no shared account.
function Groups([string]$chunk) {
    @($all[$chunk][$cfg] -split ',' | ForEach-Object { if ($_ -eq 'DM') { "DM_$cfg" } else { $_ } } | Where-Object { $_ -and $_ -ne '-' })
}

function Lane-State($current, $note) {
    @{ lane = $LaneId; pid = $PID; current = $current; note = $note; pending = @($pending); at = (Get-Date -Format s) } |
        ConvertTo-Json -Compress | Set-Content "$root\lane_$LaneId.json" -Encoding UTF8
}

# Lanes of one platform (I + J, L + L2) share one chunk list: a chunk is run by the lane that claims it first.
function Try-Acquire([string[]]$groups, [string]$who, [string]$chunk) {
    $m = [Threading.Mutex]::new($false, 'Global\ShoppixRegressionLocks')
    [void]$m.WaitOne()
    try {
        $claim = "$root\claim_${Prefix}_${cfg}_$chunk"
        if (Test-Path $claim) {
            $by = (Get-Content $claim -Raw).Trim()
            if ($by -ne $LaneId) { return 'CLAIMED' }
        }
        foreach ($g in $groups) {
            if ($g -eq 'DM') { continue }
            $mine = "$locks\$g.wait.$LaneId"
            if (-not (Test-Path $mine)) { @{ pid = $PID; at = (Get-Date).ToString('o'); groups = ($groups -join ',') } | ConvertTo-Json -Compress | Set-Content $mine -Encoding UTF8 }
        }
        foreach ($g in $groups) {
            if ($g -eq 'DM') { continue }  # per-target account, no sharing
            $f = "$locks\$g.lock"
            if (Test-Path $f) {
                $owner = Get-Content $f -Raw | ConvertFrom-Json
                if (Get-Process -Id $owner.pid -ErrorAction SilentlyContinue) { return "$g busy ($($owner.who))" }
                Remove-Item $f -Force  # stale: its lane died
            }
            if ($cooldownMin.ContainsKey($g) -and (Test-Path "$locks\$g.last")) {
                $last = [datetime](Get-Content "$locks\$g.last" -Raw).Trim()
                $free = $last.AddMinutes($cooldownMin[$g])
                if ((Get-Date) -lt $free) { return "$g cooldown until $($free.ToString('HH:mm'))" }
            }
        }
        # Fair queue: a free group goes to the lane that has waited longest for it (run rg1231: Android BS took the login
        # account for 4 chunks in a row while iOS waited ~1.5 h). Wait files of lanes that died are ignored.
        foreach ($g in $groups) {
            if ($g -eq 'DM') { continue }
            $mine = "$locks\$g.wait.$LaneId"
            $myAt = [datetime]((Get-Content $mine -Raw | ConvertFrom-Json).at)
            foreach ($w in Get-ChildItem "$locks\$g.wait.*" -ErrorAction SilentlyContinue) {
                if ($w.FullName -eq (Resolve-Path $mine).Path) { continue }
                $o = Get-Content $w.FullName -Raw | ConvertFrom-Json
                if (-not (Get-Process -Id $o.pid -ErrorAction SilentlyContinue)) { Remove-Item $w.FullName -Force; continue }
                # Only a waiter that could start now counts: one still blocked by another busy group would only stall
                # this lane (run rr1231: Android BS waited for the login account and held up Notifications / Receipts).
                if (-not $o.groups) { continue }
                $blocked = $false
                foreach ($og in ($o.groups -split ',')) {
                    if ($og -eq 'DM' -or $og -eq $g) { continue }
                    $lf = "$locks\$og.lock"
                    if (Test-Path $lf) {
                        $lo = Get-Content $lf -Raw | ConvertFrom-Json
                        if (Get-Process -Id $lo.pid -ErrorAction SilentlyContinue) { $blocked = $true; break }
                    }
                }
                if ($blocked) { continue }
                if ([datetime]$o.at -lt $myAt) { return "$g queued behind lane $($w.Name.Split('.')[-1])" }
            }
        }
        foreach ($g in $groups) {
            if ($g -eq 'DM') { continue }
            @{ pid = $PID; who = $who; at = (Get-Date -Format s) } | ConvertTo-Json -Compress | Set-Content "$locks\$g.lock" -Encoding UTF8
        }
        $LaneId | Set-Content $claim -Encoding UTF8
        # Running now: this lane no longer queues for anything.
        Remove-Item "$locks\*.wait.$LaneId" -Force -ErrorAction SilentlyContinue
        return ''
    }
    finally { $m.ReleaseMutex(); $m.Dispose() }
}

function Release([string[]]$groups) {
    foreach ($g in $groups) {
        if ($g -eq 'DM') { continue }
        Remove-Item "$locks\$g.lock" -Force -ErrorAction SilentlyContinue
        if ($cooldownMin.ContainsKey($g)) { (Get-Date -Format s) | Set-Content "$locks\$g.last" -Encoding UTF8 }
    }
}

function Stop-Tree([int]$id) {
    Get-CimInstance Win32_Process -Filter "ParentProcessId=$id" | ForEach-Object { Stop-Tree $_.ProcessId }
    Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
}

function Failed-Tests([string]$trx) {
    if (-not (Test-Path $trx)) { return @() }
    [xml]$x = Get-Content $trx -Raw
    $kd = @{}
    foreach ($ut in $x.TestRun.TestDefinitions.UnitTest) {
        $cats = @($ut.TestCategory.TestCategoryItem | ForEach-Object { $_.TestCategory })
        $kd[$ut.id] = [bool]($cats | Where-Object { $_ -like '*known_defect*' })
    }
    @($x.TestRun.Results.UnitTestResult | Where-Object { $_.outcome -eq 'Failed' -and -not $kd[$_.testId] -and $_.testName -notmatch 'KnownDefect' } |
        ForEach-Object { ($_.testName -split '\(')[0] })
}

$laneStart = Get-Date
$waitSince = @{}
$ran = [System.Collections.Generic.List[object]]::new()
$rounds = if ($RerunFailed) { 2 } else { 1 }
for ($round = 1; $round -le $rounds; $round++) {
if ($round -eq 2) {
    $retry = [ordered]@{}
    foreach ($r in $ran) {
        if ($r.chunk -in 'online', 'passive', 'surveys', 'sanity') { continue }
        $failed = Failed-Tests "artifacts\runs\$($r.name).trx"
        if ($failed.Count -gt 0) { $retry[$r.chunk] = $failed }
    }
    if ($retry.Count -eq 0) { break }
    $tests = [pscustomobject]$retry
    foreach ($c in $retry.Keys) { $pending.Add($c) }
    $Prefix = "${Prefix}rf"
}
while ($pending.Count -gt 0) {
    $picked = $null; $why = @()
    foreach ($c in @($pending)) {
        $busy = Try-Acquire (Groups $c) "$LaneId/$c" $c
        if ($busy -eq 'CLAIMED') { [void]$pending.Remove($c); continue }  # the other lane of this platform runs it
        if (-not $busy) { $picked = $c; break }
        $why += "$c : $busy"
        if (-not $waitSince.ContainsKey($c)) { $waitSince[$c] = Get-Date }
    }
    if (-not $picked) {
        if ($pending.Count -eq 0) { break }
        Lane-State $null ("waiting: " + ($why -join ' | '))
        Start-Sleep 30
        continue
    }
    $groups = Groups $picked
    $name = "${Prefix}_${LaneId}_${picked}"
    $filter = $all[$picked].f + $platformFilter[$cfg]
    if ($tests -and $tests.$picked) {
        $filter = '(' + ((@($tests.$picked) | ForEach-Object { if ($_ -like 'cat:*') { "TestCategory=$($_.Substring(4))" } else { "FullyQualifiedName~.$_" } }) -join '|') + ')' + $platformFilter[$cfg]
    }
    $console = "$root\$name.console.txt"
    Lane-State $picked "running $filter"
    $start = Get-Date
    $script = if ($Lane -eq 'L') {
        "& .\Tools\Local\run_local.ps1 -Filter '$filter' -Name $name -BuildDir $BuildDir -SkipBuild -NoReport -Device $Device" + $(if ($Port -gt 0) { " -Port $Port" } else { '' })
    }
    else {
        $plat = if ($cfg -eq 'I') { 'ios' } else { 'android' }
        "& .\Tools\BrowserStack\run_bs.ps1 -Filter '$filter' -Name $name -Platform $plat -BuildDir $BuildDir -SkipBuild -NoReport"
    }
    $timedOut = $false; $exit = -1
    try {
        $p = Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command', $script `
            -RedirectStandardOutput $console -RedirectStandardError "$console.err" -WindowStyle Hidden -PassThru
        if (-not $p.WaitForExit($MaxChunkMinutes * 60 * 1000)) {
            $timedOut = $true
            Stop-Tree $p.Id
            if ($Lane -eq 'L') {
                # PS 5.1 + ErrorActionPreference Stop turns adb's stderr into an error: never let it end the lane.
                foreach ($a in @('shell settings put system accelerometer_rotation 0', 'shell settings put system user_rotation 0', 'shell pm enable com.facebook.katana')) {
                    try { cmd /c "adb -s $Device $a >nul 2>&1" } catch { }
                }
            }
        }
        else { $exit = $p.ExitCode }
    }
    finally {
        $end = Get-Date
        Release $groups
        $waited = if ($waitSince.ContainsKey($picked)) { [math]::Round(($start - $waitSince[$picked]).TotalMinutes, 1) } else { 0 }
        @{ lane = $LaneId; chunk = $picked; name = $name; filter = $filter; groups = ($groups -join ',')
           start = $start.ToString('s'); end = $end.ToString('s'); minutes = [math]::Round(($end - $start).TotalMinutes, 1)
           waitedMin = $waited; timedOut = $timedOut; exit = $exit } |
            ConvertTo-Json -Compress | Add-Content "$root\chunks.jsonl" -Encoding UTF8
        [void]$pending.Remove($picked)
        $ran.Add(@{ chunk = $picked; name = $name })
    }
}
}Lane-State $null "DONE in $([math]::Round(((Get-Date) - $laneStart).TotalMinutes, 1)) min"
