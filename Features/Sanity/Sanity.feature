# Sanity: the quickest check that every main area of the app works, for a status report after a new build.
# One flow, every screen visited once: each scenario starts where the previous one ended, so there is one registration and
# three logins in the whole suite (rewards account, passive account, online account; Android local: the passive and the
# online account are the same, so two; one more for the challenge account when the new account has no Weekly challenge,
# except on Android local where it is the passive account too). Scenarios run in title order (S01, S02 ...).
# Many checks per trip: the new account goes through Home, Weekly challenge, a receipt upload, a survey, its notifications
# and the whole profile before its email, password, deactivate and delete are checked; slow server work (the survey
# assignment, the notifications, the Nulink connection) runs while other screens are checked.
#
# Accounts: [sanity account] = registered by S01 and deleted by S13; nothing is put back on it. When S01 cannot create it,
# S02-S13 are reported as BLOCKED (skipped with the reason), not failed. [rewards account] = the Rewards test account of the
# run target (profile completed, email confirmed); the 3,200 tokens S15 spends are given back through Manage Shoppix in the
# background while S01-S13 run. [passive account] = the Passive test account of the run target (passive on in Statsig).
# [online account] = akashtesting@test.com (Marks & Spencer invited); S18 connects M&S with its login and disconnects it
# again; only one run connects at a time (a lock file, so Android local and iOS wait for each other there).
# Checks inside a scenario do not stop it: every failed check is reported at the end of the scenario.
# A step that cannot run on a platform is reported "N/A" (not a failure): Surveys on iOS (no Surveys build yet), and one of
# S05 / S17 (the Weekly challenge is checked on the new account when it has one, else on the challenge account).
#
# Not in sanity (full regression only): field validations, background/resume/rotation, Menu toggles, FAQ, Prize draw,
# Store categories, Tokens history filters, History chips / search / date filter, receipt approval, Gmail / Yahoo / Outlook
# inbox connection and the passive scan, Nulink purchases and bonuses, the survey network errors, @ignore known defects.
# Not testable: a real Facebook or Apple connect (no test identity), iOS push on BrowserStack.
# The report (Tools/Sanity/sanity_report.py) lists these and the areas not automated yet (Features/Sanity/coverage.json).

@sanity
Feature: Sanity

  @sanity_new_user
  Rule: New user - One new account goes through every account feature and is deleted at the end

    Scenario: S01 Registration - Welcome, the waiting list with referral code SHOPTEST and registration create the sanity account
      Given the app is on the welcome screen
      Then welcome screen should show login as existing user and sign up
      When user opens sign up from the welcome screen
      Then waiting list registration screen should be displayed
      When user submits the waiting list form with a new email and referral code "SHOPTEST"
      Then registration should open with that email and the referral code filled in
      When user completes the registration with password "Sanity*Pass1"
      Then the sanity account should be created

    # The onboarding tutorial is the "How Shoppix works" walkthrough (4 pages).
    Scenario: S02 Home - The onboarding tutorial leads to Home with the welcome tokens and scratchcard
      Given the sanity account was created
      Then the onboarding tutorial should show its pages with Next and its last button should open Home
      And Home should show 100 tokens, "You need 3100 tokens for your next voucher" and "You have a scratchcard"

    # The welcome card prize varies (seen: 100 and 20 tokens).
    Scenario: S03 Rewards - First visit introduction, registration bonus and the welcome scratchcard
      Given the sanity account is on Home
      When user opens Rewards for the first time
      Then the "Get rewards" introduction should show "Send receipts", "Answer surveys", "Unlock scratchcards", "Prize draws" and "Redeem for vouchers"
      And back should show the Rewards landing page with 100 tokens and "You need 3100 tokens for your next voucher"
      And Tokens history should show only "Registration Bonus" "Welcome to Shoppix" "+100 tokens" with a balance of 100
      When user scratches the welcome scratchcard
      Then the card should show "You won!" and the tokens won
      And Home should show 100 tokens plus the tokens won, the matching "You need N tokens for your next voucher" and no scratchcard button

    # After S03: the token card and the Rewards slide must not take the Rewards first visit of S03 away. Home is walked once
    # from the top to the bottom; the bell, Rewards, the menu, "View challenge" and the tabs are opened by the other steps.
    Scenario: S04 Home - Every part of a new account's Home is shown and opens its screen
      Given the sanity account is on Home for the Home walk
      Then Home should show the bell, "Rewards" and the menu at the top and the tabs "Home", "History", "Receipt", "Online" and "Surveys"
      And the Weekly challenge card, when the account has it, should show "Weekly challenge", a message of the challenge and "View challenge"
      And the token card should show the balance and the next-voucher message of that balance
      And the banner should have 3 slides
      And every info card should show its title, its text and its button
      And Home should show no voucher card and no unread count on the bell
      And the "Shoppix Online" card should show the account's forward address, the same as Online
      And Home should end with "Remember to snap your receipts to get tokens!"
      And each part of Home should open its screen and back should return to Home:
        | Part                | Screen         |
        | token card          | Tokens history |
        | banner slide 1      | Prize draw     |
        | banner slide 2      | Shelves        |
        | banner slide 3      | Rewards        |
        | Shoppix Online card | Online         |

    # The survey of S07 (Android) and the notifications of S08 are sent here in the background. The guide shows on the first
    # open on most installs; when the challenge opens without it, that is logged (its trigger differs by platform).
    # The Weekly challenge is switched on per account (Statsig): the new accounts of 29/12/2026 had none. Then this step is
    # N/A and S17 checks the challenge on the challenge account instead (no check is dropped).
    Scenario: S05 Weekly challenge - The guide and this week's challenge with its four cards locked for a new account
      Given the sanity account is on Home and its survey and notifications are being sent
      When user taps "View challenge" on Home
      Then the guide, when it shows, should explain the challenge and "Start the challenge" should open it
      And the challenge should show the title "Weekly challenge", back and the info icon
      And the week header should show today's day, this week's Monday to Sunday and the days left until next Monday
      And the challenge should show "Email receipt scratchcards:" and "Paper receipt scratchcards:", each with an Instant and a Weekly card
      And the challenge should show the forward address with "Tip: Tap to forward your e-receipts, or copy the address." and "Snap receipt"
      And all four cards of a new account should be locked
      When user goes back from the challenge
      Then the Home Weekly challenge card should say what the cards say

    # Gallery upload: Android local pushes a new receipt JPG (adb), BrowserStack uploads it as media of the session.
    Scenario: S06 Receipts - An empty History, a gallery upload to "Thanks" and the receipt pending in History
      Given the sanity account is on History
      Then History should show "No Receipts Yet!" and "Your receipt will appear here once you get started. Submit a receipt to earn tokens!"
      Given a new receipt JPG and a PDF are on the device
      When user opens the Receipt tab
      And user opens the Gallery of the scanner
      And user picks the receipt JPG
      Then the preview should show "Page 1 of 1" and only "Finish"
      When user taps "Finish" on the preview
      Then "Don't forget!" should list "Store Name", "Items purchased", "Date" and "Total Paid" when it is shown
      When user confirms the receipt shows all of it
      Then the trip survey should ask "Who paid for this trip?" with "Me" and the recommend scale 0 to 10
      When user answers the trip survey
      Then "Thanks for your receipt!" should show "Your tokens are pending until the receipt is approved", "See receipts", "New", "Done" and the account's forward address
      When user taps "See receipts" on Thanks
      Then History should list only the new receipt, as pending
      When user opens the first receipt
      Then the receipt details should show "Pending approval", or "Approved" when ATS already approved it

    # Android only: iOS has no Surveys build yet (user, 28/12/2026), the step is N/A there. The survey (25 tokens) was
    # assigned in S05 (Tivian 5465: do not run the Surveys feature at the same time).
    Scenario: S07 Surveys - The new survey on the list and the Home card, taken to "Survey completed!" with its tokens and scratchcard
      Given the sanity account's survey is on the Surveys list with "Available (01)" and 25 tokens
      When user taps "Begin" on the Home survey card
      Then the survey should open with its whole name as the title and its question, without the bottom bar
      When user answers the survey and taps CONTINUE
      Then "Survey completed!" should say "Great job! You've successfully completed the survey and earned 25 tokens. 🎉" with the whole "Scratch now" and "Continue" (stacked or side by side by the screen size)
      When user taps "Continue" on the popup
      Then the Surveys list should show "Available (0)" and "Completed (01)"
      And Home should show 25 more tokens and 1 more scratchcard

    # The two link notifications were sent in S05; on Android the survey of S07 adds its own notification.
    Scenario: S08 Notifications - The bell counts the new notifications, the list shows them unread, each opens its screen and they are read after
      Given the sanity account is on Home with its notifications sent
      When user opens another tab and comes back to Home
      Then the bell should count at least the 2 new notifications
      When user opens Notifications
      Then the new notifications should be listed with their heading, message and the unread icon
      And the survey notification "Earn 25 tokens! ✨" should be listed on Android
      And each notification should open its screen and back should go to the screen in the table:
        | Link         | Opens    | Back goes to  |
        | my_vouchers  | Vouchers | Notifications |
        | see_vouchers | Store    | Notifications |
      When user goes back to Home, opens another tab and comes back to Home
      Then the bell should count fewer unread notifications than before
      When user opens Notifications
      Then the new notifications should show the read icon

    # Each section opens only after the one before it is submitted.
    Scenario: S09 My Profile - A new account completes all five sections one after the other
      Given the sanity account is on My Profile
      Then My Profile should show the "Complete your profile" banner
      And only Your details should be open and the other four sections should be locked
      When user completes Your details
      Then Household should be unlocked and Employment, Pets and Shopping details should still be locked
      And My Profile should show the "You're almost there" banner with the first step ticked
      When user completes Household for the first time
      Then Employment should be unlocked and Pets and Shopping details should still be locked
      When user completes Employment for the first time
      Then Pets should be unlocked and Shopping details should still be locked
      When user completes Pets with no dogs and no cats
      Then Shopping details should be unlocked
      When user completes Shopping details for the first time
      Then My Profile should show the "You're all set!" banner with all five steps ticked
      And My Profile should show the five sections in order, each marked "Completed"

    # Facebook and Apple: the options are checked and Facebook is opened and cancelled (no test identity to connect).
    Scenario: S10 Change email - Settings shows its options, Facebook opens and the email is changed
      Given the sanity account is on settings screen
      Then settings screen should display expected UI content
      And Apple login option should be visible and tappable on iOS and absent on Android
      And the Facebook option should open the Facebook login and cancelling it should return to settings
      When user changes email to a new address with the current password
      Then change email success should be displayed

    # The logins use the new email of S10, so they also prove the email change. The temporary password and the password
    # from before the reset must be refused with the invalid credentials alert.
    Scenario: S11 Login and password - Forgot password, the temporary password and a new password work with the new email
      Given the sanity account changed its email
      When user requests a password reset email
      And user logs in with the emailed temporary password
      And user changes password from the temporary password to "Sanity*Pass2"
      Then user should be signed out and only "Sanity*Pass2" should log in

    # The tokens won in S03 and the survey's tokens of S07 must still be there after reactivating.
    Scenario: S12 Deactivate account - The account is deactivated and reactivated at the next login with its tokens
      Given the sanity account is on deactivate account screen
      When user deactivates the account with the current password
      Then user should be logged out to the login screen
      When user logs in with the deactivated account
      Then reactivate screen should be displayed
      When user ticks the terms checkbox and taps Reactivate
      Then user should be logged in on the home screen

    Scenario: S13 Delete account - The account is deleted and cannot log in any more
      Given the sanity account is on delete account screen
      When user deletes the account with the current password
      Then user should be logged out to the welcome screen and the sanity account is gone
      When user logs in with the deleted account
      Then login should be rejected as invalid credentials

  @sanity_existing_user
  Rule: Existing user - The rewards account logs in once for the menu and a redeem

    Scenario: S14 Menu - Menu options, app version, How-To guides, Terms and Conditions and Privacy Policy
      Given the rewards account is on the menu
      Then menu should show every option and toggle in order with their descriptions
      And app version should be shown below Sign Out
      When user opens How-To from Tutorials
      Then How-To should list every guide
      And back from How-To should return to the menu
      When user opens "Terms and Conditions" from the menu
      Then "Terms and Conditions" should open inside the app with its heading and current version
      And back from "Terms and Conditions" should return to the menu
      When user opens "Privacy Policy" from the menu
      Then "Privacy Policy" should open inside the app with its heading and current version
      And back from "Privacy Policy" should return to the menu

    Scenario: S15 Redeem - Store, redeeming a voucher, Vouchers and Tokens history
      Given the rewards account is on the £5 Amazon.co.uk voucher of the Store
      When user redeems the voucher
      Then "Your redemption was successful! 🎉" and "Check your email to claim your voucher." should be shown with "View voucher"
      And Vouchers should show "£5", "Amazon.co.uk" and today's redemption date at the top
      And Tokens history should have a new top entry "Award Redeemed" "Amazon.co.uk" of "-3200 tokens" dated today

  @sanity_connected_user
  Rule: Connected user - Passive and Online with their own accounts, then the waiting list after signing out

    # No mail is sent and no inbox is connected here (regression only): the landing, its connected scan inbox, the forward
    # link and the tutorial.
    Scenario: S16 Passive - The Home banner opens "Connect your inbox" with the providers, the scan inbox, the forward link and the tutorial
      Given the passive account is on Home
      When user taps the passive banner
      Then the passive landing should show "Connect your inbox", its text, Gmail, Outlook/Hotmail and Yahoo
      And the passive landing should list the account's scan inbox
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

    # Only when the new account had no Weekly challenge (S05 N/A): the challenge account of the run target (Android local:
    # akashtesting@test.com, already logged in by S16) checks the same screens; its cards show this week's state.
    Scenario: S17 Weekly challenge - The guide and this week's challenge on the challenge account when the new account had none
      Given the challenge account is on Home because the new account had no Weekly challenge
      When user taps "View challenge" on Home
      Then the guide, when it shows, should explain the challenge and "Start the challenge" should open it
      And the challenge should show the title "Weekly challenge", back and the info icon
      And the week header should show today's day, this week's Monday to Sunday and the days left until next Monday
      And the challenge should show "Email receipt scratchcards:" and "Paper receipt scratchcards:", each with an Instant and a Weekly card
      And the challenge should show the forward address with "Tip: Tap to forward your e-receipts, or copy the address." and "Snap receipt"
      And each of the four cards should show this week's state: locked, ready to scratch, scratched or available on Monday
      When user goes back from the challenge
      Then the Home Weekly challenge card should say what the cards say

    # Nulink answers in 60-80 s: the Online tab's top part and its Info are checked meanwhile (one Online open, no wait
    # of its own). M&S is left disconnected at the end.
    Scenario: S18 Online and Nulink - Marks & Spencer connected with its login, the Online tab checked meanwhile, then disconnected
      Given the online account is on the Online tab with Marks & Spencer not connected
      When user connects Marks & Spencer with the M&S login
      Then the Marks & Spencer page should say the connection is in progress and may take up to 24 hours
      And the Online tab should list Marks & Spencer under "In progress"
      And the Online tab should show its title, "Get even more tokens", its text and the account's forward address
      And the Online tab should show "+25" "Tokens per receipt" and "+5" "Same-day bonus"
      When user taps Info on the Online tab
      Then the "Email receipts" tab should show "Send your email receipts", "Unlock even more tokens!" and 3 steps with the forward address
      When user goes back on the Online flow
      Then the stage DB should show Marks & Spencer connected within 3 minutes
      And the Online tab should list Marks & Spencer under "Active" with "View"
      When user opens Marks & Spencer with "View" and taps "Disconnect account"
      Then "Are you sure you want to disconnect?" should list what disconnecting means with "Cancel" and "Disconnect"
      When user taps "Disconnect account" and confirms with "Disconnect"
      Then the Marks & Spencer page should show "Account disconnected", "We'll miss you!", its text and "Accept & Connect"
      And the stage DB should show the Marks & Spencer connection disconnected
      And the Online tab should list Marks & Spencer under "Disconnected" with "Reconnect"

    # Signing out leaves the app on Welcome or Login (Login on BrowserStack Samsung, where Android back would close the app);
    # the waiting list opens from there fresh (a second submit right after Done on the same form loses the age selection).
    Scenario: S19 Waiting list - Sign out and a valid waiting list form is accepted
      Given a user is logged in
      When user signs out
      Then the logged out screen should be displayed
      When user opens the waiting list from the logged out screen
      And user submits a valid waiting list form
      Then the waiting list success alert should be displayed
      When user taps Done on the waiting list success alert
      Then the logged out screen should be displayed again
