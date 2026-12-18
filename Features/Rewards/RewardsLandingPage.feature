# Rewards landing page (Home top "Rewards" button or hamburger menu > Rewards): the token balance with its refresh icon, the
# next-voucher message and the sections Token history, scratchcards, prize draw, Store and View vouchers.
# Home also opens Rewards screens: the token card, the scratchcard button and the banner slides.
# Shelves are out of scope (the feature is being removed from the app).
#
# Accounts: [rewards account] = the Rewards test account of the run target (Android local akashshoppix@gmail.com, iOS
# BrowserStack wc@test.com, Android BrowserStack passive@test.com): it can redeem and has plenty of tokens. Tokens won on
# scratchcards cannot be put back; when the account runs low on scratchcards, the test assigns 10 surveys and completes them.
# [new account] = an account registered by the scenario itself (waiting list form + referral code SHOPTEST) and deleted at
# the end.
# Checks inside a scenario do not stop it: its last step reports every failed check.

@rewards @rewards_landing
Feature: Rewards - Landing page

  @rewards_entry
  Rule: Rewards entry points - Home and the menu open the Rewards screens

    @smoke @functional
    Scenario: Rewards entry points - Home and the menu open the right Rewards screen
      Given user is logged in with the rewards account and on Home
      Then the Home "Rewards" button should open the Rewards landing page and back should return to Home
      And the menu "Rewards" option should open the Rewards landing page and back should return to the menu
      And the Home token card should show the Rewards balance and open Tokens history
      And the Home scratchcard button should show the number of scratchcards and open Scratchcards
      And the Home banner should open Prize draw from its first slide and the Rewards landing page from its last slide

  @rewards_landing_content
  Rule: Rewards landing page - Balance, next-voucher message and sections

    @ui @functional
    Scenario: Rewards landing page - Shows the balance, the voucher message and every section
      Given user is logged in with the rewards account and on Rewards
      Then Rewards should show the same token balance as Home
      And Rewards should show "You're eligible for a voucher!" for a balance of 3,200 tokens or more
      And Rewards should show Token history, "Your scratchcards are waiting" with "Check now", "Who won? See the latest draw" with "View prize draw", Store and View vouchers
      And each section should open its screen and back should return to Rewards

    # The balance on Rewards and Tokens history changes only after the refresh icon is tapped (by design); Home changes at once.
    @functional
    Scenario: Rewards landing page - The refresh icon shows the new balance after winning tokens
      Given user is logged in with the rewards account and on Rewards
      When user wins tokens on a scratchcard and goes back to Rewards
      Then Rewards should still show the old balance
      When user taps the refresh icon on Rewards
      Then Rewards should show the old balance plus the tokens won, the same as Home

    # Android only (iOS has no phone back button). Was a known defect (empty Rewards page, run rw_and_2, 14/12/2026);
    # fixed: passed in runs fr_and_rest, fr_and_rest3 and fr_and_rw4 (17/12/2026).
    @functional @android
    Scenario: Rewards landing page - The phone's back button from Tokens history and Prize draw returns to the Rewards landing page
      Given user is logged in with the rewards account and on Rewards
      Then the phone's back button from "Token history" should show the Rewards landing page
      And the phone's back button from "View prize draw" should show the Rewards landing page

  @rewards_new_account
  Rule: Rewards for a new account - The first visit and the welcome scratchcard

    # [new account] The introduction is shown only on the first Rewards visit of an account, and the welcome scratchcard
    # only once, so a new account is registered for every run.
    @functional
    Scenario: Rewards landing page - A new account sees the introduction once and wins tokens on its welcome scratchcard
      Given a new account is registered and on Home
      Then Home should show 100 tokens, "You need 3100 tokens for your next voucher" and "You have a scratchcard"
      When user opens Rewards for the first time
      Then the "Get rewards" introduction should show "Send receipts", "Answer surveys", "Unlock scratchcards", "Prize draws" and "Redeem for vouchers"
      And back should show the Rewards landing page with 100 tokens and "You need 3100 tokens for your next voucher"
      And opening Rewards again should not show the introduction
      And Tokens history should show only "Registration Bonus" "Welcome to Shoppix" "+100 tokens" with a balance of 100
      # The welcome card prize varies (seen: 100 and 20 tokens).
      When user scratches the welcome scratchcard
      Then the card should show "You won!" and the tokens won
      And Home should show 100 tokens plus the tokens won, the matching "You need N tokens for your next voucher" and no scratchcard button
      And the new account is deleted

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # iOS (15/12/2026, artifacts/discovery/ri/i11): Rewards says "You're eligible for a voucher" without the "!" Android
    # shows. Until the fix, the landing page scenario accepts it on iOS.
    @ignore @ui @ios
    Scenario: Known defects - The voucher message is "You're eligible for a voucher!" on every platform
      Given user is logged in with the rewards account and on Rewards
      Then Rewards should show exactly "You're eligible for a voucher!"
