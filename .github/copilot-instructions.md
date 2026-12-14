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

1. **Discovery first** on Android local (`artifacts/tools/disco.py`): every screen, field, validation, alert and
   conditional logic. No guessing.
2. **Test list with the user.** Propose the list, then self-review it like a senior tester for missed positive,
   negative, functional, logical and cross-feature cases. Write feature files only after the user approves.
3. **Feature files reviewed before code.** One folder per area, one feature file per option, `Rule:` blocks and tags
   per option, user-friendly scenario titles.
4. **Write code with iOS in mind:** shared page + `Page.Android.cs` / `Page.Ios.cs`; platform-neutral steps.
5. **Order:** Android local, then iOS BrowserStack, then Android BrowserStack, using the tested Android code as reference.
6. **First run of a feature is start to end**, including the `@ignore` known-defect scenarios once.
7. **Test data:** a scenario that changes account data puts the original back inside the scenario (no long restore
   afterwards). Accounts whose data tests change are one per `RUN_PROFILE`, so Android and iOS can run in parallel.
   While the waiting list is ON, fresh registration is impossible and fresh-account tests skip.

## BrowserStack minutes are expensive

- Run only the tests that are affected by a change; never the whole suite for a small fix.
- Use short probe sessions (`artifacts/tools/disco.py`, local and gitignored) to get evidence instead of re-running long tests.
- Quit every probe session as soon as it is no longer needed.

## Working rules

- Evidence-based fixes only: page source, screenshots or logs, never guesses.
- An app behaviour that looks wrong is reported to the user as a defect candidate and kept as an `@ignore` scenario in
  the feature's known defects rule until the user decides.
- When the user says a behaviour is by design, it is not a defect.
- Analyse a failure from its evidence before re-running; never hit run after run.
- On long work, give short progress updates; never stay silent for an hour.
- Commit, push and merge only when the user asks.
- Reply to the user in short Hinglish.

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
- **Always leave it OFF (2000)** at the end of any work; check with `waiting-list status`.
- Invitations: `.\Tools\manage-shoppix.ps1 invite --registered-from <yyyy-MM-dd>` lists invite ids (no emails);
  `--invite-id <ids>` invites them. Only invite our own test entries (e.g. registered today by our tests), never
  random real waiting list users.
- Tests: `await using var on = await WaitingListApi.TurnOnForTestAsync();` (turns it off again on dispose).

## Tivian survey site (test.surveys.shoppixapp.com) - outside organisation

- Tivian is not our website. The only project we may use is **5465 "Shoppix Naykude Dummy Survey"** (the permanent
  default). Never open, read, modify, delete or otherwise touch any other project.
- Inside 5465, do nothing beyond what the user approved: participant administration for survey assignment (delete all
  participants at the start of each run, then add the requested ones).
- Manage Shoppix may only use QB 5465 and 5498 (both ours, used as the situation needs); never touch other surveys.
- Never open GET action links (`act=change_status`, `act=copy`, `act=createversion`, `proc_mark`, delete actions) unless
  the user asked for that exact action on 5465.
