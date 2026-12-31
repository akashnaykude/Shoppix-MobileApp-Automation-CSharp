# Home - discovery (Android local, iOS BrowserStack, Android BrowserStack)

Sunday 20/12/2026, same devices and builds as `Docs\WeeklyChallenge\discovery.md`. Evidence: `artifacts\discovery\wa\`
(a* Home walk, b* banner, d* header taps, e* banner taps, f* info cards, n* fresh account), `wi\` (iOS), `wb\`.

## Old and new accounts show different data

| | Old account (akashtesting@test.com) | New account (akash002@test.com, 100 tokens) |
|---|---|---|
| Bell | unread count (3, 5) | no count |
| Weekly challenge card | yes | no on this account; other newly registered accounts showed it |
| Token card | 490670, bar full ("1000.0"), "You're eligible for a voucher!" | 100, bar "30.0", "You need 3100 tokens for your next voucher" |
| Scratchcard button | "You have 9 scratchcards" | "You have a scratchcard" |
| Passive banner "Inbox connection receipt submission" | yes (also wc@test.com; not passive@test.com) | no |
| Banner (3 slides) | yes | yes |
| Voucher cards | "Your voucher is ready! 🎉" + "Your PayPal voucher is on its way! 💸" | no |
| "Shoppix Online" card | own address (ace-coin@...) | own address (ace-join@...) |
| "Remember to snap your receipts to get tokens!" | yes (last) | yes (last) |

A new registration shows the onboarding tutorial "We are Shoppix!" (4 pages, Skip / Next) before Home. iOS also shows it
after a login on a fresh install (BrowserStack installs the app for every session).

## Parts from the top and where they go (back returns to Home unless said)

| Part | Android | iOS | Opens |
|---|---|---|---|
| Bell (+ count) | `notificationLayout`, count `count` | Button "Notifications" (+ StaticText count) | Notifications |
| shoppix logo | `img_header` | (not in the tree) | - |
| Rewards | `menu_rewards` | Button "Rewards" | Rewards landing page |
| Menu | `menu_action_setting` | Button "Menu" | Menu |
| Weekly challenge card | texts + "View challenge" | same | View challenge: guide / challenge; rest of card: nothing |
| Token card | `home_item_header_token_counter` (value, `rounded_progress_bar`, message) | Button "You've got N tokens, <message>" | Tokens history |
| Scratchcard button | `home_item_header_button` | Button "You have N scratchcards" | Scratchcards |
| Passive banner | `passiveLayout` (title, subtitle) | Button "Passive receipt submission" | Connect your inbox (passive: not automated yet) |
| Banner | `ivBanner` + 3 dots (`tabLayout`) | page indicator "page N of 3" | 1 Prize draw, 2 Shelves ("Move up the shelves"), 3 Rewards |
| Voucher ready | "View my voucher" | "View voucher" | newest voucher's details; back: Vouchers (Android), back: Home |
| PayPal on its way | "View my voucher" (dark) | "View details" | PayPal voucher details; back: Vouchers (Android), back: Home |
| Shoppix Online | "More info" | "More info" | Online tab |
| Remember to snap | text only | text only | nothing |
| Tabs | Home / History / Receipt / Online / Surveys | same | History, camera, Online, Surveys |

- The banner loads a moment after Home (first read can miss it); the token card balance comes with Home.
- Pull to refresh reloads Home (balance, Weekly challenge card). The balance sometimes stays old after a win until a
  refresh on either platform; the user confirmed this is acceptable.
- Android back from Prize draw scrolls Home to its top; from Shelves it keeps the position.

## Not checked here

Notifications list (Notifications feature), the Rewards screens in detail (Rewards features), passive / inbox
connection (not automated yet), Shelves (out of scope).
