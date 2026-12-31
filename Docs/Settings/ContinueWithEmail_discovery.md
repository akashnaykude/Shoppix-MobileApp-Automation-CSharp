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

Speed audit (cwe_ios3): Facebook registration 92 s (web login + email code), password rules 62 s, two server cases 48 s, Facebook
login 43 s, delete 42 s, email login 33 s. Applied (not yet verified, blocked): iOS keyboard closed once per form instead of per
field, password rules typed into one field with the keyboard open (iOS validates live), no 3 s wait for the closed form,
shorter fixed waits in the iOS Facebook flow, one confirmation screenshot instead of three. Expected iOS ~6.5-7 min; the 5 min
budget needs either dropping the extra Facebook re-login check (~43 s) or a second device.
