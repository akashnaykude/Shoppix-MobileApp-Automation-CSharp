# My Profile update reminder ("user trigger"): a popup on Home that asks the user to check one My Profile section and pays
# bonus tokens when it is saved. Discovery: Docs/Demographics/user_trigger_discovery.md (Android 14.0.0 (1798445344)).
#
# The reminder is switched on in the stage DB (stage-shoppix-d-db dbo.UserTriggers, one row per app user: TriggerTypeId 1
# Household, 2 Pets, 3 ProfileUpdate, 4 Employment, 5 ShoppingDetails; IsEnabled; CountOfTriggersDismissed;
# LastTriggerDismissedTime). The tests set the row of the [profile account] (see MyProfile.feature) themselves and switch
# it off after every scenario, so the other My Profile features never see the popup. Rewards: stage-shoppix-i-db
# dbo.[Transaction].
#
# Rules found in discovery:
#   - shown at an app start ~1 s after Home and on a pull-to-refresh of Home (not on a resume), when the reminder is on
#     and was dismissed 48+ hours ago (or never); modal (phone back and a tap outside keep it); the title has no question
#     mark, by design (the picture is a big question mark, user 29/12/2026)
#   - "Remind me later" adds 1 to the dismiss count and starts the 48 hours again; from 5 dismissals it is not offered
#   - "Let's check!" opens the section of the reminder; saving it (also from My Profile) switches the reminder off and pays
#     20 tokens ("<Section> Updated"); the completed dialog then leads to Home (Android: Done, iOS: Continue)
#   - ProfileUpdate (40 tokens): leads through all five sections to "Profile completed" (Android: fixed in 14.0.0 (1798563578))
#   - saving another section changes nothing; leaving the section unsaved keeps the reminder (iOS shows the popup again at
#     once, Android at the next start or refresh)
#
# Every scenario saves the sections with their saved answers (nothing is changed, nothing to put back). The scenarios are
# numbered: NUnit runs them in title order. Checks inside a scenario do not stop it: its last step reports every failure.

@my_profile @user_trigger
Feature: My Profile - Update reminder popup

  @user_trigger_popup
  Rule: Update reminder popup - When it shows, what it says and Remind me later

    @ui @functional
    Scenario: Update reminder 1 - The popup shows at an app start and on refresh, stays until a button is tapped and Remind me later snoozes it for 48 hours
      Given the profile account has the "ProfileUpdate" update reminder on, never dismissed
      When the app is started again
      Then the update reminder popup should show "Have you updated your profile" with 40 bonus tokens, "Let’s check!" and "Remind me later"
      And the phone back button and a tap outside should not close the popup
      When user taps "Remind me later" on the popup
      Then Home should be shown without the popup
      And the update reminder should be on, dismissed 1 time, just now
      When the reminder was last dismissed 47 hours 50 minutes ago and Home is refreshed
      Then the update reminder popup should not be shown
      When the reminder was last dismissed 7 days ago and the app comes back from the background
      Then the update reminder popup should be shown only on iOS
      When the reminder was last dismissed 48 hours 10 minutes ago and Home is refreshed
      Then the update reminder popup should be shown
      When user taps "Remind me later" on the popup
      And the reminder is switched off and Home is refreshed
      Then the update reminder popup should not be shown

    @functional
    Scenario: Update reminder 2 - After 5 dismissals only Let's check! is offered, and leaving the section unsaved keeps the reminder
      Given the profile account has the "ShoppingDetails" update reminder on, dismissed 4 times, last 7 days ago
      When Home is refreshed
      Then the update reminder popup should show "Have you updated your profile" with 20 bonus tokens, "Let’s check!" and "Remind me later"
      When user taps "Remind me later" on the popup
      Then the update reminder should be on, dismissed 5 times, just now
      When the reminder was last dismissed 7 days ago and Home is refreshed
      Then the update reminder popup should show "Have you updated your profile" with 20 bonus tokens and only "Let’s check!"
      And the phone back button and a tap outside should not close the popup
      When user taps "Let’s check!" on the popup
      Then Shopping details should be shown
      When user leaves Shopping details with the top back arrow without saving
      Then Home should be shown, with the popup again at once only on iOS
      And the update reminder should be on, dismissed 5 times, 7 days ago
      When Home is refreshed
      Then the update reminder popup should be shown

  @user_trigger_reward
  Rule: Update reminder reward - Saving the section of the reminder pays 20 tokens once and ends it

    @functional
    Scenario: Update reminder 3 - Let's check! opens the section, saving it pays 20 bonus tokens and ends the reminder
      Given the profile account is on Home
      Then for each update reminder Let's check! should open its section and saving it should pay the bonus and end the reminder
        | Reminder        | Section          | Reason                   |
        | Employment      | Employment       | Employment Updated       |
        | ShoppingDetails | Shopping details | Shopping Details Updated |
        | Pets            | Pets             | Pets Updated             |
        | Household       | Household        | Household Updated        |

    @functional
    Scenario: Update reminder 4 - Saving the section from My Profile ends the reminder, saving another section does not
      Given the profile account has the "Pets" update reminder on, dismissed 1 time, just now
      When user saves "Your details" from My Profile without changes
      Then the update reminder should be on, dismissed 1 time, just now
      And no bonus tokens should be paid
      When user saves "Pets" from My Profile without changes
      Then the update reminder should be off
      And 20 bonus tokens "Pets Updated" should be paid

    # iOS 13.0.0 (discovery ui/i23-i26, 29/12/2026): the ProfileUpdate reminder's "Let's check!" leads through all five
    # sections to "Profile completed" and pays 40 tokens. Android: fixed in 14.0.0 (1798563578) (it opened nothing before).
    @functional
    Scenario: Update reminder 5 - Let's check! of the ProfileUpdate reminder leads through the whole profile and pays 40 bonus tokens
      Given the profile account has the "ProfileUpdate" update reminder on, never dismissed
      When Home is refreshed
      And user taps "Let’s check!" on the popup
      Then Let's check! should lead through all five My Profile sections to "Profile completed"
      And the update reminder should be off
      And 40 bonus tokens "Profile Updated" should be paid
