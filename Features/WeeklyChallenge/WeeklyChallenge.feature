# Weekly challenge (Home card "View challenge"): every week (Monday-Sunday) an account can unlock 4 scratchcards. Each
# kind of receipt (email receipt forwarded to the account's address, paper receipt snapped or uploaded) unlocks 2: an
# Instant card to scratch at once and a Weekly card that opens next Monday. Cards not scratched stay until the end of the
# following week under "Don't miss your scratchcard! 🎉" at the top of the challenge.
# Screen: title, back and info (the guide), the week header (today's day, Monday-Sunday dates, "N Days left" until
# Monday), "Submit receipts. Get 2 scratchcards.", the Email and Paper sections with their two cards, the forward address
# (tap = email to it, icon = copy) and "Snap receipt" (camera, the same flow as the Receipt tab).
# The guide (4 steps + "Start the challenge") is also accessible from the info icon. Its automatic appearance differs
# by platform; observed triggers are documented in discovery and are not assumed universal.
# Discovery: Docs/WeeklyChallenge/discovery.md.
#
# Availability can vary by account and Statsig configuration; new registrations showed it on 20/12/2026.
# Accounts: [challenge account] one per RUN_PROFILE (artifacts/state/challenge_accounts.<RUN_PROFILE>.json): Android
# local akashtesting@test.com, iOS BrowserStack wc@test.com, Android BrowserStack akash.naykude@wp.numerator.com.
# Test data: a receipt is approved with Tools/Receipts/approve_receipt.py (Receipt DB + transcription queue; needs the
# wp.numerator.com az login and the office network/VPN). The cards of a kind unlock once a week: when this week's are
# used already, the paper scenario checks that another receipt unlocks nothing more. A gallery upload (digital receipt)
# unlocks the paper cards too (discovery 20/12/2026): BrowserStack phones stand upright (no camera photo), so they upload.
# Email receipts need the receipt system (ATS: Monday-Friday 9:00-21:00 IST); outside it they are not verifiable.
# Checks inside a scenario do not stop it: its last step reports every failed check.

@weekly_challenge
Feature: Weekly challenge

  @wc_guide
  Rule: Guide - How the challenge works and the platform-specific guide entry points

    # Discovery 20/12/2026 (5 logins): the guide opens on the first "View challenge" after the device had another account
    # logged in; logging the same account out and in again does not show it again (run hc_and2).
    @ui @functional
    Scenario: Guide - View challenge or the info icon opens the guide, Start the challenge works and the next open skips it
      Given user logs in with the challenge account after another account
      When user taps "View challenge" on Home
      Then the guide should show "Weekly challenge", "Unlock 4 scratchcards" and "Send 2 receipts a week for a chance to win tokens."
      And the guide should show its 4 steps with the account's forward address in step 1
      And the guide should end with "Ready to win? 🎁", "Send your first receipt this week and start scratching." and "Start the challenge"
      When user taps "Start the challenge"
      Then the challenge should be shown
      When user taps the info icon of the challenge
      Then the guide should be shown
      When user goes back
      Then the challenge should be shown
      When user goes back
      Then Home should be shown
      When user taps "View challenge" on Home
      Then the challenge should be shown without the guide

  @wc_screen
  Rule: Challenge screen - The week, the four cards of this week and the Home card saying the same

    # Android says "1 Days left" on Sunday: tracked separately as WC-01.
    @ui @functional
    Scenario: Challenge screen - Today's day, this week's dates, the days left until Monday and the four cards in this week's state
      Given user is logged in with the challenge account and on the challenge
      Then the challenge should show the title "Weekly challenge", back and the info icon
      And the week header should show today's day, this week's Monday to Sunday and the days left until next Monday
      And the challenge should show "Submit receipts. Get 2 scratchcards." and "Each e-receipt or paper receipt unlocks 2 scratchcards — scratch one now and the other on Monday."
      And the challenge should show "Email receipt scratchcards:" and "Paper receipt scratchcards:", each with an Instant and a Weekly card
      And the challenge should show the forward address with "Tip: Tap to forward your e-receipts, or copy the address." and "Snap receipt"
      And each card should show its state: locked, ready to scratch, "Reward claimed" with its tokens, or "Available on Monday"
      And a Weekly card should be open for Monday only when the Instant card of its kind is unlocked
      And every card under "Don't miss your scratchcard! 🎉" should show its kind and "Available until" a date not before today
      When user taps a locked card
      Then the challenge should still be shown
      When user goes back
      Then the Home Weekly challenge card should say what the cards say

  @wc_forward
  Rule: Email forward - The forward address of the challenge

    # iOS opens the mail-app chooser from the icon; tapping the address stayed on the challenge in discovery, but its
    # action is not independently verified. The user accepts platform differences; clipboard cannot be read here.
    @functional
    Scenario: Email forward - The account address and platform-specific address actions work
      Given user is logged in with the challenge account and on the challenge
      Then the challenge's forward address should be the account's address on Home
      When user taps the copy icon of the forward address
      Then the forward address icon should perform its platform-specific action
      When user taps the forward address
      Then the forward address should perform its platform-specific action
      When user goes back to the challenge
      Then the challenge should be shown

  @wc_paper
  Rule: Paper receipt - A paper receipt sent from the challenge unlocks the paper cards once a week

    # Android local: camera photo; BrowserStack: gallery upload (unlocks the paper cards too). When this week's paper
    # cards are unlocked already (an earlier run), the receipt part is not repeated and the card is scratched if it is not.
    @functional @e2e
    Scenario: Paper receipt - The paper cards reflect the current week's state and the Instant card can be scratched
      Given user is logged in with the challenge account and on the challenge
      When user sends a paper receipt from "Snap receipt" unless this week's paper cards are unlocked
      And the receipt is approved
      And user opens the challenge again
      Then the Instant paper card should be ready to scratch or claimed and the Weekly paper card "Available on Monday"
      And the Home Weekly challenge card should say what the cards say
      When user scratches the Instant paper card unless it is claimed
      Then the scratchcard should show "You won!" with the tokens or "No luck!"
      When user goes back to the challenge
      Then the Instant paper card should show "Reward claimed" and the tokens won
      And Home should show the tokens won added to the balance

    # Verified 01/01/2027 on Android local (fx9d) and iOS BrowserStack (fx8): a disposable account gets the challenge (Statsig
    # tool only when Home has no card after a refresh), its receipt is approved (stage may approve it at once) and the account
    # is deleted afterwards.
    @functional @e2e @new_account
    Scenario: Paper receipt - A new account's first approved receipt unlocks both paper cards
      Given a new account is registered
      When user skips the tutorial
      And the new account opens the challenge with both paper cards locked
      And user sends a paper receipt from "Snap receipt"
      Then camera tips should have appeared on the first camera use
      When the receipt is approved
      And user opens the challenge again
      Then the Instant paper card should be ready to scratch and the Weekly paper card "Available on Monday"
      When user scratches the Instant paper card unless it is claimed
      Then the scratchcard should show "You won!" with the tokens or "No luck!"
      When user goes back to the challenge
      Then the Instant paper card should show "Reward claimed" and the tokens won
      And the new account is deleted

    @functional @e2e
    Scenario: Paper receipt - The second approved receipt of the week unlocks no more cards
      Given user is logged in with the challenge account and on the challenge
      And this week's paper cards are unlocked
      When user sends a paper receipt from "Snap receipt"
      And the receipt is approved
      And user opens the challenge again
      Then the four cards should be in the same state as before the receipt

  @wc_earlier_cards
  Rule: Earlier cards - Cards not scratched in their week wait under "Don't miss your scratchcard! 🎉"

    # Only an account that got cards in an earlier week and did not scratch them has these (e.g. every Weekly card on
    # the Monday after its receipt). Without one the scenario is skipped with that reason.
    @functional
    Scenario: Earlier cards - A card under "Don't miss your scratchcard!" is scratched and leaves the list
      Given user is logged in with the challenge account and on the challenge
      And the challenge shows a card under "Don't miss your scratchcard! 🎉"
      When user scratches the first card under "Don't miss your scratchcard! 🎉"
      Then the scratchcard should show "You won!" with the tokens or "No luck!"
      When user goes back to the challenge
      Then that card should no longer be under "Don't miss your scratchcard! 🎉"

  @wc_email
  Rule: Email receipt - An e-receipt forwarded to the account's address unlocks the email cards once a week

    @functional @e2e @ats
    Scenario: Email receipt - The first approved e-receipt of the week unlocks the Instant email card to scratch now and the Weekly one for Monday
      Given the receipt system (ATS) is running
      And user is logged in with the challenge account and on the challenge
      And this week's email cards are locked
      When a new receipt PDF is mailed from the test Gmail address to the challenge's forward address
      And the forwarded receipt is approved within 10 minutes
      And user opens the challenge again
      Then the Instant email card should be ready to scratch and the Weekly email card "Available on Monday"
      And the Home Weekly challenge card should say what the cards say

  # Was known defect WC-01 (Android "1 Days left"); fixed (user, 02/01/2027).
  Rule: Week header - The days left are written correctly

    Scenario: Week header - The week header says "1 Day left" on the last day of the week
      Given user is logged in with the challenge account and on the challenge
      Then the days left should be written "1 Day left" on a Sunday and "N Days left" on other days

  @wc_known_defects
  Rule: Known defects - Confirmed by the user (not run)

    # WC-06 iOS 13.0.0: iOS says "award"; the user confirmed it should say "reward".
    @ignore @known_defect @ios
    Scenario: Known defect - The iOS cards say Email reward and Paper reward
      Given user is logged in with the challenge account and on the challenge
      Then the card labels should say Email reward and Paper reward
