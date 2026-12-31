# Receipts (History tab + Receipt tab) - Android discovery

Android local, Redmi OZ4L75ORKZ5DH6ZL (Android 10), Shoppix 14.0.0 (1797582205) Stage, 19/12/2026.
Evidence: `artifacts\discovery\rc\` (`h*` History, `r*` Receipt tab, `o*` Online, `f*` fresh account, `p*` permission;
each step has `.xml` + `.png`). Accounts:

| Account | Use | State on 19/12/2026 |
|---|---|---|
| akash.naykude@wp.numerator.com ("history account") | read-only history checks | ~220 receipts: every status and reason, 4 submit types; forward address winter-rain@staging.shoppix.me |
| akash002@test.com ("upload account") | uploads | 100 tokens; 2 gallery uploads + 3 forwarded emails made during discovery; address ace-join@staging.shoppix.me |
| notifications empty account (`artifacts\state\notifications_empty_account.<profile>.json`) | "No Receipts Yet!" | never submitted a receipt: keep it so (no uploads) |

## Receipt types (submission ways) and their list icon

The History row and the detail header show only an icon for the type (no text, no accessibility label):

| Way | How | Icon | Confirmed by |
|---|---|---|---|
| Paper | Receipt tab camera (scanner) | paper roll | own camera upload 19/12 (`r19`), "Snap your receipt" in the Submit sheet |
| Digital | Gallery button inside the scanner (images only) | document | own gallery upload 19/12 (`r19`) |
| Forward eReceipt (active) | PDF mailed to the account's `<word>-<word>@staging.shoppix.me` | envelope with @ | "Forward your e-receipt" icon in the Submit sheet (`f04`) |
| Passive inbox | connected mailbox (Amazon / Morrisons) | open envelope with a receipt | inferred: only Amazon/Morrisons rows have it (user: passive works for Amazon PDF and Morrisons). Not tested (later) |
| Nulink | connected retailer (Online tab, Docs/Online/discovery.md) | link icon (iOS `nulink_receipt_icon`) | M&S connection 21/12/2026 (`oa/a30`, `oi/i44`) |

Only Paper and Digital have "Challenge" and "Receipt image preview" on an approved receipt; forwarded / passive ones do
not (`h24`, `h26`).

## History tab

- First History visit after a login opens "Sending receipts" (= the Info page): Snap receipts / Email forward /
  Upload digital, "Want more tokens?" card with "Get the time bonus by sending the receipt the same day you
  purchased!" and **Get Tokens** -> Online tab. Back -> History. Not shown again until the next login.
- Header: Back (-> Home), "History", Info (-> Sending receipts). Balance card: "My Balance" + balance + refresh icon
  (accessibility label "Reset date filter", same as Tokens history) + voucher line ("You're eligible for a voucher!"
  or "You need N tokens for your next voucher"), **Redeem now** -> Store, **Token history** -> Tokens history; Back
  returns to History.
- Status chips All / Approved / Not approved / Pending: **multi-select** (Not approved + Pending shows both);
  unselecting all goes back to All. Selected state is only a colour (CheckBox checked=false in the tree).
- Search "Search by store name" (EditText) + clear (X). Partial and case-insensitive (`tes`, `LIDL`). No match:
  "No Results Found!" + "We couldn't find anything matching your search.\nPlease check your spelling and try again."
  (the same text for a filter with no results).
- Date filter (icon, accessibility "Date filter"): popup "Date filter" + reset icon + Last 24 hours / Last 7 days /
  Last 30 days / Last 60 days / Last 90 days (single choice). Selected: the icon becomes a "Last 7 days v" button.
  Reset removes it (status chip stays).
- Filters stay after opening a receipt and coming back; **search text is cleared** (list unfiltered) - observation.
- Leaving the tab (Home and back) resets chips, search and date filter.
- Pull to refresh reloads the list (needed: "See receipts" right after an upload did not show the new receipt yet,
  `r18` vs `r19`).
- Rows (Compose, no ids), newest submission first:
  - Approved: store, purchase date dd/MM/yyyy, "£12.00", "+30 tokens" (also "+25", "+0"; a few old rows have no
    amount or no store).
  - Pending: "Processing..." + "Your paper receipt is being reviewed." (grey card, no date). Also for digital uploads.
  - Challenged: "Being reviewed" + "Your paper receipt is being reviewed."
  - Rejected: "Not approved" + reason (red): Invalid receipt / Not an approved merchant / Store name, date or total
    missing / From more than 7 days ago / Already snapped before / Already snapped by a different Shoppix user.
- The list is paged (loads while scrolling; ~220 rows on the history account).
- History screen and the scanner are portrait only (rotation request fails: "Is it locked programmatically?").

## Receipt details (tap a row)

- Approved: icon + "Approved" / "Your receipt has been approved."; store, "Purchase date:", date, "Receipt total",
  amount; "Receipt sent on:" date; "Token summary": Receipt approved N tokens, Time bonus N tokens, Total tokens earned.
  Paper/Digital also: **Challenge** button, "Receipt image preview" (tap -> full screen image, Back).
- Pending / challenged: "Pending approval" / "Your receipt is being reviewed. We'll notify you once it's approved." +
  image preview.
- Not approved: "Not approved" / "Your receipt has been rejected."; "--" store / "--/--/----" / "--" total when not
  read; 0 tokens rows ("Receipt rejected"); reason box; **Snap again** (camera); image preview (up to 3 images).
- Challenge: "Why are you disputing the review of this receipt?" Date wrong / Rejected / Total wrong / Tokens wrong /
  Shop name wrong / Other. **Tapping a reason submits at once** (no confirm): "Challenge Completed!" / "Thank you,
  look out for an update in app within the next few days." / Go back; the row becomes "Being reviewed". Done once on
  Tesco £12.00 17/12/2026 (history account) during discovery.

## Receipt tab (scanner)

- Camera permission on first use: Allow / Deny. Deny -> toast "Permission is required to continue." (stays). Second
  ask adds "DENY & DON'T ASK AGAIN"; after that every Receipt tap only shows the toast (no way to Settings), and the
  Gallery is unreachable too (it is inside the scanner).
- First open (per login/install): "Camera - Get the perfect shot" tips page + "Want +5 bonus tokens?" + **Start
  snapping**. Same page from the scanner Info button.
- Scanner: back, modes Standard / Long / A4 with tooltips "Snap the receipt inside the dotted lines. You can add up to
  three photos." (Standard, A4) / "Snap sections of your receipt then align them to stitch together. You can add up
  to two further sections." (Long); shutter; Gallery (accessibility label "Navigate up"); Flash (Auto -> On -> Off,
  icon only); Info; "DONE" once a photo exists.
- Tilt: string `scanner_message_keep_device_flat` = "You need to keep your device flat to take a clear picture"
  (accelerometer); not shown with the phone flat on the desk.
- After a shot: "Page 1 of 1", "For receipts of more than one page, add up to two more shots", Additional photo
  needed? / Retake / Finish. Page 3: "You have reached the limit of pictures for this receipt." and Additional photo
  disabled. Retake -> camera, the new shot replaces the page. Back -> "Retake" dialog "Are you sure you want to go
  back? All the pictures you have taken will be lost." Yes / Cancel.
- Finish -> "Don't forget!" (Store Name, Items purchased, Date, Total Paid; "Does it show all of this?") No, go back
  / Yes, it does / "Don't show me this again". **No, go back drops all photos** and reopens an empty camera.
- -> "Nearly done" ("Lastly, before uploading, please share a few more details to get tokens for this receipt.")
  Let's go / "Don't show this message again".
- -> Trip survey: "Who paid for this trip?" (Me + household members, e.g. "wife"; an account without household:
  Me / Someone else in household) and 0-10 "how likely is it you would recommend this store"; Next is disabled until
  both are answered.
- -> "Thanks for your receipt!" / "Your tokens are pending until the receipt is approved. this may take a day or so."
  See receipts (-> History; from History > Snap again it went back to the tips page) / New (-> scanner) / Done
  (-> Home); card "Want to earn more tokens?" with the forward address + copy (toast "Data Copied to Clipboard").
- Gallery: Android document picker (DocumentsUI), images only (PDFs in Downloads are not listed); cancel -> scanner.
  Pick -> preview "Page 1 of 1" with only Finish, then the same dialogs/survey.

## Online tab / email forward

- Online: "Get even more tokens", the forward address + Copy, +25 Tokens per receipt, +5 Same-day bonus, Learn more!
  (Details: "You can forward receipts from any email account, including those of household members"), Link your
  account (Marks & Spencer Disconnected / Reconnect on the history account).
- Home (fresh account) card "Shoppix Online - Forward your e-receipts to <address>".
- Sent 19/12 13:05 from akashshoppix@gmail.com: Lidl PDF + Waitrose JPG to winter-rain; 13:22 Waitrose PDF, the same
  Lidl PDF, ASDA+Boots PDFs in one mail to ace-join (`Tools\Receipts\send_receipt_email.py`). Result: see "Email
  forward results" below.

## Empty account

"No Receipts Yet!" / "Your receipt will appear here once you get started. Submit a receipt to earn tokens!" /
**Submit receipt now** -> sheet "Submit a receipt" (Snap your receipt -> camera tips page, Forward your e-receipt,
Connect retailer -> Online tab).

## Email forward results

19/12/2026, checked 14:45-14:50 (1.5-2 h after sending): none of the 5 mails (Lidl PDF + Waitrose JPG to winter-rain,
Waitrose PDF, Lidl PDF, ASDA+Boots PDFs to ace-join) shows in either account's History (only snapped/uploaded rows).
Open question for the user: does stage accept forwards only from the account's own email / household members' emails,
or is the stage inbox processing slow / off? The 17/12 Asda row with the forward icon (history account) shows the
pipeline worked then. The forward-to-History test is not written until this is clear.

## Defect candidates - decisions of the user (19/12/2026)

| # | What | Decision |
|---|---|---|
| 1 | Submit a receipt sheet: "Forward your e-receipt" closes the sheet and opens nothing | **Defect** (RC-01) |
| 2 | Challenge: one tap on a reason submits the challenge (no confirm / no comment) | By design |
| 3 | "No, go back" on "Don't forget!" drops all photos without warning (Back arrow warns) | Explained again to the user, waiting |
| 4 | Camera "Don't ask again": Receipt tab only toasts, no path to Settings; Gallery upload blocked too | Explained again to the user, waiting |
| 5 | Search text cleared after returning from a receipt (filters kept) | By design (now checked as such) |
| 6 | Search/filter only on loaded pages | By design (search works) |
| 7 | Forwarded/passive approved receipts: Time bonus 0 and "Receipt approved 30" (Online says 25 + 5) | By design |
| 8 | Texts: "this may take a day or so" (lower case after a full stop); "Your paper receipt is being reviewed." for digital and email receipts | **Defect** (RC-02 / RC-03, iOS too) |
| 9 | Accessibility: balance refresh icon labelled "Reset date filter"; Gallery labelled "Navigate up" | Not raised |

Email forward: the receipt system (ATS) runs Monday-Friday 9:00-21:00 IST only. The 5 mails of 19/12/2026 were sent on a
Saturday, which is why nothing showed in History. On stage a PDF can be forwarded from any address.

## Accounts (user, 19/12/2026)

akash002@test.com is the fresh account and must stay fresh: no uploads / forwards with it. (During the first discovery
it got 2 gallery uploads, a few camera photos and 3 forwarded mails before this rule; they are on stage now.) All uploads
use akash.naykude@wp.numerator.com.
