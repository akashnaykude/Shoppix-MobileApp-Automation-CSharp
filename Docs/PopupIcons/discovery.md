# Popup icon animations ("App should use animated popup icons") - discovery

Ticket: "App should use animated popup icons". Design: Figma page "-Other screens", section "Pop up icon animation"
(node 15621:41307): Error animation, Sucess animation, Receipt confirmation animation, Leave animation, Gift box
animation, Confirmation icon (Figma Motion, Lottie export 2-2.5 s at 60 fps). PNGs:
`python Tools\Figma\figma_read.py export --page "other screens"`.

Build: Android 14.0.0 (1798455111), Realme 7342ffa0 (Android 16), account akash.naykude@wp.numerator.com, 29/12/2026.

## In the app (APK)

- The common popup takes an icon type (enum, obfuscated `ZN0`) = Lottie in `res/raw` + a static fallback drawable:
  SUCCESS = `raw/sucess_animation` (`ic_dialog_success`), FAILURE = `raw/error_animation` (`failure`), WARNING =
  `raw/error_animation` (`ic_new_warning`), CONFIRMATION = `raw/confirmation_icon` (`ic_new_warning`), GIFT =
  `raw/gift_voucher` (`ic_voucher_card_dialog_icon`), LOGOUT = `raw/log_out` (`ic_leave`), RECEIPT = `raw/receipt`
  (`ic_receipt_icon`). The Lottie files match the Figma animations (same layer names, 2 s / 2.5 s, 60 fps).
- Uses found in the code (strings next to the call): SUCCESS - My Profile "... completed" dialogs, Forgot password,
  waiting list "Thank you for your interest", Survey completed; FAILURE - login, Forgot password, registration, receipt
  submit results, Passive Gmail/Yahoo connect; WARNING - "Connection Error"; LOGOUT - Sign Out, "Leave this survey?",
  "Something went wrong"; GIFT - redeem confirm; CONFIRMATION - "Your redemption was successful!"; RECEIPT - **no use**.
- How it was found: `aapt2 dump resources` (raw names) + androguard over the dex (`const` of the raw id / `sget-object`
  of the enum fields).

## Checked on the device (burst of screenshots of the icon, ~1.2 s apart; screenrecord is blocked on the Realme)

| # | Flow | Popup | Icon | Animated |
|---|---|---|---|---|
| 1 | Login > wrong password > Login | Sorry / Incorrect email or password entered | Error | yes, loops |
| 2 | Login offline > Login | Sorry / Sorry, something went wrong | Error | yes, loops |
| 3 | Settings > Sign Out | Sign Out / Are you sure you want to sign out? | Leave | yes, loops |
| 4 | My Profile > Your details > change > Back | Leave this survey? | Leave | yes, loops |
| 5 | My Profile > Your details > Done | Your details completed | Success | yes, loops |
| 6 | Settings > Settings > Change password > wrong old password | Incorrect password entered | Error | yes, loops |
| 7 | Rewards > Store > Amazon.co.uk > 5 > Redeem voucher | voucher will be emailed to ... Submit / Cancel | Gift box | yes, loops |
| 8 | Login > Forgot Password? > Send | If the email address you entered ... Go to login | Success | yes |
| 9 | Settings > Settings > Delete account > wrong password > Continue | Sorry / Incorrect password | **old static red triangle** | **no** (2x) |
| 10 | Settings > Settings > Deactivate my account > wrong password > Continue | Sorry / Incorrect password | **old static red triangle** | **no** (2x) |
| 11 | Receipt > Gallery > pick > Finish > Yes > questions > Next | Thanks for your receipt! | static 3D green tick | **no** (Receipt confirmation never used) |
| 12 | Welcome > register with email > waiting list form > Continue (new email) | Thank you for your interest in Shoppix! | Success | yes, loops |
| 13 | Same form with an already registered email | Oops / This email is already registered | Error | yes, loops |
| 14 | My Profile > Shopping details > Done | Shopping details completed | Success | yes |
| 15 | My Profile > Pets > Next ... Done | Pets completed | Success | yes |
| 16 | My Profile > Employment > Next ... Done | Employment completed | Success | yes |
| 17 | My Profile > Household > Next ... Done | Household completed | Success | yes |
| 18 | Home passive banner > Gmail > Already enabled > I have my app password > inbox of another account > Connect inbox | Something went wrong / This email is already connected to another account | Error | yes, loops |
| 19 | App start with no internet | Connection Error / Please check your internet connection and try again. | Error | yes, loops |
| 20 | Redeem > Submit with an unconfirmed email | Almost! / Please confirm the email address ... | Error | yes, loops |
| 21 | Redeem > Submit with an incomplete profile (rewards@test.com) | Complete your profile to redeem your voucher / View profile / Cancel | Confirmation | yes, loops |
| 22 | Survey > complete > Survey completed! | Survey completed! / Scratch now / Continue | Success | yes (Surveys run 28/12, same build, `artifacts\discovery\sv\popframes2`); not re-run 29/12: all four Tivian surveys were in use |

No icon popup (out of scope): Household "You have N people ... is that correct?" (no icon), redeem success (in-screen
illustration, no popup), receipt uploaded after coming back online (no popup), offline My Profile Done / Rewards (no
popup; inline "Network error" on Rewards). Receipt confirmation animation: in the APK but not used by any screen.

Test data made 29/12/2026: one £5 Amazon redeem on akashshoppix@gmail.com; +3,200 tokens on
akashshoppix+rc_empty1797677350987@gmail.com (redeem stopped by its unconfirmed email); waiting list entry
akashshoppix+wlpi1798543091@gmail.com; receipts Tesco-2026-533 and ASDA-2026-571 on akash.naykude@wp.numerator.com.

Open question for the user/design: Figma animations play once (2-2.5 s); the app loops them for as long as the popup
is open.

## Decisions (user, 29/12/2026)

- Deactivate my account > wrong password: old static icon. 29/12/2026 called a defect; **30/12/2026 the user decided it
  is NOT a defect** (it uses another symbol, the ticket does not apply).
- Delete account > wrong password and "Thanks for your receipt!": **not defects** - the ticket does not apply to them
  (they use other symbols).
- Rows 1-8: working as expected.

## Next: iOS BrowserStack (user, 29/12/2026: run the same 22 checks on 30/12/2026)

- Build: `bs://6727229de8c36ce61c56864499a99a5c82e83404` = "Shoppix iOS Annimation", 13.1.0 (261224124644), uploaded
  29/12/2026 11:29 UTC.
- Same 22 flows and the same accounts (iOS BrowserStack accounts from `artifacts\state\*.stage.ios.browserstack.json`;
  rewards / receipts / passive accounts of the iOS profile). Animation check = several screenshots of the popup icon
  over ~5 s (Appium screenshots; every command is a BrowserStack round trip). iOS uploads use the gallery (BrowserStack
  media), the phone stands upright (no camera snap). Offline popups: BrowserStack network API (no-network / reset).
- Report in the same 22-row list (English, Flow + Status Fine / Not fine); rows 20-22 are not in the ticket (not
  defects, user 30/12/2026), check iOS
  separately.

## iOS BrowserStack results (29/12/2026)

Build 13.1.0 (261224124644) `bs://6727229de8c36ce61c56864499a99a5c82e83404`, iPhone 17 / iOS 26, 3 parallel disco.py
probes (pa / pb / pc, `BS_REDUCE_MOTION=false`), ~25 min. Evidence: `artifacts\discovery\pa|pb|pc\` (`*b_N.png` bursts,
`*_strip.png`). Accounts: wc@test.com (Rewards), rewards@test.com (Empty), Unconfirmed rewards account, demographics
account, passive@test.com.

| # | Flow | iOS result | Status |
|---|---|---|---|
| 1 | Login wrong password | Sorry, Error animation | Fine |
| 2 | Login offline | Sorry / "Please try again when you're back online", Error animation | Fine |
| 3 | App start offline | full screen "You are offline" (Get snapping / Retry), no popup | Not in scope on iOS |
| 4 | Change password, wrong old password | "Something went wrong / Incorrect password entered", Error animation | Fine |
| 5 | Waiting list, registered email | "Thank you for your interest in Shoppix. / Appuser email already exists", Error animation | Fine |
| 6 | Redeem with unconfirmed email | "Almost!" popup has **no icon** (2x) | Not fine |
| 7 | Passive Gmail, inbox of another account | "We couldn't verify this email", **static** blue warning image `passive_warning_alert` (2x) | Not fine |
| 8 | Forgot password > Send | "Check your email", **static** envelope icon (2x) | Not fine |
| 9 | Waiting list, new email | Success animation | Fine |
| 10-14 | Your details / Household / Employment / Pets / Shopping details completed | Success animation | Fine |
| 15 | Survey completed | not run: iOS Surveys on hold, all Tivian surveys in use | Not verified |
| 16 | Sign out | Leave animation | Fine |
| 17 | Leave this survey? | Leave animation | Fine |
| 18 | Redeem confirm | Gift box animation | Fine |
| 19 | Complete your profile to redeem | Confirmation animation | Fine |
| 20 | Deactivate, wrong password | Sorry, Error animation (not in the ticket, user 30/12/2026) | Fine |
| 21 | Delete account, wrong password | Sorry, Error animation | Fine (not in ticket) |
| 22 | Thanks for your receipt! | not run (not in ticket, upload costs BS minutes) | Not verified |

Side effect: wc@test.com got "Too many failed login attempts. Profile is temporarily blocked" after 4 wrong passwords.
## Android retest on the new build (30/12/2026)

Build Android 14.0.0 (1798551092), Realme 7342ffa0 (Android 16). Tool: `python Tools\PopupIcons\popup_probe.py` (adb
only: dump / tapt / login / wizard / burst; it stops before any input while a phone call or the dialer is on screen).
Evidence: `artifacts\discovery\pr\rNN_<i>.png` (full screens of the burst, NN = row). Accounts: akash.naykude@wp.numerator.com
(logged out rows, upload), demographics account, akashshoppix@gmail.com (gift box, change password, deactivate),
rewards@test.com (confirmation, deactivate 2nd), receipts "Empty" unconfirmed account (Almost!, delete),
akashtesting@test.com (passive, survey 5480).

| # | Flow | Result | Status |
|---|---|---|---|
| 1 | Login wrong password | Sorry, Error animation | Fine |
| 2 | Login offline | Sorry / something went wrong, Error animation | Fine |
| 3 | App start offline | Connection Error, Error animation | Fine |
| 4 | Change password, wrong old password | Incorrect password entered, Error animation | Fine |
| 5 | Waiting list, registered email | Oops / already registered, Error animation | Fine |
| 6 | Redeem with unconfirmed email | Almost!, Error animation | Fine |
| 7 | Passive Gmail, inbox of another account | Something went wrong / already connected, Error animation | Fine |
| 8 | Forgot password > Send | Success animation | Fine |
| 9 | Waiting list, new email | Thank you for your interest, Success animation | Fine |
| 10-14 | Your details / Household / Employment / Pets / Shopping details completed | Success animation | Fine |
| 15 | Survey completed! (Tivian 5480) | Success animation | Fine |
| 16 | Sign Out | Leave animation | Fine |
| 17 | Leave this survey? | Leave animation | Fine |
| 18 | Redeem confirm | Gift box animation (cancelled) | Fine |
| 19 | Complete your profile to redeem | Confirmation animation | Fine |
| 20 | Deactivate my account, wrong password | Sorry, old static red triangle (2x: akashshoppix@gmail.com, rewards@test.com) | Not in the ticket - not a defect (user, 30/12/2026: uses another symbol) |
| 21 | Delete account, wrong password | Sorry, static red triangle | Not in the ticket (user, 29/12/2026) |
| 22 | Thanks for your receipt! | full screen, static green tick | Not in the ticket (user, 29/12/2026) |

Test data 30/12/2026: waiting list entry akashshoppix+wlpi1798610314@gmail.com; gallery receipt Tesco-2026-345 on
akash.naykude@wp.numerator.com; survey 5480 assigned to and completed by akashtesting@test.com; no voucher redeemed.