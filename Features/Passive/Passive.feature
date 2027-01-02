# Passive (inbox connection): Home banner "Inbox connection receipt submission" -> "Connect your inbox". The user
# connects Gmail (2-Step verification + app password), Yahoo (app password) or Outlook/Hotmail (Microsoft sign-in);
# Shoppix scans the inbox for receipt mails, the user submits (or declines) them and an approved one gives 30 tokens.
# Discovery: Docs/Passive/discovery.md (Android local, iOS BrowserStack, Android BrowserStack 20/12/2026).
#
# Rules (user, 20/12/2026):
# - 2+1: at most 2 inboxes of one provider and at most 3 connected inboxes in total.
# - Connect / disconnect use the app passwords already made for the test inboxes: no new app password is generated; the
#   Google / Yahoo buttons are only checked to open their pages.
# - Only mails from akash.naykude@wp.numerator.com with a subject starting "Passive Testing" are scanned (the stage
#   whitelist row in UserInboxFilters, shop Amazon); an Amazon PDF is approved. Other stores: being checked (see docs).
# - An approved passive receipt gives one "Receipt Approved" +30 (no separate +5 time bonus); History shows the passive
#   icon. The receipt system (ATS) runs Monday-Friday 9:00-21:00 IST: outside it a submission waits (not verifiable now).
# - Inboxes removed after a test: DELETE FROM AppUserEmailAccount (stage, only rows of the test account).
# Accounts: [passive account] an old account with passive switched on (Statsig), one per RUN_PROFILE
# (artifacts/state/passive_accounts.<RUN_PROFILE>.json): Android local akashtesting@test.com, iOS BrowserStack
# passive@test.com. Android shows the banner only after the app is opened again after the first login on a new install
# (every BrowserStack session): the tests relaunch the app once when it is missing.
# The scan inbox stays connected and receives the test mails; the test Gmail and Yahoo are connected and removed by the
# tests. BrowserStack installs the app for each session, so the scan inbox shows "Connected on other device" there.
# Speed: one page source per screen; the mails are sent while the first scenario runs; checks inside a scenario do not
# stop it (its last step reports every failed check).

@passive
Feature: Passive

  @passive_landing
  Rule: Passive landing - The Home banner opens "Connect your inbox" with the providers, the forward link and the tutorial

    @ui @smoke @functional
    Scenario: Passive 1 landing - Banner, providers, forward address and the "Link your email account" tutorial (Info)
      Given the passive test mails of this run are sent to the scan inbox
      And user is logged in with the passive account and on Home
      When user taps the passive banner
      Then the passive landing should show "Connect your inbox", its text, Gmail, Outlook/Hotmail and Yahoo
      And the passive landing should end with "Can't connect? Forward to" and the account's forward address
      When user taps Info on the passive landing
      Then the tutorial should show "Link your email account", "Unlock even more tokens!" and its steps:
        | Step                                    |
        | Step 1: Choose your email provider      |
        | Step 2: Set up secure access            |
        | Step 3: Connect your inbox              |
        | Step 4: Let us scan your inbox          |
        | Step 5: Submit your receipts            |
        | Step 6: Earn your tokens!               |
        | Earn 30 tokens for every receipt scanned. |
      When user goes back on the passive flow
      Then the passive landing should be shown

  @passive_receipts
  Rule: Passive receipts - The scan lists only whitelisted receipt mails; the user selects, declines and submits them

    # The mails of this run: 2 Amazon PDFs with a "Passive Testing ..." subject and 1 Amazon PDF with another subject.
    # Android does not expose the tick of a mail: its selection is checked through "Select all" / "Deselect all" and the
    # number of mails each action reports.
    @functional
    Scenario: Passive 2 receipts - Scan finds this run's whitelisted mails only; deselect, decline (with confirm) and submit
      Given user is logged in with the passive account and on the passive landing
      When user opens the scan inbox and scans it
      Then the scan should list this run's 2 "Passive Testing" mails from "akash.naykude@wp.numerator.com" dated today, all selected
      And the scan should not list this run's mail with another subject
      When user deselects all mails
      Then no mail should be selected and "Decline" and "Submit" should do nothing
      When user selects only this run's second mail and taps "Decline"
      Then "Are you sure?" should say "This receipt will be declined and won't be scanned for rewards." with "Cancel" and "Decline"
      When user cancels the decline
      Then the second mail should still be listed
      When user declines the second mail
      Then a declined message should show and the second mail should leave the list
      When user selects only this run's first mail and taps "Submit"
      Then a submitted message should show and the first mail should leave the list
      And the stage DB should have a new passive submission of the account, the first mail submitted and the second declined

  @passive_approval
  Rule: Passive approval - An approved passive receipt shows in History with the passive icon and gives 30 tokens

    # Needs ATS (Monday-Friday 9:00-21:00 IST); a submission made outside it is approved when ATS runs again.
    @functional @ats
    Scenario: Passive 3 approval - The submitted Amazon receipt is approved: History, +30 tokens and Tokens history
      Given the receipt system (ATS) is running
      And the newest passive submission of the passive account is known
      And user is logged in with the passive account and on Home
      When the passive submission is approved
      Then History should show it on top as approved "Amazon" with "+30 tokens" and the passive icon
      And Home should show 30 tokens more than before the approval
      And Tokens history should show "Receipt Approved" "Amazon" "+30 tokens" today and no separate time bonus

  @passive_gmail
  Rule: Gmail connect - 2-Step verification and app password screens, the Google pages, the form checks and the connection

    @functional @negative
    Scenario: Passive 4 Gmail connect - Every screen and Google link, every refused input, then the test Gmail connects and hits the Gmail limit
      Given user is logged in with the passive account and on the passive landing with only the scan inbox
      When user taps "Gmail" on the passive landing
      Then the 2-Step verification screen should show "Turn on Google 2-Step verification", its text and the steps Password, Verification code and Gmail
      And "View Google step-by-step guide" should open Google's 2-Step Verification help inside the app and back should return
      And "Set up 2-step verification" should open the Google sign in inside the app and back should return
      When user taps "Already enabled!"
      Then the app password screen should show "Create an app password" and its 3 steps for Gmail
      And "View Google step-by-step guide" should open Google's app passwords help inside the app and back should return
      And "Generate Gmail app password" should open the Google sign in inside the app and back should return
      When user taps "I have my app password!"
      Then the Gmail form should refuse an empty email and "abc"
      And the Gmail form should refuse the Gmail of another Shoppix account with "This email is already connected to another account"
      And the Gmail form should refuse the scan inbox, which is already connected
      And the Gmail form should refuse an empty app password and a wrong app password with "Invalid email or password."
      When user connects the test Gmail with its app password
      Then the connection should show the test Gmail and "We haven't found any receipts to scan yet. Check back later."
      When user goes back to the passive landing
      Then "All accounts" should list the scan inbox and the test Gmail
      And Gmail should be disabled with "Limit reached. You can connect up to 2 Gmail accounts." while Outlook/Hotmail and Yahoo stay enabled
      And the stage DB should show the test Gmail connected

  @passive_yahoo
  Rule: Yahoo connect and the 3-account limit - Yahoo connects with its app password; then no provider can be added

    @functional @negative
    Scenario: Passive 5 Yahoo connect - App password screen, Yahoo pages, refused input, the connection and the 3-account limit
      Given user is logged in with the passive account and on the passive landing with the scan inbox and the test Gmail
      When user taps "Yahoo" on the passive landing
      Then the app password screen should show "Create an app password" and its 3 steps for Yahoo
      And "View Yahoo step-by-step guide" should open Yahoo's help inside the app and back should return
      And "Generate Yahoo app password" should open the Yahoo sign in inside the app and back should return
      When user taps "I have my app password!"
      Then the Yahoo form should refuse a Gmail address
      When user connects the test Yahoo with its app password
      Then the connection should show the test Yahoo and "We haven't found any receipts to scan yet. Check back later."
      When user goes back to the passive landing
      Then "All accounts" should list the scan inbox, the test Gmail and the test Yahoo
      And the 3-account limit should show and Gmail, Outlook/Hotmail and Yahoo should be disabled

  @passive_disconnect
  Rule: Disconnect and reconnect - An inbox is disconnected after a confirm, stays listed and reconnects with its app password

    @functional
    Scenario: Passive 6 disconnect and reconnect - Account screen, switch inbox, disconnect (Cancel, then Disconnect), reconnect, then the test inboxes are removed
      Given user is logged in with the passive account and on the passive landing with the scan inbox, the test Gmail and the test Yahoo
      When user opens the test Yahoo on the passive landing
      Then the account screen should show "Yahoo account selected", the test Yahoo, "Scan now", "Last scanned:" and "Disconnect inbox"
      And the inbox list of the account screen should switch to the test Gmail and show "Gmail account selected"
      When user taps "Disconnect inbox" for the test Yahoo
      Then "Are you sure?" should say "Your inbox connection for this Yahoo account will be disconnected." with "Cancel" and "Disconnect"
      When user cancels the disconnect
      Then the test Yahoo should still be connected
      When user disconnects the test Yahoo
      Then "All accounts" should show the test Yahoo with "This account is disconnected"
      And Outlook/Hotmail and Yahoo should be enabled again
      And the stage DB should show the test Yahoo disconnected
      When user reconnects the test Yahoo from "All accounts" with its app password
      Then the form should show the test Yahoo filled in
      And "All accounts" should show the test Yahoo connected again and the 3-account limit again
      When the test Gmail and the test Yahoo are removed from the account
      Then the passive landing should list only the scan inbox and every provider should be enabled

  @passive_outlook
  Rule: Outlook - "Connect with Outlook" opens the Microsoft sign-in; closing it connects nothing

    # A full Outlook connection needs the Microsoft Authenticator approval of the test mailbox: not automated (see docs).
    @functional
    Scenario: Passive 7 Outlook - Outlook screen, the Microsoft sign-in opens and closing it returns without a connection
      Given user is logged in with the passive account and on the passive landing
      When user taps "Outlook/Hotmail" on the passive landing
      Then the Outlook screen should show its title, "Sign in with your Outlook or Hotmail account to connect your inbox." and its button
      When user taps the Outlook connect button
      Then the Microsoft sign-in should open with "Sign in" and "Email or phone number"
      When user closes the Microsoft sign-in
      Then the Outlook screen should be shown again and no Outlook inbox should be connected

  # Was known defect PV-02 (Android banner only after an app relaunch). User (02/01/2027): a Home pull-to-refresh (1-2 times)
  # is allowed; passed that way in run kd_L1 (02/01/2027). A banner that needs a relaunch still fails; the test then logs the
  # account's Statsig gate.
  @passive_banner @android
  Rule: Passive banner - The banner shows on Home after the login (a pull-to-refresh at most)

    Scenario: Passive 8 banner - Android: the passive banner shows after the login without an app relaunch
      Given user is logged in with the passive account and on Home
      When user taps the passive banner
      Then the passive banner should have shown without an app relaunch

  @passive_known_defects
  Rule: Passive known defects - Confirmed by the user (20/12/2026)

    # By design (user, 20/12/2026), not defects: iOS "MSALErrorDomain error -50005" alert after closing the Microsoft
    # sign-in; Android scan list dates as MM/dd/yy ("12/20/26").
    @ignore @known_defect @android
    Scenario: Passive 9 known defect - Android: the Gmail and Yahoo forms accept an address of another provider
      # Reproduced in runs pv_and1-3: shoppix.nobody.test@yahoo.com in the Gmail form and shoppix.nobody.test@gmail.com
      # in the Yahoo form go on to the app password step. iOS refuses them ("Please use a supported Gmail address
      # (gmail.com, googlemail.com)." / "Please use a supported Yahoo address (yahoo.com, ymail.com, rocketmail.com).").
      Given user is logged in with the passive account and on the passive landing with only the scan inbox
      When user taps "Gmail" on the passive landing
      And user taps "Already enabled!"
      And user taps "I have my app password!"
      Then the Gmail form should refuse a Yahoo address
      When user goes back to the passive landing
      And user taps "Yahoo" on the passive landing
      And user taps "I have my app password!"
      Then the Yahoo form should refuse a Gmail address (known defect)
