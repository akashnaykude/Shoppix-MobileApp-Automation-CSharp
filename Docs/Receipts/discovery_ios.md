# Receipts (History tab + Receipt tab) - iOS discovery

BrowserStack iPhone 17 (iOS 26), Shoppix 13.0.0 (261209114313) Stage, 19/12/2026, old account
akash.naykude@wp.numerator.com. Evidence: `artifacts\discovery\ri\rc_i*.xml/.png`. Same screens as Android
(`discovery_android.md`); only the differences and the iOS locators are listed here.

## Locators (page source)

- Every element has its text in `label`; many share `name="receiptHistory.screen"`. Search field: TextField whose
  `value` is the text ("Search by store name" when empty). `visible` is false for some texts on screen (e.g.
  "No Results Found!"), so the reads keep elements by their frame and leave visible/accessible/index/traits out of the
  source (faster).
- History rows: Buttons labelled `"<store>, <dd/MM/yyyy>, £<total>, +N tokens"`, `"Processing..., Your paper receipt is
  being reviewed."`, `"Not approved, <reason>"`, inside the tall ScrollView (y 406-767). **Type icon** in each row:
  `paper_receipt_icon`, `digital_receipt_icon`, `forward_email_receipt_icon`, `Passive_receipt_icon` (Android has no name).
- Chips: Buttons All / Approved / Not approved / Pending; the **selected chip is 34 pt high** (others 22), so no
  screenshot is needed. Chips move when one is selected (re-read before the next tap).
- Date filter: Button `filter-icon`; popup "Date filter" + reset Image `date_filter_reset_icon` + 5 range Buttons; a
  picked range shows as a Button "Last 7 days" next to the search field.
- Balance refresh: "Refresh token balance" (Android labels it "Reset date filter").
- Details: same texts; back `chevron.left` (label Back); image Image "Receipt image preview" -> full screen
  NavigationBar `Shoppix.SingleReceiptPreviewView`, close `iconX`. Challenge reasons as Buttons.
- Scanner: `backArrowWhite`, modes Standard / Long / A4 (selected has value 1), shutter `takePhoto`, `Gallery`,
  flash `autoFlash` -> `iconFlash` -> ... (the name tells the state), info `infoIcon`, tip in Image `toolTip`.
- Gallery: the iOS photo picker (Photos / Collections, Cancel); tiles "Photo, December 19, 10:41", newest first.
  Preview "Photo 1 of 1" + Finish, back `backArrow`.
- Thanks: copy button `copy`, extra "Show me how" button.

## Differences from Android (platform, not defects unless the user decides)

| # | iOS | Android |
|---|---|---|
| 1 | Challenged receipt: "Your challenge is under review…" | "Being reviewed" |
| 2 | Rejected details have **no "Snap again"** | Snap again opens the camera |
| 3 | History has **no back arrow** (a tab) | back arrow to Home |
| 4 | History **keeps chips / date range** when another tab is opened and History opened again (seen after Online / Receipt / See receipts) | resets them |
| 5 | Online opens "Send your email receipts" (steps 1-3 + address) first after a login, Back -> Online | straight to Online |
| 6 | Scanner tips and "Nearly done" text without the final full stop | with full stop |
| 7 | Pending details: "Your paper receipt is being reviewed. We'll notify you once it's approved." (paper also for digital) | "Your receipt is being reviewed. ..." |
| 8 | Camera permission prompt "“Shoppix” would like to access the Camera. so you can snap receipts" (Allow / Don’t Allow) on the first Start snapping | Allow / Deny |
| 9 | Gallery preview "Photo 1 of 1" | "Page 1 of 1" |

Same defects as Android: Thanks "this may take a day or so" (lower case t); "Your paper receipt is being reviewed." for
digital receipts (row and details).

**Defect candidate (iOS, 2/2 runs rc_ios_s4/s5, 19/12/2026):** searching "tes" or "TESCO" also lists Neonmart receipts
(Neonmart | £161.61 | 27/11/2026 and others) and a rejected receipt; Android lists only Tesco. Evidence
`artifacts\screenshots\rc_other_stores_174333.*`.

**Challenge reasons differ by receipt (iOS):** a paper receipt offers Date wrong / Rejected / Total wrong / Tokens wrong /
Shop name wrong / Other; another (digital) one offered Date wrong / Rejected / Total wrong / Other / Not a Duplicate /
Product Details are Included (run rc_ios_s4). The test checks the full list on paper receipts (it prefers them).

## Android BrowserStack (Android 13+, Shoppix 14.0.0 (1797496376))

- Camera permission dialog "While using the app" / "Only this time" / "Don’t allow", then a notifications permission.
- Gallery is the system **photo picker** (Photos / Albums, "Photo taken on ..." tiles, images only).
- The phone stands upright too: one text "Please try again\nYou need to keep your device flat to take a clear picture";
  the shutter stays enabled but takes no photo. With BrowserStack camera image injection on, Shoppix **closed** when the
  shutter was tapped (runs rc_abs_s2, rc_abs_s3; without injection it stayed open, probe 19/12/2026).
- The clipboard reads empty (Android clipboard privacy), as on the BrowserStack iPhone.

## Tilt / camera on BrowserStack

The BrowserStack iPhone stands upright in its rack: the scanner shows **"Please try again" / "You need to keep your
device flat to take a clear picture"** and the shutter is disabled (`takePhoto enabled=false`). So on iOS BrowserStack
the tilt error is tested (Tilt scenario), and the camera snap scenarios are skipped (the shutter cannot be used); the
upload itself is tested with the gallery. Camera image injection was on (generated Sainsbury's receipt); the picker then
showed that image as the newest photo.

## Clipboard

Reading the clipboard of a real iPhone returns empty while the app is in front (WebDriverAgent limitation): the copy
icons on Thanks / Online are tapped but their result is not verifiable on iOS BrowserStack.
