# Weekly challenge - discovery (Android local, iOS BrowserStack, Android BrowserStack)

Sunday 20/12/2026. Android local Redmi OZ4L75ORKZ5DH6ZL (Android 10), Shoppix 14.0.0 (1797496376) Stage; Android
BrowserStack Samsung Galaxy S23 (Android 13) same build; iOS BrowserStack iPhone 17 (iOS 26), Shoppix 13.0.0 (261209114313).
Evidence: `artifacts\discovery\wa\` (Android local), `wi\` (iOS), `wb\` (Android BrowserStack); each step `.xml` + `.png`.

## Accounts (availability can vary by account and Statsig configuration)

| Account | Platform in the tests | State on 20/12/2026 |
|---|---|---|
| akashtesting@test.com | Android local (`challenge_accounts.stage.android.local.json`) | paper cards used this week (2 receipts approved in discovery), email locked |
| wc@test.com | iOS BrowserStack | paper unlocked by a gallery upload (iOS discovery), instant not scratched; 2 earlier cards scratched |
| akash.naykude@wp.numerator.com | Android BrowserStack | all 4 used this week ("Your next reward is coming Monday") |
| passive@test.com, akash002@test.com (fresh) | - | no Weekly challenge card |

## Home card (above the token card)

"Weekly challenge" pill, a title, a text and **View challenge** (only that button opens the challenge; the rest of the
card does nothing). Messages seen:

| This week | Title | Text |
|---|---|---|
| nothing unlocked | You have 4 scratchcards to unlock! | Submit receipts to unlock scratchcards. |
| paper unlocked | You have 2 scratchcards to unlock! | Submit an email receipt to unlock scratchcards. |
| email unlocked (expected, not seen) | You have 2 scratchcards to unlock! | Submit a paper receipt to unlock scratchcards. |
| both unlocked | Your next reward is coming Monday | Keep submitting receipts to unlock more surprises. |

## Guide (first "View challenge" after a login; info icon)

"Weekly challenge", "Unlock 4 scratchcards", "Send 2 receipts a week for a chance to win tokens.", picture, 4 steps:
1 "Snap or forward a receipt" (with the account's forward address), 2 "Instant cards: scratch now", 3 "Weekly cards:
scratch next week", 4 "Don't let them expire" ("Scratch them by the end of the following week."), "Ready to win? 🎁",
"Send your first receipt this week and start scratching.", **Start the challenge** (opens the challenge). Back from the
guide opened from the info icon returns to the challenge. Observed: Android showed the guide after **another account**
was logged in (the same account logging out and in again: no guide, run hc_and2); iOS showed it over the challenge a
moment later and did not show it again in the observed session. Exact repeat triggers remain unverified. The user accepts
platform differences. iOS writes the claimed card "Reward Claimed" (Android "Reward claimed").

## Challenge screen

- Top bar: back, "Weekly challenge", info icon (Android: unlabelled view; iOS "Info").
- Week header: day (SUN), "Dec 14 - Dec 20" (Monday-Sunday), "N Days left" until Monday (Sunday: Android "1 Days left",
  iOS "1 Day left").
- "Submit receipts. Get 2 scratchcards." / "Each e-receipt or paper receipt unlocks 2 scratchcards — scratch one now and
  the other on Monday."
- Optional **"Don't miss your scratchcard! 🎉"** stack above the sections: cards of an earlier week not scratched yet
  ("Instant"/"Weekly", "Email reward", "Available until Dec 21", Scratch now). Scratching removes the top card; the
  section goes when the stack is empty. wc@test.com had 2 (Instant email: No luck 0; Weekly email: 10 tokens).
- **Email receipt scratchcards:** Instant + Weekly card, the forward address row (tap = new email to it; the icon at its
  right = copy), "Tip: Tap to forward your e-receipts, or copy the address."
- **Paper receipt scratchcards:** Instant + Weekly card, **Snap receipt**.
- Card states: locked (lock picture; Android "Scratch now" button `enabled=false`, iOS image `mini_scratchcard_lock_overlay`
  and the button stays enabled), ready ("Scratch now" enabled), claimed ("Reward claimed" + "N tokens", also "0 tokens"),
  weekly after its receipt "Available on Monday". Android names the cards "Email reward"/"Paper reward", iOS 13.0.0
  "Email award"/"Paper award". Tapping a locked card does nothing.
- The paper section is laid out only when scrolled to it (both platforms): the tests read the screen top and bottom.

## What unlocks what (approved with `Tools\Receipts\approve_receipt.py`)

| Receipt | Result |
|---|---|
| Paper (camera) snapped from the challenge, approved | Instant paper ready, Weekly paper "Available on Monday"; Home "2 to unlock / Submit an email receipt" (after a pull) |
| Second paper receipt the same week | nothing changes (cards and Home the same) |
| Gallery upload (digital, Type 4) on an account with paper **used** | nothing changes; it does not unlock the email cards |
| Gallery upload (digital) on an account with paper **locked** (iOS wc@test.com) | the **paper** cards unlock (as a paper receipt) |
| Email forward | not verifiable today: ATS runs Monday-Friday 9:00-21:00 IST |

Scratch: "Time to reveal your surprise!" / "Scratch to see what you've won." -> "You won!" "10 tokens" "The tokens have
been added to your balance." View History, or "No luck!" "0 token". Back -> the challenge, card "Reward claimed".

## Snap receipt flow from the challenge

Camera tips "Get the perfect shot" -> Start snapping -> scanner -> shutter (or Gallery) -> preview -> Finish -> "Don't
forget!" Yes -> "Nearly done" Let's go -> trip survey (Me + score) -> Next -> "Thanks for your receipt!" -> Done.
The user confirmed Done returns to the challenge and WC-02 was not tested correctly. Camera tips are expected on the
first camera use after login. Retest the complete first-use flow; prior Android tip-screen observations are not a defect.
The Receipt tab's Done goes Home.

## Forward address row

| | Android local (Gmail signed in) | Android BrowserStack | iOS BrowserStack |
|---|---|---|---|
| Tap the address | Gmail compose, To = the address | Gmail "Welcome to Gmail" (no account) | no change observed (runs hc_ios1/2) |
| Copy icon | copies the address (clipboard), no message | copies it (clipboard read) | opens "Open Mail App - Select the mail app you want to open" + Cancel |

## User decisions and outstanding verification

- WC-01 Android: "1 Days left" on Sunday (iOS "1 Day left").
- WC-06 iOS: "Email award" / "Paper award" should say "Email reward" / "Paper reward".
- WC-02, WC-04 and WC-05 are not defects; platform-specific guide and address behaviour is accepted by the user.
- Balance requiring a refresh, the displayed expiry date and the challenge appearing on new registrations are accepted.
- "No luck! 0 token" was observed once; it is not a confirmed defect.

## Not verified (why)

- Email cards unlock (ATS off on Sunday); Monday: the Weekly cards opening and moving under "Don't miss" (the week ends
  today); expiry of an earlier card; first-receipt unlock and deletion with a newly registered disposable account on each
  platform. The new scenario is ignored until its first targeted verification. The iOS address tap needs independent
  verification; the previous tap observation may have been affected by the automation.
