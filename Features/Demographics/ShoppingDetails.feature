# My Profile > Shopping details: one page "What loyalty cards do you own?" with check boxes, Back and Done,
# "Shopping details completed" at the end. "None of them" cannot be picked together with a store.
# As designed: after saving "None of them", the page opens again with nothing selected and Done disabled.
#
# Accounts: [profile account] = the My Profile test account of the run target (see MyProfile.feature). Every change is
# put back at the end of the scenario. Checks inside a scenario do not stop it: its last step reports every failed check.

@my_profile @shopping_details
Feature: My Profile - Shopping details

  @shopping_details_cards
  Rule: Shopping details loyalty cards - Picking, saving and keeping the loyalty cards

    @ui @functional
    Scenario: Shopping details - Every loyalty card is offered and "None of them" cannot be combined with a store
      Given user is logged in with the profile account and on Shopping details
      Then Shopping details should ask "What loyalty cards do you own?" with these options in order
        | Option       |
        | Tesco        |
        | Asda         |
        | Sainsbury's  |
        | Morrisons    |
        | Waitrose     |
        | Co-op        |
        | M&S          |
        | Aldi         |
        | Lidl         |
        | Iceland      |
        | Boots        |
        | Superdrug    |
        | Ocado        |
        | Amazon Prime |
        | None of them |
      And several stores should be selectable together
      And picking "None of them" should clear every store
      # iOS keeps the stores disabled while "None of them" is picked: see the known defect below.
      And picking a store should clear "None of them" on Android
      And nothing selected should keep Done disabled

    @functional
    Scenario: Shopping details - Picked stores are saved and kept after relaunch and a new login
      Given user is logged in with the profile account and on Shopping details
      When user picks two stores and taps Done
      Then "Shopping details completed" should be shown and Continue should return to My Profile
      And Shopping details should show the two stores selected
      When app is relaunched and user opens Shopping details
      Then Shopping details should show the two stores selected
      When user signs out, logs in again and opens Shopping details
      Then Shopping details should show the two stores selected

    @functional
    Scenario: Shopping details - "None of them" can be saved and the page then opens with nothing selected
      Given user is logged in with the profile account and on Shopping details
      When user picks "None of them" and taps Done
      Then "Shopping details completed" should be shown and Continue should return to My Profile
      And Shopping details should still be marked "Completed"
      And Shopping details should open with nothing selected and Done disabled

    @functional
    Scenario: Shopping details - Leaving with changes asks first and Leave keeps the saved cards
      Given user is logged in with the profile account and on Shopping details
      When user picks another store without saving
      Then the top back arrow should ask "Leave this survey?"
      When user confirms with Leave
      Then reopening Shopping details should show the saved stores

  # Fixed app defect (Android showed no full stop; passed on 14.0.0 in the A-Z regression 01/01/2027).
  Rule: Completed message

    @ui @android
    Scenario: The Shopping details completed message ends with a full stop
      Given user is logged in with the profile account and on Shopping details
      When user taps Done on Shopping details
      Then the completed message should be "Thanks for sharing your responses."
