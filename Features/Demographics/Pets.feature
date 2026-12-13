# My Profile > Pets: two questions, dogs then cats ("Question N out of 2"), Next and Done, "Pets completed" at the end.
# The number of dogs or cats decides the follow-up questions: none hides them, one asks about that pet, more ask about the
# youngest and oldest (and, for three or more dogs, how many are under 18 months). Dogs also have size questions.
#
# Accounts: [profile account] = the My Profile test account of the run target (see MyProfile.feature). Every change is
# put back at the end of the scenario. Checks inside a scenario do not stop it: its last step reports every failed check.
# Dashes in the option texts are matched whatever dash character the app uses.
# The number fields have up and down arrows ("Go Up" / "Go Down" on iOS).

@my_profile @pets
Feature: My Profile - Pets

  @pets_dogs
  Rule: Pets dogs - The number of dogs decides the questions

    @functional
    Scenario: Pets - The number of dogs decides which age and size questions are asked
      Given user is logged in with the profile account and on Pets
      Then the number of dogs should show these follow-up questions
        | Dogs  | Follow-up questions                                                                                     |
        | 0     | none                                                                                                    |
        | 1     | How old is your dog?, What size/weight is your dog?                                                     |
        | 2     | youngest and oldest dog age, smallest and largest dog size                                              |
        | 3     | how many are less than 18 months old, youngest and oldest dog age, smallest and largest dog size        |
      And one or two dogs should offer the ages "Less than 1 year", "From 1 year to 18 months", "From 18 months to 3 years", "From 4 to 7 years", "From 8 to 9 years", "From 10 to 13 years" and "14 years and older"
      And the up and down arrows should change the number of dogs by one and never go below 0
      And changing the number of dogs should empty the follow-up answers
      # iOS hides the follow-up questions and disables Next for an empty number: see the known defects below.
      And an empty number of dogs should keep the follow-up questions and Next enabled on Android
      And a large number of dogs such as 99 should be accepted

    # Three or more dogs: "From 1 to 3 years" instead of the 18-month split, as the under-18-months question tells the young
    # dogs apart (one or two dogs: see the scenario above).
    @negative @validation
    Scenario: Pets - Dog ages and sizes only offer answers that fit the other answers
      Given user is logged in with the profile account and on Pets with 3 dogs
      # iOS also offers "From 1 to 3 years" to dogs under 18 months: see the known defects below.
      Then with one dog under 18 months the youngest dog should only offer "Less than 1 year" on Android
      And the oldest dog should offer "Less than 1 year", "From 1 to 3 years", "From 4 to 7 years", "From 8 to 9 years", "From 10 to 13 years" and "14 years and older"
      And dog size should offer "Toy — Up to 4.9 kgs", "Small — 5 to 10.9 kgs", "Medium — 11 to 25.9 kgs", "Large — 26 to 44.9 kgs" and "Very Large — Over 45 kgs"
      And more dogs under 18 months than dogs should show the too-many message and keep Next disabled
        | Android                                 | iOS                                                        |
        | Cannot exceed the total number of dogs. | This value cannot be more than the total number of dogs.   |
      And no dogs under 18 months should leave out "Less than 1 year" for the youngest and the oldest dog
      And all dogs under 18 months should only offer "Less than 1 year" for the youngest and the oldest dog on Android
      And the oldest dog should not offer ages below the youngest dog and the youngest dog should not offer ages above the oldest dog
      And the largest dog should not offer sizes below the smallest dog
      And Next should stay disabled until every follow-up question is answered

  @pets_cats
  Rule: Pets cats - The number of cats decides the questions

    @functional
    Scenario: Pets - The number of cats decides which age questions are asked
      Given user is logged in with the profile account and on the Pets cats question
      Then the number of cats should show these follow-up questions
        | Cats  | Follow-up questions                    |
        | 0     | none                                   |
        | 1     | How old is your cat?                   |
        | 2     | youngest and oldest cat age            |
        | 3     | youngest and oldest cat age            |
      And cat age should offer "Less than 1 year", "From 1 to 3 years", "From 4 to 7 years" and "8 years and older"
      And the oldest cat should not offer ages below the youngest cat and the youngest cat should not offer ages above the oldest cat
      And Done should stay disabled until every follow-up question is answered

  @pets_save
  Rule: Pets saving and navigation - Answers are saved, kept and only lost after the user confirms

    @functional
    Scenario: Pets - Dogs and cats are saved and kept after relaunch and a new login
      Given user is logged in with the profile account and on Pets
      When user answers 2 dogs and 1 cat with their ages and sizes and taps Done
      Then "Pets completed" should be shown and Continue should return to My Profile
      And Pets should show the saved dogs and cats
      When app is relaunched and user opens Pets
      Then Pets should show the saved dogs and cats
      When user signs out, logs in again and opens Pets
      Then Pets should show the saved dogs and cats

    @functional
    Scenario: Pets - Back keeps the answers and leaving with changes asks first
      Given user is logged in with the profile account and on Pets
      Then the top back arrow without changes should return to My Profile without asking
      When user changes the number of cats and goes back to the dogs question with Back
      And user goes to the cats question again
      Then the cats question should still show the changed answer
      And the top back arrow should ask "Leave this survey?"
      When user confirms with Leave
      Then reopening Pets should show the saved answers

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # iOS (run dm_ios_pt1, 12/12/2026): with dogs under 18 months the youngest (and, for all of them, the oldest) dog also
    # offers "From 1 to 3 years"; Android only offers "Less than 1 year".
    @ignore @validation @ios
    Scenario: Known defects - iOS dogs under 18 months only offer "Less than 1 year"
      Given user is logged in with the profile account and on Pets with 3 dogs
      Then with one dog under 18 months the youngest dog should only offer "Less than 1 year"
      And all dogs under 18 months should only offer "Less than 1 year" for the youngest and the oldest dog

    # iOS (run dm_ios_pt1, 12/12/2026): an empty number of dogs hides the follow-up questions and disables Next; Android keeps
    # them and Next enabled.
    @ignore @functional @ios
    Scenario: Known defects - iOS keeps the follow-up questions and Next enabled for an empty number of dogs
      Given user is logged in with the profile account and on Pets
      Then an empty number of dogs should keep the follow-up questions and Next enabled
