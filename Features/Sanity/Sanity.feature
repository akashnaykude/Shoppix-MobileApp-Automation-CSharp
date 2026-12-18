# Sanity: the quickest check that every main area of the app works, for a status report after a new build.
# One flow, every screen visited once: each scenario starts where the previous one ended, so there is one registration and
# two logins in the whole suite. Scenarios run in title order (S01, S02 ...).
#
# Accounts: [sanity account] = registered by S01 and deleted by S08; nothing is put back on it. When S01 cannot create it,
# S02-S08 are reported as BLOCKED (skipped with the reason), not failed. [rewards account] = the Rewards test account of the
# run target (profile completed, email confirmed); the 3,200 tokens S11 spends are given back through Manage Shoppix in the
# background while S01-S08 run.
# Checks inside a scenario do not stop it: every failed check is reported at the end of the scenario.
#
# Not in sanity (full regression only): field validations, background/resume/rotation, Menu toggles, FAQ, Prize draw,
# Store categories, Tokens history filters, Household/Employment/Pets/Shopping details questions, @ignore known defects.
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

    Scenario: S04 My Profile - A new account completes Your details and Household unlocks
      Given the sanity account is on My Profile
      Then My Profile should show the "Complete your profile" banner
      And only Your details should be open and the other four sections should be locked
      When user completes Your details
      Then Household should be unlocked and Employment, Pets and Shopping details should still be locked
      And My Profile should show the "You're almost there" banner with the first step ticked

    # Facebook and Apple: the options are checked and Facebook is opened and cancelled (no test identity to connect).
    Scenario: S05 Change email - Settings shows its options, Facebook opens and the email is changed
      Given the sanity account is on settings screen
      Then settings screen should display expected UI content
      And Apple login option should be visible and tappable on iOS and absent on Android
      And the Facebook option should open the Facebook login and cancelling it should return to settings
      When user changes email to a new address with the current password
      Then change email success should be displayed

    # The logins use the new email of S05, so they also prove the email change. The temporary password and the password
    # from before the reset must be refused with the invalid credentials alert.
    Scenario: S06 Login and password - Forgot password, the temporary password and a new password work with the new email
      Given the sanity account changed its email
      When user requests a password reset email
      And user logs in with the emailed temporary password
      And user changes password from the temporary password to "Sanity*Pass2"
      Then user should be signed out and only "Sanity*Pass2" should log in

    # The tokens won in S03 must still be there after reactivating.
    Scenario: S07 Deactivate account - The account is deactivated and reactivated at the next login with its tokens
      Given the sanity account is on deactivate account screen
      When user deactivates the account with the current password
      Then user should be logged out to the login screen
      When user logs in with the deactivated account
      Then reactivate screen should be displayed
      When user ticks the terms checkbox and taps Reactivate
      Then user should be logged in on the home screen

    Scenario: S08 Delete account - The account is deleted and cannot log in any more
      Given the sanity account is on delete account screen
      When user deletes the account with the current password
      Then user should be logged out to the welcome screen and the sanity account is gone
      When user logs in with the deleted account
      Then login should be rejected as invalid credentials

  @sanity_existing_user
  Rule: Existing user - The rewards account logs in once for its profile, the menu and a redeem

    Scenario: S09 My Profile - The rewards account logs in and its profile is complete
      Given user logs in with the rewards account
      When user opens My Profile with the rewards account
      Then My Profile should show the "You're all set!" banner with all five steps ticked
      And My Profile should show the five sections in order, each marked "Completed"

    Scenario: S10 Menu - Menu options, app version, How-To guides, Terms and Conditions and Privacy Policy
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

    Scenario: S11 Redeem - Store, redeeming a voucher, Vouchers and Tokens history
      Given the rewards account is on the £5 Amazon.co.uk voucher of the Store
      When user redeems the voucher
      Then "Your redemption was successful! 🎉" and "Check your email to claim your voucher." should be shown with "View voucher"
      And Vouchers should show "£5", "Amazon.co.uk" and today's redemption date at the top
      And Tokens history should have a new top entry "Award Redeemed" "Amazon.co.uk" of "-3200 tokens" dated today

    # Signing out leaves the app on Welcome or Login (Login on BrowserStack Samsung, where Android back would close the app);
    # the waiting list opens from there fresh (a second submit right after Done on the same form loses the age selection).
    Scenario: S12 Waiting list - Sign out and a valid waiting list form is accepted
      Given the rewards account is logged in
      When user signs out
      Then the logged out screen should be displayed
      When user opens the waiting list from the logged out screen
      And user submits a valid waiting list form
      Then the waiting list success alert should be displayed
      When user taps Done on the waiting list success alert
      Then the logged out screen should be displayed again
