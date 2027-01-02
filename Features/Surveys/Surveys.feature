# Surveys (bottom tab "Surveys", new UI of Android 14.0.0 (1798024540), fixes in 14.0.0 (1798455111)): a tutorial the
# first time the tab opens after another account was logged in on the phone (not after a relogin of the same account),
# the list with the Available / Completed tabs, the survey itself (Tivian page inside the app), the
# "Survey completed!" popup, the Home survey card and the survey notifications. Discovery: Docs/Surveys/discovery.md.
#
# [surveys account] = the Surveys test account of the run target (artifacts/state/surveys_accounts.<RUN_PROFILE>.json,
# "Surveys" or "Fresh"; registered with the waiting list + SHOPTEST when the file has none). Its surveys come from Manage
# Shoppix (Tivian 5465 only; every assignment replaces the previous 5465 copy, so never assign 5465 from two runs at once).
# Duration = the time each user gets a survey ("N days left"; minimum shown "1 day left", user 28/12/2026). A Duration of
# 0 days 0 hours makes a survey that is already over when it arrives.
# By design (user, 28/12/2026): the Completed tab with 0 completed shows the "No surveys available!" empty state; Retry
# after an answer sent without network does not recover (the user leaves and starts again).
# The scenarios build on each other in their number order (one walk, many checks); each one first makes the data it needs
# when it runs alone. Checks inside a scenario do not stop it: its last step reports every failed check.

# iOS is on hold (no iOS build with the new Surveys yet, user 28/12/2026): the feature is tagged @android until it comes.
@surveys @android
Feature: Surveys

  @surveys_empty @surveys_tutorial
  Rule: Empty list and tutorial - After another account the tutorial shows once, a survey that is already over is not offered, and the empty list leads to sending a receipt

    # [other account] = the "Old" entry of the same state file (only logs in, so the tutorial shows: it shows the first
    # time after another account was logged in on the phone, not after a relogin of the same account; probe 28/12/2026).
    # One walk: login -> tutorial -> empty list -> Home -> list again (no tutorial) -> Info -> the notification of the
    # over survey -> Submit receipt now and its three options -> back to Home.
    @ui @functional
    Scenario: Surveys 1 empty list - After another account the tutorial shows once, a survey that is already over is not listed and the empty list leads to sending a receipt
      Given the surveys account got 1 survey that is already over
      And user logs in with the other account and then with the surveys account
      When user opens the Surveys tab
      Then the Surveys tutorial should show "Surveys", "Share your opinion, earn tokens", its text and the steps "What are surveys?", "How do I get them?" and "Where do I find mine?", without the bottom bar
      When user goes back from the tutorial
      Then the Surveys list should show the title "Survey", Info, "No surveys available!", "Submit your receipts to see available surveys and get the chance to earn more tokens" and "Submit receipt now", without the Available and Completed tabs
      And Home should show no survey card
      When user opens the Surveys tab again
      Then the tutorial should not show again
      And Info should open the tutorial and its back should return to the Surveys list
      And the notification of the survey that is over should not open a survey
      And "Submit receipt now" should open "Submit a receipt" with "Snap your receipt", "Forward your e-receipt" and "Connect retailer", and a tap outside should close it
      And each option of "Submit a receipt" should open its screen
        | Option                 | Opens  |
        | Forward your e-receipt | Online |
        | Connect retailer       | Online |
        | Snap your receipt      | Camera |
      And back from the Surveys list should go to Home

  @surveys_list
  Rule: New surveys - New surveys show in the open app with their tokens, minutes and days left, on the list, the Home card and in Notifications

    # Values on purpose: 25 tokens and 4 days (a chip of 4 days or more is light blue with navy text; up to 3 days it is
    # red, see scenario 5), 1 minute (card "1 minute"; the notification says "1 minutes": by design, user 28/12/2026) and a
    # long name (wraps on the card and the title).
    @ui @functional
    Scenario: Surveys 2 new surveys - Two new surveys show without a pull down, with their tokens, minutes and days left on the list, the Home card and the notification
      Given user is on the Surveys list of the surveys account
      When 2 surveys named "Automation survey with a very long in-app name to check the wrapping on cards" of 25 tokens, 1 minute and 4 days are sent to the account
      And user opens Home and comes back to the Surveys tab
      Then the list should show "Available (02)" and "Completed (0)" without a pull down
      And each card should show the whole name, "4 days left" on a light blue chip with navy text, "25 tokens" and "Takes approximately 1 minute."
      And Home should show one survey card with the name, "Take part in this survey and get 25 tokens!" and "Begin"
      And Notifications should list "Earn 25 tokens! ✨" with "Your new survey is ready. It only takes 1 minutes to complete." and "Start now"

  @surveys_take
  Rule: Take a survey - Leaving asks first, the answer is required, and completing pays the tokens and a scratchcard

    @ui @functional
    Scenario: Surveys 3 take a survey - Leave asks first, the answer is required, completing pays 25 tokens and a scratchcard, and the popup closes at once on the list
      Given the surveys account has 2 Available surveys of 25 tokens and user is on Home
      When user taps "Begin" on the Home survey card
      Then the survey should open with its whole name as the title and its question, without the bottom bar
      And the app's back and the phone's back should ask "Leave survey?" "Are you sure you want to exit the survey?" with "Leave" and "Cancel", and Cancel or a tap outside should keep the survey
      And CONTINUE without an answer should ask to answer the question
      When user answers the survey and taps CONTINUE
      Then "Survey completed!" should say "Great job! You've successfully completed the survey and earned 25 tokens. 🎉" with the whole "Scratch now" and "Continue" (stacked or side by side by the screen size)
      And the phone's back and a tap outside should keep the popup
      When user taps "Continue" on the popup
      Then the popup should close at once and the Surveys list should show "Available (01)" and "Completed (01)"
      And the Completed tab should show the survey with "Earned 25 tokens", "Earned 1 scratchcard" and "Completed surveys will be available for a limited time and will then be automatically removed."
      And the completed survey should open Scratchcards and back should return to the Surveys list
      And Home should show 25 more tokens and 1 more scratchcard

  @surveys_notification
  Rule: From a notification - Start now opens the survey, the answer survives the background, Scratch now opens Scratchcards and the list ends empty

    @functional
    Scenario: Surveys 4 from a notification - Start now opens the survey, the answer stays after the background, Scratch now opens Scratchcards and the list ends empty
      Given the surveys account has 1 Available survey of 25 tokens and user is on Home
      When user taps "Start now" on the survey notification
      Then the survey should open with its question
      When user ticks an answer and the app goes to the background and comes back
      Then the answer should still be ticked
      When user taps CONTINUE and then "Scratch now" on the popup
      Then Scratchcards should open with a new scratchcard and back should return to the Surveys list
      And the Surveys list should show "Available (0)", "Completed (02)" and "No surveys available!"
      And Home should show no survey card
      And Notifications should list "You've earned a scratchcard! 🎉" with "Thanks for completing your survey. Scratch your card to see if you've won!"
      And "Start now" on the survey notification should say "This survey is already completed" and OK should close it

  @surveys_network
  Rule: Network and default survey - A default survey is red with "1 day left"; without network the list and the survey offer a retry that works once the network is back

    # Without network: Android local switches Wi-Fi and data with adb; BrowserStack sets the session's network profile
    # "no-network" / "reset" (REST API). The survey of this scenario stays Available (the next run replaces it).
    @functional
    Scenario: Surveys 5 network - A default survey shows "1 day left" in red with 10 tokens; without network the list and the survey offer a retry that works once the network is back; a double tap opens one survey
      Given user is on the Surveys list of the surveys account
      When 1 default survey of 10 tokens, 1 minute and 1 day is sent to the account
      And user pulls the Surveys list down
      Then the card should show "1 day left" on a light chip with red text, "10 tokens" and "Takes approximately 1 minute."
      When the phone loses its network and user pulls the Surveys list down
      Then the list should keep its survey and show "Sorry, something went wrong. Please try again later." with "Try again"
      When user opens the survey without network
      Then the survey should show "Something went wrong" with "Retry"
      When the network is back and user taps "Retry"
      Then the survey question should show
      And Leave should return to the Surveys list
      And a double tap on the card should open the survey only once
