# Passive (inbox connection) - discovery

Sunday 20/12/2026. Android local: Redmi OZ4L75ORKZ5DH6ZL, Shoppix 14.0.0 (1797582205). iOS BrowserStack: iPhone 17 / iOS
26, Shoppix 13.0.0 (261209114313). Android BrowserStack: Samsung Galaxy S23 / Android 13, 14.0.0 (1797496376) and
(1797582205, uploaded as bs://081f18ca3a7f9a7d3691d9de07a3ef47afd1f52b). Evidence: `artifacts\discovery\pa\` (Android
local), `pi\` (iOS), `pb\` (Android BrowserStack), DB deletes in `artifacts\discovery\pv\db_deletes.log`.

## Who sees passive

Passive is switched on per account (Statsig); a new account does not have it by default (user).

| Account | Android local | iOS BrowserStack | Android BrowserStack |
|---|---|---|---|
| akashtesting@test.com | banner shown | - | no banner after the first login; shown after an app relaunch |
| passive@test.com | - | banner shown | no banner after the first login; shown after an app relaunch |

Statsig gate `Inbox_Connection` (StatsigUser = AppUserId + appVersion 14.0.0; checked with the APK's client key on
`/v1/initialize`): TRUE for both accounts (rule 100%, country does not matter). **Android BrowserStack cause found
(20/12/2026 19:13):** after the first login on a new install (every BrowserStack session) Android Home has no passive
banner; after the app is closed and opened again (terminateApp + activateApp) the banner shows (S23, passive@test.com,
`artifacts\discovery\pe\e01_home` vs `e03_relaunch`). The local Redmi keeps its install, so it always showed the banner.
The tests relaunch the app once when the banner is missing and log it. Entry points: Home banner "Inbox connection receipt submission" / "You can
now add your account here" (Android `passiveLayout`, iOS Button "Passive receipt submission"), Menu > Tutorials > How-To >
"Passive " (the tutorial; also checked by the Menu feature).

## Screens

| Screen | Texts / parts | Notes |
|---|---|---|
| Landing "Connect your inbox" | text, Gmail, Outlook/Hotmail, Yahoo, "Can't connect? Forward to <word-word>@staging.shoppix.me", Info (i) | With inboxes: "All accounts" list on top |
| Info = tutorial | "Link your email account", "Unlock even more tokens!", Steps 1-6, "Earn 30 tokens for every receipt scanned." | Same as Tutorials > Passive |
| Gmail: "Turn on Google 2-Step verification" | Password > Verification code > Gmail, shield note, "View Google step-by-step guide", "Set up 2-step verification", "Already enabled!" | Guide: Google help "Turn on 2-Step Verification" in-app; Set up: Google sign-in in-app |
| "Create an app password" (Gmail) | 3 steps, "View Google step-by-step guide", "Generate Gmail app password", "I have my app password!" | Guide: "Sign in with app passwords"; Generate: Google sign-in |
| "Create an app password" (Yahoo) | 3 steps (Yahoo texts), "View Yahoo step-by-step guide", "Generate Yahoo app password", "I have my app password!" | No 2-Step screen for Yahoo; Generate: "Sign in to Yahoo" |
| Form "Connect your Gmail" / "Connect your Yahoo Mail" (Android) / "Connect your Yahoo" (iOS) | Email address; after a valid, free address: App password + "Your regular ... password won't work here" | The email field locks once the app password field shows |
| Connecting | Android "Inbox connected!" + "Scanning in N seconds"; iOS "Connecting your inboxâ€¦" | then "Scanning your inboxâ€¦" (Yahoo takes longer) |
| Scan result | inbox header; "N Receipts found" + list (subject, sender, date), "Deselect all"/"Select all", Decline, Submit; or "We haven't found any receipts to scan yet. Check back later." | Android also "Can't find your email? Forward to ..." |
| Account screen | "<Provider> account selected", inbox chip with a dropdown of all inboxes, "Scan now", "Last scanned: ...", "Disconnect inbox" | Scan now once per 5 min ("Try again in N minutes") |
| Disconnect confirm | "Are you sure?" "Your inbox connection for this <Provider> account will be disconnected." Cancel / Disconnect | |
| Decline confirm | "Are you sure?" "This receipt will be declined and won't be scanned for rewards." Cancel / Decline | |
| Outlook | Android "Continue with Microsoft" / "Connect with microsoft"; iOS "Continue with Outlook" / "Connect with Outlook" | Android: Chrome custom tab; iOS: prompt "Shoppix Wants to Use login.microsoftonline.com", then login.live.com |

## Rules seen

- **2+1**: Gmail disabled after 2 Gmail: "Limit reached. You can connect up to 2 Gmail accounts." 3 connected: Android
  "Limit reached. You can connect up to 3 accounts in total."; iOS "You've reached the 3-account limit. Disconnect an
  account to connect another." (+ the Gmail line). All providers disabled (Android: `enabled=false` on the row, iOS
  Button enabled=false).
- A **disconnected** inbox stays listed ("This account is disconnected") and does not count: the providers are enabled
  again (Android adds "Connect an existing account on this device, or disconnect an account to add a new one."). Tapping
  it reconnects (email filled in; iOS "Reconnect your Yahoo"). There is no Remove in the app: the user's DB delete is.
- **Connections are per device** (AppUserEmailConnection.DeviceId). A new install (every BrowserStack session) lists the
  inboxes as "ðŸ“± Connected on other device. Connect here" -> sheet "Connect on this device" -> app password -> connected
  here. A disconnected inbox of another device is not listed on a new device.
- **One inbox, one Shoppix account**: an inbox of another account is refused ("This email is already connected to another
  account"; iOS title "We couldn't verify this email", Android "Something went wrong"), also when it is only disconnected
  there. Own inbox again: Android "This email is already connected on this device".
- Form checks: empty email (iOS "Add the Gmail address you want to connect before continuing.", Android button disabled),
  "abc" (iOS "Please enter a valid email address.", Android "Enter valid email address"), other provider (iOS "Please use a
  supported Gmail address (gmail.com, googlemail.com)." / "...Yahoo address (yahoo.com, ymail.com, rocketmail.com).";
  Android: accepted, see defects), empty app password (iOS "Please enter your app password.", Android button disabled),
  wrong app password ("Something went wrong" / "Invalid email or password.").
- **Scan**: only mails matching UserInboxFilters (sender + subject start) are listed: from akash.naykude@wp.numerator.com
  with "Passive Testing..." (shop Amazon). A mail with another subject is not listed and not logged. The scan lists
  every matching mail not handled yet (also older ones); all selected at first.
- Submit: iOS "1 email(s) submitted." / "All receipts submitted successfully.", Android "1 receipt submitted
  successfully."; Decline: iOS "1 email(s) declined.". Scan log: AppScanned -> AppSubmitted / UserDeclined.
- **Approval** (17/12, ATS on): PassiveSubmissionEmail StatusId 2 -> 4 within ~10-30 s, Receipt APPROVED, one token
  transaction "Receipt Approved" / shop / +30 (no separate +5 time bonus; 11/12 it was 25 + 5). Same receipt again:
  ReasonId 14 (no new receipt). On Sunday 20/12 the submissions stayed at StatusId 2 (ATS off).
- Other stores (open): a Tesco PDF and a Morrisons PDF with the whitelisted subject were listed and submitted on 20/12
  (akashtesting / passive@test.com); their result shows when ATS runs (Monday). A Morrisons receipt was approved on 17/12.

## Outlook

Needs Microsoft sign-in with the Authenticator approval of the mailbox (sazia7866quadri@outlook.com: password, then
"approve request NNNNN on your Microsoft Authenticator app"): not automatable. Automated: the screen, that the sign-in
opens, and that closing it connects nothing. Options for a full test: an outlook.com test mailbox without
Authenticator (password + email code to a mailbox we can read), or a manual approval during a run.

## Defects (user decisions 20/12/2026)

| ID | Platform | What |
|---|---|---|
| PV-01 | Android | The Gmail form accepts a Yahoo address and the Yahoo form a Gmail address (go on to the app password); iOS refuses both. A connected Yahoo in the Gmail form shows "Provider does not match the existing connection" |

By design (user), not defects: iOS "We couldn't connect this mailbox / ... (MSALErrorDomain error -50005.)" after closing
the Microsoft sign-in; Android scan list dates "12/20/26" (MM/dd/yy).

Defect PV-02 (Android, reproduced in every new install 20/12/2026: probe pe, runs pv_abs1-9): the passive banner is
missing after the first login on a new install and shows after an app relaunch.

**Android BrowserStack (S23) specifics handled by the steps:** the WebView of the Google/Yahoo pages is left out of the
source (only Back + title: treated as the web page); the providers and the scan list go below the fold (swipe; the
"N Receipts found" header is compared with the whole list); taps during a sheet/scroll animation do nothing (retry once
when the screen did not change; "Connect on this device" by element click); BrowserStack ends a session after ~90 s
without a command, so the 5-min "Scan now" cooldown wait pings the driver; Yahoo "Generate" opens a page titled
"Create an app password" (local: "Sign in to Yahoo").

Seen, to confirm with the user: iOS "Last scanned: Few second ago" (Android "Few seconds ago"); Android button "Connect with
microsoft" (lower case); iOS hides "Can't find your email? Forward to" on the scan result after a connection (shown on the
account screen); Android "Last scanned" kept 4:50 PM after a later Scan now listed a new mail.

## Test data

`artifacts\state\passive_accounts.<RUN_PROFILE>.json` (gitignored): Account, ScanInbox (stays connected, gets the test
mails), Gmail + Yahoo (connected and removed by the tests), TakenGmail (an inbox of another Shoppix account, only typed
into the form), Outlook. Android local: akashtesting@test.com with akashshoppix@gmail.com, akashnaykude207@gmail.com,
mayank19goyal37@yahoo.com. iOS BrowserStack: passive@test.com with theabnstuff@gmail.com, akashnaykude143@gmail.com,
shoppix.testuser5@yahoo.com. Tools: `Tools\Passive\send_passive_email.ps1` (Outlook desktop of akash.naykude@wp.numerator.com,
COM), `Tools\Passive\passive_tool.py` (accounts / remove / submissions / scanlog / inbox / transactions).
DB cleanup run during discovery (only the user's own test accounts): rows of theabnstuff, 207, testuser5, sazia
(akash.naykude@wp.numerator.com) and 143 (wc@test.com).
