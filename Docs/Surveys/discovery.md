# Surveys (new UI) - discovery, Android local

Build: Android 14.0.0 (1798024540), new Surveys UI (released 23/12/2026). Device: Redmi OZ4L75ORKZ5DH6ZL. Date: 28/12/2026.
iOS: on hold (no iOS build with the new UI yet).

Evidence: `artifacts\discovery\sv\` (s00-s157 `.xml` + `.png`), Appium log `artifacts\runs\sv_disco_appium.log`.

## Accounts and test data

| Role | Account | Notes |
|---|---|---|
| Fresh | akashshoppix+sv1798444503869@gmail.com (registered 28/12/2026 via waiting list + SHOPTEST) | AppUserId B0D25F16-69A6-4040-B8F9-99F9F150D277; login in `artifacts\state\surveys_accounts.stage.android.local.json` |
| Old | akashtesting@test.com | AppUserId C338F8EA-0937-47FA-AEC2-52288F533A62; 500k+ tokens, Weekly challenge, Nulink history |

- Surveys come from `.\Tools\manage-shoppix.ps1 assign-survey --email <a>,<b> --count N [--expiry-days D | --expiry-minutes M]
  [--tokens T] [--name "..."] [--minutes M] [--duration-days D --duration-hours H]` (Tivian 5465 = one mandatory
  question "Select data" with 6 checkboxes). The card chip "N days left" = Duration; "Takes approximately N minutes" =
  `--minutes`. **This chat uses only 5465** (5480, 5495, 5498 are in use in another chat; user 28/12/2026).
- **Every assign deactivates the previous 5465 copy and deletes ALL its Tivian participants.** An assign from another chat
  wipes the surveys of every other account (28/12/2026 13:33: our 12 surveys broke). Assign all accounts of a run in ONE
  call and never assign from two chats at the same time.
- A deactivated copy also removes its surveys from the user's **Completed** tab at once.

## Screens

| Screen | What is on it | Locators (Android) |
|---|---|---|
| Surveys tutorial (first open of the tab after every login; also the list's Info button and Settings > Tutorials > How-To > Complete surveys) | back arrow; "Surveys"; "Share your opinion, earn tokens"; "Quick questions, quick rewards - answer a few and watch your token add up."; image; 3 steps: What are surveys? / How do I get them? / Where do I find mine?. No CTA button, no bottom bar | ids `tutorial_surveys_*` (button_back, text_heading, text_subtitle, text_description, image_hero, step_1..3) |
| Surveys list (tab "Surveys", title "Survey") | back arrow (desc `Back`), Info (desc `Info`), segmented tabs "Available (NN)" / "Completed (NN)", cards | **no resource-ids** (Compose): texts / desc; a card is a clickable View holding the texts |
| Available card | icon, "N day(s) left" chip, "N tokens" chip, in-app name (wraps, no truncation), "Takes approximately N minutes.", arrow | whole card clickable; arrow not separately clickable |
| Empty Available | image, "No surveys available!", "Submit your receipts to see available surveys and get the chance to earn more tokens", "Submit receipt now" | texts |
| Completed tab | card: name, "Earned N tokens", "Earned 1 scratchcard", arrow; info box "Completed surveys will be available for a limited time and will then be automatically removed."; with 0 completed: the empty state above | texts |
| Survey screen | header = survey name (wraps: a long name takes 4 lines and pushes the page down), back arrow, Tivian WebView card; no bottom bar | WebView content is **only sometimes** in the tree (ids `v_1x1`..`v_6x1`, labels `v_1x1-label`.., CONTINUE id `os`); no WEBVIEW context (debugging off) |
| Leave dialog (app back arrow or hardware back on a survey) | "Leave survey?" / "Are you sure you want to exit the survey?" / Leave / Cancel; outside tap = Cancel | texts |
| Completion popup | green tick, "Survey completed!", "Great job! You've successfully completed the survey and earned N tokens. 🎉", "Scratch now", "Continue"; modal (hardware back and outside tap do nothing) | texts |
| Survey load/submit error | "Something went wrong" + "Retry" over the WebView | texts |
| List error (pull-to-refresh offline) | "Sorry, something went wrong. Please try again later." + "Try again" above the kept list | texts |

## Where every tap goes

| From | Tap | Lands on |
|---|---|---|
| Tutorial | back arrow / hardware back | Surveys list |
| List | Info | tutorial; back returns to the same tab (Completed stays selected) |
| List | back arrow / hardware back | Home |
| Another tab, then Surveys | - | Available tab (Completed not remembered) |
| Empty list | Submit receipt now | sheet "Submit a receipt": Snap your receipt (camera tutorial, camera; closing the camera -> **Home**), Forward your e-receipt (-> Online tab, top), Connect retailer (-> Online tab, top, not "Link your account"); outside tap closes the sheet |
| Available card | tap | the survey opens directly (old UI detail page with Begin is gone); loads in ~4 s |
| Survey | Leave | Surveys list (old defect "Exit goes to Home" is fixed) |
| Survey | Cancel / outside tap | stays on the survey |
| Completion popup | Continue | Surveys list, Available -1, Completed +1 |
| Completion popup | Scratch now | Scratchcards list (not the new card itself) |
| Completed card | tap | Scratchcards list; back -> Surveys list |
| Scratch result | View history | Tokens history; back -> Scratchcards -> Surveys list -> Home |
| Home survey card (one card only, even with 6 surveys: name, "Take part in this survey and get N tokens!", Begin) | Begin | the survey; Leave / Continue -> **Surveys list** (not Home) |
| Push "Earn N tokens! ✨ / Your new survey is ready. It only takes 1 minutes to complete." | tap | the survey opens directly; Leave -> Surveys list |
| Bell item "Earn N tokens! ✨" | Start now | a survey opens (when surveys are Available); with 0 Available: popup "This survey is already completed" + OK |
| Bell item "You've earned a scratchcard! 🎉 / Thanks for completing your survey..." | Scratch now | Scratchcards (Notifications feature) |

## Data and rules seen

- Completing a survey: +N tokens (Tokens history "Survey Completed" / survey name) and +1 scratchcard ("Available until
  Feb 1" on 28/12); push + bell item "You've earned a scratchcard!". Old account: 501280 -> 501290, 9 -> 10 cards.
- Values are dynamic: `--tokens 25` showed 25 on the chip, popup, Completed card, Home card, push title and the balance.
- Counts are zero-padded ("Available (06)", "Completed (01)") but zero is "(0)".
- The Home survey card disappears when no survey is Available.
- The answer is mandatory: CONTINUE without a tick shows Tivian's "Note: One or more questions are important ..." page.
- Background + resume during a survey keeps the ticked answer. A double tap on a card opens one survey only.
- Offline: opening a survey -> "Something went wrong / Retry"; Retry after the network is back loads the survey.
- Cold start loads the list; tab switch, Leave and resume do NOT (only pull-to-refresh).
- The app is portrait-locked (Appium rotation refused).
- The Surveys tutorial shows the first time the tab opens after ANOTHER account was logged in on the phone (or after a
  new install / update); a relogin of the same account shows no tutorial (probe 28/12/2026, corrected).
- Rewards main page has no survey entry (only the Rewards intro text "Answer surveys").

## Issues found (re-checked 28/12/2026 afternoon; waiting for the user's decision)

### A. Defect candidates (app, reproduced)

| # | Issue | Evidence (`artifacts\discovery\sv\`) | Seen |
|---|---|---|---|
| SV-02 | Completion popup: the left button shows only "Scratch" — the text in the tree is "Scratch now" but it wraps to a 2nd line that is cut off (button text sits higher than "Continue") | s53, s146, video sv_popup_close.mp4 | 3 |
| SV-03 | New surveys do not appear in the open app: tab switch, Leave, Home -> Surveys and background -> resume all keep the old list (or "No surveys available!"); only pull-to-refresh or a cold start loads them (a push tap opens the survey itself) | s23; s45-s47; s117/s119; s181-s184 | 3 |
| SV-08 | "Takes approximately 1 minutes." and push "It only takes 1 minutes" (5 minutes is fine); tutorial "watch your token add up" (tokens) | s24, s08, s159, push dump | always |
| SV-10 | Days-left chip colours: <= 3 days = light pink background + dark red text; >= 4 days = **navy background (0,47,98) + pure red text** (hard to read). Figma "7 day left" = light blue background + navy text. No green state (user saw the same at "10 days left") | pixel check s24 (1 d), s160 (0 d), s161 (4 d), s159 (5 d) | 4 values |
| SV-11 | Completion popup button order: app = Scratch now, Continue; Figma = Continue, Scratch now (user) | s53, s146 | always |
| SV-12 | Continue on the completion popup: the app first navigates to the Surveys list and the popup stays on top of it (tick animation plays again) ~0.7 s, then fades; ~0.85 s from tap to gone (screen recording at 20 fps: tap 1.35 s, list behind the popup 1.95 s, fade 2.05-2.20 s) (user) | sv_popup_close.mp4, popframes\strip.png | 3 |

### By design (user, 28/12/2026) - not defects

- SV-01: days-left chip minimum is "1 day left"; hours are not shown (0 d 1 h -> "0 days left" is accepted).
- SV-04: answer sent offline, Retry does not recover after the network is back (Leave and start again).
- SV-05: Completed tab with 0 completed shows the "No surveys available!" empty state.

- SV-14 (expired survey still available and paid) - **not a defect** (DB check, user 28/12/2026): stage-shoppix-s-db
  `SurveyInstance` has its own `ExpiryDate` per user survey = `CreatedDateTime` + Survey Duration (1 d 1 h by default).
  The app follows that instance expiry; `Survey.ExpiryDate` (Manage Shoppix Expiry) is the campaign end and does not
  shorten instances already sent. Example: instance created 09:14:15 UTC, instance expiry 29/12 10:14:15 UTC, survey
  Expiry 28/12 09:17 UTC, completed 09:18:22 and 09:31:43 -> inside its instance expiry. Duration 0 d 0 h -> instance
  expiry = created time -> never listed.

Status: SV-03 already raised by the user.

### B. Minor / UX observations

- SV-09 Long survey name: the survey header takes 4 lines and Tivian's CONTINUE moves below the screen (needs a scroll).
- Count "(0)" while other counts are 2 digits ("(06)"); Figma shows "(03)"/"(02)" only.
- The completion popup does not mention the scratchcard earned (the Completed card does).
- Error texts are generic ("Sorry, something went wrong. Please try again later.", "Something went wrong"), no "no
  internet" hint.

### C. Caused by our test setup (NOT app defects) - corrected after re-check

- **Raw Tivian "incorrect access data / Code" page (was SV-06):** our tool deletes all Tivian participants (= the access
  codes behind the survey links) on every assign (`TivianParticipants.ReplaceAllAsync`). Production never deletes them.
  Only a stale card of a wiped copy shows it.
- **Bell "Start now" results (was SV-07):** "This survey is already completed" came from a copy in which the account
  had really completed a survey; opening "another" survey came from a wiped copy. Not reproducible without the tool.
- **Duration 0 d 0 h push (was SV-13):** Manage Shoppix accepts 0 d 0 h; the survey never lists but the push is sent.
  Admin-side validation, not the app.
- **Expiry times:** Manage Shoppix keeps survey times in **UTC**; the tool sent local IST, so earlier "expiry" checks
  (14:31 / 14:35 IST) had not really expired. Fixed in the tool (expiry now sent in UTC); SV-14 is the valid re-test.
- **List title "Survey":** Figma also says "Survey" - not a defect.

User's own defects (28/12/2026, raised by the user): "1 minutes" (SV-08), "Scratch now" label (SV-02), button order
(SV-11), chip colour logic (SV-10), slow popup close (SV-12).

### Duration vs Expiry (Manage Shoppix fields)

- **Duration** (days + hours, minimum 1 hour) drives the chip text. Duration 0 d 0 h = the survey never lists.
- **Expiry** (date + time in UTC, `--expiry-minutes`) changed nothing in the app within 14 minutes (SV-14).
- A survey that really ends on the device therefore needs Duration to pass (minimum 1 hour) - or SV-14 is fixed.

Old-UI defects re-checked (Rewards chat, 13-16/12/2026): **fixed** - two "Leave survey?" dialogs on one back (now one),
Exit survey goes to Home (now the Surveys list), Cancel on the detail page empties the list (detail page removed).
**Still there** - "1d left" (SV-01), "1 minutes" (SV-08).

## Questions for the user

1. Leave / Continue on a survey opened from Home or a push goes to the Surveys list, not back to Home. Design?
2. Surveys > Submit receipt now > Snap your receipt: closing the camera goes to Home, not Surveys. Design?
3. "Connect retailer" opens the Online tab at the top (forward email), not "Link your account". Design?
4. Completed tab: how long should a completed survey stay ("limited time")? Should a deactivated survey vanish from it at once?
5. Does the days-left chip count down from the moment the survey reaches the user, or does it only show the Duration?
6. The completion popup does not mention the scratchcard earned (the Completed card does). OK?
7. Receipt-triggered surveys ("others pop up after you snap a receipt"), multi-page surveys, screen-out / quota-full
   endings: 5465 has one question only and the other surveys are in use in another chat.
8. Should a duration under one day show hours ("1 hour left") instead of "0 days left" (SV-01)? Days-left colours:
   up to which day is it red, and is there a green state (SV-10)?
9. SV-14: should an expired survey leave the list and stop paying, or is Expiry only an admin-side date?

## Not verified (and why)

- A survey whose Duration ends while it is on the device (minimum 1 hour of waiting); the user preferred not to wait.
- Removal of completed surveys after the "limited time": duration unknown.
- Receipt-triggered, multi-question, screen-out / quota-full surveys: only 5465 may be used in this chat (5480, 5495,
  5498 are used in another chat, user 28/12/2026).
- iOS: no build with the new UI.

## Retest on 14.0.0 (1798455111), 28/12/2026 (runs sv_and1-sv_and8)

- Fixed: SV-02 ("Scratch now" whole; the popup buttons are now stacked: Scratch now above Continue - order against
  Figma to be confirmed by the user), SV-03 (tab switch reloads the list), SV-08 card text ("Takes approximately 1
  minute."), SV-10 (<= 3 days light chip with red text, >= 4 days light blue with navy text), SV-12 (Continue: the popup
  fades on the survey screen, the list shows after ~0.5-0.6 s, no popup over the list).
- **Still there (defect, 4 runs: sv_and2, sv_and4, sv_and6, sv_and7):** the survey notification says "Your new survey is
  ready. It only takes 1 minutes to complete." (push and bell) while the card says "1 minute".
- Observed once (not confirmed): sv_and4 - a double tap on a card opened two survey screens (one Leave still showed a
  survey); sv_and6 - Home still showed the survey card of the survey just completed (Available (0)). Not seen in later
  runs.
- Build change (not a defect): the sign-out confirmation now says "Are you sure you want to sign out?" (was "wish");
  the Notifications screen has ids (notifications_button_back ...). Test code updated.

## User decisions on the retest (28/12/2026)

Not defects / by design: popup buttons stacked or side by side by the screen resolution; tutorial only after another
account; notification text "1 minutes" stays; tutorial "watch your token add up" is fine; sign-out text "Are you sure you
want to sign out?" stays. The double tap (two survey screens) and the Home card after the last survey were not
reproduced by the user: not defects. Budget Android local 3-5 min.

## Android BrowserStack (Samsung Galaxy S23, Android 13), 29/12/2026 (probe svb, runs sv_abs1-sv_abs8)

Build 14.0.0 (1798455111) (bs://8dbc62cf68dc45132bc4a3909431e46e3e92b4e5), same accounts as Android local (never run
both at once: one 5465 copy). Screens, texts, ids and flows are the same as on the Redmi; no new app defect.

| Seen on S23 | Handling |
|---|---|
| Fresh install every session: Home opens straight after login (no permission popup); the Surveys tutorial shows at the first open | scenario 1 still logs in with the Old account first (same check as local) |
| Tivian WebView missing from the source (marked not visible to the user) | `allowInvisibleElements` in `SurveysPage.StartSession` (cloud Android only); answers v_1x1..v_6x1, CONTINUE id os |
| With it, off-screen WebView nodes get zero height at the WebView bottom (CONTINUE under the "Note: One or more questions..." text) | `Answer` scrolls when CONTINUE / the answer is at the bottom edge |
| The window height leaves out the nav bar (2196-2340); screenshots are 2340 high | pixel reads scale by width only; checkbox x scaled from 720 to the width |
| The Tivian tick is drawn later than 400 ms | `Answer` waits up to 2.5 s for the tick before tapping again |
| Submit sheet, tutorial and Home list animate; taps during the animation are lost (camera permission dialog appeared from a late tap) | wait until the sheet options / back arrow / Begin stand still |
| A pull down on the empty list does not reload it | tab switch (Home and back) after an assignment |
| "Survey completed!" buttons stacked (Scratch now above Continue); popup gone 0.4-0.5 s after Continue | by design (resolution) |
| Network off/on: BrowserStack API `update_network.json` no-network ~9 s, reset ~17 s | used by scenario 5; the list error and Retry checks wait for the state instead of fixed sleeps |

Runs: sv_abs1 3/5 (sheet animation, Begin under the tab bar), sv_abs3 4/5 (tap during Home fling), sv_abs4-6 (S3 CONTINUE
off-screen, y scale, late tick), sv_abs7 5/5 3.5 min, sv_abs8 5/5 3.2 min.
