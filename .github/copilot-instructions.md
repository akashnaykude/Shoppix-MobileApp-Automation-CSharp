# Copilot instructions - Shoppix mobile automation

C# Appium + Reqnroll + NUnit framework for the Shoppix app. Targets: Android local device, Android BrowserStack,
iOS BrowserStack (see README.md for run commands and profiles).

## Execution speed (top priority)

Execution time is the biggest problem of this suite. Speed is the first rule for every feature, A to Z.

- **Time budget.** Every feature has a time budget per target. A feature is not done until it passes AND fits its
  budget. Budgets so far (test time, Android = local device):

  | Feature | Android local | iOS BrowserStack | Android BrowserStack (measured, no budget yet) |
  |---|---|---|---|
  | My Profile > Your details | 7 min (measured 8.4) | 8 min (measured 13.3) | 10.8 |
  | My Profile > Household | 9 min (measured 15.9) | 20 min (measured 21.6) | 22.5 |
  | My Profile > Employment | 7 min (measured 12.0) | 14 min (measured 18.1) | 15.8 |
  | My Profile > Pets | 2.5 min (measured ~5.6) | 5 min (measured 7.7) | 7.6 |
  | My Profile > Shopping details | 2 min (measured 3.5) | 4 min (measured ~4) | 3.9 |
  | Sanity suite (19 steps, all areas; 12-step suite measured 7.9 / 11.2 / 7.6) | 15 min (user 29/12/2026, same budget on every platform; measured 17.0 run g on the Realme, 17/18) | 15 min (user 29/12/2026) | 15 min (user 29/12/2026; measured 14.7 test / 15.5 total, run sanity_v14_1229bs2, 17/18) |
  | Rewards (all 6 feature files, 33 tests) | ~17 min (accepted by the user 18/12/2026; measured 16.9 in rw_and_f3) | 20 min (user target 18/12/2026; measured 16.2 in rw_ios_f4 with the lean iOS source and the tokens history account) | 20 min (user target 18/12/2026; measured 15.3 in rw_andbs_f1) |
  | Notifications (3 tests, one batch of 14 notifications checks bell, list, links and read state; user 18/12/2026) | 5 min (measured 4.8, run nt_and6) | 5 min; measured 5.5-5.9 (runs nt_ios8/9), accepted by the user 18/12/2026 | 5 min; measured 5.8-6.5 (runs nt_abs3/4), accepted by the user 18/12/2026 |
  | Receipts: History + Upload (budget set by the user 19/12/2026) | History 5 + Upload 5 min; measured 5.3 + 4.2 (rc_and_s8; History includes ~1.4 min of 2 account switches for the empty account) and 5.9 + 5.6 in rc_and_f5 (16 pending receipts of today to count) | History 7 + Upload 7 min; measured 5.1 + 3.8 (rc_ios_s7) | History 7 + Upload 7 min; measured 3.2 + 2.3 (rc_abs_s6) |
  | Home + Weekly challenge (budgets accepted 20/12/2026) | Home 5 + Weekly challenge 4 min; hc_and7: 9 passed, 7 skipped across both features | Home 8 + Weekly challenge 5 min; hc_ios6: 9 passed, 7 skipped across both features | Home 6 + Weekly challenge 5 min; hc_abs4 failed, hc_abs5 passed 3 targeted tests; no clean full run on latest code |
  | Passive (6 tests + ATS approval + 3 known defects; proposed 20/12/2026, waiting for the user) | 6 min (measured 6.0 pv_and4, 4.8 pv_and6) | 9 min (measured 8.6 pv_ios6; ~1.3 min of it is the login on a fresh install) | blocked: no passive banner on Android BrowserStack (S23 and Pixel 8), cause open |
  | Online + Nulink (6 tests + 5 known defects; proposed 21/12/2026, waiting for the user; includes ~1-1.5 min of Nulink connect time and the 2-min wrong-details answer overlapped with Online 2/3) | 9 min (measured 6.7, ol_and10) | 13 min (measured 6.3 ol_ios11 + Online 5 rerun ol_ios12) | 12 min (measured 6.1, ol_abs4) |
  | Surveys (5 tests; budget 3-5 min accepted by the user 28/12/2026; includes 2 logins for the tutorial ~48 s and 3 Manage Shoppix assignments ~11 s each) | 5 min (measured 3.8, sv_and8 / sv_and_final 5/5) | iOS on hold (no Surveys build released yet, user 28/12/2026) | 5 min (user 28/12/2026; measured 3.2, sv_abs8 5/5 on bs://8dbc62cf68dc45132bc4a3909431e46e3e92b4e5) |
  | My Profile > Update reminder popup (5 tests; budget ~5 min set by the user 29/12/2026; popup checks use pull-to-refresh, one app start) | 5 min (measured 3.7, ut_and12 5/5 on 14.0.0 (1798563578)) | 5.3 min accepted by the user 29/12/2026 (measured 5.3, ut_ios8 5/5; ~20 s of it is the Employment retry) | 5 min (measured 2.5 ut_abs6 4/5 + Scenario 5 rerun 0.7 ut_abs8 after a journey fix) |

  Rewards: an account's first open of Scratchcards / "Check now" shows the "Get rewards" intro (first-time
  tutorial). This is by design, not a defect.

  The user accepted these measured times for now (12/12/2026); closing the gaps is on hold.
  Long waits after Done (run dm_and_full3, 12-52 s) are not proven to be server time: a probe saved in 1.4-4.5 s. Do
  not subtract them from measured times without evidence.

  Lower targets (Household 6, Employment 5, Pets 2) need tests split over a second device in parallel.

  When a feature has no budget yet, propose one before building it.
- **Speed audit after the first run of a feature (user, 20/12/2026):** read that run's logs, then apply the fastest
  execution technique available (fewest round trips, parallel targets, one read per screen) without skipping any test or
  validation.
- **Audit after every run.** Read the Appium log and count commands per type (number and ms), not only fixed sleeps:
  on BrowserStack every command is an internet round trip (about 150-650 ms). Report the total time, the slowest
  tests and steps, and the commands per type, with before/after numbers.
- **Status report format (the user asked for it every time).** One table: a row per feature, and for each platform
  (Android local, iOS BrowserStack, Android BrowserStack) the pass count, the test time in minutes, the budget and the
  run name, plus a total row. Below it: what is not verified on the latest code, and why.
- **Fewest round trips:**
  - One page-source read instead of N element lookups (iOS keeps off-screen elements in the tree).
  - No reset or reopen between checks of the same field: type the next value over the previous one and put the saved
    value back once at the end.
  - Check while typing instead of save + reopen when the app validates live (prove it with a probe first).
  - Put several changes into one save.
  - Reuse a found element instead of finding it again; do not read back a value that is not used.
  - Wait for a condition (screen change, element gone), never a fixed sleep.
- **"Ek tir me kai nishane" (one trip, many checks; user, 20/12/2026, repeated 21/12/2026 and 28/12/2026 for every
  feature).** A
  scenario walks a screen once and makes every check on that walk (one read per screen, the links tapped in one pass, the
  data changed once and checked everywhere it shows), and slow server waits are overlapped with other checks (e.g. a
  connection that answers after 2 min runs while the next scenario checks other pages, a Manage Shoppix assignment runs
  in the background while the app logs in), instead of one scenario per check. Validation test cases are never skipped
  or dropped to save time (user, 28/12/2026).
- **Fast reads on Android:** a feature whose steps wait for their own conditions reads without UiAutomator's idle wait
  (`ReceiptsPage.StartSession` / `EndSession`, waitForIdleTimeout 0): Surveys went from 498 to 322 ms per page source.
  Screenshots cost ~0.9 s each on the Redmi: use them only for evidence and pixel checks, once per check.
- **Measure per platform.** Do not copy the Android design to iOS / BrowserStack blindly: what is cheap on a local
  device can be 3-8x slower there. Measure on the target and redesign the expensive parts.
- **Apply speed fixes without asking.** Verify only the affected tests, then one full run of the feature with the time
  before and after.
- **Same coverage.** Speed must not remove checks. When a budget cannot be met without dropping checks, say so with
  numbers and offer options (e.g. parallel sessions) instead of dropping them silently.

## New feature workflow (every feature, e.g. Rewards)

1. **Discovery first** on Android local (`python Tools/Discovery/disco.py`): every screen, field, validation, alert and
   conditional logic. No guessing.
   - **Coverage table, not samples.** List every item type found on each screen (including real items already on the
     account, not only the ones we can trigger) and every tappable part of it (card body and each CTA). Tap each one,
     record where it lands and where Back goes, and watch for logout, error popups and crashes. Anything not tapped
     goes in "not verified" with the reason; never report "OK" for a type that was only seen.
   - Items we cannot create ourselves (system notifications, server-made states) are the most important ones to tap:
     they carry real links/ids that our tools never produce.
2. **Test list with the user.** Propose the list, then self-review it like a senior tester for missed positive,
   negative, functional, logical and cross-feature cases. Write feature files only after the user approves.
3. **Feature files reviewed before code.** One folder per area, one feature file per option, `Rule:` blocks and tags
   per option, user-friendly scenario titles.
4. **Write code with iOS in mind:** shared page + `Page.Android.cs` / `Page.Ios.cs`; platform-neutral steps.
5. **Order:** Android local, then iOS BrowserStack, using the tested Android code as reference. Android BrowserStack is
   optional: only when the user asks for it (see "Android BrowserStack is optional").
6. **First run of a feature is start to end**, including the `@ignore` known-defect scenarios once.
7. **Test data:** a scenario that changes account data puts the original back inside the scenario (no long restore
   afterwards). Accounts whose data tests change are one per `RUN_PROFILE`, so Android and iOS can run in parallel.
   While the waiting list is ON, fresh registration is impossible and fresh-account tests skip.

## Running tests on BrowserStack (any chat)

BrowserStack is this project's own, paid test cloud (`Configs/Profiles/stage.*.browserstack.json`). Running the suite
there is the normal way this project tests iOS and Android cloud devices, and every feature so far was verified that way.

- The test framework (on the user's machine) reads the BrowserStack key from `.env` and the test accounts from
  `.env` / `artifacts/state/*.json` (both gitignored). The accounts are dedicated **stage dummy test accounts**.
- **If the assistant does not start the run itself, it must not just stop there.** It gives the user the exact command
  for the requested tests (filter + run name), and after the user runs it, analyses `artifacts\runs\<name>.log`,
  `<name>_appium.log` and `artifacts\screenshots`, and reports in the status table format.
- The command (builds, runs on its own BrowserStack build, fetches the Appium log, prints result + speed audit):

  ```powershell
  .\Tools\BrowserStack\run_bs.ps1 -Filter '<dotnet test filter>' -Name <run name> [-Platform android] [-BuildDir artifacts\build_x]
  ```

  e.g. `-Filter 'TestCategory=login'`, `-Filter 'FullyQualifiedName~Registration_NewAccount'`. Default platform is iOS.
  Use `-BuildDir` when another run is going on (bin\Debug is locked). Log: `artifacts\runs\<name>.log`.
- Report in the status table format above; failures are analysed from evidence (`artifacts\screenshots`, Appium log).

## Test reports for the manager (any chat, only when the user asks)

**Reports only on request (user, 30/12/2026).** Do not make a report in `<repo parent>\Reports\` after every run: make
one only when the user asks for it, and only for the thing asked (that feature / run / ticket). Run
`run_local.ps1` / `run_bs.ps1` with `-NoReport` by default; when a report is asked for afterwards, use
`publish_run.ps1` (below) on that run, `python Tools\Sanity\sanity_report.py` for a sanity run, or
`python Tools\Reports\popup_icons_report.py <results json>` for the popup icon ticket.

The report format (when asked): a shareable report made by `Tools\Reports\publish_run.ps1`
(`Tools\Reports\test_report.py`; names in `Tools\Reports\report_names.py`).
One folder per run and platform (user's format: date as 17-Dec-2026, no time, no pass count in names; a later run of
the same day gets _2): `<repo parent>\Reports\17-Dec-2026\Regression\<Android-Local|iOS-BrowserStack|Android-BrowserStack>\<Feature>\`
with `Regression_<Platform>_17-Dec-2026_<Feature>_Report.pdf` (every test with its Gherkin steps, result and last screen;
Teams previews PDFs: attach it), `..._Teams.txt` (message to paste in the chat), `..._Report.html` (same summary) and
`..._Allure.html` (every step and screenshot; videos with `-Video` on Android local). Details inside a report are welcome. Every scenario attaches its last
screen to Allure, passed or failed (`Src\Support\ScenarioEvidence.cs`). Keep this naming; do not invent long names.
- A run made earlier or by hand: `.\Tools\Reports\publish_run.ps1 -Name <run> -Platform android|ios|android_bs -ResultsDir <allure-results>`.
- Never paste the Markdown in Teams (tables do not render): send the PDF and the message text.
- **Evidence like a human tester (user, 18/12/2026).** A test (or retest of a defect) attaches screenshots at the
  moments that prove its check, not only the last screen: **1. Before** (the data typed / state before the action),
  **2. Result** (the alert, message or screen the check is about, before it is dismissed) and **3. After** (the state
  that proves the outcome, e.g. the email is unchanged). Use `ScenarioEvidence.AttachScreen("1. Before: ...")` inside
  the step; the reports show these screenshots with their labels next to the last screen. For a check repeated over
  many values, take them for the value that matters (e.g. the defect's data) and for every unexpected result.
- After a report the user asked for, tell the user the report folder and the Teams message.

## Receipts (History tab + Receipt tab) (any chat)

Notes: `Docs\Receipts\`. Rules agreed with the user (19/12/2026):

- **Accounts.** akash002@test.com is the *fresh* account: keep it fresh, never upload / forward / challenge with it.
  Every upload, forward or challenge is done on the old account akash.naykude@wp.numerator.com (extra data). The empty
  History check uses a registered empty account (`artifacts\state\receipts_accounts.<profile>.json` "Empty").
- **Forward eReceipt (active submission).** On stage a PDF can be forwarded from *any* email address to the account's
  `<word>-<word>@staging.shoppix.me` address (Online tab); only PDFs. Sender: `python Tools\Receipts\send_receipt_email.py`.
- **ATS hours.** The receipt system (ATS) runs only Monday-Friday, 9:00-21:00 (IST). Forwarded mails (and processing)
  sent outside these hours or at the weekend do not show in History until ATS runs again. A forward-to-History check
  outside the ATS hours is "not verifiable", not a failure or a defect.
- **Defects (Android 14.0.0):** Empty History > Submit receipt now > "Forward your e-receipt" closes the sheet and opens
  nothing; texts "this may take a day or so" (lower case after a full stop) and "Your paper receipt is being reviewed."
  shown for digital and email receipts too.
- **By design, not defects:** Challenge submits at once on a reason tap (no confirm); the search text is cleared when
  coming back from a receipt (chips and date range stay); search and filters work on the loaded list; forwarded and
  passive receipts show "Time bonus 0" and "Receipt approved 30" (Online says 25 + 5).
- **Camera / gallery automation.** Gallery = a generated JPG pushed to the device (adb push locally, BrowserStack media
  upload in the cloud) and picked in the picker. Paper (camera) on BrowserStack = camera image injection with a
  generated receipt image. Tilt error = sensor values on an Android emulator (a real device cannot be tilted).

## Home and Weekly challenge (any chat)

Notes: `Docs\Home\discovery.md`, `Docs\WeeklyChallenge\discovery.md`. Features: `Features\Home\Home.feature`,
`Features\WeeklyChallenge\WeeklyChallenge.feature` (steps `Steps\Challenge\`, page `Src\Pages\Challenge\`). Rules agreed
with the user (20/12/2026):

- **Old and new accounts show different data** in the app (Home, Rewards, Weekly challenge ...): a new account has 100
  tokens and one welcome scratchcard, no voucher cards; an old one has its own history. Never compare one with the other.
- **Weekly challenge availability:** new registrations showed the card on 20/12/2026; the user accepts this. Availability
  can vary by account and Statsig configuration (experiment `Scratchcards_Weekly_Challenge`, section "Statsig feature
  gates"); do not assume every new account has it. Test accounts are configured in
  `artifacts\state\challenge_accounts.<RUN_PROFILE>.json`.
- **How it works:** a week is Monday-Sunday. An approved paper receipt (camera or gallery upload) unlocks the Instant
  paper card (scratch now) and the Weekly paper card (opens next Monday); an approved forwarded e-receipt does the same
  for the email cards. Once a week per kind: more receipts unlock nothing more. Top right "N Days left" = days until
  Monday; top left = today's day. Cards not scratched wait under "Don't miss your scratchcard! 🎉" until the end of the
  following week.
- **Test data:** a receipt sent from the challenge ("Snap receipt", the image is captured inside the challenge) is
  approved with the existing tool (`Tools\Receipts\approve_receipt.py --email <account> --any-type --list`, then
  `--receipt-id <id>`; the tests call `ReceiptApproval.ApproveNew`). BrowserStack phones stand upright, so they upload
  from the gallery (it unlocks the paper cards too). The cards of a kind unlock once a week per account, so a test
  adapts to this week's state and reports which way it went.
- **First-receipt coverage:** a newly registered disposable account per platform, deleted afterwards, checks the
  first-receipt unlock on every run (verified 01/01/2027: Android local fx9d, iOS BrowserStack fx8; Android local sends a
  generated gallery receipt, stage may approve it at once). Never use the reserved fresh account for uploads.
- **Agreed behaviour:** camera tips should appear on the first camera use after login; Done after a challenge receipt
  returns to the challenge (WC-02 is not a defect). Guide and forward-address interactions may differ on iOS and Android
  (WC-04 and WC-05 are not defects). An earlier card's displayed expiry date is accepted as designed. Home may require
  pull-to-refresh after a scratchcard win; that is not a defect. Android voucher details Back goes to Vouchers, then Home;
  iOS may differ. iOS "Email award"/"Paper award" instead of "reward" is a defect; WC-01 Android "1 Days left" is
  fixed (user, 02/01/2027).
- **Not defects (user, 29/12/2026):** the Home token card staying collapsed under the header after the test scrolls a
  short Home back up (not reproduced by hand: the test's slow drags, not the app); the bell showing 1 with 2+ unread on
  the Realme 7342ffa0 (Android BrowserStack counted 6 correctly). Do not raise them again without a manual repro.
- **ATS:** the receipt system runs only Monday-Friday 9:00-21:00 IST; outside it **email forward is off** (forwarded
  receipts are not processed), so the email-card scenario is skipped as "not verifiable now", never failed.
- Passive (inbox connection) is not automated yet: only its Home banner is checked. Shelves are out of scope.

## Passive (inbox connection) (any chat)

Notes: `Docs\Passive\discovery.md`. Feature `Features\Passive\Passive.feature` (steps `Steps\Passive\`, page
`Src\Pages\Passive\`). Rules agreed with the user (20/12/2026):

- **Availability:** passive is switched on per account in Statsig (not by default for a new account). Accounts:
  `artifacts\state\passive_accounts.<RUN_PROFILE>.json` (Android local akashtesting@test.com, iOS BrowserStack
  passive@test.com). Statsig gate `Inbox_Connection` (StatsigUser = AppUserId + appVersion) is TRUE for both accounts.
  Android shows no banner after the first login on a new install (every BrowserStack session) until the app is opened
  again; `OpenLanding` relaunches the app once when the banner is missing (found 20/12/2026: S23/Pixel 8 showed it
  after a relaunch). The gate can be checked with the Statsig client key from the APK (`/v1/initialize`).
- **By design (user, 20/12/2026), not defects:** iOS alert "MSALErrorDomain error -50005" after closing the Microsoft
  sign-in; Android scan-list date MM/dd/yy ("12/20/26"). Defects: PV-01 Android Gmail/Yahoo forms accept another
  provider's address (iOS refuses); PV-02 Android banner missing after the first login on a new install. A missing
  banner is first checked with a Home pull-to-refresh (1-2 times) and the account's Statsig gate (`StatsigTool.Check`);
  only a banner that needs an app relaunch counts (user, 02/01/2027). iOS "Connect inbox" with an empty app password
  shows "Please enter your app password." (user's manual check 02/01/2027): not a defect.
- **Android BrowserStack (S23):** WebView content is not in the source, providers/scan list below the fold, taps during
  animations are lost, and a session dies after ~90 s without a command (keep-alive in the 5-min scan cooldown wait).
  Details in `Docs\Passive\discovery.md`. iOS BS and Android BS share passive@test.com: never run them in parallel.
- **2+1:** max 2 inboxes per provider (Gmail / Yahoo / Outlook) and max 3 connected inboxes in total.
- **App passwords:** use the app passwords already made for the test inboxes (in the state file, gitignored). Never
  generate new ones; the 2-Step / step-by-step guide / Generate app password buttons are only checked to open their page.
- **Whitelist:** only mails from akash.naykude@wp.numerator.com with a subject starting "Passive Testing" (anything may
  follow) are scanned (UserInboxFilters, stage-shoppix-rl-db, shop Amazon); an Amazon PDF is approved. Other stores:
  Tesco and Morrisons PDFs were submitted on 20/12/2026, result pending (ATS). Do not insert more filter rows.
- **Send the mail** with `.\Tools\Passive\send_passive_email.ps1 -To <inbox> -File <pdf> -Subject "Passive Testing ..."`
  (classic Outlook desktop profile of akash.naykude@wp.numerator.com via COM; a modal Outlook dialog blocks the Outbox).
- **Approval:** one token transaction "Receipt Approved" / shop / +30 (no separate +5 time bonus); History shows the
  passive icon; Tokens history has the entry. Needs ATS (Mon-Fri 9:00-21:00 IST); outside it the approval scenario is
  skipped as "not verifiable now".
- **Cleanup:** remove the inboxes a test connected with `python Tools\Passive\passive_tool.py remove --email <account>
  --inbox <a,b>` (= the user's `DELETE FROM AppUserEmailAccount WHERE EmailAddress=... AND AppUserId=...`, only rows of
  our test accounts; approved by the user 20/12/2026). Never touch inboxes of other people's accounts.
- **Free the test inboxes (user, 01/01/2027; any chat):** when a connect says "This email is already connected to another
  account" (or before a Passive run), `python Tools\Passive\passive_tool.py reset-inboxes` (dry run: lists the rows) then
  `... reset-inboxes --apply`: deletes the AppUserEmailAccount rows (stage-shoppix-rl-db) of the 8 test inboxes in
  `TEST_INBOXES` (theabnstuff, akashnaykude143, akashnaykude207, akashshoppix @gmail; rajiniragupathy, sazia7866quadri
  @outlook; mayank19goyal37, shoppix.testuser5 @yahoo) whatever account they are on (the user's own statements).
  `--email <test account>` / `--appid <id>` instead deletes every inbox row of that account (only our test accounts; a
  new connection then pays the tokens again, e.g. winter rain F5728A97-68D8-4EE6-98D8-230FCA0524CC). The assistant may run
  `--apply` itself when a test needs it; report the rows deleted. Run 01/01/2027: 5 rows deleted.
  After a reset every old "Passive Testing" mail of the scan inbox is scanned again and this run's mails come too late
  (fx4_L_passive: 7 min not enough). Then `python Tools\Passive\passive_tool.py clean-mails --inbox <scan inbox>
  [--older-than 60] --apply` moves this project's old "Passive Testing" mails (from akash.naykude@wp.numerator.com) to
  Trash (dry run without `--apply`). Reset the inboxes only when needed: sanity S16 expects the
  passive account's scan inbox connected (fx3_J_sanity failed after the reset).
- **Outlook** needs the Microsoft Authenticator approval: only the screen, the sign-in opening and closing it are automated.
- Connections are per device: every BrowserStack session shows the inboxes as "Connected on other device. Connect here".

## Online tab and Nulink (any chat)

Notes: `Docs\Online\discovery.md`. Feature `Features\Online\Online.feature` (steps `Steps\Online\`, page
`Src\Pages\Online\`, DB reads `python Tools\Online\nulink_tool.py stores|state|bonus|receipts --email <account>`). Rules
agreed with the user (21/12/2026):

- **Online tab** = top half email forward (active submission), bottom half "Link your account" = Nulink (retailer
  linking). A store shows only when the user's INSERT into `UserInvitations` (stage-shoppix-rl-db) offers it. Do not add,
  change or delete DB rows without need; the `DELETE FROM UserConnections ...` query is for emergencies only (not trusted).
  When the user asks to add stores to an account, run `python Tools\Online\nulink_tool.py invite --email <a,b> --stores
  "Marks & Spencer,Walmart,Uber Eats"` (INSERT INTO `UserInvitations` only for missing rows, test accounts only). `StoreInformation` has two Uber Eats rows: "Uber Eats" (vendor 1564, used by default)
  and "UberEats" (vendor 1478). akashtesting2@test.com (6311533D-...) and akashtesting3@test.com (9FEF5B4B-...)
  were offered M&S, Walmart and Uber Eats on 01/01/2027 (user's request).
- **Only Marks & Spencer** is connected, with the M&S login in `artifacts\state\online_accounts.json` (gitignored).
  That login is **not ours**: only connect and disconnect in the app; never send it mails, never change its password,
  never try a wrong password on it (wrong-details tests use an address that does not exist).
- Account: akashtesting@test.com (password `SHOPPIX_LOGIN_PASSWORD` in `.env`, changed by the user 21/12/2026) on all
  three targets: one M&S connection per account, so Online runs never go in parallel on two targets.
- Connect takes 60-80 s (DB ConnectionInProgress -> Connected); wrong details fail after ~2 min. While M&S is connected
  Nulink sends the login's old purchases every ~2 min (rejected "From more than 7 days ago"): the tests leave M&S
  disconnected at the end.
- A forwarded e-receipt cannot be tested end to end (no original receipt mails): automate as much as the app shows.
- Never tap "Accept & Connect" of Amazon / Walmart: it creates a stage connection row at once and opens the store's web
  sign-in (found in run ol_and5; it failed by itself ~10 min later). Their pages are only read.
- **Not defects (user, 02/01/2027):** Android Online tab showing the old connection state right after Back from a store
  page (it updates after a refresh or Home and back; the tests do that), and Info > "Link account" showing the email
  receipts text (that is the design). `nulink_tool.py receipts` is read only (SELECT on RetailerLinkingReceiptLog): it
  never makes receipts.

## Surveys (any chat)

Notes: `Docs\Surveys\discovery.md` (new UI, Android 14.0.0 (1798024540); iOS on hold). Rules agreed with the user (28/12/2026):

- This chat area uses only Tivian 5465 (5480, 5495, 5498 are used in another chat). Accounts: fresh
  akashshoppix+sv1798444503869@gmail.com and old akashtesting@test.com (`artifacts\state\surveys_accounts.<profile>.json`).
- **By design, not defects:** the days-left chip minimum is "1 day left" (no hours; under one day shows "0 days left");
  Retry after an answer sent offline does not recover; the Completed tab with 0 completed shows "No surveys available!".
  Also (user, 28/12/2026, build 14.0.0 (1798455111)): the "Survey completed!" buttons stack (Scratch now above Continue)
  or sit side by side depending on the screen resolution; the tutorial shows only after another account (same-account
  relogin: none); the survey notification says "It only takes 1 minutes to complete."; the tutorial says "watch your
  token add up"; the sign-out confirmation says "Are you sure you want to sign out?". Not reproduced by the user (not
  defects): a double tap opening two survey screens, the Home card staying after the last survey was completed.
- Raised: SV-03 (new surveys need pull-to-refresh). SV-14 is NOT a defect: each user survey has its own expiry
  (stage-shoppix-s-db `SurveyInstance.ExpiryDate` = created + Duration); Manage Shoppix Expiry only ends the campaign.
  Check survey availability against `SurveyInstance`, not the Manage Shoppix Expiry.
- The "incorrect access data" Tivian page only comes from our tool deleting participants: not an app defect.
- Tests: `Features\Surveys\Surveys.feature` (5 chained scenarios, steps `Steps\Surveys\`, page `Src\Pages\Surveys\`), run
  `.\Tools\Local\run_local.ps1 -Category surveys -Name <run>`. The Surveys tutorial shows the first time the tab opens
  after ANOTHER account was logged in on the phone (same-account relogin: none), so scenario 1 logs in with the "Old"
  account first. Each survey has its own notification ("Start now" of a completed one says "This survey is already
  completed"). Android Tivian checkboxes always say checked="false": the tick is read from a screenshot.
- **Android BrowserStack (Galaxy S23, Android 13; discovery 29/12/2026, `Docs\Surveys\discovery.md`):** same screens and
  texts as the Redmi. The Tivian WebView is in the source only with `allowInvisibleElements` (set by
  `SurveysPage.StartSession` in the cloud); off-screen WebView nodes then get zero height at the WebView bottom (scroll
  first). Screenshot pixels = tree bounds (window height leaves out the nav bar: scale by width only). The tick shows
  later than 400 ms (wait for it), sheets / tutorial / Home lists animate (wait until still before a tap), offline via the
  BrowserStack network API (no-network ~9 s, reset ~17 s). Run: `.\Tools\BrowserStack\run_bs.ps1 -Filter
  'TestCategory=surveys' -Name <run> -Platform android`.

## My Profile update reminder popup ("user trigger") (any chat)

Notes: `Docs\Demographics\user_trigger_discovery.md`. Feature `Features\Demographics\UpdateReminder.feature` (tag
`@user_trigger`; steps `Steps\Demographics\DemographicsSteps.UpdateReminder.cs`, page
`Src\Pages\Demographics\UpdateReminderPopup*.cs`, DB `Src\Support\UserTriggers.cs`). Rules agreed with the user (29/12/2026):

- Switched on in stage-shoppix-d-db `dbo.UserTriggers` (one row per AppUserId; TriggerTypeId 1 Household, 2 Pets,
  3 ProfileUpdate, 4 Employment, 5 ShoppingDetails). The user approved `UPDATE dbo.UserTriggers SET IsEnabled = 1,
  LastTriggerDismissedTime = DATEADD(DAY, -7, GETDATE()), CountOfTriggersDismissed = 1, TriggerTypeId = <type> WHERE
  AppUserId = '<id>'` and a one-time `INSERT` for a test account without a row; only rows of our test accounts.
- Test account: the My Profile account of the run target. Every scenario switches the reminder off afterwards, so the other
  My Profile features never see the popup; do not run this feature and another My Profile feature at the same time.
- Run: `.\Tools\Local\run_local.ps1 -Category user_trigger -Name <run>`; BrowserStack `.\Tools\BrowserStack\run_bs.ps1 -Filter
  'TestCategory=user_trigger' -Name <run> [-Platform android]` (accounts: the My Profile account of each target, trigger
  rows added 29/12/2026).
- iOS 13.0.0 differences (platform behaviour, not defects): the section's completed dialog from the popup has Continue
  (Android: Done); leaving the section unsaved and coming back from the background show the popup again at once (Android:
  only at an app start or refresh). ProfileUpdate "Let's check!" leads through all five sections to "Profile
  completed" (+40) on iOS and, since 14.0.0 (1798563578), on Android (Update reminder 5 runs on every target).
- Fixed (user's manual test + runs ut_and12/ut_and14, ut_abs6/ut_abs8, 30/12/2026, Android 14.0.0 (1798563578)): the
  ProfileUpdate "Let's check!" that opened nothing on 14.0.0 (1798445344). By design: the popup title has no "?" (the
  picture is a big question mark). The popup shows at an app start AND on a pull-to-refresh of Home. Not a defect (user,
  29/12/2026): saving the reminder's section from My Profile (popup snoozed or never opened) also pays the bonus and ends
  the reminder; it is paid only once either way.

## Settings > Continue with email (Facebook-only account) (any chat)

Notes: `Docs\Settings\ContinueWithEmail_discovery.md`. Rule `@continue_with_email` in `Features\Settings.feature` (steps
`Steps\SettingsSteps.ContinueWithEmail.cs`). Rules agreed with the user (30/12/2026):

- Budget 5 min per platform (measured 31/12/2026: Android local 4.8 (cwe_and18), iOS BrowserStack 6.6 (cwe_ios12); the user wants 3 min local / 3-5 min BrowserStack, which needs a second test Facebook account and two devices in parallel (floor on one device ~4.5 / ~6 min, Docs\Settings\ContinueWithEmail_discovery.md); iOS BrowserStack got a Facebook reCAPTCHA when Facebook runs came less than ~10-30 min apart). A captcha is not a blocker (user, 31/12/2026): never solve it, quit, wait ~25-30 min and retry in a new session (or find another way); keep Facebook runs ~30 min apart..
- Two test Facebook accounts (user, 31/12/2026): `FB_EMAIL` (Android local + iOS BrowserStack) and `FB2_EMAIL` / `FB2_PASSWORD`
  ("Akash New Shoppix", made on a phone number; Android BrowserStack, chosen by `FacebookAccount.UsesSecond`, `FB_ACCOUNT=1|2`
  forces one). FB2 needs an email (Gmail + alias) on the Facebook account before use: security codes and the Shoppix email come from it.
- Never run two targets at once on the same Facebook account. Each run registers a Facebook-only account and deletes
  it. Its email equals the Android local rewards account's email: the tests give that account `akashshoppix+fbswap@gmail.com`
  for the time of the test and restore it (approved DB swap; `artifacts\state\fb_email_swap.json`). Approved unlink statement:
  `UPDATE AppUser SET FacebookEmail=NULL, FaceBookId=NULL WHERE Id='<id>'` (stage-shoppix-p-db, only our test accounts).
- The verify link is confirmed through the API (`python Tools\Settings\verify_email.py --to <email>`).
- Facebook login: Android local Facebook app, iOS BrowserStack Safari + email security code from Gmail; Android BrowserStack gets a
  captcha. Too many logins made Meta show a "change your password" security prompt (30/12/2026). The user changed the password
  (31/12/2026) and allows the assistant to change it when Facebook asks again: set a new one, put it in `.env` `FB_PASSWORD` and
  tell the user at once. Keep Facebook logins to the test runs.
- **Few Facebook logins (user, 31/12/2026: "ek tir me kai shikar").** Each run has one credentials login (the registration); the
  Facebook re-login check reuses that session and the account is deleted from its email login (no Facebook re-check). Batch all
  fixes and run each target once (~30 min apart); verify small fixes with probes or logs, never with another Facebook run.
- "Email for notifications" needs a verified second email (user). Defects confirmed by the user (31/12/2026), retest when the new
  build comes: (1) Android row "Connect with email" vs screen "Continue with email"; (2) iOS temporary email domain shows "This
  account is already linked to a Shoppix account" instead of "Temporary email domains are not allowed"; (3) iOS accepts and
  connects a password containing the email's local part (Android refuses it). Notes: `Docs\Settings\ContinueWithEmail_discovery.md`. Not defects (user, 31/12/2026): Android Settings rows update only when Settings are opened again
  from Home ("Connect with email" gone after Home and back; "Email for notifications" after the verification needs a Home
  pull-to-refresh, retest cwe_and16); the tests do the same before checking them.

## Artifacts size (any chat)

`artifacts\` grows with every run (a ~160 MB `build_*` folder per new `-BuildDir` name, Allure HTML, Appium logs); on
31/12/2026 it had reached 12.9 GB and was cleaned to 5.2 GB. Agreed with the user (31/12/2026):

- Clean only with `.\Tools\Cleanup\clean_artifacts.ps1`: dry run by default (list + sizes); `-Apply` only after the user's
  OK. It sends everything to the Recycle Bin (never a permanent delete), stops while a test runs, keeps the last
  `-Days` (2) and touches only old `build_*` folders (not `build_sanity*`), old `*.html` / `*.pdf` reports and old
  `*_appium.log` (zipped, SHA256-checked, then the original is recycled). Never touched: `state`, `figma`, `discovery`,
  `screenshots`, `apk`, test logs, `.trx`, videos and every artifacts path named in Docs / .github / Tools / README.
- Evidence cited only outside the repository (chat, memories) goes into `Tools\Cleanup\keep.md` so it is kept.
- `run_local.ps1` / `run_bs.ps1` end with a one-line warning when `artifacts\` is over 7 GB. Old reports are not needed
  (user, 31/12/2026).
- **The assistant does the cleanup, the user only gives permission (user, 31/12/2026).** When the warning shows in a run
  output, or about once a week while working on this project, the assistant runs the dry run itself, shows the user the
  table (items + GB per kind, `artifacts\` size before and expected after) and asks. `-Apply` runs only after the user's
  explicit OK for that list; without the OK nothing is applied. Afterwards report the before / after size and skipped
  items. Emptying the Recycle Bin is also done only after the user's OK.
- Not agreed (risk to work or quality): a shared build-folder pool (parallel Android + iOS runs would overwrite each
  other's build and allure-results), compressing or deleting discovery PNGs, removing Playwright's `node.exe`.

## Approve paper receipts (any chat)

When the user asks to approve paper receipts ("paper receipt approve karo", "3 approved receipts chahiye"), run the
tool directly. It does NOT run test scenarios (user, 20/12/2026): it snaps with the app, reads the receipt Id from
the Receipt DB and sends the transcription to the queue.

- Snap + approve: `python Tools\Receipts\approve_receipt.py --snap N` (local Android device, app logged in with the
  receipts upload account akash.naykude@wp.numerator.com, phone flat). Measured 20/12/2026: 1 receipt ~30 s
  (Appium 4 + session 7 + snap 13 + DB/send/approval ~3), each extra receipt +13 s; `--keep-appium` leaves Appium
  running so the next call saves ~4 s (stop it afterwards). It prints the time per phase.
- Already pending receipts: `--email <email>` (latest), `--email <email> --all`, `--receipt-id <id>[,<id>]`;
  `--list` shows the pending ones, `--dry-run` prints the message only.
- Message = `Data\Receipts\transcription_template.json` (given by the user); only providerReceiptId (= Receipt Id),
  receiptDateTime (today or the last 5 days, unique time), total/subtotal/totalPaid (unique) and shopName (a UK
  store of `Data\Receipts\stores.json`, or `--shop`) change. Used values: `artifacts\state\approve_history.json`.
- The tool waits until the Receipt DB shows APPROVED (status 15; points are written a moment later). Approval itself
  takes ~0.3-2 s after the send.
- Needs `az login --tenant 957d766b-8558-4771-b48f-a6c9e96a639f` (wp.numerator.com account; the user approves MFA),
  office network/VPN, `pip install azure-servicebus pyodbc Appium-Python-Client`. Never approve the fresh account's
  receipts (akash002@test.com stays fresh) or anyone else's.

## Android BrowserStack is optional

Android BrowserStack is an optional target. When a test or feature already ran on Android local, do NOT run it on Android
BrowserStack (also not for the sanity suite) unless the user asks for it. The default targets are Android local and
iOS BrowserStack.

## A-Z regression (any chat)

When the user asks for a full / A-Z regression (every feature file, every test, the `@ignore` known defects too; first
run rg1231 on 31/12/2026, user away, status mails):

- Build once with `@ignore` stripped from the feature files (restore them right after the build; the 3 Continue with
  email known-defect scenarios stay ignored: each registers an extra Facebook-only account that is never deleted and
  keeps the rewards account's email swapped) into `artifacts\build_rg_L`, copy it to `build_rg_I` / `build_rg_B`.
- One lane per platform, in parallel: `.\Tools\Regression\run_lane.ps1 -Lane L|I|B -RunId <id> -BuildDir artifacts\build_rg_<lane>`
  (L = Android local Redmi, I = iOS BrowserStack, B = Android BrowserStack; BrowserStack allows 2 sessions at once).
  A lane runs one chunk per feature (`rg_<lane>_<chunk>` runs, `-SkipBuild -NoReport`) and takes the next chunk whose
  shared test accounts are free (lock files in `artifacts\regression\locks`; account groups are listed at the top of the
  script; Facebook account 1 keeps 30 min between runs). Platform-only scenarios of the other platform are N/A (filtered
  out with `TestCategory!=ios` / `!=android`). `-Only <chunk,chunk>` reruns chunks.
- Status: `python Tools\Regression\status.py <id>` (`artifacts\regression\<id>\status.html` + `results.csv`);
  `.\Tools\Regression\mail_loop.ps1 -RunId <id>` mails it every 2 h and at the end (`Tools\Mail\send_mail.ps1`, classic
  Outlook to akash.naykude@wp.numerator.com).
- The Android BrowserStack profile uses `bs://1ecfc63854c66dde92104088735a619469a33608` = 14.0.0 (1798614205), the same
  build as the Redmi (31/12/2026; the older `bs://8dbc62...` was deleted by BrowserStack after 30 days unused).
- Lessons of the first run (rg1231, 31/12/2026 - 01/01/2027; summary in `<repo parent>\Reports\01-Jan-2027\Regression\A-Z\`):
  the shared login account akashtesting@test.com is the main bottleneck (fair queue in `run_lane.ps1`: the lane waiting
  longest gets a free account); never start a 3rd BrowserStack session (2 allowed, a 3rd is refused at once); several
  platforms registering at once get stage "429 Rate limit"; a night run hit a home-IP change (DB firewall: run
  `Tools\Azure\whitelist_ip.ps1`) and a stage login block from the home IP (~1.5 h); between 00:00 and 05:30 IST the app
  shows UK dates (`Src\Support\DeviceClock.cs`). Prefer starting a regression ~12:00-14:00 IST on a weekday (ATS hours);
  for a night run, `Tools\Regression\ats_window.ps1` runs the ATS checks at 09:05 and mails the final report.
- Rerun only failed / invalid chunks with a new run id and prefix (`-RunId rr2 -Prefix rr2 -Only ...`); the final report
  merges them: `python Tools\Regression\final_report.py <out dir> rg1231 rr1231 rr2 ...`; speed audit per chunk:
  `python Tools\Regression\speed_audit.py <run id> <csv>`.
- **Rerun only the failed tests (user, 01/01/2027):** `-TestsFile <json>` (`{"L": {"auth": ["TestMethod", ...],
  "sanity": ["cat:sanity_new_user"]}, "I": {...}}`; `cat:` = a TestCategory for chained scenarios: sanity rules, the whole
  `online` chunk). Known-defect scenarios that fail again are NOT rerun: they go to the Excel
  `python Tools\Defects\regression_kd_defects.py` (Android / iOS sheets with steps, Not verified, By design, Looks fixed).
- **Login account per target (user, 01/01/2027):** Android local akashtesting@test.com, iOS BrowserStack
  akashtesting2@test.com, Android BrowserStack akashtesting3@test.com (emails confirmed 01/01/2027). `.env`
  `SHOPPIX_LOGIN_EMAIL__STAGE_IOS_BROWSERSTACK` / `__STAGE_ANDROID_BROWSERSTACK` (+ `SHOPPIX_LOGIN_PASSWORD__...`) override
  `SHOPPIX_LOGIN_EMAIL` (`Hooks.UseProfileLoginAccount`); run_lane groups A / A2 / A3, so auth, settings and menu run in
  parallel on the three targets. Online, Surveys "Old", local Passive and iOS rewards History still use akashtesting.
- Decisions of 01/01/2027: every Android brand page says "38 vouchers" = defect (AN-01, `@ignore` scenario in
  `Features\Rewards\Store.feature`); iOS pre-fills the waiting list postcode (the test types SW1A 1AA) in a new account's
  Your details = by design; Shelves is probably removed from the Home banner (check the banner against the app, not 3
  fixed slides). `sqlcmd` UPDATEs on stage `AppUser` need `-I` (QUOTED_IDENTIFIER on), else Msg 1934.
- **Free hand for blockers (user, 01/01/2027):** to save time or remove a blocker the assistant may register more test
  accounts (akashtesting4@test.com, akashtesting5@test.com ..., same password as akashtesting2) and prepare them with the
  project tools (tokens, scratchcards, surveys, Weekly challenge / Inbox connection in Statsig, email confirm, passive
  inbox reset), safely and only on our test accounts; decide safe things itself and tell the user (short status mails
  while the user is away). Record every new account and what it was given in this section.
- **Android BrowserStack may be held (user, 01/01/2027)** to give both BrowserStack sessions to iOS (two iOS lanes in
  parallel); Android is still covered by the local device. Say so in the status. **Order (user, 01/01/2027): Android
  BrowserStack stays on hold until Android local and iOS BrowserStack are complete**; iOS then uses both sessions.
- **Tools: full permission (user, 01/01/2027).** Every project tool (`Tools\...`: Statsig, tokens, scratchcards,
  surveys, notifications, passive, Nulink, approve receipt, email confirm, DB firewall ...) may be used by the assistant
  or by the tests whenever a requirement or a blocker needs it, without asking; only on our test accounts, with the DB
  limits below (exact statement, only our accounts). Tell the user what was used.
- **Pre-flight before a regression / long run:** `.\Tools\Regression\preflight.ps1` (report) and `-Fix` (safe repairs:
  DB firewall, Facebook link of the login accounts, passive scan inbox backlog). It caught nothing new on 01/01/2027
  13:38 because the problems of the night had been repaired by hand; run it first every time. Start the lanes with
  `-RerunFailed`: at the end each lane reruns its failed tests once (not known defects, not the chained online / passive
  / surveys / sanity chunks) as `<prefix>rf_*`, so a night run ends with flakes already told apart.
- Decisions of 01/01/2027 (afternoon): passive receipts are paid once per store per day (later ones +0 tokens, by
  design; Passive 3 expects +0 then); the iOS bell and the Online list update with a delay (by design; the tests refresh
  Home / go Home and back); the iOS M&S disconnect lines were a test read-depth issue (dialog read at depth 60). The
  first-receipt challenge test gives a new account the Weekly challenge with `StatsigTool.Give` (statsig_tool.py add)
  and relaunches the app. A Facebook login that completes without Cancel is undone at once
  (`FacebookAccount.UnlinkIfLinked`). The Redmi Facebook app holds two Facebook accounts (switch by requirement; "Akash
  Shoppix" was active on 01/01/2027). **Facebook cancel checks on the local device (user, 01/01/2027):** the framework
  disables the Facebook app (`pm disable-user`) for every local scenario except `@continue_with_email`, so Shoppix opens
  the browser login whose close (X) is the cancel (no Facebook login, no captcha); it is enabled again before the CWE
  tests, at run end, at process exit and in `run_local.ps1`'s `finally` (`Src\Core\FacebookApp.cs`); pre-flight `-Fix`
  enables it if a killed run left it off. Known defect AN-16 (user, 01/01/2027): an Android `surveys_list` notification
  opens a blank screen; the normal links scenario logs it, the `@known_defects` scenario checks it. Known defect AN-17
  (user, 01/01/2027): Android Nulink receipts say "Invalid receipt" with date / total "--"; Online 5 logs it, the Online 9
  known-defect scenario checks it strictly. Retest 02/01/2027: day-old receipts show correctly (akashtesting and winter
  rain), so it shows only in the first minutes after Nulink sends a purchase; still a defect (user, 02/01/2027).
  AN-14 (Android bell not counting a new notification after the app comes back from the background) is a defect
  (user, 02/01/2027), unlike IO-06. **Camera tips (user, 01/01 and 02/01/2027):** the tips show the first time the
  camera is used after a new account, an install or a data clear (by design). Tips again after "Done" of a challenge
  receipt are NOT a defect (user, 02/01/2027, not reproduced by hand; ex AN-18, like WC-02 before): the step logs it,
  relaunches the app and goes on from the challenge. The Android local first-receipt check sends a generated receipt from the gallery (the camera photo of the desk
  was rejected by stage at once). **The Realme 7342ffa0 is the user's personal phone: never use
  it for regression lanes** (user, 01/01/2027); Android local = the Redmi only.
- Decisions of 02/01/2027: a known-defect scenario that passes on every target it runs on is moved out of the known
  defects into a normal rule (no `@ignore`, no "Known defects -" title); scenarios the user calls by design / not a
  defect are deleted from the feature files. Not defects: iOS bell not counting while Home stays open (the count changes
  on a refresh), the profile-not-completed redeem message (fixed: popup "Complete your profile to redeem your voucher"
  with "View profile"). The Android Menu App Notifications known defect needs Android 13+ (POST_NOTIFICATIONS): not
  verifiable on the Redmi (Android 10). Android 10 shows "Deny & don't ask
  again" only on the second camera permission prompt.
- Decisions of 02/01/2027 (noon): AN-20 Android "View profile" on the redeem profile popup only closes it = defect.
  Receipts "No, go back" on "Don't forget!" dropping the photo and opening the camera = by design (not a defect).
  After "Deny & don't ask again" the Receipt tab only shows the toast "Permission is required to continue." = not a
  defect; a feature improvement (a way to the camera setting), listed on the Excel "Improvements" sheet.
- Reruns of 01/01/2027 (fx1-fx6): lane `J` = a second iOS BrowserStack lane (same accounts / filters as I); chunk
  `waitlist` = waiting list / registration tests that never log in (no account lock, so they do not wait for the login
  account). `final_report.py` counts J as iOS and waitlist as auth. The Redmi Facebook test linked akashtesting@test.com to
  Facebook (Settings then hides "Continue with Facebook", sanity S10 says "already registered"): unlink it with the
  approved statement and leave the Facebook tests out until the Facebook app on the Redmi is fixed. Time data: first run
  wall time L 4.0 h, B 5.7 h, iOS 7.7 h (of it 3.6 h waiting for shared accounts): per-target accounts are the next
  speed step.
- **Parallel testing (02/01/2027).** The framework has one driver per process (`TestHost.Driver`), so parallel =
  more lanes (one session / phone each), each with its own accounts. Two lanes of one platform share one chunk list:
  start `-Lane I` and `-Lane J` with the same `-RunId` (each chunk runs once; "iOS ka dusra session"). The My Profile
  account (DM) is locked per platform. Chunks are ordered ATS first, then longest first (rg1231 times): iOS test time
  ~5.2 h -> ~2.6 h wall on two sessions. Android BrowserStack Surveys "Old" = akashtesting3 (no more waiting for
  akashtesting). Online stays on akashtesting on every target: the M&S login is not ours, so it is not connected to a
  second Shoppix account. iOS Tokens history still uses akashtesting (it needs a confirmed, profile-complete account with
  a redeem); a new account for it is only worth it if iOS waits for akashtesting again.
- **Android ka dusra phone (not ready, 02/01/2027).** `run_lane.ps1 -Lane L -Device <udid> -Port 4725` runs a second
  Android phone on lane L's list (camera / Facebook chunks stay on the Redmi); `.\Tools\Local\start_emulator.ps1` boots
  the AVD with 4 GB and installs the stage APK (1 GB RAM: no touch input). The emulator (Android 16) still fails the
  login (the keyboard moves the form, the password field reports no text): fix that before using it. The Realme is
  never a lane.

## Sanity suite (any chat)

When the user asks for a sanity / app status check ("sanity karo", new build): `.\Tools\Sanity\run_sanity.ps1
-Platform both` (Android local + iOS BrowserStack in parallel; `android`, `ios` alone; `android_bs` only on request).
19 steps (`Features\Sanity\Sanity.feature`, extended 29/12/2026: at least one positive flow of every automated feature, many
checks per trip): one account is registered (waiting list + SHOPTEST), goes through Home (every part and link), Weekly
challenge, a gallery receipt upload to History, a survey (Android; iOS N/A), its notifications, all five My Profile
sections and every
account feature and is deleted; the rewards account logs in once for the menu and a redeem; the passive account opens
the passive landing; the online account checks the Online tab and connects / disconnects Marks & Spencer (Nulink; a
lock file keeps parallel runs from connecting at once; its 60-80 s wait overlaps the Online Info checks). The survey
(Tivian 5465) and the notifications are sent in the background in S05: do not run the Surveys feature at the same time
(run sanity_v14_1229: another chat's Surveys run assigned 5465 meanwhile and the sanity survey was gone). The Weekly
challenge is switched on per account (new accounts of 29/12/2026 had none): S05 checks it on the new account when it has
one, else S17 checks it on the challenge account (the other step is N/A). A second local device runs with its own Appium
port: `run_sanity.ps1 -Device 7342ffa0 -Port 4725` (systemPort 8210), so it does not touch a run on 4723.
Since 14.0.0 (1798455111) a redeem needs a complete My Profile ("Complete your profile to redeem your voucher" with "View
profile" / Cancel). The Android local rewards account akashshoppix@gmail.com was registered again on 18/12/2026 (new
AppUserId 5134FA26..., empty profile); its five My Profile sections were filled on 29/12/2026 for S15.
Its reports go to
`<repo parent>\Reports\17-Dec-2026\Sanity\<Android-Local|iOS-BrowserStack|Android-BrowserStack>\`
(`Sanity_<Platform>_17-Dec-2026_Report.pdf / _Teams.txt / _Report.html / _Allure.html`) with every area
PASS / FAIL / BLOCKED / N/A and what the sanity does NOT check.
- A new app feature is added to `Features\Sanity\coverage.json` (notAutomatedYet) at once, and gets a sanity step (max
  ~30-45 s, joined to a screen the flow already visits) when it is automated.
- After a fix, re-run only the affected rule (`-Filter 'TestCategory=sanity_new_user'` = S01-S13,
  `sanity_existing_user` = S14-S15, `sanity_connected_user` = S16-S19) and merge:
  `python Tools\Sanity\sanity_report.py <name> ios=<run1>+<run2>`.
- A BrowserStack app deleted after 30 days unused: the run shows "is not on BrowserStack any more" and lists the uploaded
  builds; use the right one (`-App bs://...` or the profile's `app`), or upload the build (`curl -u` to
  `api-cloud.browserstack.com/app-automate/upload`, keys from `.env`).

## Project tools and test services (any chat)

Every service below belongs to this project's **stage test setup** and uses only dummy stage test accounts. The keys
live in `.env` / `artifacts/state` (gitignored) on the user's machine; the project's own code reads them. Each action is
one command; when the assistant does not run it itself, it gives the user the exact command and analyses the output.

| Action | Command |
|---|---|
| Android local run (device check, Appium start/stop, result + audit + report) | `.\Tools\Local\run_local.ps1 -Filter '<filter>' -Name <run>` (or `-Category <tag>`; `-Video` for videos) |
| iOS / Android BrowserStack run (+ report) | `.\Tools\BrowserStack\run_bs.ps1 -Filter '<filter>' -Name <run> [-Platform android]` |
| Sanity suite (+ report) | `.\Tools\Sanity\run_sanity.ps1 -Platform both` |
| Probe / discovery session (local or BrowserStack) | `python Tools/Discovery/disco.py <probe> start <profile>`, then `src`, `click`, `type`, `tap`, `quit` |
| Waiting list, surveys, tokens, notifications, invites | `.\Tools\manage-shoppix.ps1 ...` (sections below) |
| AppUserId from an email (stage Profile DB, read-only) | `sqlcmd` on `STAGE_DB_SERVER` with `PROFILE_DB_USER` / `PROFILE_DB_PASSWORD`: `SELECT Id FROM dbo.AppUser WHERE Email='<email>' OR TemporaryEmail='<email>'` (an unconfirmed account has its email only in `TemporaryEmail`) |
| Confirm the email of a test account (enables voucher redeem for dummy emails; user's procedure 30/12/2026, run when the user asks for that account) | AppUserId from Profile DB, then `stage-shoppix-p-db`: `UPDATE AppUser SET TemporaryEmail=NULL, Email='<email>', IsFirstEmailConfirmed=1, ShoppixEmail='<email>' WHERE Id='<id>'` and `stage-shoppix-i-db`: `UPDATE AppUserDetails SET IsFirstEmailConfirmed=1 WHERE AppUserId='<id>'` (check first that no other AppUser has that email) |
| Remove the account security warning (voucher redeem blocked after a device change / new device, 4 days; user's procedure 30/12/2026) | `stage-shoppix-i-db`: `UPDATE AppUserDetails SET DeviceChangedDateTime = DATEADD(DAY, -5, SYSDATETIMEOFFSET()) WHERE AppUserId='<id>'` (5+ days ago, not a fixed date; only our test accounts) |
| Receipt DB (stage, read-only) | DB `stage-shoppix-r-db` (table `Receipt`, column `ProcessingState`) on `STAGE_DB_SERVER`; no SQL user: Azure AD token of the user's wp.numerator.com `az login` (tenant 957d766b-8558-4771-b48f-a6c9e96a639f, MFA), pyodbc with `attrs_before={1256: token}`. Needs office network/VPN (SQL firewall). |
| Service Bus `stage-shoppix-sb-primary` (queue `transcriptionoutput`) | same `az login`; the namespace SAS comes from `az servicebus namespace authorization-rule keys list` (never print/save it). Send only through `Tools\Receipts\approve_receipt.py` for our own test receipts. |
| Approve paper receipts (snap + approve) | `python Tools\Receipts\approve_receipt.py --snap N` (section "Approve paper receipts" below) |
| Free the passive test inboxes ("already connected to another account"; user 01/01/2027) | `python Tools\Passive\passive_tool.py reset-inboxes [--email <test account> \| --appid <id>] [--apply]` (dry run by default; section "Passive") |
| Give scratchcards (~5 s for 1-50 cards, no phone; INSERT into stage-shoppix-i-db `dbo.ScratchCard` Source 0, approved by the user 30/12/2026, only our test accounts) | `python Tools\Rewards\give_scratchcards.py --email <email> --count N [--prize random\|10\|20\|50\|100\|2000\|10000\|boo]` (`--appid`, `--list`, `--dry-run`); run directly when asked ("5 scratch cards do"). The app shows them after a Home refresh; reveal pays the prize. |
| Temporary password / confirmation mail of a test account | read by the tests from `GMAIL_ADDRESS` (`GmailReader`); test accounts are `+` aliases of it |
| Store receipt (each PDF/JPG a unique invoice, Balance Due 0) | `python Tools/Receipts/make_receipt.py --store <key\|all> [--format both\|pdf\|jpg] [--days-ago 0]` |
| Figma design of an app area (read-only: screens, PNG, texts, design vs app texts) | `python Tools\Figma\figma_read.py screens\|export\|compare --page <area>` (`Docs\Figma\README.md`) |
| Keep `artifacts\` small (dry run by default; `-Apply` only after the user's OK, Recycle Bin) | `.\Tools\Cleanup\clean_artifacts.ps1` (`-Days N`, `-Apply`; section "Artifacts size") |
| Offer Nulink stores to a test account (Online > Link your account; user's request 01/01/2027) | `python Tools\Online\nulink_tool.py invite --email <a,b> --stores "Marks & Spencer,Walmart,Uber Eats"` (names as in `nulink_tool.py stores`; only missing rows are inserted) |
| Statsig: Inbox connection (gate) / Weekly challenge (experiment) for our test accounts ("StagSig Automation"; only adds ids, user 01/01/2027) | `python Tools\Statsig\statsig_tool.py add --email <a,b>` (or `--appid`; `--gate inbox\|weekly`), check only: `... check --email <a,b>` (section "Statsig feature gates") |
| Whitelist this machine's IP on the stage SQL server (DB login / connect fails with a firewall error "Client with IP address ... is not allowed"; approved by the user 31/12/2026) | `.\Tools\Azure\whitelist_ip.ps1` (`-Check` only reports, `-Ip <ipv4>`); run it yourself, no need to ask (see "DB firewall" below) |
| Start the Android emulator with the stage build (second Android phone; emulator only, removes its Play Store app) | `.\Tools\Local\start_emulator.ps1` (`-Avd`, `-RamMb`; see "A-Z regression", Android ka dusra phone) |

**DB firewall (user, 31/12/2026).** When a stage DB connection fails because of the SQL firewall (home / mobile IP
changed), run `.\Tools\Azure\whitelist_ip.ps1` at once and retry. It only creates or moves the user's own rule
"Allow Akash Naykude" on `stage-shoppix-dbserver` (resource group `stage-shoppix-rg`, subscription
501fa2b7-aca9-45f1-8e8c-01dba0f372a1) to the current public IP. Never add, change or delete any other firewall rule,
network setting or anything else on the server, and never open the portal for it. Needs the `az login` above (MFA
once; it stays valid until the refresh token expires or a policy asks again; then give the user the MFA number).
Tell the user the old -> new IP.

Limits that do stay (ask the user first): any DB `UPDATE` / `DELETE` (say the exact statement), any non-stage
environment, and the Tivian rules below. Never print key or password values in chat or commit them.

## Statsig feature gates (any chat)

"StagSig Automation" tool (user, 01/01/2027): `python Tools\Statsig\statsig_tool.py`. Statsig console project Shoppix
(`console.statsig.com/6MpCWg2DJFpocK8156XDBd`, login `STATSIG_EMAIL` / `STATSIG_PASSWORD` in `.env`, email + password,
no MFA). When the user asks to give an account Inbox connection / Weekly challenge, run it directly.

- **Check the app first (user, 01/01/2027):** before giving an account the Weekly challenge / Inbox connection, refresh
  Home (pull down; relaunch once for the passive banner) and look: if the card / banner is already there, do not run the
  tool; only when it is missing, run `statsig_tool.py add` and relaunch the app.
- **Only add our ids and save.** Never delete, edit or reorder anything else in Statsig (rules, conditions, other ids,
  gates, keys, settings). The tool adds only missing ids and checks before Save that every old id is still there
  (otherwise it discards).
- `Inbox_Connection` (gate, the Home passive banner): rule "inbox" = App Version >= 13.0.0 AND User ID any of [...];
  our ids go into that list.
- Weekly challenge card = **experiment `Scratchcards_Weekly_Challenge`** (Experiments > Setup > Manage Overrides,
  parameter `isWeeklyChallengeEnabled`; user, 01/01/2027): ID override with group **Test**, ID type User ID, environment
  **staging**. The gate `Weely_Challenge` is NOT read by the app (0 checks); akashtesting2/3 were also put in its Pass
  overrides on 01/01/2027 before this was known (left there, nothing is deleted).
- The override table is virtualised and its Search is case-sensitive: the tool looks up each id in upper and lower case.
- `check` shows what the stage app gets (client SDK `/v1/initialize` with `STATSIG_CLIENT_KEY`, user environment tier
  staging; names are SHA-256 hashed in the response): e.g. `Inbox_Connection=True (rule id)`,
  `Scratchcards_Weekly_Challenge=True (Test)`; Control = no card (passive@test.com).
- Added on 01/01/2027: akashtesting2@test.com 6311533D-5981-405E-B66F-17B763B55809 and akashtesting3@test.com
  9FEF5B4B-4918-46D8-9943-7059FB833351 (Inbox_Connection + experiment Test/staging). App check on the Realme, 14.0.0
  (1798614205), after an app relaunch: both show the Inbox connection banner and the Weekly challenge card ("You have 4
  scratchcards to unlock!"). Login alone did not show the banner until a relaunch (as PV-02). Evidence:
  `artifacts\discovery\sg\` (sg19-sg23).
- **Verified 01/01/2027 (run fx7b_I_home_wc):** the first add on a new id worked (Manage Overrides 25 -> 26, Save, the
  app showed the card after a relaunch). `nulink_tool.py invite`'s INSERT path is still unverified on a new account.

## Figma designs (any chat)

- Shoppix Figma file (`figma.com/design/lBMYnTflvzJxBPfv7cNsan/Shoppix`) is **read-only for us** (user, 29/12/2026):
  only open, view and read pages / frames (File > Pages: Ready for dev, Individual flows, Prototype ...). Never edit,
  move, comment, request edit access or change anything in Figma. Never save the Figma login in the repository.
- How to read it in the browser (Google login by the user, Copy as PNG, clipboard save): `Docs\Figma\README.md`,
  "Browser method".
- **Design-based UI testing (user, 29/12/2026):** the UI/UX team keeps one Figma page per app area (-Tutorials hub,
  -Survey UI, -Rewards flow ...); a UI ticket is tested against its area's page. Use the read-only tool
  `python Tools\Figma\figma_read.py` (`pages`, `screens --page tutorial`, `export --page tutorial` -> PNG + texts +
  `index.md` in `artifacts\figma\<page>\`, `texts`, `compare --node <screen> --xml <app page source>`, `png`, `find`).
  Token `FIGMA_TOKEN` in `.env` (read-only scopes, expires 29/03/2027). Our view-only seat allows only a few file reads
  (429 for days): the tool keeps a snapshot in `artifacts\figma\_cache` and reuses it; use `--refresh` only when the
  design changed. Details, limits and the browser fallback: `Docs\Figma\README.md`.

## Popup icon animations (any chat)

Ticket "App should use animated popup icons" (Figma "-Other screens" > "Pop up icon animation"). Notes, the 22 checked
flows, decisions and the iOS plan: `Docs\PopupIcons\discovery.md`. Android local done 29/12/2026, retested on
14.0.0 (1798551092) 30/12/2026 with `python Tools\PopupIcons\popup_probe.py` (all rows 1-19 Fine). **Not defects (user,
30/12/2026):** Deactivate my account wrong password, Delete account wrong password and "Thanks for your receipt!" use
another symbol, so the ticket does not apply to them; do not raise them again. iOS BrowserStack done 29/12/2026 on build `bs://6727229de8c36ce61c56864499a99a5c82e83404` (13.1.0
(261224124644)), results in the same doc; report as a 22-row English list with Flow and Status Fine / Not fine.
iOS animation checks: 3 parallel disco.py probes started with `BS_APP=<build>` and `BS_REDUCE_MOTION=false` (the
profile's reduceMotion can stop Lottie), then `disco.py <probe> burst <name> 4 <crop>` (frame diff > ~1 = moving) and
`disco.py <probe> net off|on` for offline popups. Too many wrong passwords block an account for a while (wc@test.com was
blocked after 4): spread wrong-password checks over accounts.

## BrowserStack minutes are expensive

- Run only the tests that are affected by a change; never the whole suite for a small fix.
- Use short probe sessions (`python Tools/Discovery/disco.py <probe> start <profile>`) to get evidence instead of re-running long tests.
- Quit every probe session as soon as it is no longer needed.

## Working rules

- Evidence-based fixes only: page source, screenshots or logs, never guesses.
- An app behaviour that looks wrong is reported to the user as a defect candidate and kept as an `@ignore` scenario in
  the feature's known defects rule until the user decides.
- When the user says a behaviour is by design, it is not a defect.
- Analyse a failure from its evidence before re-running; never hit run after run.
- **Run discipline (user, 29/12/2026, after 3 hours of back-to-back sanity runs without updates):** before every run tell
  the user in one line what runs, why and how long; after it, report the result table at once. At most one rerun per
  fix batch on your own; any further run needs the user's go-ahead. Rerun only the failed steps (rule filter), not the
  whole suite. Never leave the user without an update for more than ~15 minutes.
- Commit, push and merge only when the user asks.
- **Auto-rotate always OFF after testing** (local Android device): rotation tests may turn it on; the framework puts it
  back OFF + portrait at run start, after every rotation scenario, at run end / process exit
  (`Src\Core\DeviceRotation.cs`, `Hooks`), in `run_local.ps1` `finally` and on `disco.py quit`. Keep this for new code.
- **Never end, reject or touch a phone call** on a test device (user, 30/12/2026): the local phones are personal and
  calls on them are the user's. Do not send KEYCODE_ENDCALL (6) or tap the dialer. If a call / dialer screen shows,
  stop the test, do no taps on it and tell the user; continue only when the user says so.
- Reply to the user in short Hinglish.
- **Keep the project simple (user, 01/01/2027).** Do not add new concepts, lane letters, run-name schemes, report names or
  test titles that the user has to learn; reuse what exists, use plain names, and explain to the user in simple words
  (e.g. "iOS ka dusra session", not "lane J").
- **Mails while the user is away (user, 01/01/2027):** in simple Hinglish. A blocker (something that stops the testing
  and needs the user) is mailed at once, not in the next status mail. The final mail says in the subject and first line,
  plainly: "Sari testing khatam ho gayi hai - seat pe wapas aao", then the short result.

## Keep every rule for all chats (any chat)

A chat's history and its session folder are not visible to other chats; only the repository is. So:

- When the user gives a lasting rule, format, correction or preference (e.g. "defects aise likho", "hamesha ...",
  "age se ..."), add it to this file in the same turn and tell the user which section changed. Do not keep it only in
  the chat or in memory.
- Scripts, templates and notes that a later chat may reuse go in the repository (`Tools\...`, `Docs\...`), never only in
  the session folder.
- **Every tool or technique is global (user, 01/01/2027).** Any new tool, script or working technique (e.g. a console /
  DB / device trick) must work from every chat, new or old: put it in `Tools\<Area>\` with a usage docstring, keep
  secrets only in `.env` / `artifacts\state` (read by the tool, never hard-coded), add a row to the "Project tools and
  test services" table and, when it has rules, a short "(any chat)" section here, in the same turn it is made.
- Before a task, check this file and `Docs\` for an earlier agreed way of doing it, and follow it.

## Defect reports for developers (any chat)

When the user asks for defects / a defect list / defects to raise to devs:

- **Defect only when reproduced 2+ times** (two runs or a retest). Seen once = "Observed once (not confirmed)" sheet,
  never in the defect list. Retest a single occurrence before calling it a defect. By design (user said) = not a defect.
- **Excel** in a date folder (user, 02/01/2027; same date format as the reports):
  `<repo parent>\Defects\<dd-Mon-yyyy>\Shoppix_<Area>_Defects_<yyyy-MM-dd>.xlsx`, evidence in
  `<repo parent>\Defects\<dd-Mon-yyyy>\<Area>_evidence_<yyyy-MM-dd>\` with files prefixed by the defect id (DM-01_...,
  OF-03_...). The generators in `Tools\Defects\` make the date folder from their `DATE` (`DATE_FOLDER`).
- Columns: ID, Title, Area, Platform (Android / iOS / Both), Severity, Description, Preconditions (account state and
  exact data), Steps to reproduce, Actual result, Expected result, Build (app version + build number, device, OS),
  Reproduced (times / runs), Evidence, Status. Plus a Summary sheet (counts per platform and severity), an
  "Observed once" sheet and a "Fixed" sheet (fixed in which build, who verified).
- Simple, easy English. **Description and steps in full detail so a developer can reproduce without asking**: exact
  screen names and button texts as in the app, exact test data (values, household size, names), every tap numbered,
  what to check at the end. Retest the written steps when the user cannot reproduce, and correct the sheet.
- Generators: `python Tools\Defects\demographics_defects.py`, `python Tools\Defects\other_features_defects.py`
  (data inside the script; copy one for a new area). Defect lists per platform in chat: Android only / iOS only / both.
- Feature notes from discovery (screens, fields, validations) live in `Docs\<Area>\`.
- **iOS and Android may react differently; that alone is not a defect.** Before reporting "differs from Android", check
  whether the iOS way still lets the user do the task. Writing steps for iOS, use the iOS way. By design (user, 18/12/2026):
  - iOS: while one item is selected/marked (e.g. a child marked for deletion, 'None of them' in Shopping details), the
    others are disabled; untick the first one, then pick another.
  - iOS: an empty number of dogs hides the follow-up dog questions and disables Next.
  - iOS: a lower case postcode stays lower case while typing; after saving and reopening it shows in capitals.
  - Household: after 'I live alone', choosing to share again pre-fills size 1 and 1/0 or 1/1 on question 3.
- Agreed Demographics rules (user, 18/12/2026): a date of birth more than 100 years ago and a Household birth year of
  1900 must be accepted and saved; a dog of 12-17 months is under 18 months AND 'From 1 to 3 years', so the youngest
  dog offers both 'Less than 1 year' and 'From 1 to 3 years' (iOS is correct). A too short phone (123) on Android was
  not reproducible: not a defect.
- Demographics status on Android 14.0.0 (1798445344) (user, 28/12/2026): DM-03 (+44 phone refused) stays open, to be
  fixed in a future build; DM-09 (Employment text accepts only spaces / 300 characters) is NOT a defect for now;
  DM-06 ('Ak1sh' saved) and DM-07 (Address Line 1 '@@@' saved) are NOT defects (user, 29/12/2026: the app works this
  way; do not raise them again). Fixed on this build (seen passing 28/12/2026):
  DM-02, DM-04 (date of birth over 100 years saved), DM-05 (youngest dog also offers 'From 1 to 3 years'), DM-12 (full
  stop). Candidate with the developers: 'Full time education' is saved as WorkingSituationId 14, which is 'Retired' in
  stage-shoppix-d-db `dbo.WorkingSituation` and in the backend enum (14 Retired, 15 Full time education). Confirmed
  29/12/2026: the app's own ids are employment_workingSituation_option_14 = 'Full time education', _option_15 = 'Retired',
  and saving 'Retired' stores 15 (swap). Also fixed on Android 14.0.0 (29/12/2026): the empty Gender placeholder ('Please
  select an option') and Household 'Non Binary'. NOT a defect (user, 29/12/2026, by design): the Household person name
  accepts '@@', 'D4d' and 51 letters; do not raise it again.
  Sheet: `python Tools\Defects\demographics_defects.py` (Shoppix_Demographics_Defects_2026-12-29.xlsx, 2 open defects,
  to be fixed in a future build (user, 29/12/2026): +44 phone, WorkingSituation swap). Fixed on iOS 13.1.0 (261224124644)
  (tickets 225722 / 225719, run tk_ios1 30/12/2026): the iOS Household ethnicity pre-fill, the iOS redeem dialog "Amazon"
  instead of "Amazon.co.uk" and the iOS no-scratchcards "you can" lower case; the tests now check them strictly on every
  target (no iOS workaround), and the iOS BrowserStack profile uses this build.
- A status-update sheet for developers (e.g. "latest status on v14") lists ONLY open, valid defects: no not-a-defect
  items, no fixed ones, no "Fixed" sheet (user, 18/12/2026). Number its defects again from DM-01 with no gaps (old IDs
  are not kept).
- Defect sheet generators: Demographics `Tools\Defects\demographics_defects.py` (2 open, see above), other features
  `Tools\Defects\other_features_defects.py` (6 Rewards defects agreed 18/12/2026; its 2 iOS items, the redeem dialog
  "Amazon" and the no-scratchcards "you can", are fixed on iOS 13.1.0, see above). Every other item of the 17/12/2026 sheets
  (incl. the TokenCounterNew crash, the iOS legal-link Safari, the welcome scratchcard balance, the change password
  spinner, tapping outside the redeem dialog, Check now > Get rewards) is NOT a defect: do not raise it again without
  new evidence reproduced 2+ times.

## Assign surveys (any chat)

When the user asks to assign / add N surveys to an app user ("<email or app user id> isko 10 survey assign karo"), run it
directly (no questions, no code changes):

- Email: `.\Tools\manage-shoppix.ps1 assign-survey --email <email> --count N`
- App user id: `.\Tools\manage-shoppix.ps1 assign-survey --appid <id> --count N`
- Several users: comma-separated (`--email a@x.com,b@y.com`); count is per user (1-50, default 5).

Each run replaces the previous assignment of that survey (all its old Tivian participants are deleted). Report the app
user id, the emails added, the Manage Shoppix result and the total time. If Microsoft asks for MFA, give the user the
printed number.

- **Other survey (user, 28/12/2026):** when 5465 is busy in another chat (or the user names another survey), add
  `--qb 5498` (or `--qb 5495` / `--qb 5480`), e.g. `assign-survey --qb 5498 --email <email> --count 5 --name "Survey for automation by
  AkashNaykude"`. First check with `surveys --qb <id> --top 3` that it is not in use (launched and not expired). Each
  survey has its own lock, so two chats can assign at once on different surveys.
- **Different settings per survey (user, 28/12/2026):** `--name`, `--tokens` (1-1000), `--minutes` (survey time),
  `--duration-days` / `--duration-hours` and `--expiry-days` (1-60). These belong to one survey copy, so all its users
  get the same values; N surveys with N different settings need N survey ids (one assignment per id).
- `--expiry-minutes N` (1-1440) sets the Expiry in minutes; the tool sends Expiry in **UTC** (Manage Shoppix keeps survey
  times in UTC). The app follows each user survey's own expiry (`SurveyInstance.ExpiryDate` = sent time + Duration; chip
    "N days left", minimum "1 day left"); the Manage Shoppix Expiry only ends the campaign (`Docs\Surveys\discovery.md`).

Tests use the same code in-process: `SurveyAssigner.AssignAsync(new[] { emailOrAppId }, count)`
(`Src/ManageShoppix/SurveyAssigner.cs`; no MFA wait, file lock so only one assignment runs at a time). Rewards tests that
run out of scratchcards assign surveys this way and complete them (+1 scratchcard each).

## Give scratchcards (any chat)

When the user asks for scratchcards on an account ("<email> pe 5 scratch card do", "winter rain pe 2 scratch card"), run
the tool directly (no questions, no code changes, no phone):

- `python Tools\Rewards\give_scratchcards.py --email <email> --count N` (or `--appid <id>`; 1-50 cards, ~5 s).
- Prize: `--prize random` (default, like the backend: 10 tokens 34 %, 20 13 %, 50 6 %, 100 2 %, rest "Boooooooooo!")
  or a fixed `10`, `20`, `50`, `100`, `2000`, `10000`, `boo`. `--list` shows the account's unrevealed cards,
  `--dry-run` adds nothing.
- How: INSERT into stage-shoppix-i-db `dbo.ScratchCard` (Source 0 = a normal card), approved by the user 30/12/2026 for
  our test accounts only (the tool refuses other emails). The app shows the cards after a Home refresh; the normal reveal
  pays the prize (verified 30/12/2026 on Android: +20 in Tokens history). It skips the card notification; use completed
  surveys (section "Assign surveys") when the real issue flow itself is under test.
- Account nicknames: "winter rain" = akash.naykude@wp.numerator.com (forward address winter-rain@staging.shoppix.me).
- Report the account, the cards and prizes added, unrevealed before -> after and the time. Needs the office network / VPN.

## Add tokens / send notifications (any chat)

Same way, run directly when asked ("<email or id> ko 500 tokens add karo", "<email> ko notification bhejo"):

- Tokens: `.\Tools\manage-shoppix.ps1 add-tokens --email <email> --tokens N` (`--reason`, `--description` optional).
- Notification: `.\Tools\manage-shoppix.ps1 send-notification --email <email> --heading "..." --message "..."`
  (`--screen home` default). Push is always on. "Sare notifications" = `--screen all` (one per app screen, in parallel;
  use `{n}` / `{screen}` in the heading, e.g. `--heading "Test {n} - {screen}"`).
- Report the app user id, the result counts and the time. Tests call the static `BulkLoadApi.AddTokensAsync(users,
  tokens)` / `BulkLoadApi.SendNotificationsAsync(users, heading, message, screens)` (`Src/ManageShoppix/BulkLoadApi.cs`,
  users = emails or app user ids, no MFA wait).

## Waiting list (any chat)

- Waiting list commands: `.\Tools\manage-shoppix.ps1 waiting-list status` / `on` (threshold 2). Never `off` (rule below).
- **The waiting list is always ON with live buyers threshold 2 (since 17/12/2026, permanent).** Stage was attacked and
  the waiting list stops attackers from creating accounts. Never turn it OFF or change the threshold, not even for a
  test run, and never propose it: it is not needed, because a new user can always be registered with the referral
  code SHOPTEST (below). Tests that "need the waiting list OFF" use the SHOPTEST path instead. Check with
  `waiting-list status`.
- While it is ON, register with the referral code SHOPTEST: the waiting list form with SHOPTEST opens the registration
  form with the email and the code filled in, and submitting it creates the account (tutorial follows). Fixed in
  Android 14.0.0 (1797496376) (Android observations 2 and 3, verified manually by the user 17/12/2026); 13.0.0
  (1796637813) still opens the form empty and goes back to the waiting list (runs wlref_and1-3). The framework uses this
  path itself (`AccountFlows.PassWaitingListWithReferral`), so registration tests run while the waiting list is ON on a
  fixed build.
- Invitations: `.\Tools\manage-shoppix.ps1 invite --registered-from <yyyy-MM-dd>` lists invite ids (no emails);
  `--invite-id <ids>` invites them. Only invite our own test entries (e.g. registered today by our tests), never
  random real waiting list users.
- Tests: `await using var on = await WaitingListApi.TurnOnForTestAsync();` (puts the previous threshold back on dispose).
- **Waiting list form limit (user, 28/12/2026):** after many submits from one device in a short time (~8-10), every new
  email gets "Sorry, something went wrong, please try again later". This is a limit, not a defect: keep waiting list
  checks to a few submits, and never report this error without a retest on another device or after a pause.
- **Retest a backend fix on 2+ accounts** (e.g. a new account and an older one, with and without `+` in the email)
  before saying "not fixed" (BE unconfirmed-email waiting list fix: one `+` account looked not fixed at 12:45, the
  user's account and two others were blocked correctly at 13:00).
- Waiting list entries live in Azure Table Storage `stageshoppixwlstor` (resource group `stage-shoppix-rg`, subscription
  501fa2b7-aca9-45f1-8e8c-01dba0f372a1), tables `WaitingList` and `WaitingListInvites`. Read-only; needs
  `az login` with the user's wp.numerator.com account (MFA), the default az login has no access.

## Tivian survey site (test.surveys.shoppixapp.com) - outside organisation

- Tivian is not our website. The only projects we may use are the user's own: **5465 "Shoppix Naykude Dummy Survey"**
  (the permanent default), **5480** "Copy of Shoppix Naykude Dummy Survey", **5495** and **5498** (allowed by the user 28/12/2026). Never open, read, modify, delete or
  otherwise touch any other project.
- Inside these projects, do nothing beyond what the user approved: participant administration for survey assignment
  (delete all participants at the start of each run, then add the requested ones).
- Manage Shoppix may only use QB 5465, 5480, 5495 and 5498 (all ours, used as the situation needs); never touch other surveys.
- Never open GET action links (`act=change_status`, `act=copy`, `act=createversion`, `proc_mark`, delete actions) unless
  the user asked for that exact action on one of these projects.
