# Settings > Continue with email (Facebook-only account) and Email for notifications - discovery

Builds: Android 14.0.0 (1798614205) (Redmi OZ4L75ORKZ5DH6ZL, BrowserStack `bs://1ecfc63854c66dde92104088735a619469a33608`),
iOS 13.1.0 (261224124644) (`bs://6727229de8c36ce61c56864499a99a5c82e83404`). Discovery 30/12/2026, probes `artifacts\discovery\cwe`
(Android local), `cwi` (iOS BrowserStack), `cwa` (Android BrowserStack).

Feature: `Features\Settings.feature` Rule `@continue_with_email` (2 chained scenarios + `@ignore` known defects rule), steps
`Steps\SettingsSteps.ContinueWithEmail.cs`, pages `Src\Pages\ContinueWithEmailPage*.cs`, `EmailForNotificationsPage*.cs`,
`FacebookAuthPage.cs`, `FacebookSignUpPage.cs`, DB/verify helper `Src\Support\FacebookAccount.cs`.
Run: `.\Tools\Local\run_local.ps1 -Filter 'TestCategory=continue_with_email&TestCategory!=known_defects' -Name <run>`;
iOS `.\Tools\BrowserStack\run_bs.ps1 -Filter '<same>' -Name <run>`.

## Test data (agreed with the user 30/12/2026)

- Only one test Facebook account (`FB_EMAIL` / `FB_PASSWORD` in `.env`, = `akashshoppix@gmail.com`). One Facebook account can be
  linked to one Shoppix account only; deleting the Shoppix account (anonymised `Android_<id>` / `Apple_<id>`, AccountStatus 1)
  frees it. Approved unlink statement: `UPDATE AppUser SET FacebookEmail=NULL, FaceBookId=NULL WHERE Id='<id>'` (stage-shoppix-p-db).
  On 30/12/2026 it was linked to akashtesting@test.com (C338F8EA...) and was unlinked with it.
- A Facebook registration takes the Facebook email as the Shoppix login email (Android: locked in the waiting list form; iOS:
  no email field). The Android local rewards account 5134FA26... has the same email, so the registration is refused ("This email is
  already registered" / iOS "That email is already in use by another Shoppix user"). Option A (approved): for the test the
  rewards account gets `akashshoppix+fbswap@gmail.com` and gets its email back once the Facebook account is deleted
  (`FacebookAccount.FreeFacebookEmail` / `Restore`, state in `artifacts\state\fb_email_swap.json`, restored by every later run).
- Option B (approved, tried): a normal email account with FaceBookId / FacebookEmail set in the DB does NOT show "Continue with
  email": Settings rows follow the login session (Facebook login vs email login), not the DB. So B cannot replace a real
  Facebook login.
- The verify email link is confirmed without a browser: the link leads to `stage-shoppix.azurewebsites.net/verifyemail?token=...`,
  whose page posts the token to `POST https://staging-api.shoppixapp.com/api/shoppixpublic/me/valid_email` (header
  `authorization: <token>`, `X-API-Version: v12.0.0`, `CountryCode: gb`) -> 204. `python Tools\Settings\verify_email.py --to <email>`.

## Facebook login per target

- Android local: the Facebook app (com.facebook.katana). It may ask "Log into your Meta Account" (password), then "Verify with
  Google / Try another way" -> Email -> security code from Gmail ("NNNNNNNN is your security code"), "Session expired - OK",
  Google autofill lists and "Save password to Google?" (always NOT NOW). All handled by `FacebookAuthPage`.
- iOS BrowserStack: alert "Shoppix Wants to Use limited.facebook.com" -> Continue -> Safari login form -> passkey sheet (close) ->
  "Something went wrong" OK -> "Try another way" -> Email -> code from Gmail -> "Continue as Akash". No captcha seen.
- Android BrowserStack: m.facebook.com in a Chrome tab; the first attempt reached the passkey / email-code choice, the second
  attempt got "Complete a challenge to verify you're a human" (FunCaptcha): not automatable. Android BrowserStack is optional.
- 31/12/2026 Android BrowserStack, 3 more tries (all FunCaptcha right after the credentials, never solved):
  - cwe_abs1: Galaxy S23, Chrome tab (the Chrome flow is now automated in `FacebookAuthPage.ChromeStep`).
  - cwe_abs4: Galaxy S22 with the Facebook app installed (`BS_DEVICE`, `BS_OS_VERSION`, `BS_OTHER_APPS` = the Redmi's
    Facebook 591 APK, 32-bit only, uploaded as bs://7aad3381e3a987523a91f34a48cae47be3c5b541): Shoppix still opened the Chrome
    tab (BrowserStack instruments other apps, so the Facebook SDK does not use them, most likely).
  - cwe_abs5: Galaxy S23 through a BrowserStackLocal --force-local tunnel (`BS_LOCAL`, office IP): still the challenge, so it
    is the fresh browser / device and the many logins of the day, not the cloud IP.
  Next try: after a long pause (next day), first Facebook login of the day (user, 31/12/2026: Android BrowserStack first,
  the other platforms after it). Command (default Galaxy S23, Chrome flow, no tunnel / other apps):
  `.\Tools\BrowserStack\run_bs.ps1 -Filter 'TestCategory=continue_with_email&TestCategory!=known_defects' -Name cwe_abs6 -Platform android -App bs://1ecfc63854c66dde92104088735a619469a33608`
  On a captcha: stop, no retry the same morning. The Chrome flow after the login form (passkey sheet, Try another way, email
  code) is written from the cwa screens but not run yet: check the first run's screenshots.
  - cwe_abs6 (31/12/2026 16:22 IST, ~6 h pause): no captcha, but Facebook's "Allow the use of cookies by Facebook on this
    browser?" sheet covered the filled form and swallowed the "Log in" tap (timeout 150 s). Fixed in `ChromeStep`: tap
    "Decline optional cookies" (else "Allow all cookies"), then tap "Log in" again while the form still shows (max 2).
  - cwe_abs7 (16:27 IST, the rerun with the fix): "Confirm you are human" reCAPTCHA Enterprise right after the login. Stopped,
    not solved. Next: next morning, first Facebook login of the day, Android BrowserStack before the other platforms.
  - 31/12/2026 second test Facebook account FB2 (made on a phone number, email theabnstuff@gmail.com added and confirmed):
    cwe_abs8-10, 3 Chrome logins, no captcha. Facebook gives Shoppix no email for it: the waiting list Email field is empty and
    editable, so `FacebookSignUpPage` types `FB2_EMAIL` (keyboard closed by `WaitingListPage.EnterEmail`). cwe_abs10: Scenario 1
    passed (2.9 min, every validation); Scenario 2 passed connect, verify and Email for notifications, then Login with Facebook
    ("Continue as") showed "Sorry - Incorrect email. Please try again." (seen once, from the session video at 11:58 UTC; the
    account was deleted by the cleanup).
  - cwe_abs11 (12:13 UTC, phone number already removed from the Facebook account by the user): same result, reproduced a
    2nd time: Facebook consent lists "Email address", Shoppix still gets no email (waiting list Email empty), Scenario 1
    passed (3.0 min), Scenario 2 "Incorrect email" on Login with Facebook. Evidence
    `artifacts\screenshots\cwe_abs8_fb2_consent_email.png`, `cwe_abs8_fb2_waitlist_email_empty.png`,
    `cwe_abs10_fb2_login_incorrect_email.png`, `cwe_abs11_fb2_login_incorrect_email.png`. Not raised: the user thinks it is the
    Facebook account setup (the email was "Only me" until ~18:00 IST 31/12/2026, then made public).
  - cwe_abs12 (18:06 IST, after the email was made public): FunCaptcha "Complete a challenge to verify you're a human" on FB2
    (5th login in ~1 h, right after the account's contact/visibility changes). Stopped. Next: first login of the next morning
    with FB2; check whether the waiting list Email now comes filled from Facebook.
- **30/12/2026 ~21:45 IST: after ~15 Facebook logins in one evening (local + BrowserStack), the Facebook app showed "Akash, change
  your password to keep your account secure - Meta took steps to protect your account because someone may have hacked it".
  Not touched (user's decision). No more Facebook logins until the user has looked at it.**
- 31/12/2026: the user changed `FB_PASSWORD` and allows the assistant to change it again when Facebook asks (update `.env`, tell
  the user). After the change: Android Facebook app showed "Continue as Akash Shoppix" (password typed by `FacebookAuthPage`);
  iOS Safari showed "Save your login info to Facebook?" (Not now), and the next BrowserStack session got a Google reCAPTCHA
  "Confirm that you are human" (cwe_ios6): reported as blocked, never solved.

## Screens

Settings of a Facebook-only account (Facebook session):
- Android: "Connect with email", "Deactivate my account", "Delete account" (no Change email / Change password / Facebook).
- iOS: "Continue with email", "Continue with Apple", "Deactivate my account", red "Delete account" (rows not in the XCUITest
  tree; hidden legacy table "Connect with Email", "Change to Apple login", ...; rows tapped by position 182 + 61.5 pt each).

Continue with email:
- Android: title "Continue with email"; Email / "Enter your email address", Password / "Enter your password", Confirm password /
  "Confirm your password", two eye toggles, Done. Errors after Done: "Please enter a valid email address", "Please enter a valid
  password" (also for a password with the email's local part), "Passwords do not match". Server: "Oops!" "User with such email
  already exists" (email with a verified Shoppix email), "Temporary email domains are not allowed", success "Email Connected" /
  "Your email has been connected successfully." + OK -> Settings. A second connect: "User already has an account with shoppix".
- iOS: title "Continue with Email"; "Email:", "Create password:", "Confirm password:", "Show password" toggles, Continue disabled
  while a field is empty. Live errors: "That's not a valid email address", "Your password must consist of at least 8 characters,
  ... Your user name must not be part of your password.", "Your password and confirm password are different" (when the confirm
  field ends editing). Server errors in an alert "Thank you for your interest in Shoppix." + message, OK closes the form.
  Success: back on Settings, no message. The keyboard return key submits the form: close it with the toolbar Done.
- DB: connect -> TemporaryEmail = new email; verify -> Email = ShoppixEmail = new email, TemporaryEmail NULL.
- Back discards the typed values. Login with the new email + password works already before verification (Android).

Email for notifications (after verification; Android after a Home pull-to-refresh):
- Title + heading "Email for notifications", "Please choose your email of preference to receive our email notifications and
  redeem your vouchers", one radio row per email (new email first, selected), Continue.
- Confirm: Android "Please confirm <email> as your email notification option." Cancel / OK; iOS "Please confirm" /
  "<email> as your email notifications option" No / Yes. OK/Yes -> Settings, AppUser.Email = the chosen email. Cancel/No stays.
  Back discards an unsaved choice. iOS shows the selection only as the radio colour (read from a screenshot).
- Settings with an email login: Change email, Change password, Email for notifications, Deactivate, Delete. With a Facebook
  login: Email for notifications, Deactivate, Delete (iOS: Continue with Apple first).
- Delete with a Facebook login: no password; "verify your account details" Continue re-checks Facebook, then the usual pages.

## Defect candidates (retested 31/12/2026; 1, 5 and 6 confirmed as defects by the user, raised in Azure, retest on the next build)

1. Android: Settings row "Connect with email" opens a screen titled "Continue with email" (user: the only defect, fix coming).
2. NOT a defect (user, 31/12/2026; retest cwe_and14-17): right after "Email Connected" Android Settings still offer "Connect with
   email"; after Home and back it is gone.
3. NOT a defect (user, 31/12/2026): Android "Email for notifications" shows after the verification once Home is pulled to refresh
   and Settings are opened again (retest cwe_and16: not on resume, not on Home and back, not 30 s later; Home refresh: shown).
4. NOT a defect (retest cwe_ios9 31/12/2026): after Home and back, iOS Settings row 2 opens Deactivate, so "Email for
   notifications" is not offered before the verification. The earlier observation came from Settings not yet reloaded. Like
   Android, iOS shows "Email for notifications" after the verification only once Home is refreshed (cwe_ios9).
5. iOS: a temporary email domain gets "This account is already linked to a Shoppix account. For further info please contact
   Shoppix support" instead of "Temporary email domains are not allowed". Reproduced 31/12/2026 (cwe_ios5) with two domains
   (mailinator.com, yopmail.com), temporary domain checked first (not after the registered-email case).
6. iOS: a password containing the email's local part is not flagged while typing (Android refuses it); reproduced cwe_ios5 and
   cwe_ios9. The iOS check is live (a valid password clears the message), and the server ACCEPTS it: cwe_ios9 connected the
   email with `akashshoppix+cwe1798694298908A1*` (`IosRefusesLocalPartPassword`). Defect candidate.
7. Seen once (DB swap only): an email that is the login Email of another, unverified account (ShoppixEmail NULL) was accepted
   ("Email Connected"); its verification then failed with HTTP 500. Not retested (needs one more Facebook account flow): not a
   defect until reproduced.

## Runs (30/12/2026)

| Run | Target | Result | Test time |
|---|---|---|---|
| cwe_and12 | Android local | 2/2 passed | 5.6 min (incl. ~40 s deleting an earlier run's leftover account; ~4.9 min without) |
| cwe_ios3 | iOS BrowserStack | 2/2 passed | 7.9 min |
| cwe_and13 | Android local (speed fixes) | blocked: Meta security prompt in the Facebook app | - |
| cwe_and14-16 (31/12) | Android local | retests of candidates 2 and 3 (Home and back, resume, 30 s, Home refresh) | - |
| cwe_and17 (31/12) | Android local | 2/2 passed | 4.9 min (budget 5) |
| cwe_ios4 (31/12) | iOS BrowserStack | failed: new "Save your login info to Facebook?" screen (Not now now handled) | - |
| cwe_ios5 (31/12) | iOS BrowserStack | scenario 1 failed: stale confirm message read by the password checks (fixed); candidates 5, 6 reproduced | - |
| cwe_ios6 (31/12) | iOS BrowserStack | Facebook reCAPTCHA "Confirm that you are human" right after cwe_ios5 | - |
| cwe_ios7 (31/12) | iOS BrowserStack | ~10 min later: login OK; tutorial shown after the notification alert (retry added) | - |
| cwe_ios8 (31/12) | iOS BrowserStack | right after cwe_ios7: reCAPTCHA | - |
| cwe_ios9 (31/12) | iOS BrowserStack | ~35 min later: scenario 1 passed; scenario 2 failed: iOS Settings also need a Home refresh after the verification (fixed) | 5.4 min for 1.6 scenarios |
| cwe_ios10 (31/12) | iOS BrowserStack | ~6 min later: reCAPTCHA. Rule: keep Facebook runs ~30 min apart, retry in a new session | - |
| cwe_ios11 (31/12) | iOS BrowserStack | ~27 min later, one credentials login per run (new order: Facebook re-login before the email login, delete from the email login): 2/2 passed | 7.5 min |
| cwe_and18 (31/12) | Android local | same design + speed fixes (iOS refresh straight after verify, one options read): 2/2 passed | 4.8 min (budget 5) |
| cwe_and19 (31/12) | Android local | after the second speed batch: 2/2 passed (+15 s: the app started logged in to another account) | 5.1 min (~4.8 without the logout) |
| cwe_ios12 (31/12) | iOS BrowserStack | second speed batch (fields in document order, field states / email rows from one page source, Facebook web loop looks in the source before finding): 2/2 passed | 6.6 min (was 7.5) |

Speed floor (31/12/2026, user target 3 min local / 3-5 min BrowserStack): the fixed flows alone (Facebook registration, Facebook
re-login, email login, delete) take ~2.4 min on Android and ~2.8 min on iOS, the rest are ~25 validations (server cases 4-7 s
each). On one device with one Facebook account the floor is ~4.5-4.8 min Android and ~6-6.5 min iOS without dropping checks; the
target needs the two scenarios in parallel on two devices with a second test Facebook account (not available).

Speed audit (cwe_ios3): Facebook registration 92 s (web login + email code), password rules 62 s, two server cases 48 s, Facebook
login 43 s, delete 42 s, email login 33 s. Applied (not yet verified, blocked): iOS keyboard closed once per form instead of per
field, password rules typed into one field with the keyboard open (iOS validates live), no 3 s wait for the closed form,
shorter fixed waits in the iOS Facebook flow, one confirmation screenshot instead of three. Expected iOS ~6.5-7 min; the 5 min
budget needs either dropping the extra Facebook re-login check (~43 s) or a second device.
