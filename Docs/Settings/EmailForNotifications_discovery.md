# Settings > Email for notifications / Connect with Facebook - discovery notes

Status: superseded by `ContinueWithEmail_discovery.md` (30/12/2026): Continue with email and Email for notifications are
automated there. The notes below are the first discovery (18/12/2026).

## What the option is (user, 18/12/2026)

- "Email for notifications" shows in Settings only when the Shoppix account has 2 or more emails connected, e.g. an
  account created with email and then connected to Facebook (or Apple).
- Only one test Facebook account exists (credentials in `.env`: `FB_EMAIL`, `FB_PASSWORD`). A Facebook account can be
  linked to one Shoppix account at a time, so a test that connects it must delete that Shoppix account at the end to
  free Facebook for the next run.

## Seen so far (Android 14.0.0 (1797496376))

- Email-only account (1 email): Settings shows Change email, Change password, Connect with Facebook, Deactivate my
  account, Delete account. No "Email for notifications" row (Android BrowserStack and local).
- Android BrowserStack: Connect with Facebook opens m.facebook.com in a Chrome custom tab. After email + password +
  "Log in", Facebook shows "Complete a challenge to verify you're a human" (FunCaptcha). Every BrowserStack session is
  a new device, so Facebook connect cannot be automated there. Run these tests on Android local only, where the
  Facebook app (com.facebook.katana) is logged in.
- Android local (Redmi, Facebook app logged in): Connect with Facebook on a new account, while the Facebook account is
  already linked to another Shoppix account, shows the popup "This account is already linked to a Shoppix account. For
  further info please contact Shoppix support" with OK. OK returns to Settings; "Connect with Facebook" is still shown.
- Settings has no "Disconnect Facebook" option. The only way to free Facebook from the app is to delete the linked
  Shoppix account.

## Observed once (not confirmed, user report 18/12/2026)

- Android: after signing up with email and connecting Facebook, "Connect with Facebook" is still shown in Settings
  (expected: hidden once connected). Retest after a successful connect.

## Accounts made during discovery (stage, delete when done)

- `akashshoppix+efn12180830@gmail.com` (Android BrowserStack probe, not connected)
- `akashshoppix+efl12181153@gmail.com` (Android local probe, not connected)
- Passwords: `artifacts\discovery\efn\account.txt`, `artifacts\discovery\efl\account.txt` (gitignored).

## Next

1. The user frees the Facebook account (unlinks it from the Shoppix account it is linked to).
2. Discovery on Android local with a new account: connect, Settings after connect, the Email for notifications
   screen (emails listed, selection, save, Back, validations), relaunch persistence, then delete the account.
3. Test list with the user, then feature/steps/pages, Android local run + speed audit.
