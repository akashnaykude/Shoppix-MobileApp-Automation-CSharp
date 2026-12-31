# My Profile update reminder popup ("user trigger") - discovery

Android 14.0.0 (1798445344), Redmi OZ4L75ORKZ5DH6ZL, 29/12/2026 (probe `ut`, `artifacts\discovery\ut\`). iOS: not
discovered yet. Feature: `Features\Demographics\UpdateReminder.feature`, steps
`Steps\Demographics\DemographicsSteps.UpdateReminder.cs`, page `Src\Pages\Demographics\UpdateReminderPopup*.cs`, DB
`Src\Support\UserTriggers.cs`.

## Switching it on (stage DB)

`stage-shoppix-d-db`, one row per app user (PK `AppUserId`):

| Table | Columns |
|---|---|
| `dbo.UserTriggers` | AppUserId, TriggerTypeId (tinyint), LastTriggerDismissedTime (datetimeoffset, NULL = never), CountOfTriggersDismissed (tinyint), IsEnabled (bit) |
| `dbo.UserTriggerType` | 1 Household, 2 Pets, 3 ProfileUpdate, 4 Employment, 5 ShoppingDetails |

The user's query (29/12/2026) to show it: `UPDATE dbo.UserTriggers SET IsEnabled = 1, LastTriggerDismissedTime =
DATEADD(DAY, -7, GETDATE()), CountOfTriggersDismissed = 1, TriggerTypeId = <type> WHERE AppUserId = '<id>'`. A new
account needs a one-time `INSERT` first (`UserTriggers.Set` does it). Test account: the My Profile account of the run
target (Android local akashshoppix+dm1796805396439@gmail.com, AppUserId FDCF0F4E-DD9B-4CAA-8F93-04420BF22F4E, row added
29/12/2026). The tests switch it off after every scenario (other My Profile features must not see the popup).

## When it shows

- At an app start (cold start), ~1 s after Home (measured 8.0-8.4 s after activate on the Redmi), and on a pull-to-refresh
  of Home (the user's rule, 29/12/2026; probe r01-r03: shown ~3.2 s after the drag, not shown after "Remind me later").
  Not on a resume from the background.
- Only when `IsEnabled = 1` and `LastTriggerDismissedTime` is NULL or 48+ hours ago (47 h 55 min: none, 48 h 5 min:
  shown; boundary checked with counts 1 and 2). `IsEnabled = 0`: never.
- While it shows, the page source holds only the dialog (no Home ids): `AccountFlows.Detect` treats it as Home.

## The popup

- Dialog `dialog_pet_trigger` (Household: `dialog_baby_trigger`, same look): picture `ivLogo` (question mark), title
  `tv_title` "Have you updated your profile" (no question mark: by design, the picture is a big question mark; user
  29/12/2026), text `tv_sub_title` "Take a quick
  moment to make sure your profile is up-to-date and get N bonus tokens as a thank you!" (N = 40 for ProfileUpdate, 20 for
  the others), buttons `btn_Profile` "Let’s check!" and `btn_later` "Remind me later".
- Modal: phone back and a tap outside keep it.
- "Remind me later": closes it, `CountOfTriggersDismissed` + 1, `LastTriggerDismissedTime` = now, still enabled. From a
  count of 5 (5, 255 checked) the popup shows only "Let’s check!".

## Let's check! and the reward

| Type | Let's check! opens | Reward when the section is saved |
|---|---|---|
| 1 Household | Household (question 1 of 6) | 63 "Household Updated" +20 |
| 2 Pets | Pets (question 1 of 2) | 64 "Pets Updated" +20 |
| 3 ProfileUpdate | nothing on 14.0.0 (1798445344) (defect, confirmed by the user 29/12/2026); FIXED in 14.0.0 (1798563578): leads through all five sections to "Profile completed" | 62 "Profile Updated" +40 |
| 4 Employment | Employment (question 1) | 66 "Employment Updated" +20 |
| 5 ShoppingDetails | Shopping details | 67 "Shopping Details Updated" +20 |

- Saving the section (no change needed) switches the reminder off: IsEnabled 0, count 0, time NULL; the token is paid at
  once (`stage-shoppix-i-db dbo.[Transaction]`) and Home shows the new balance.
- The completed dialog of a section opened from the popup has **Done** (to Home); opened from My Profile it has
  **Continue** (to My Profile).
- Saving the section from My Profile while its reminder is on (in the 48 h snooze) also ends it and pays: by design, not a
  defect (user, 29/12/2026: the bonus is paid only once, with or without the popup).
- Saving another section changes nothing (no reward, reminder stays).
- ProfileUpdate (type 3): saving Your details, Household, Employment or Pets does not end it; saving **Shopping details**
  (also alone, without the others) ends it and pays 62 "Profile Updated" +40 (probe p/q 29/12/2026, 2x). The user
  expected all five sections: waiting for the user's decision.
- Leaving the section unsaved (top back) returns to Home; the row is unchanged and the popup comes again at the next start.

## iOS (BrowserStack iPhone 17, iOS 26, app 13.0.0 (261209114313); probe ui, 29/12/2026)

Test account: akashshoppix+dm1796810116403@gmail.com (AppUserId 33089001-82B9-4AE6-85A6-308EBBEB518E, row added
29/12/2026). Android BrowserStack: akashshoppix+dm1796810116546@gmail.com (F7245393-959E-4EB9-92F9-9FE73D9CAA78, row added).

- Same popup, texts and rules (48 h, count 5 = only "Let’s check!", pull-to-refresh shows it, tap outside keeps it). The
  popup's StaticTexts and Buttons are `visible="true"`; Home stays in the tree with `visible="false"`. The picture is not
  in the tree.
- The section's completed dialog opened from the popup has **Continue** (Android: Done); both lead to Home.
- Leaving the section unsaved (Back) and coming back from the background show the popup again at once (Android: only
  at the next start or refresh; run ut_ios1). Platform behaviour.
- Employment opened from its reminder right after the popup showed was a page without its question in runs
  ut_ios2-5 ("Question 1 out of 10", one "Enter text here" field); by hand it opens normally: NOT a defect (user,
  29/12/2026). The test goes Back and taps Let's check! once more when it happens.
- **ProfileUpdate (type 3): "Let’s check!" opens Your details, and Next leads through Household, Employment, Pets and
  Shopping details (no dialog in between) to "Profile completed" + Continue (Home); +40 "Profile Updated", reminder
  off.** Android does the same since 14.0.0 (1798563578) (dialog button Done; Pets -> Shopping details can take ~5 s
  with Next disabled while it saves, runs ut_abs7 / ut_and13).
- Your details opened from the popup loads its saved answers ~4+ s late (gender empty, Next disabled at the first read).
- Shopping details saved as "None of them" opens with nothing picked and Done disabled (by design): the tests pick
  "None of them" again (same answer).
## Speed (Android local)

- An app start costs ~7.5 s (terminate ~0.9 s, activate ~0.4 s, app start). Page reads without UiAutomator's idle wait
  (`UpdateReminderPopup.FastReads`): the Home read after a start took 3.4 s with it.
- Without the idle wait a read during the start can show the launcher: wait for Home or the popup
  (`WaitForHomeOrPopup`) instead of the generic return-to-Home (it re-activated the app 39 times, run ut_and3).
- "Not shown" is checked for 3 s after Home (the popup came 0.9-1.4 s after Home).
