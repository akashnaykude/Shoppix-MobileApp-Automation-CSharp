# Online tab: the top half is the email forward (active submission) part, the bottom half "Link your account" is Nulink
# (retailer linking): the stores invited to the account (stage UserInvitations) can be connected with the store login;
# Nulink then sends the account's purchases, which become receipts in History, and the first connection gives the
# store's signup bonus ("Account Linking Bonus"). Discovery: Docs/Online/discovery.md (21/12/2026, all three targets).
#
# Rules (user, 21/12/2026):
# - Only Marks & Spencer is connected, with the M&S login of the test data. That login is NOT ours: only connect and
#   disconnect in the app; no mails to it, no password change, no wrong password tries on it (a wrong-details test uses
#   an address that does not exist).
# - Stores are offered through stage UserInvitations rows (the user's INSERT); the tests only read the DB. A connection
#   is deleted only by the user's own query, in an emergency.
# - A forwarded e-receipt cannot be tested end to end here (no original receipt mails): the email part is checked as far
#   as the app goes (address, Copy, texts, pages). Nulink purchases of the M&S login are old, so they come in rejected
#   ("From more than 7 days ago").
# Account: [online account] akashtesting@test.com (Amazon, Marks & Spencer and Walmart invited; artifacts/state/
# online_accounts.json). One M&S connection per account: the targets run one after the other, never in parallel.
# While M&S is connected Nulink keeps sending the login's purchases (~2 per minute): the last scenario leaves it
# disconnected.
# Speed: one page source per screen; the wrong-details connection (fails after ~2 min) runs while the tab and the store pages are
# checked; checks inside a scenario do not stop it (its last step reports every failed check).

@online
Feature: Online

  @online_tab
  Rule: Online tab - Email forward part on top (address, Copy, bonuses, Learn more, Info) and the stores below

    @ui @smoke @functional
    Scenario: Online 2 tab - Forward address and Copy, +25/+5, Learn more, both Info tabs and the invited stores by state
      Given user is logged in with the online account and on Home
      When user opens the Online tab
      Then the first visit after a login on iOS should show "Send your email receipts" and "Get Tokens" should open the Online tab
      And the Online tab should show its title, "Get even more tokens", its text and the account's forward address
      And the Online tab should show "+25" "Tokens per receipt" and "+5" "Same-day bonus"
      When user taps Copy next to the forward address
      Then the clipboard should hold the forward address
      When user taps "Learn more!" of the email part
      Then "Details" should explain e-receipt forwarding with the forward address, 25 tokens and the 5 tokens bonus
      When user goes back on the Online flow
      And user taps Info on the Online tab
      Then the "Email receipts" tab should show "Send your email receipts", "Unlock even more tokens!" and 3 steps with the forward address
      And the "Link account" tab should show "Link your store account" and its 5 steps:
        | Step                                                                                                              |
        | Tap the Online button in the bottom navigation bar.                                                               |
        | Choose your retailer from the available list and tap Connect.                                                     |
        | Enter your account credentials securely.                                                                          |
        | We'll connect your account. This may take up to 24 hours. You'll get a notification once the connection is ready. |
        | Enjoy receiving tokens automatically - no extra effort needed!                                                    |
      When user goes back on the Online flow
      Then "Link your account" should show its text and every store invited to the account (stage DB) in the section of its connection
      When user taps "Learn more!" of "Link your account"
      Then "Details" should open "About M&S Sparks Linking" and back should return to the Online tab

  @online_connect_form
  Rule: Connect form - The Marks & Spencer sign-in sheet, its field checks, closing it, and details that do not exist

    # The wrong-details connection is checked by "Online 4" (Nulink answers after ~2 min): "Online 2" and "Online 3" run
    # meanwhile. Only the M&S sheet is used: "Accept & Connect" of Amazon / Walmart (Hybrid) creates a connection at once
    # and opens the store's web sign-in (run ol_and5), so the other stores' pages are only read, never accepted.
    @functional @negative
    Scenario: Online 1 connect form - Sheet texts, Connect disabled while a field is empty, the eye, closing it, then wrong details go in progress
      Given user is logged in with the online account and on the Online tab with Marks & Spencer not connected
      When user opens Marks & Spencer's sign-in sheet
      Then the sheet should show "Marks & Spencer", "Use the same details you use to log in to Marks & Spencer", "Email", "Password" and "Connect"
      And "Connect" should be disabled with both fields empty and with only the email
      And the eye should show the typed password and hide it again
      And "Connect" should stay disabled for the email "abc" on iOS (Android known defect OL-01)
      When user closes the sheet
      Then the Marks & Spencer page should still offer "Accept & Connect" and the stage DB connection should not change
      When user connects Marks & Spencer with an email and password that do not exist
      Then the Marks & Spencer page should say the connection is in progress and may take up to 24 hours
      And the stage DB should show the Marks & Spencer connection in progress
      And the Online tab should list Marks & Spencer under "In progress"

  @online_store_pages
  Rule: Store pages - Every other invited store opens "Connect your <store> account" with its bonuses, Information, Terms and Privacy

    @functional
    Scenario: Online 3 store pages - Amazon and Walmart pages in the state of their connection, their bonuses (stage DB), Information, Terms and Privacy
      Given user is logged in with the online account and on the Online tab
      Then every invited store other than Marks & Spencer should open "Connect your <store> account" in the state of its connection with its bonuses from the stage DB
      And "Information about account connection" of each store page should open "Details" with "About <...> Linking" and back should return
      And "Terms" should open "Terms and Conditions" and "Privacy" should open "Privacy Policy" and back should return to the store page

  @online_failed_connection
  Rule: Failed connection - Details that do not exist end in "connection not established": notification, store page, Online tab

    @functional @negative
    Scenario: Online 4 failed connection - "Marks & Spencer connection not established" notification opens the store, which offers to connect again
      Given user is logged in with the online account and a Marks & Spencer connection with details that do not exist was started
      When the stage DB shows the connection failed
      Then the newest notification should be "Marks & Spencer connection not established" with "Something went wrong connecting your account. Please try again"
      When user taps that notification
      Then the Marks & Spencer page should open and offer to connect again without a token change
      And the Online tab should list Marks & Spencer with "Reconnect" or "Connect" and not as active

  @online_connect
  Rule: Connect - The M&S login connects: in progress, then connected; notification, store page, no second signup bonus, purchases arrive

    @functional @smoke
    Scenario: Online 5 connect - M&S connects (in progress, then connected), notification, "View" page, one signup bonus only, purchases as Nulink receipts in History
      Given user is logged in with the online account and on the Online tab with Marks & Spencer not connected
      When user connects Marks & Spencer with the M&S login
      Then the Marks & Spencer page should say the connection is in progress and may take up to 24 hours
      And the stage DB should show Marks & Spencer connected within 3 minutes and purchases received after the connection
      And the newest notification should be "Your Marks & Spencer account is now connected!" with "Future purchases will now be collected and rewarded automatically"
      When user taps that notification
      Then the Marks & Spencer page should say "Your Marks & Spencer account is connected." with "Disconnect account", +50 signup bonus and +25 per scan
      And the Online tab should list Marks & Spencer under "Active" with "View"
      And the account should have one Marks & Spencer "Account Linking Bonus" of 50 (stage DB) and the same token balance as before the connection
      And History should show the newest Nulink receipt of Marks & Spencer with its purchase date, total and status from the stage DB

  @online_disconnect
  Rule: Disconnect - "Disconnect account" asks first (Cancel keeps it); disconnecting turns the tracking off and offers Reconnect

    @functional
    Scenario: Online 6 disconnect - Confirm texts, Cancel keeps the connection, Disconnect shows "Account disconnected" and the list offers "Reconnect"
      Given user is logged in with the online account and on the Online tab with Marks & Spencer connected
      When user opens Marks & Spencer with "View" and taps "Disconnect account"
      Then "Are you sure you want to disconnect?" should list what disconnecting means with "Cancel" and "Disconnect"
      When user cancels the disconnect
      Then the Marks & Spencer page should still say "Your Marks & Spencer account is connected." and the stage DB should show it connected
      When user taps "Disconnect account" and confirms with "Disconnect"
      Then the Marks & Spencer page should show "Account disconnected", "We'll miss you!", its text and "Accept & Connect"
      And the stage DB should show the Marks & Spencer connection disconnected
      And the Online tab should list Marks & Spencer under "Disconnected" with "Reconnect"

  @online_known_defects
  Rule: Online known defects - Defect candidates found in discovery (21/12/2026), waiting for the user's decision

    @ignore @known_defect @android
    Scenario: Online 9 known defect - Android: the sign-in sheet accepts the email "abc" and the connection fails at once
      # Discovery 21/12/2026 (Redmi): "abc" + a password enables Connect; tapping it closes the sheet and the store page shows
      # "Could not create store connection for user" (stage DB: ConnectionFailed). iOS keeps Connect disabled for "abc".
      Given user is logged in with the online account and on the Online tab with Marks & Spencer not connected
      When user opens Marks & Spencer's sign-in sheet
      Then "Connect" should stay disabled for the email "abc" (known defect)

    @ignore @known_defect @android
    Scenario: Online 9 known defect - Android: the Online tab shows the old connection state after Back from a store page
      # Discovery 21/12/2026, Redmi and Galaxy S23: after Disconnect (or Connect) and Back the list still shows the old
      # section ("Active" / "Available to connect") until another tab is opened and Online again. iOS shows the new state.
      Given user is logged in with the online account and on the Online tab with Marks & Spencer connected
      When user opens Marks & Spencer with "View" and taps "Disconnect account"
      And user taps "Disconnect account" and confirms with "Disconnect"
      Then after Back the Online tab should list Marks & Spencer under "Disconnected" without another tab being opened

    @ignore @known_defect @android
    Scenario: Online 9 known defect - Android: "Link account" opens scrolled down, its title hidden, after the "Email receipts" tab was scrolled
      # Runs ol_and1-3, probes p1/p2 (Redmi) and q1-q6 (Galaxy S23), 21/12/2026: after scrolling the "Email receipts" tab
      # down, the "Link account" tab opens at the same scroll position: the picture is cut and "Link your store account" /
      # "Unlock even more tokens!" are hidden until the user scrolls up. Opened from the top it shows its title.
      Given user is logged in with the online account and on the Online tab
      When user taps Info on the Online tab
      And user scrolls the "Email receipts" tab to its end
      Then the "Link account" tab should show "Link your store account" at its top (known defect)

    @ignore @known_defect
    Scenario: Online 9 known defect - Both: Info "Link account" tab shows the email receipts text under "Link your store account"
      # Discovery 21/12/2026, Android and iOS: under "Link your store account" / "Unlock even more tokens!" the tab shows
      # "Send us email receipts for your online purchases: online stores, groceries, deliveries - anything goes!".
      Given user is logged in with the online account and on the Online tab
      When user taps Info on the Online tab
      Then the "Link account" tab should not show the email receipts text "Send us email receipts for your online purchases: online stores, groceries, deliveries - anything goes!"

    @ignore @known_defect
    Scenario: Online 9 known defect - Both: Nulink purchases still arrive after Marks & Spencer is disconnected
      # Discovery 21/12/2026: while the connection was Disconnected (05:13:34-05:19 UTC) RetailerLinkingReceiptLog got 6
      # purchases and 2 new rejected receipts showed in History; the page says "Automatic purchase tracking has been turned off".
      Given Marks & Spencer of the online account is disconnected
      When 3 minutes pass after the disconnection
      Then the stage DB should have no Nulink purchase of the account received after the disconnection
