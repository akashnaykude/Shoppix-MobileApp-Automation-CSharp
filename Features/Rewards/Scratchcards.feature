# Scratchcards (Rewards > "Check now" or the Home scratchcard button): "Your scratchcards are here! 🎉" and a grid of cards,
# each "Your reward", "Available until <date>" and "Scratch now". A card shows "Time to reveal your surprise!", is scratched
# by hand and then shows "You won!" with the tokens (and "View history") or "No luck!" with "0 token".
# With no cards: "No scratchcards available!" and "Submit receipt". The welcome scratchcard of a new account is in
# RewardsLandingPage.feature.
#
# Accounts: [rewards account] = the Rewards test account of the run target (see RewardsLandingPage.feature). Scratched cards
# cannot be put back: when the account runs low, the test assigns 10 surveys and completes them (1 card each).
# [empty account] = an account of the run target that never gets scratchcards or vouchers and never completes its profile
# (Android local rewards@test.com, iOS BrowserStack rewards_bs_ios@test.com, Android BrowserStack rewards_bs_android@test.com).
# Checks inside a scenario do not stop it: its last step reports every failed check.

@rewards @scratchcards
Feature: Rewards - Scratchcards

  @scratchcards_list
  Rule: Scratchcards list - Every card and the count on Home

    @ui @functional
    Scenario: Scratchcards - Every card shows its end date and the count matches Home
      Given user is logged in with the rewards account and on Scratchcards
      Then Scratchcards should show "Your scratchcards are here! 🎉"
      And every card should show "Your reward", "Available until <date>" and "Scratch now"
      And the number of cards should match the Home scratchcard button

  @scratchcards_scratch
  Rule: Scratching a card - The prize is added and the card is used up

    @functional
    Scenario: Scratchcards - A winning card adds its tokens to the balance and the history
      Given user is logged in with the rewards account and on Scratchcards
      When user scratches a winning card
      Then the card should show "You won!", the tokens won and "The tokens have been added to your balance."
      And "View history" should open Tokens history with a new top entry "Scratch Card Win" of the tokens won dated today
      And Home should show the balance plus the tokens won and one scratchcard less

    # Cards are opened (not scratched) until a losing one is found; more cards are earned with surveys if needed.
    @functional @negative
    Scenario: Scratchcards - A losing card adds nothing
      Given user is logged in with the rewards account and on Scratchcards
      When user scratches a losing card
      Then the card should show "No luck!" and "0 token"
      And Home should show the same balance and one scratchcard less
      And Tokens history should have no new entry

    @functional
    Scenario: Scratchcards - Leaving a half-scratched card keeps it with the same prize
      Given user is logged in with the rewards account and on Scratchcards
      When user scratches half of a card and goes back
      Then Scratchcards should show the same number of cards
      And opening the card again should show the same prize

  @scratchcards_empty
  Rule: No scratchcards - The empty screen points to receipts

    @negative @empty_account
    Scenario: Scratchcards - An account without scratchcards is told how to get more
      Given user is logged in with the empty account and on Home
      Then Home should show no scratchcard button
      When user opens "Check now" on Rewards
      Then Scratchcards should show "No scratchcards available!" and "You have no scratchcards at the moment. You can get more by snapping receipts and completing surveys."
      And "Submit receipt" should open the receipt camera

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # iOS (15/12/2026, artifacts/discovery/re2/e03): "...at the moment. you can get more..." with a small "y" (Android "You
    # can"). Until the fix, the empty scratchcards scenario accepts it on iOS.
    @ignore @ui @ios @empty_account
    Scenario: Known defects - The no-scratchcards text starts its second sentence with a capital letter
      Given user is logged in with the empty account and on Home
      When user opens "Check now" on Rewards
      Then Scratchcards should say exactly "You have no scratchcards at the moment. You can get more by snapping receipts and completing surveys."
