# Online tab and Nulink (retailer linking) - discovery

Monday 21/12/2026. Android local: Redmi OZ4L75ORKZ5DH6ZL, Shoppix 14.0.0 (1797582205). iOS BrowserStack: iPhone 17 /
iOS 26, Shoppix 13.0.0 (261209114313). Android BrowserStack: Samsung Galaxy S23 / Android 13, 14.0.0 (1797582205,
bs://081f18ca3a7f9a7d3691d9de07a3ef47afd1f52b). Evidence: `artifacts\discovery\oa\` (Android local), `oi\` (iOS), `ob\`
(Android BrowserStack), DB polls `artifacts\discovery\oa\db_poll*.log`.

## Test data

- Shoppix account: **akashtesting@test.com** (password = `SHOPPIX_LOGIN_PASSWORD` in `.env`), AppUserId
  C338F8EA-0937-47FA-AEC2-52288F533A62; invited stores (UserInvitations): Amazon, Marks & Spencer, Walmart. The same
  account is used on all three targets: one M&S connection per account, so the targets never run in parallel.
- M&S login: in `artifacts\state\online_accounts.json` (gitignored). **Not our account** (user): only connect and
  disconnect in the app; no mails, no password change, no wrong password tries on it. Wrong-details tests use an address
  that does not exist (`shoppix.nulink.nouser.<time>@example.com`).
- Other accounts: akash.naykude@wp.numerator.com (F5728A97-...) is invited to M&S, Walmart and Uber Eats (M&S
  ConnectionFailed after a bonus: shows "Disconnected / Reconnect"); passive@test.com, wc@test.com and
  akashshoppix@gmail.com have no invitation (Online shows "Link your account" with its text and "Learn more!", no store).
- Adding a store is the user's INSERT into `UserInvitations` (AppUserId, StoreInformationId); removing a connection is
  the user's emergency `DELETE FROM UserConnections ...` (not tested, not used).

## Stage DB (stage-shoppix-rl-db, read with `python Tools\Online\nulink_tool.py`)

| Table | What |
|---|---|
| StoreInformation | 9 stores: Asda, Tesco, Lidl, Sainsburys, Amazon (signup 40 / per scan 40), Marks & Spencer (50 / 25, backscrape 365 days), UberEats, Walmart (10 / 10), Uber Eats; FaqDetailsRelativeUrl (Amazon and most stores point to marksandspencer.json, Walmart walmart.json, Uber Eats ubereats.json) |
| UserInvitations | AppUserId + StoreInformationId: the stores the app offers to the account |
| UserConnections | one row per account and store: VendorStoreConnectionId (Nulink id, new on every connect), ConnectionStatus ConnectionInProgress / Connected / ConnectionFailed / Disconnected, LastPurchaseReceivedDateTime, IsSignupBonusReceived |
| AppUserDetails | IsRegisteredForRetailerLinking (true after the first connect) |
| stage-shoppix-r-db RetailerLinkingReceiptLog | every purchase Nulink sent (InvoiceId, ShopName, ReasonId, ReceiptId, RawPayload JSON with PurchaseDateTime, TotalPaid, OrderNumber) |
| stage-shoppix-i-db Transaction | "Account Linking Bonus" (ReasonCode 65), Description = store |

Commands: `stores`, `state --email`, `bonus --email`, `receipts --email [--since <UTC>]` (read-only).

## Screens

| Screen | Texts / parts | Notes |
|---|---|---|
| iOS Online intro (first Online visit after a login) | "Send your email receipts", "Unlock even more tokens!", Steps 1-3 (address), "Want more tokens? 🎉", time bonus text, **Get Tokens** -> Online | Android has none |
| Online tab | Android title "Online" + Back + Info; iOS "Shoppix online" + Info. "Get even more tokens", "Forward your email receipts to Shoppix and earn tokens, just like with paper receipts.", forward address + Copy, "Tip: Copy address & forward your e-receipts to it.", +25 Tokens per receipt, +5 Same-day bonus, Learn more! | Copy: Android icon becomes "Copied", clipboard = address |
| Learn more (email) | Details "How e‑receipt forwarding works" (non-breaking hyphen), address, How it works 1-4, any email account incl. household, 25 tokens, 5 tokens bonus, extra bonuses | |
| Info | tabs **Email receipts** (Send your email receipts, steps 1-3) and **Link account** ("Link your store account", "Unlock even more tokens!", steps 1-5) | Link account shows the email text (OL-03) |
| Link your account | text "Connect your shopping accounts and earn tokens automatically from your purchases.", sections **Active** (View), **In progress** (View), **Disconnected** (Reconnect), **Available to connect** (Connect), Learn more! (-> Details "About M&S Sparks Linking") | Android: below the fold (one drag) |
| Store page (Connect) | "Connect your <store> account", consent text, "Information about account connection", **Accept & Connect**, "What you'll earn" Signup bonus +N / Every scan earns you +N (= DB), Terms, Privacy | iOS: the link is the last line of the consent text |
| Sign-in sheet | "<store>", "Use the same details you use to log in to <store>", Email ("Enter your email id"), Password + eye, **Connect** (disabled while a field is empty) | Reconnect opens the sheet directly; tap outside closes it (no change) |
| In progress | "Your account connection is in progress. This may take up to 24 hours — we'll notify you once it's complete. You can close this tab." | page does not update itself |
| Connected | "Your <store> account is connected.", "We'll automatically track and reward eligible purchases going forward - no need to upload or forward receipts. You can disconnect this account at any time.", **Disconnect account** | |
| Disconnect confirm | "Are you sure you want to disconnect?", "Disconnecting your Marks & Spencer account means:", "No automatic reward tracking.", "You'll need to upload receipts again to earn tokens.", "You can reconnect at any time.", Cancel / Disconnect | |
| Disconnected | "Account disconnected", "We'll miss you!", "You've disconnected ... Automatic purchase tracking has been turned off for this retailer. You're free to reconnect whenever you want.", Accept & Connect, "Your tokens are on hold." "All earned rewards remain in your account — nothing is lost." | |
| Information | Details "About M&S Sparks Linking" / "About Walmart Sparks Linking": What data will we collect? / How will we use your data? | Amazon shows the M&S text (DB FAQ url) |
| Terms / Privacy | "Terms and Conditions" / "Privacy Policy" (WebView) | Back -> store page |

## Behaviour seen

- **Connect**: Connect -> page "in progress" at once (~3 s), DB ConnectionInProgress with a Nulink id; **Connected after
  60-80 s** (Android local 63 s, iOS 76 s, S23 76 s); purchases start a few seconds later.
- **First connection**: +50 "Account Linking Bonus" / Marks & Spencer in Tokens history (DB ReasonCode 65), Home balance
  +50, notification "Your Marks & Spencer account is now connected!" / "Future purchases will now be collected and
  rewarded automatically" (tap -> M&S page). Reconnects: the notification again, **no second bonus** (IsSignupBonusReceived).
- **Wrong details** (address that does not exist): in progress, then **ConnectionFailed after ~2 min**; notification
  "Marks & Spencer connection not established" / "Something went wrong connecting your account. Please try again"
  (tap -> M&S page). After a failure the list shows M&S as Disconnected/Reconnect (bonus already received) or
  Available/Connect (never connected).
- **Email "abc"**: iOS keeps Connect disabled; Android enables it and the page shows "Could not create store connection
  for user" (DB ConnectionFailed at once) - OL-01.
- **Purchases (backscrape)**: the M&S login's purchases (365 days) arrive every ~2 min as long as M&S is connected
  (25 in 13 min). ReasonId 8: a receipt is made and rejected "From more than 7 days ago" (Type 3, £ total, 0 tokens);
  ReasonId 7: no receipt (duplicate / already sent). The same order can come again with a new invoice id and maps to the
  same receipt. History row: "Not approved" / "From more than 7 days ago" with the Nulink link icon (iOS
  `nulink_receipt_icon`); details "Marks & Spencer", purchase date, total, "Receipt rejected 0 tokens", reason box.
  Every rejected receipt also sends "Snap receipts within 7 days ⏰" ... "See receipt" (opens the receipt).
- **Disconnect**: DB Disconnected, page "Account disconnected", the list "Disconnected / Reconnect". Android keeps the
  old list after Back until another tab is opened (OL-02, Redmi and S23); iOS shows the new state.
- **Purchases after disconnect**: 05:13:34-05:19 UTC (disconnected / failed) 6 purchases still arrived and 2 new
  rejected receipts were made (OL-04, to be confirmed by the known-defect scenario).
- Connections are per account (not per device like passive): a connection made on Android shows "Active" on iOS.
- **Walmart / Amazon (ConnectionType Hybrid / Legacy-web)**: "Accept & Connect" does NOT open the sheet: it creates the
  connection at once (DB ConnectionInProgress with a Nulink id) and opens the store's web sign-in inside the app
  (Walmart: "Sign in or create your account", phone number or email, Continue, "I'M FINISHED"). Left without a login the
  connection turned ConnectionFailed after ~10 min (Walmart 06:36:45 -> 06:47:00 UTC, run ol_and5) and the list then shows
  Walmart under "Disconnected" with "Reconnect". The tests therefore only read the other stores' pages (never accept).
- **"now connected!" notification**: sent on a connect and on reconnects 20 min apart; a reconnect ~7 min after the
  previous one got none (run ol_and8). The test logs that case as not verifiable instead of failing.
- After a failed connection the store page shows "Something went wrong, We couldn't connect your Marks & Spencer account.
  Please try again later." under "Accept & Connect" (both platforms); the notification "connection not established"
  opens the store page with the sign-in sheet already open (Android) / the store page (iOS).
- iOS keeps the screens below in the page source (e.g. the notifications list under the store page) and a typed-in sheet
  grows to full height (closed by dragging its handle down).

## Defect candidates (waiting for the user)

| Id | Platform | What |
|---|---|---|
| OL-01 | Android | Sign-in sheet accepts the email "abc": Connect is enabled and fails at once with "Could not create store connection for user" (iOS keeps Connect disabled) |
| OL-02 | Android | Online tab keeps the old connection state after Back from a store page (after Connect / Disconnect) until another tab is opened |
| OL-03 | Both | Info > "Link account" shows the email text "Send us email receipts for your online purchases: ..." under "Link your store account" |
| OL-04 | Both (server) | Nulink purchases still arrive (and make receipts) after the store is disconnected |
| OL-05 | Android | Info > "Link account" opens at the scroll position of "Email receipts" (title hidden until the user scrolls up) |

Observations (not raised): "Your tokens are on hold." next to "nothing is lost"; the rejection notification of a
linked purchase says "Snap receipts within 7 days"; Amazon's "Information" shows the M&S Sparks text (DB FAQ url).

## Not verified

- Approved Nulink receipt (+25 tokens): the M&S login only has old purchases (all rejected "From more than 7 days ago").
- First-connection signup bonus in the regular run: the test account already received it (verified once in discovery:
  491230 -> 491280, Tokens history "Account Linking Bonus" +50); the run checks that no second bonus comes.
- Forwarded e-receipt end to end (no original receipt mails, user).
