# Shoppix MobileApp Automation (C#)

Android and iOS UI automation using C#, Appium, Reqnroll (BDD) and NUnit. This
is the C# port of the original Python (pytest + pytest-bdd) suite. Android runs
locally or on BrowserStack; iOS runs on BrowserStack App Automate.

## Stack
- .NET (targets `net10.0`) + Appium.WebDriver 5.x
- Reqnroll.NUnit (Gherkin / BDD) + NUnit 3
- POM-style page objects
- JSON-based run profiles and test data
- Allure reporting (`Allure.Reqnroll`)

## Folder layout
- `Features/`: Gherkin `.feature` files (plus Reqnroll-generated `.feature.cs`)
- `Steps/`: Reqnroll step bindings
- `Src/Core/`: config loader, driver factory, APK/activity resolvers
- `Src/Pages/`: page objects (`BasePage` holds shared waits/gestures); platform-specific locators live in `*.Ios.cs` / `*.Android.cs` subclasses resolved by `Src/Support/PageFactory.cs`
- `Src/Support/`: lifecycle hooks, shared session state, step helpers
- `Src/ManageShoppix/`: API client for the Manage Shoppix admin website (surveys; later vouchers, waiting list...)
- `Tools/ManageShoppix/`: console tool on top of that client (`Tools/manage-shoppix.ps1`)
- `Configs/Profiles/`: execution profiles
- `Data/Login/`: test data
- `artifacts/screenshots/`: failure screenshots + page source
- `allure-results/`: Allure output

## Feature execution order
`Features/FeatureExecutionOrder.cs` pins the end-to-end order the Python suite
enforced via `conftest.py`:
Welcome -> WaitingList (RegistrationFlowWithWaitingListEnabled) -> Registration -> Login
-> ForgotPassword -> Settings -> Hamburger menu -> My Profile (`Features/Demographics/DemographicsExecutionOrder.cs`:
My Profile, Your details, Household, Employment, Pets, Shopping details).

## Notes
- APK is resolved from the latest dated folder under:
  `C:/Users/akash.naykude/source/Shoppix android Build APKs`
- Expected APK filename: `Shoppix.apk`
- Real credentials must be provided via `.env` only (never commit real secrets).

## Local setup
1. Restore dependencies:
   `dotnet restore`
2. Create `.env` from `.env.example` and set at least:
   - `SHOPPIX_LOGIN_EMAIL`
   - `SHOPPIX_LOGIN_PASSWORD`
3. Start the Appium server on port 4723.
4. Connect an Android device via adb (USB debugging enabled); confirm with `adb devices`.
   On Xiaomi/MIUI devices also enable Developer options > "USB debugging (Security settings)" and
   "Install via USB"; without them taps/typing fail with `INJECT_EVENTS permission`.
5. The device is picked automatically from the `devices` list in `Configs/Profiles/stage.android.local.json`
   (Xiaomi Redmi 9A `OZ4L75ORKZ5DH6ZL` Android 10, and Realme GT 6T `7342ffa0` Android 16): the first listed one that
   `adb devices` shows as connected is used. With both connected, choose one with `$env:ANDROID_UDID="7342ffa0"`.
   For a new device, add its `udid` and `platformVersion` to that list.

## BrowserStack execution policy (IMPORTANT — default platform)

There is **no Mac machine available** for local iOS testing, so BrowserStack
exists primarily to cover **iOS**. Therefore:

- **"Run on BrowserStack" (unqualified) ALWAYS means iOS first.** Default to the
  `stage.ios.browserstack` profile and exclude Android-only scenarios:
  `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory!=android"`
- **Run Android on BrowserStack only when Android is explicitly requested.** Then
  use `stage.android.browserstack`:
  `$env:RUN_PROFILE="stage.android.browserstack"; dotnet test`

In short: BrowserStack = iOS unless the request explicitly says Android.

## Run commands
- Build:
  `dotnet build`
- List all discovered tests:
  `dotnet test --list-tests`
- Run the full suite:
  `dotnet test`
- Run only the Welcome feature:
  `dotnet test --filter "TestCategory=welcome"`
- Run a single scenario by name:
  `dotnet test --filter "Name=WelcomeScreenLoadsWithExpectedUIContent"`
- Run on BrowserStack with result + speed audit (iOS by default, `-Platform android` for Android):
  `.\Tools\BrowserStack\run_bs.ps1 -Filter "TestCategory=login" -Name ios_login1`
  (log in `artifacts\runs\<name>.log`; needs `BROWSERSTACK_USERNAME` / `BROWSERSTACK_ACCESS_KEY` in `.env`).
- Run on the local Android device (checks the device, starts and stops Appium, prints result + speed audit):
  `.\Tools\Local\run_local.ps1 -Filter "TestCategory=login" -Name and_login1` (`-Device <udid>` to pick a device).
  Rewards categories run in 2 passes, rewards account first, then `@empty_account` / `@unconfirmed_account` scenarios
  (fewer account switches, one result file and report); `-OnePass` turns it off. When the latest APK folder holds several
  APKs, the newest file is installed.
- Probe a screen step by step (page source + screenshot in `artifacts\discovery\<probe>\`):
  `python Tools/Discovery/disco.py p1 start stage.android.local`, then `src home`, `click acc Menu`, ..., `quit`.

Feature categories available for `--filter "TestCategory=..."`:
`welcome`, `waitlist_registration` (temporary email domains, ticket 225314: `temporary_email`), `registration`, `login`,
`forgotpassword`, `settings`, `menu`, `my_profile`
(per section: `your_details`, `household`, `employment`, `pets`, `shopping_details`), `sanity`.

## Sanity suite (quick app status after a new build)

`Features\Sanity\Sanity.feature` checks every main area in one flow (19 steps, S01-S19), at least one positive flow of
every automated feature: one new account is registered through the waiting list with the referral code SHOPTEST, goes
through Home (every part and its links), Rewards (introduction, Tokens history, welcome scratchcard), Weekly challenge,
a gallery receipt upload to History, a survey (Android; N/A on iOS), its notifications, all five My Profile sections,
Settings (Facebook / Apple options, Change email), Forgot password, Change password, Deactivate / Reactivate and is
deleted; then the rewards account logs in once for the menu (app version, How-To, Terms, Privacy) and a redeem, the
passive account opens the passive landing, the online account checks the Online tab and connects / disconnects Marks &
Spencer (Nulink), signs out and submits the waiting list. The survey and the notifications are sent in the background
while other screens are checked.

- Run: `.\Tools\Sanity\run_sanity.ps1` (Android local), `-Platform ios` (iOS BrowserStack), `-Platform both` (both in
  parallel), `-Platform android_bs` (optional, only on request: not after an Android local run).
- Report for the manager: `artifacts\sanity\<name>.md` (platform summary with app version and time vs budget, every
  area PASS / FAIL / BLOCKED, every step with its time, failures, and what the sanity does NOT check); Allure single-file
  HTML: `artifacts\sanity\<name>_<platform>_allure.html`.
- Shareable copies, one folder per platform (`SANITY_REPORTS_DIR` overrides the root):
  `<repo parent>\Reports\17-Dec-2026\Sanity\<Android-Local|iOS-BrowserStack|Android-BrowserStack>\` (a later run of the
  same day: `_2`) with `Sanity_<Platform>_17-Dec-2026_Report.pdf` (every step with its Gherkin steps and last screen; Teams previews it),
  `_Teams.txt` (message to paste in a Teams chat), `_Report.html` and `_Allure.html`. Every other run
  (`run_local.ps1` / `run_bs.ps1`) publishes the same way to `Reports\17-Dec-2026\Regression\<Platform>\<Feature>\` (`Tools\Reports`).
- Evidence: every sanity scenario (passed or failed) attaches its last screen to Allure; Android local also attaches a
  video per scenario (`SANITY_VIDEO=0` turns it off); BrowserStack attaches the link to its session video with the time
  each scenario starts in it (`Src\Support\ScenarioEvidence.cs`).
- Re-run only some steps after a fix: `-Filter 'TestCategory=sanity_new_user'` (S01-S13), `sanity_existing_user`
  (S14-S15) or `sanity_connected_user` (S16-S19), then merge with the earlier run: `python Tools\Sanity\sanity_report.py <name> ios=<run1>+<run2>`.
- When S01 cannot create the account, S02-S13 are reported BLOCKED (skipped with the reason), not failed. A step that
  cannot run on a platform (Surveys on iOS) is reported N/A and not counted; the Weekly challenge runs on the new account in S05 when it has one, else on the challenge account in S17 (the other one is N/A).
- `Features\Sanity\coverage.json`: which step checks which area, the time budgets, and the areas checked only by the
  full regression or not automated yet. A new app feature goes there first, so the report shows it as not checked
  until it gets a sanity step.
- `Steps\SanitySteps.cs` reuses the regression step methods (Settings, Rewards, Menu, My Profile steps are injected and
  called directly); only the flow (accounts, BLOCKED, background token top-up) lives there.

## Manage Shoppix tool (assign surveys)

Manage Shoppix (`https://stage-shoppix-manage.azurewebsites.net`) is the admin website. Launching a survey there puts it
in the app's Survey tab (completing it gives scratch cards). The tool calls the website's own API
(`stage-shoppix-apim.azure-api.net/api`), so no clicking:

- `.\Tools\manage-shoppix.ps1 assign-survey`: deactivates the active copy of survey 5498, validates and adds it again
  ("Survey for automation by AkashNaykude", 10 tokens, expiry in 3 days, 1 day / 1 hour / 1 minute, push on),
  refreshes users, waits for `UsersListRefreshed` and launches it (about 10 s). Options: `--qb`, `--name`,
  `--tokens 1-100`, `--expiry-days`, `--no-push`, `--keep-active`.
- `.\Tools\manage-shoppix.ps1 surveys --qb 5498`: list surveys and their status / user count.
- `.\Tools\manage-shoppix.ps1 assign-survey --appid <app user id>[,<id2>] --count 10`: gives these app users `count`
  surveys each at once (default 5). It deactivates survey 5465 in Manage Shoppix, deletes **all** participants of the
  Tivian project 5465 "Shoppix Naykude Dummy Survey" (`test.surveys.shoppixapp.com`), adds `count` tester participants
  per app id (`akashnaykude<N>@test.com`, N from `artifacts/state/tivian_email_counter.txt`, never reused), checks the
  list, then adds / refreshes / launches 5465 (about 20-30 s for 10; the Tivian part ~7 s posts its forms directly with the
  logged-in browser's cookies). `--appid` can be repeated.
- `.\Tools\manage-shoppix.ps1 assign-survey --email <email>[,<email2>] --count 10`: the same, by the app user's email.
  The app user id is read (read-only) from the Profile DB `stage-shoppix-p-db` (`dbo.AppUser.Id` where `Email` or
  `ShoppixEmail` matches; exactly one user, otherwise it stops before changing anything). Needs `STAGE_DB_SERVER`,
  `PROFILE_DB_USER` and `PROFILE_DB_PASSWORD` in `.env`. `--email` and `--appid` can be mixed.
- `.\Tools\manage-shoppix.ps1 appid --email <email>`: only print the app user id.
- `.\Tools\manage-shoppix.ps1 add-tokens --email <email>[,<email2>] --tokens 500` (or `--appid`): Bulk Load >
  Incentives. Optional `--reason` (default "Lottery By Akash", max 200) and `--description` (default "Token Bonus By
  Akash", max 400): the app shows them in the tokens history. `--file Data\ManageShoppix\Transaction-Bulk-Load.csv`
  uploads a ready file instead (header `AppUserId,TransactionValue`). About 4 s.
- `.\Tools\manage-shoppix.ps1 send-notification --email <email> --heading "..." --message "..." [--screen home]`:
  Bulk Load > Notifications (heading max 100, message max 400). Push is always on (`--no-push` = in-app only).
  `--screen a,b` or `--screen all` sends one notification per screen, 4 at a time (all 14: ~31 s instead of ~99 s one
  by one); `{screen}` and `{n}` in the heading / message are replaced per notification. Screens are listed in `help`.

From tests, without a process or MFA wait: `BulkLoadApi.AddTokensAsync(new[] { emailOrAppId }, 500)` and
`BulkLoadApi.SendNotificationsAsync(new[] { emailOrAppId }, "Heading", "Message", new[] { "home" })`.

Waiting List (`Src/ManageShoppix/WaitingListApi.cs`):

- `.\Tools\manage-shoppix.ps1 waiting-list on | off | status`: the app shows the waiting list form instead of registration
  while live buyers >= threshold. `on` = threshold 2, `off` = 2000. **It is always ON** (since 17/12/2026, stage was
  attacked): never turn it off; new users register through the waiting list form with the referral code SHOPTEST.
- The waiting list form is limited to 3 requests per IP every 5 minutes (`RequestBudget.Waitlist`); over it Android shows
  the red inline "Sorry, something went wrong, please try again later" (run te_and2).
- `.\Tools\manage-shoppix.ps1 invite [--registered-from 2026-12-14] [--age Age25To34] [--postcode SW]`: lists the invite
  ids of waiting list users who have not registered (the API gives ids only, no emails). `--invite-id <id>[,<id2>]`
  invites those, `--count N` invites N random ones (only use it on test entries). The user gets "Your Shoppix invite is
  here!" (~45 s) with a unique "Register here" link (valid ~3 weeks).
- Tests: `await using var on = await WaitingListApi.TurnOnForTestAsync();` turns it on and puts the previous threshold
  back on dispose, also when the test fails. The toggle is shared by the whole stage environment: while it is on,
  registration tests of every run (and real users) see the waiting list.

Bulk Load works like the website: get a SAS token, PUT the CSV to the bulk upload blob container as `<guid>.csv`, then
POST the form fields with that file name (`/admins/me/bulk_incentives`, `/admins/me/bulk_notifications`;
`Src/ManageShoppix/BulkLoadApi.cs`). The other Bulk Load types (account deletion, rework, ereceipt merchant status, shop
lookup) are not automated.

From tests (e.g. Rewards: out of scratchcards -> assign surveys -> complete them), call the same code in-process:
`await SurveyAssigner.AssignAsync(new[] { email }, count)` (`Src/ManageShoppix/SurveyAssigner.cs`). It does not wait
for MFA: when the saved login has expired it fails at once with the command to run by hand. Only one assignment runs at
a time on a machine (`artifacts/state/survey_assign.lock`, others wait up to 5 min), because every assignment deletes the
previous Tivian 5465 participants: parallel Android / iOS runs take turns, and the later one replaces the earlier
one's surveys that are not completed yet. It needs this laptop's saved Chrome logins (not usable from CI).
- `.\Tools\manage-shoppix.ps1 deactivate --qb 5498`, `.\Tools\manage-shoppix.ps1 login`, `... help`.

Only surveys 5465 and 5498 may be used. Tivian belongs to another organisation: the tool only touches project 5465.
Tivian logs in with the same Microsoft account through Okta; its Chrome profile is `artifacts/state/tivian_chrome`.

Login: set `MANAGE_SHOPPIX_EMAIL` / `MANAGE_SHOPPIX_PASSWORD` in `.env`. The tool logs in with Chrome (headless) only to
get an API token (valid ~1 h, cached in `artifacts/state/manage_shoppix_token.json`). The Chrome profile is kept in
`artifacts/state/manage_shoppix_chrome`, so later logins are silent (~12 s). When Microsoft asks for MFA (first run or
after that session expires), the tool prints the number to approve in Microsoft Authenticator; add `--show-browser` to
see the window.

## Receipt generator (receipt upload tests)

`Tools/Receipts/make_receipt.py` makes store receipts (invoices) on invoice-generator.com (no account): it opens the
editor with a prefilled `?data=` link, types the number, uploads the store logo and downloads the PDF (a JPG receipt is
that PDF rendered, then the PDF is deleted).
Store details, items and Bill To live in `Data/Receipts/stores.json`, logos in `Data/Receipts/Logos`.
Every receipt: GBP, Payment Terms Cash, PO Number = invoice number, Due Date = Date, no tax/discount/shipping,
Amount Paid = Total so Balance Due is £0.00 (checked in the PDF text; the tool fails otherwise).

**Every file is a unique invoice.** A PDF and a JPG are never the same invoice: `--format both` (default) makes two
different invoices per store. `Receipts\receipts_index.json` lists every receipt still on disk; a new one never repeats a
number, a store's items + quantities, or a store's date + amount (random ones are re-drawn, `--number` / `--item` fail).

```powershell
python Tools/Receipts/make_receipt.py --list
python Tools/Receipts/make_receipt.py --store tesco                      # 1 PDF + 1 JPG, 1-3 random items, date 0-6 days ago
python Tools/Receipts/make_receipt.py --store all --days-ago 0           # every store, dated today (~5 s per receipt)
python Tools/Receipts/make_receipt.py --store amazon --format pdf --number Amazon-2026-627 --date "Dec 16, 2026" --item "Colgate oral care:1:15"
```

Output: `C:\Users\<you>\source\Receipts\<today yyyy-MM-dd>\<number>.pdf` or `.jpg` (the `Receipts` folder next to the
repo; `--out` changes the root) and one JSON line per receipt (number, date, total, items, path). Each run deletes day
folders older than 6 days (only `yyyy-MM-dd` folders under that root).
Needs `pip install playwright pymupdf` and `python -m playwright install chromium`.

## Approve paper receipts (stage)

`Tools/Receipts/approve_receipt.py` approves paper receipts without a transcriber: it snaps a receipt with the app on
the local Android device (`Tools/Receipts/snap_receipt.py`, no test checks), reads its Id from the stage Receipt DB and
sends a transcription result (`Data/Receipts/transcription_template.json`, unique date/time and total, a UK store) to
the Service Bus queue `transcriptionoutput`, then waits for APPROVED.

```powershell
python Tools/Receipts/approve_receipt.py --snap 1                           # snap + approve 1 (upload account, ~30 s; +13 s per extra receipt)
python Tools/Receipts/approve_receipt.py --email <email> --all              # approve every pending paper receipt
python Tools/Receipts/approve_receipt.py --receipt-id <id> --shop Tesco --total 12.34 --days-ago 0
```

Needs `az login --tenant 957d766b-8558-4771-b48f-a6c9e96a639f` (wp.numerator.com, MFA), office network/VPN and
`pip install azure-servicebus pyodbc Appium-Python-Client`.

## Settings feature

`Features/Settings.feature` covers every Settings option. Each option is a Gherkin `Rule:`
block whose tag applies to all its scenarios, and every scenario title starts with the option
name (`Change password - ...`), so test names read `ChangePassword_...`, `ChangeEmail_...` etc.
Rule categories: `settings_options`, `login_password`, `change_password`, `change_email`,
`deactivate_account`, `delete_account`.

- Scenarios marked `[fixed]` use the `.env` account read-only (a dummy old password is used
  wherever a submit could otherwise change it).
- Scenarios marked `[any]` change nothing and run on whichever account is logged in (the shared fresh
  account while it is logged in, else the `.env` account), reusing the open screen, so a run does not log
  out/in just to switch accounts (measured 20-45s per switch on BrowserStack). This is order-independent:
  scenarios do not have to run alphabetically.
- Scenarios marked `[fresh]` share one Gmail alias account of `GMAIL_ADDRESS` per run
  (`<local>+<tag><timestamp>@gmail.com`). The stage backend allows only about one registration
  every few minutes ("Too many requests"), so the account is **kept between runs**: its current email and
  password are saved after every scenario to `artifacts/state/fresh_account.<RUN_PROFILE>.json` (gitignored,
  one per profile so parallel targets never share it) and the next run logs in with it instead of registering
  (forgot-password temporary password if the saved one fails; a new account is registered only when the kept
  one is unusable). Set `FRESH_ACCOUNT_DELETE=true` to delete it at the end of a run instead.
  They need `GMAIL_ADDRESS` and `GMAIL_APP_PASSWORD` in `.env`. Change email moves the shared account to a
  new alias (tracked, so cleanup deletes the new address) and reads the "Verify Email" / "Email Change"
  emails from that inbox. Deactivate account deactivates the shared account and reactivates it in the same
  scenario; any login that lands on the "Welcome back!" reactivate screen (e.g. cleanup after a failed
  scenario) ticks the terms and reactivates it, so the account stays usable and deletable. Delete account
  deletes the shared account and registers its email again with the same password (proving the email is free);
  the new account becomes the kept account, so the next run needs no extra registration or password change.
- Deactivate and Delete account share one page object (`DeactivateAccountPage` with `AccountAction`) and one set
  of steps whose text names the option (`(deactivate|delete)` in the step patterns). Scenarios run alphabetically by
  title, so the destructive delete scenario ("Delete account - Your account ...") runs last of its Rule, as far as
  possible from the deactivate scenario's registration check: the stage backend refuses to create an account, and to
  answer a registration with a deactivated account's email, for ~6 minutes after any answered registration request
  ("already registered" answers for active accounts are never limited). `RegistrationGate` remembers the last answered
  request per run profile (`artifacts/state`) and waits exactly what is left, then retries every 30s if refused.
- `Features/Registration.feature` checks the new-password rules on registration without submitting (the age
  checkbox stays unticked, so only the on-device validation runs: no account, no registration limit) and does one
  real registration with a special character + spaces password that must log in again (deleted afterwards).
- Checks that must not stop a scenario (new-password rules, change email / deactivate validation and results) are
  collected and reported together by the scenario's last step.
- Run every new Settings scenario on all three targets, Android local first, then iOS BrowserStack, then Android
  BrowserStack, e.g. Change password only (Change email: `TestCategory=change_email`, Deactivate account:
  `TestCategory=deactivate_account`):
  - `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory=change_password&TestCategory!=android"`
  - `$env:RUN_PROFILE="stage.android.browserstack"; dotnet test --filter "TestCategory=change_password"`
  - `$env:RUN_PROFILE="stage.android.local"; dotnet test --filter "TestCategory=change_password"`
- Optional: set `BROWSERSTACK_BUILD_NAME` (e.g. `$env:BROWSERSTACK_BUILD_NAME="Shoppix iOS - Change password"`)
  to give a targeted BrowserStack run its own build; the session is always named after what ran
  (e.g. `iOS - Settings screen: Change password`).

## Hamburger menu feature

`Features/Menu.feature` covers the menu screen (rows in order, toggle descriptions, the app version below Sign Out,
back / Android back, background and resume, double tap), FAQ (expand / collapse, "Click here" full FAQ page and its
sections), Tutorials (the How Shoppix works walkthrough, every How-To guide and the screen its button opens, Watch
videos), Terms and Conditions / Privacy Policy (current and older versions) and the App Notifications / Send receipt
via Wi-Fi toggles. Rule categories: `menu_screen`, `faq`, `tutorials`, `terms_privacy`, `menu_toggles`, `known_defects`.

- Scenarios run on whichever account is logged in (the kept fresh account while it is logged in, else the `.env`
  account). The toggles scenario switches both toggles, checks them after going home, a relaunch and a sign out +
  login, and always switches them back (also when the scenario stops early). The camera is never granted: the camera
  buttons are left with Cancel / Back.
- `notifications_denied` (iOS only): BrowserStack blocks the iOS Settings app, so notifications can only be refused on
  the permission prompt of the first login after the app is installed. Run it alone on a new session, otherwise it is
  skipped: `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory=notifications_denied"`
- `known_defects`: one scenario per app defect. Open defects are `@ignore` (Android App Notifications vs blocked
  notifications, the Shoppix link of Terms / Privacy); fixed ones run as regression checks (How-To page titles, Android
  Shoppix challenge texts, the Weekly challenge day and days left).
  Remove `@ignore` from a scenario once its fix ships and run it on every target.
- Run on all three targets, e.g.:
  - `$env:RUN_PROFILE="stage.android.local"; dotnet test --filter "TestCategory=menu"`
  - `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory=menu&TestCategory!=android"`
  - `$env:RUN_PROFILE="stage.android.browserstack"; dotnet test --filter "TestCategory=menu&TestCategory!=ios"`
- BrowserStack Android (Samsung Galaxy S23 / Android 13) marks the WebView content of the web pages (full FAQ, Terms,
  Privacy, video) as not visible to the user although it is on screen, so Appium leaves it out. When only the page title
  is found, the steps turn on the UiAutomator2 setting `allowInvisibleElements` while the web page is open (texts are then
  found by XPath, as UiSelector ignores that setting) and run the full content checks.
- BrowserStack re-signs iOS apps without their push notification entitlement, so App Notifications stays off even
  after "Allow": the toggles scenario then checks only Send receipt via Wi-Fi (App Notifications is checked manually on
  a real iPhone).

## My Profile (Demographics) feature

`Features/Demographics/` has one feature per My Profile part: `MyProfile.feature` (the screen: banner, privacy note,
sections and their locked / completed state, the new-account journey, Employment reconfirm), `YourDetails.feature`,
`Household.feature`, `Employment.feature`, `Pets.feature` and `ShoppingDetails.feature`. Steps are partials of
`Steps/Demographics/DemographicsSteps*.cs` (scoped to `@my_profile`), pages are `Src/Pages/Demographics/*Page.cs` with
`.Android.cs` / `.Ios.cs` locators.

- Accounts: the profile account of each run target (`artifacts/state/demographics_account.<RUN_PROFILE>.json`, gitignored,
  never the `.env` account), so Android and iOS can run at the same time. Its household needs a partner and a child.
  The new-account journey registers its own account and deletes it afterwards (skipped while the waiting list is on).
- Saved answers: each section's answers are read the first time a run opens it and kept in
  `artifacts/state/demographics_<section>.<RUN_PROFILE>.json`. A run that finds different answers puts the baseline back
  first, and every scenario that saves a section puts its answers back afterwards (also when it fails).
- Speed: the Android pages read one page source per check (Next/Done state, question values, option cards), wait for the
  screen to settle instead of fixed sleeps, drag only while content goes on below the screen and use a fast fling before
  `scrollToBeginning`. Android shows choice and check box selection only as a teal tick (read from a screenshot).
- `known_defects`: one `@ignore` scenario per open app defect; remove `@ignore` once the fix ships and run it on every target.
- Run, e.g.:
  - `$env:RUN_PROFILE="stage.android.local"; dotnet test --filter "TestCategory=my_profile"`
  - `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory=my_profile&TestCategory!=android"`

## Notifications feature

`Features/Notifications/Notifications.feature`: 3 scenarios (budget 5 min on every target). One batch of 14
notifications (one per Manage Shoppix link) checks the Home bell (two-digit count), the list (heading, message, age,
unread icon, newest first), pull to refresh with a long text with emoji / special characters, every link and its back,
and the read state; the empty state (and that another account's notification does not show); the card buttons
(View voucher, Scratch now, Start now). Table cells "iOS / Android" hold platform differences. Steps: `Steps/Notifications/NotificationsSteps.cs` (scoped to `@notifications`),
page: `Src/Pages/Notifications/NotificationsPage.cs` with `.Android.cs` / `.Ios.cs` (one page source per read; iOS keeps
the loaded rows below the screen in the tree, with their read / unread icon).

- Accounts: the notifications account of each run target (`artifacts/state/notifications_account.<RUN_PROFILE>.json`,
  gitignored: `Email`, `Password`, `AppUserId`). Scenarios send it their notifications through Manage Shoppix by app user
  id (no Profile DB lookup; a missing `AppUserId` is looked up once and saved, a missing file registers a new account).
  The card buttons use the Rewards account of the target (Rewards runs give it voucher, scratchcard and survey cards).
  The empty-list scenario uses the empty account (`notifications_empty_account.<RUN_PROFILE>.json`, registered once;
  nothing is ever sent to it, so one account can serve several targets).
- Push cannot be checked on BrowserStack iOS (re-signed build, no APNs): the push scenario is `@ignore @push`.
- `known_defects`: one `@ignore` scenario per open app defect; remove `@ignore` once the fix ships and run it on every target.
- Run, e.g. `.\Tools\BrowserStack\run_bs.ps1 -Filter 'TestCategory=notifications' -Name nt_ios1 [-App bs://...]`.

## Receipts feature (History tab + Receipt tab)

Discovery: `Docs/Receipts/discovery_android.md` (Android local) and `Docs/Receipts/discovery_ios.md` (iOS BrowserStack,
platform differences). Features in `Features/Receipts/`:

- `ReceiptHistory.feature` (`@receipt_history`): History screen, its links and complete rows; status chips (multi-select);
  search; date filter (ranges, combined with a chip and search, kept after a receipt, reset by leaving the tab); receipt
  details (approved: token summary, image, Challenge reasons without submitting; pending; rejected + Snap again); empty
  history and its "Submit a receipt" sheet.
- `ReceiptUpload.feature` (`@receipt_upload`): scanner (modes, tips, flash, info, gallery cancel, portrait); camera photos
  (3 max, Retake, back dialog); camera upload and gallery upload through "Don't forget!", "Nearly done", the trip survey
  and Thanks, with the new pending receipt in History (Pending chip + Last 24 hours, counted before and after); tilt
  error (device not flat: runs on the BrowserStack iPhone); camera permission (Android local, adb); Online forward
  address + Copy; email forward to History (`@ats`: only Monday-Friday 9:00-21:00 IST, else skipped).
- Steps `Steps/Receipts/ReceiptsSteps*.cs` (scoped to `@receipts`), page `Src/Pages/Receipts/ReceiptsPage.cs` +
  `.Android.cs` / `.Ios.cs`. One page source per read; Android reads without the UiAutomator2 idle wait
  (`waitForIdleTimeout` 0 during the Receipts features), iOS with a lean source. Android chip selection is read from the
  chip colour (one screenshot); iOS from the chip height.
- Accounts: `artifacts/state/receipts_accounts.<RUN_PROFILE>.json` (gitignored) `{"History": {...}, "Upload": {...},
  "Empty": {...}}`: History and Upload = the old account akash.naykude@wp.numerator.com (akash002@test.com stays fresh);
  Empty = never submitted a receipt (when it has one, a new account is registered with SHOPTEST and stored).
- Receipt files: `Src/Support/ReceiptFiles.cs` takes an unused JPG of today from `<repo parent>\Receipts\<yyyy-MM-dd>`
  (`artifacts/state/receipts_used.json`), generates one with `make_receipt.py` when none is left, and `adb push`es it.
  BrowserStack: `run_bs.ps1` runs `Tools/Receipts/bs_media.py`, which makes 2 new receipt JPGs and uploads them: one to
  the gallery / camera roll (`uploadMedia`), one for camera image injection (the scanner photographs it).
- Email forward (active submission): `python Tools/Receipts/send_receipt_email.py --to <account address> --file
  <receipt>.pdf` (sends from `GMAIL_ADDRESS`; any sender address works on stage).
- Run: `.\Tools\Local\run_local.ps1 -Category receipts -Name rc_and1` / `.\Tools\BrowserStack\run_bs.ps1 -Filter
  'TestCategory=receipts' -Name rc_ios1 [-Platform android]` (2 passes: the empty account last).

## Home and Weekly challenge features

Discovery: `Docs/Home/discovery.md`, `Docs/WeeklyChallenge/discovery.md` (all three targets, 20/12/2026).

- `Features/Home/Home.feature` (`@home`): Home from top to bottom (header, Weekly challenge card, token card, scratchcard
  button, passive banner, banner slides, info cards incl. "Receipt approved!", tabs); every part's link and back; pull to
  refresh after tokens given through Manage Shoppix; a new account (registered with SHOPTEST): tutorial Skip, its Home,
  deleted at the end.
- `Features/WeeklyChallenge/WeeklyChallenge.feature` (`@weekly_challenge`): guide (platform-specific first open, info
  icon); week header (day, Monday-Sunday, days left); the 4 cards' states and the Home card message; forward address (copy,
  email); paper receipt sent from "Snap receipt" (camera locally, gallery on BrowserStack) and approved with
  `Tools/Receipts/approve_receipt.py` (`Src/Support/ReceiptApproval.cs`), scratched, claimed, Home balance; a second
  receipt unlocks nothing; earlier weeks' cards ("Don't miss your scratchcard!"); email receipt (ATS hours only); known
  defects (`@ignore`). A strict first-paper-receipt scenario using a disposable new account is also `@ignore` until its
  first targeted device verification, including account deletion. An already-unlocked account does not prove that flow.
- Steps `Steps/Challenge/HomeChallengeSteps*.cs` (scoped to `@home` and `@weekly_challenge`), page
  `Src/Pages/Challenge/ChallengePage.cs` + `.Android.cs` / `.Ios.cs` (one page source per read with the Receipts reader).
- Account: `artifacts/state/challenge_accounts.<RUN_PROFILE>.json` (gitignored) `{"Challenge": {"Email", "Password"}}`:
  an account with Weekly challenge available. The guide scenario also logs in the rewards Empty account.
- Run: `.\Tools\Local\run_local.ps1 -Filter 'TestCategory=home|TestCategory=weekly_challenge' -Name hc_and1` /
  `.\Tools\BrowserStack\run_bs.ps1 -Filter 'TestCategory=home|TestCategory=weekly_challenge' -Name hc_ios1 [-Platform android]`
  (BrowserStack runs get a new gallery receipt image from `Tools/Receipts/bs_media.py`).

## Passive feature (inbox connection)

Discovery: `Docs/Passive/discovery.md` (all three targets, 20/12/2026; Android BrowserStack (S23, Pixel 8) shows no passive banner after the first login on a new install; the tests relaunch the app once and it shows).

- `Features/Passive/Passive.feature` (`@passive`, scenarios numbered for their run order): landing + tutorial (Info);
  receipts (this run's mails from the whitelisted sender: scan, deselect, decline with confirm, submit, stage DB scan log);
  approval (ATS hours only: History with the passive icon, +30, Tokens history, one "Receipt Approved" transaction);
  Gmail (2-Step and app password screens, Google pages, every refused input, connect, Gmail limit); Yahoo (screens, connect,
  3-account limit); disconnect / reconnect, then the test inboxes are removed (stage DB); Outlook (Microsoft sign-in opens
  and closing it connects nothing); known defects (`@ignore`).
- Steps `Steps/Passive/PassiveSteps*.cs`, page `Src/Pages/Passive/PassivePage.cs` + `.Android.cs` / `.Ios.cs`, data
  `Src/Support/PassiveAccounts.cs` (`artifacts/state/passive_accounts.<RUN_PROFILE>.json`, gitignored).
- Tools: `Tools/Passive/send_passive_email.ps1` (mail from akash.naykude@wp.numerator.com through Outlook desktop),
  `Tools/Passive/passive_tool.py` (stage DB reads, inbox cleanup, IMAP check), `Tools/Defects/passive_defects.py`.
- Run: `.\Tools\Local\run_local.ps1 -Filter 'TestCategory=passive' -Name pv_and1` /
  `.\Tools\BrowserStack\run_bs.ps1 -Filter 'TestCategory=passive' -Name pv_ios1` (needs `az login`, office network/VPN).

## Online tab and Nulink (retailer linking)

Discovery: `Docs/Online/discovery.md` (all three targets, 21/12/2026). Top half of the Online tab = email forward (active
submission), bottom half "Link your account" = Nulink: stores invited to the account (stage `UserInvitations`) connect
with the store login; Nulink then sends the purchases (receipts in History) and the first connection gives the signup bonus.

- `Features/Online/Online.feature` (`@online`, scenarios numbered for their run order): connect form (sheet texts,
  Connect disabled while a field is empty, eye, close, details that do not exist go in progress); tab (iOS intro, forward
  address + Copy, +25/+5, Learn more, both Info tabs, invited stores by connection state, Link Learn more); store pages
  (Amazon / Walmart consent, bonuses = stage DB, Information, Terms, Privacy); failed connection ("connection not
  established" notification, store page, list); connect with the M&S login (in progress -> connected, notification,
  connected page, list, one signup bonus only, a Nulink receipt in History = stage DB); disconnect (confirm, Cancel,
  Disconnect, list); known defects (`@ignore`).
- Steps `Steps/Online/OnlineSteps*.cs`, page `Src/Pages/Online/OnlinePage.cs` + `.Android.cs` / `.Ios.cs`, data
  `Src/Support/OnlineAccounts.cs` (`artifacts/state/online_accounts.json`, gitignored: the M&S login is not ours, connect
  and disconnect only).
- Tools: `Tools/Online/nulink_tool.py` (read-only stage DB: stores, invitations, connections, linking bonus, Nulink
  purchases), `Tools/Defects/online_defects.py`.
- Run (one target at a time: one M&S connection per account): `.\Tools\Local\run_local.ps1 -Filter 'TestCategory=online' -Name ol_and1` /
  `.\Tools\BrowserStack\run_bs.ps1 -Filter 'TestCategory=online' -Name ol_ios1` (needs `az login`, office network/VPN).

## Platform-specific checks (Android back)

The hardware/Android **Back** button has no iOS equivalent. Instead of separate `@android` scenarios, the Android back
checks run inside the bigger scenarios of each screen (Welcome, Login, Forgot password, Registration, Settings) and are
skipped on iOS, so every scenario runs on both platforms. The `@android` tag / `TestCategory!=android` filter is still
honoured if a future scenario only makes sense on Android:

- `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory!=android"`

## Scenario layout

Each screen's checks are grouped into a few bigger scenarios (one visit of the screen checks everything possible
there), which saves the navigation and app state setup of many small scenarios. Checks that must not stop a scenario
are recorded (`Src/Support/SoftChecks.cs`) and reported together by the scenario's last step, with evidence (page
source + screenshot) saved to `artifacts/screenshots` for failed checks.
