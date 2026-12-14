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
5. Ensure the `appium:udid` in `Configs/Profiles/stage.android.local.json` matches the device.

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

Feature categories available for `--filter "TestCategory=..."`:
`welcome`, `waitlist_registration`, `registration`, `login`, `forgotpassword`, `settings`, `menu`, `my_profile`
(per section: `your_details`, `household`, `employment`, `pets`, `shopping_details`).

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
  while live buyers >= threshold. `on` = threshold 2, `off` = 2000 (the normal stage state: **always leave it off**).
- `.\Tools\manage-shoppix.ps1 invite [--registered-from 2026-12-14] [--age Age25To34] [--postcode SW]`: lists the invite
  ids of waiting list users who have not registered (the API gives ids only, no emails). `--invite-id <id>[,<id2>]`
  invites those, `--count N` invites N random ones (only use it on test entries). The user gets "Your Shoppix invite is
  here!" (~45 s) with a unique "Register here" link (valid ~3 weeks).
- Tests: `await using var on = await WaitingListApi.TurnOnForTestAsync();` turns it on and back off (2000) on dispose,
  also when the test fails. The toggle is shared by the whole stage environment: while it is on, registration tests of
  every run (and real users) see the waiting list.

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
