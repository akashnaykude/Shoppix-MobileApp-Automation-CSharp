# Receipt upload (Receipt tab): the scanner snaps a paper receipt (modes Standard / Long / A4, up to 3 photos, Retake,
# Flash, Info) or picks an image from the device (Gallery button, images only). Finish asks "Don't forget!" (store name,
# items, date, total) and "Nearly done" (both can be turned off with "Don't show ... again"), then a trip survey ("Who paid
# for this trip?" + 0-10 recommend, Next only when both are answered), then "Thanks for your receipt!" (See receipts / New /
# Done and the account's forward address). The receipt shows as "Processing..." in History. Digital receipts can also be
# mailed (PDF, from any email address) to the account's forward address (Online tab).
# Discovery: Docs/Receipts/discovery_android.md (iOS: Docs/Receipts/discovery_ios.md).
#
# Accounts: [upload account] = the old account akash.naykude@wp.numerator.com (the "Upload" entry of
# artifacts/state/receipts_accounts.<RUN_PROFILE>.json). The fresh account akash002@test.com stays fresh: never upload with it.
# Receipt files: Tools/Receipts/make_receipt.py (each file a unique invoice, used once; artifacts/state/receipts_used.json).
# The camera: Android local snaps whatever the device camera sees; BrowserStack injects a generated receipt image into the
# camera (camera image injection). The gallery: Android local = adb push; BrowserStack = uploaded media (camera roll).
# Speed (budget 5 min, BrowserStack 7): each scenario walks one screen through all its checks; the History count before and
# after an upload is read with one source when the list fits the screen. Checks inside a scenario do not stop it: its last
# step reports every failed check.

@receipts @receipt_upload
Feature: Receipt upload

  @upload_scanner
  Rule: Scanner - The Receipt tab opens the scanner with its modes, tips, flash and gallery

    @ui @functional @negative
    Scenario: Scanner - Standard, Long and A4 with their tips, Info, Flash and Gallery (cancel returns) and it stays portrait
      Given user is logged in with the upload account and on Receipt
      Then the scanner should show "Standard", "Long", "A4", the shutter, "Gallery", "Flash" and "Info"
      And the "Standard" tip should be "Snap the receipt inside the dotted lines. You can add up to three photos."
      When user picks the "Long" mode
      Then the "Long" tip should be "Snap sections of your receipt then align them to stitch together. You can add up to two further sections."
      When user picks the "A4" mode
      Then the "A4" tip should be "Snap the receipt inside the dotted lines. You can add up to three photos."
      When user picks the "Standard" mode
      And user taps Flash 3 times
      Then the flash icon should change at every tap and be back to the first one after 3 taps
      When user taps Info on the scanner
      Then the camera tips "Get the perfect shot" should show "Hold it flat and parallel", "Stay within the guide", "Printed on both sides? Snap both", "Long receipt? Use sections" and "Check before you finish"
      When user goes back
      Then the scanner should be shown
      When user opens the Gallery of the scanner
      And user cancels the picker
      Then the scanner should be shown
      When user rotates the device to landscape
      Then the scanner should still be shown in portrait

  @upload_camera
  Rule: Camera - Up to three photos a receipt, Retake replaces one and Back asks before dropping them

    @functional
    Scenario: Camera - Three photos at most, Retake keeps the count and Back asks before dropping the photos
      Given user is logged in with the upload account and on Receipt
      When user snaps a photo
      Then the preview should show "Page 1 of 1" and "For receipts of more than one page, add up to two more shots"
      And the preview should offer "Additional photo needed?", "Retake" and "Finish"
      When user adds 2 more photos
      Then the preview should show "Page 3 of 3" and "You have reached the limit of pictures for this receipt."
      And "Additional photo needed?" should be disabled
      When user retakes the photo
      Then the preview should show "Page 3 of 3"
      When user taps back on the preview
      Then the dialog "Retake" should ask "Are you sure you want to go back? All the pictures you have taken will be lost." with "Yes" and "Cancel"
      When user taps "Cancel" on the dialog
      Then the preview should show "Page 3 of 3"
      When user taps back on the preview
      And user taps "Yes" on the dialog
      Then the scanner should be shown without photos

  @upload_camera
  Rule: Camera upload - A snapped receipt goes through the checks and the trip survey to "Thanks" and shows in History as Processing

    # BrowserStack: the camera photographs a generated receipt (camera image injection). A device that is not held flat
    # (the BrowserStack iPhone stands upright) cannot snap: the scenario is skipped there; see the Tilt rule.
    @functional @smoke
    Scenario: Camera upload - A snapped receipt reaches "Thanks" (forward address copied) and shows in History as Processing
      Given user is logged in with the upload account and on History
      And the pending receipts of the last 24 hours are counted
      When user opens the Receipt tab
      And user snaps a photo
      And user taps "Finish" on the preview
      Then "Don't forget!" should list "Store Name", "Items purchased", "Date" and "Total Paid" when it is shown
      When user confirms the receipt shows all of it
      Then the trip survey should ask "Who paid for this trip?" with "Me" and the recommend scale 0 to 10
      And "Next" should stay disabled until who paid and a score are both picked
      When user answers the trip survey
      Then "Thanks for your receipt!" should show "Your tokens are pending until the receipt is approved", "See receipts", "New", "Done" and the account's forward address
      When user taps the copy icon of the forward address
      Then the clipboard should hold the account's forward address
      When user taps "New" on Thanks
      Then the scanner should be shown
      When user opens the History tab
      Then History should show 1 more pending receipt of the last 24 hours

  @upload_gallery
  Rule: Gallery upload - A receipt image from the device is uploaded like a snapped one; PDFs are not offered

    @functional @smoke
    Scenario: Gallery upload - A generated JPG (no PDF offered) reaches "Thanks" and shows in History as Processing
      Given a new receipt JPG and a PDF are on the device
      And user is logged in with the upload account and on History
      And the pending receipts of the last 24 hours are counted
      When user opens the Receipt tab
      And user opens the Gallery of the scanner
      Then the picker should offer the receipt JPG and not the PDF
      When user picks the receipt JPG
      Then the preview should show "Page 1 of 1" and only "Finish"
      When user taps "Finish" on the preview
      And user confirms the receipt shows all of it
      And user answers the trip survey
      Then "Thanks for your receipt!" should show "Your tokens are pending until the receipt is approved", "See receipts", "New", "Done" and the account's forward address
      When user taps "See receipts" on Thanks
      Then History should show 1 more pending receipt of the last 24 hours
      When user opens the first receipt
      Then the receipt details should show "Pending approval"
      And the details should show "Your receipt is being reviewed. We'll notify you once it's approved." and "Receipt image preview"

  @upload_tilt
  Rule: Tilt - A device that is not held flat cannot snap: the scanner says why

    # Runs where the device is not flat (BrowserStack iPhone, upright in its rack); skipped on a device lying flat (Android
    # local on the desk). An Android emulator with a set accelerometer value could run it too.
    @functional @negative
    Scenario: Tilt - "Please try again" asks to keep the device flat and the shutter takes no photo
      Given user is logged in with the upload account and on Receipt
      And the device is not held flat
      Then the scanner should show "Please try again" and "You need to keep your device flat to take a clear picture"
      And the shutter should be disabled
      When user taps the shutter
      Then the scanner should still be shown without a photo

  @upload_permission
  Rule: Camera permission - Without the camera permission the scanner does not open

    # Android local: the permission is taken away with adb (the app restarts) and given back at the end.
    @functional @android @local_only
    Scenario: Camera permission - Denying the camera shows "Permission is required to continue." and allowing opens the scanner
      Given user is logged in with the upload account and on Home
      And the camera permission of Shoppix is taken away
      When user opens the Receipt tab
      And user denies the camera permission
      Then the toast "Permission is required to continue." should show and the scanner should not open
      When user opens the Receipt tab
      And user allows the camera permission
      Then the scanner or its camera tips should open

  @upload_email
  Rule: Email forward - Each account has its own forward address, shown on Online and copied with one tap; a PDF mailed to it from any address is a receipt

    @functional
    Scenario: Email forward - Online shows the account's forward address and Copy puts it on the clipboard
      Given user is logged in with the upload account and on Online
      Then Online should show the account's forward address
      And Online should show "+25" "Tokens per receipt" and "+5" "Same-day bonus"
      When user taps Copy on Online
      Then the clipboard should hold the account's forward address

    # The receipt system (ATS) runs Monday-Friday 9:00-21:00 IST only: outside these hours the scenario is skipped
    # (not verifiable), and it is not in the time budget (the mail can take minutes to arrive).
    @functional @ats
    Scenario: Email forward - A receipt PDF mailed from another email address to the forward address shows in History
      Given the receipt system (ATS) is running
      And user is logged in with the upload account and on History
      And the receipts of the last 24 hours are counted
      When a new receipt PDF is mailed from the test Gmail address to the account's forward address
      Then History should show 1 more receipt of the last 24 hours within 10 minutes

  @upload_known_defects
  Rule: Known defects - Confirmed by the user or waiting for the user's decision (not run)

    # RC-02 (always, Android and iOS; confirmed a defect by the user 19/12/2026): "this may take a day or so" starts with a
    # lower case t after a full stop. RC-03 (always): a gallery / email receipt says "Your paper receipt is being reviewed.".
    @ignore @known_defect
    Scenario: Known defect - "Thanks for your receipt!" says "This may take a day or so." with a capital T
      Given a new receipt JPG and a PDF are on the device
      And user is logged in with the upload account and on Receipt
      When user opens the Gallery of the scanner
      And user picks the receipt JPG
      And user taps "Finish" on the preview
      And user confirms the receipt shows all of it
      And user answers the trip survey
      Then "Thanks for your receipt!" should say "Your tokens are pending until the receipt is approved. This may take a day or so."
      When user taps "See receipts" on Thanks
      Then the newest pending receipt should not say "Your paper receipt is being reviewed."

    # Waiting for the user's decision (1x, 19/12/2026): "No, go back" drops every photo and opens an empty camera, while
    # the back arrow of the preview first warns "All the pictures you have taken will be lost."
    @ignore @known_defect
    Scenario: Known defect - "No, go back" on "Don't forget!" keeps the photos
      Given user is logged in with the upload account and on Receipt
      When user snaps a photo
      And user taps "Finish" on the preview
      And user taps "No, go back" on "Don't forget!"
      Then the preview should show "Page 1 of 1"

    # Waiting for the user's decision (1x): after "Deny & don't ask again" every tap on the Receipt tab only shows the toast:
    # no way to the phone settings, and the Gallery (inside the scanner) cannot be reached either.
    @ignore @known_defect @android @local_only
    Scenario: Known defect - After "Don't ask again" the Receipt tab points to the camera setting
      Given user is logged in with the upload account and on Home
      And the camera permission of Shoppix is taken away
      When user opens the Receipt tab
      And user denies the camera permission for good
      And user opens the Receipt tab
      Then the app should offer to open the camera setting
