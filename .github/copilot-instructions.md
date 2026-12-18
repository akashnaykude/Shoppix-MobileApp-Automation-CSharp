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
  | Sanity suite (12 steps, all areas) | 12 min (measured 7.9) | 18 min (measured 11.2) | 15 min (proposed; measured 7.6) |
  | Rewards (all 6 feature files, 33 tests) | ~17 min (accepted by the user 18/12/2026; measured 16.9 in rw_and_f3) | 20 min (user target 18/12/2026; measured 16.2 in rw_ios_f4 with the lean iOS source and the tokens history account) | 20 min (user target 18/12/2026; measured 15.3 in rw_andbs_f1) |
  | Notifications (3 tests, one batch of 14 notifications checks bell, list, links and read state; user 18/12/2026) | 5 min (measured 4.8, run nt_and6) | 5 min; measured 5.5-5.9 (runs nt_ios8/9), accepted by the user 18/12/2026 | 5 min; measured 5.8-6.5 (runs nt_abs3/4), accepted by the user 18/12/2026 |

  Rewards: an account's first open of Scratchcards / "Check now" shows the "Get rewards" intro (first-time
  tutorial). This is by design, not a defect.

  The user accepted these measured times for now (12/12/2026); closing the gaps is on hold.
  Long waits after Done (run dm_and_full3, 12-52 s) are not proven to be server time: a probe saved in 1.4-4.5 s. Do
  not subtract them from measured times without evidence.

  Lower targets (Household 6, Employment 5, Pets 2) need tests split over a second device in parallel.

  When a feature has no budget yet, propose one before building it.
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

## Test reports for the manager (any chat, every run)

Every run of `run_local.ps1` / `run_bs.ps1` (regression, one feature, a few tests) ends with a shareable report, made
automatically by `Tools\Reports\publish_run.ps1` (`Tools\Reports\test_report.py`; names in `Tools\Reports\report_names.py`).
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
- After a run, tell the user the report folder and the Teams message.

## Android BrowserStack is optional

Android BrowserStack is an optional target. When a test or feature already ran on Android local, do NOT run it on Android
BrowserStack (also not for the sanity suite) unless the user asks for it. The default targets are Android local and
iOS BrowserStack.

## Sanity suite (any chat)

When the user asks for a sanity / app status check ("sanity karo", new build): `.\Tools\Sanity\run_sanity.ps1
-Platform both` (Android local + iOS BrowserStack in parallel; `android`, `ios` alone; `android_bs` only on request).
12 steps (`Features\Sanity\Sanity.feature`): one account is registered (waiting list + SHOPTEST), goes through every
account feature and is deleted; the rewards account logs in once for My Profile, the menu and a redeem. Its reports go to
`<repo parent>\Reports\17-Dec-2026\Sanity\<Android-Local|iOS-BrowserStack|Android-BrowserStack>\`
(`Sanity_<Platform>_17-Dec-2026_Report.pdf / _Teams.txt / _Report.html / _Allure.html`) with every area
PASS / FAIL / BLOCKED and what the sanity does NOT check.
- A new app feature is added to `Features\Sanity\coverage.json` (notAutomatedYet) at once, and gets a sanity step (max
  ~30-45 s, joined to a screen the flow already visits) when it is automated.
- After a fix, re-run only the affected rule (`-Filter 'TestCategory=sanity_new_user'` = S01-S08,
  `sanity_existing_user` = S09-S12) and merge: `python Tools\Sanity\sanity_report.py <name> ios=<run1>+<run2>`.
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
| AppUserId from an email (stage Profile DB, read-only) | `sqlcmd` on `STAGE_DB_SERVER` with `PROFILE_DB_USER` / `PROFILE_DB_PASSWORD`: `SELECT Id FROM dbo.AppUser WHERE Email='<email>'` |
| Temporary password / confirmation mail of a test account | read by the tests from `GMAIL_ADDRESS` (`GmailReader`); test accounts are `+` aliases of it |
| Store receipt (each PDF/JPG a unique invoice, Balance Due 0) | `python Tools/Receipts/make_receipt.py --store <key\|all> [--format both\|pdf\|jpg] [--days-ago 0]` |

Limits that do stay (ask the user first): any DB `UPDATE` / `DELETE` (say the exact statement), any non-stage
environment, and the Tivian rules below. Never print key or password values in chat or commit them.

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
- On long work, give short progress updates; never stay silent for an hour.
- Commit, push and merge only when the user asks.
- **Auto-rotate always OFF after testing** (local Android device): rotation tests may turn it on; the framework puts it
  back OFF + portrait at run start, after every rotation scenario, at run end / process exit
  (`Src\Core\DeviceRotation.cs`, `Hooks`), in `run_local.ps1` `finally` and on `disco.py quit`. Keep this for new code.
- Reply to the user in short Hinglish.

## Keep every rule for all chats (any chat)

A chat's history and its session folder are not visible to other chats; only the repository is. So:

- When the user gives a lasting rule, format, correction or preference (e.g. "defects aise likho", "hamesha ...",
  "age se ..."), add it to this file in the same turn and tell the user which section changed. Do not keep it only in
  the chat or in memory.
- Scripts, templates and notes that a later chat may reuse go in the repository (`Tools\...`, `Docs\...`), never only in
  the session folder.
- Before a task, check this file and `Docs\` for an earlier agreed way of doing it, and follow it.

## Defect reports for developers (any chat)

When the user asks for defects / a defect list / defects to raise to devs:

- **Defect only when reproduced 2+ times** (two runs or a retest). Seen once = "Observed once (not confirmed)" sheet,
  never in the defect list. Retest a single occurrence before calling it a defect. By design (user said) = not a defect.
- **Excel** in `<repo parent>\Defects\Shoppix_<Area>_Defects_<yyyy-MM-dd>.xlsx` (always this folder), evidence in
  `<repo parent>\Defects\<Area>_evidence_<yyyy-MM-dd>\` with files prefixed by the defect id (DM-01_..., OF-03_...).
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
- A status-update sheet for developers (e.g. "latest status on v14") lists ONLY open, valid defects: no not-a-defect
  items, no fixed ones, no "Fixed" sheet (user, 18/12/2026). Number its defects again from DM-01 with no gaps (old IDs
  are not kept).
- Final lists agreed with the user (18/12/2026): Demographics 12 defects (`Tools\Defects\demographics_defects.py`),
  other features 6 Rewards defects (`Tools\Defects\other_features_defects.py`). Every other item of the 17/12/2026 sheets
  (incl. the TokenCounterNew crash, the iOS legal-link Safari, the welcome scratchcard balance, the change password
  spinner, tapping outside the redeem dialog, Check now > Get rewards) is NOT a defect: do not raise it again without
  new evidence reproduced 2+ times.

## Assign surveys (any chat)

When the user asks to assign / add N surveys to an app user ("<email or app user id> isko 10 survey assign karo"), run it
directly (no questions, no code changes):

- Email: `.\Tools\manage-shoppix.ps1 assign-survey --email <email> --count N`
- App user id: `.\Tools\manage-shoppix.ps1 assign-survey --appid <id> --count N`
- Several users: comma-separated (`--email a@x.com,b@y.com`); count is per user (1-50, default 5).

Each run replaces the previous 5465 assignment (all old Tivian 5465 participants are deleted). Report the app user id,
the emails added, the Manage Shoppix result and the total time. If Microsoft asks for MFA, give the user the printed number.

Tests use the same code in-process: `SurveyAssigner.AssignAsync(new[] { emailOrAppId }, count)`
(`Src/ManageShoppix/SurveyAssigner.cs`; no MFA wait, file lock so only one assignment runs at a time). Rewards tests that
run out of scratchcards assign surveys this way and complete them (+1 scratchcard each).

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

- "Waiting list on/off karo": `.\Tools\manage-shoppix.ps1 waiting-list on` (threshold 2) / `off` (2000) / `status`.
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
- Waiting list entries live in Azure Table Storage `stageshoppixwlstor` (resource group `stage-shoppix-rg`, subscription
  501fa2b7-aca9-45f1-8e8c-01dba0f372a1), tables `WaitingList` and `WaitingListInvites`. Read-only; needs
  `az login` with the user's wp.numerator.com account (MFA), the default az login has no access.

## Tivian survey site (test.surveys.shoppixapp.com) - outside organisation

- Tivian is not our website. The only project we may use is **5465 "Shoppix Naykude Dummy Survey"** (the permanent
  default). Never open, read, modify, delete or otherwise touch any other project.
- Inside 5465, do nothing beyond what the user approved: participant administration for survey assignment (delete all
  participants at the start of each run, then add the requested ones).
- Manage Shoppix may only use QB 5465 and 5498 (both ours, used as the situation needs); never touch other surveys.
- Never open GET action links (`act=change_status`, `act=copy`, `act=createversion`, `proc_mark`, delete actions) unless
  the user asked for that exact action on 5465.
