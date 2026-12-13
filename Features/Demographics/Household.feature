# My Profile > Household: who lives with the user. A question-by-question survey ("Question N out of M") with Back and
# Next, Done on the last question and "Household completed" at the end. The number of questions changes with the
# answers: living alone or not sharing the household ends the survey at once, no children skips the children page, and a
# new main shopper for groceries adds the ethnicity question. "Person 1: You" comes from Your details and cannot be edited.
#
# Accounts: [profile account] = the My Profile test account of the run target (see MyProfile.feature). Every change is
# put back at the end of the scenario. Birth years are worked out from today's date when the scenario runs.
# Android and iOS were built separately: where their texts differ, the tables show both. Messages are matched without a
# trailing full stop (iOS ends them with one). Where iOS shows no message it only keeps Next disabled.
# "Person 1: You" is written "Person 1- You" on iOS.
# Checks inside a scenario do not stop it: its last step reports every failed check.

@my_profile @household
Feature: My Profile - Household

  @household_questions
  Rule: Household questions - Every question, its options and the saved answers

    @ui @functional
    Scenario: Household - Every question shows its options and the saved answers
      Given user is logged in with the profile account and on Household
      Then question 1 should ask "What type of household do you live in?" with its explanation and these options
        | Option                                                              |
        | Share household with a partner or family members                    |
        | Share household with others who are not a partner or family members |
        | Share household with a mix of family and non-family members         |
        | I live with others but do not share household                       |
        | I live alone                                                        |
      And question 2 should ask for the household size with the saved number
      And Next should ask to confirm the household size with Yes and No
        | Android                                                                       | iOS                                                                         |
        | You have N people in your household (including yourself), is that correct?   | You have N people in your household (including yourself). Is this correct?  |
      And question 3 should ask how many people are 16 or older and how many are under 16 with the saved numbers
      And question 4 should show the info text and one card per person aged 16 or older with the saved answers
      And "Person 1: You" should show the user's name, gender and birth year and month without letting the user edit them
      And the children question should show one card per child with the saved answers
      And the main shopper question should offer the adults in the order of question 4 and no children
      And the question counter should match every page

    @functional
    Scenario: Household - Changes are saved and kept after relaunch and a new login
      Given user is logged in with the profile account and on Household
      When user renames an adult, changes a child's birth month and picks the same main shopper
      And user taps Done on Household
      Then "Household completed" should be shown and Continue should return to My Profile
      And Household should show the changed answers
      When app is relaunched and user opens Household
      Then Household should show the changed answers
      When user signs out, logs in again and opens Household
      Then Household should show the changed answers

  @household_size
  Rule: Household size - Size and age groups must add up

    @negative @validation
    Scenario: Household - Household size accepts only whole numbers from 2 to 20 and must be confirmed
      Given user is logged in with the profile account and on Household question 2
      Then household size should keep only digits when typing "abc", "-1" and "2.5"
      And household size should give these results
        | Size  | Result                                      |
        | empty | Next disabled                               |
        | 0     | "Please enter a number between 2 and 20"    |
        | 1     | "Please enter a number between 2 and 20"    |
        | 2     | accepted                                    |
        | 20    | accepted                                    |
        | 21    | "Please enter a number between 2 and 20"    |
      When user taps Next and answers No to the size question
      Then Household should stay on question 2
      When user taps Next and answers Yes to the size question
      Then Household should show question 3

    @negative @validation
    Scenario: Household - Adults and children must add up to the household size with at most 10 in each group
      Given user is logged in with the profile account and on Household question 3
      Then typing the number of adults should fill in the number of children with the rest of the household
      # Typing a number up to the household size fills in the other field, so only a number above the size can leave
      # the two numbers not adding up (e.g. 2 adults and 2 children in a household of 3 cannot be entered).
      And numbers that do not add up should show "The total number of people does not match the total in the household you mentioned in the previous screen (N)! Please check your answer." and keep Next disabled
        | Adults              | Children            | iOS message                             |
        | household size + 1  | 0                   |                                         |
        | 0                   | household size + 1  | Please enter a number between 1 and 10  |
      And these numbers should keep Next disabled with their message
        | Adults | Children | Android message               | iOS message                         |
        | 11     | 0        | Maximum 10 allowed per field  | Please enter a number between 1 and 10 |
        | 0      | all      | no message                    | Please enter a number between 1 and 10 |
      And 0 children should leave out the children page and make the survey one question shorter
      And changing the household size should keep Next disabled until both numbers add up to the new size

  @household_people
  Rule: Household people - Adults and children need valid details

    @negative @validation
    Scenario: Household - Adults must be 16 or older and every detail of a person is required
      Given user is logged in with the profile account and on Household question 4
      Then the info button should explain why the details are asked and OK should close it
      And an adult without a name, gender, birth year or birth month should keep Next disabled
      And an adult's gender should offer "Male", "Female", "Non binary" and "Prefer not to say"
      And an adult's birth year and month should give these results
        | Answer                    | Android result                                | iOS result    |
        | year: turns 16 this year  | accepted                                      | accepted      |
        | year: turns 15 this year  | Adult age must be 16 years of age or older.   | Next disabled |
        | year: next year           | Enter a valid year (1900-<this year>)         | Next disabled |
        | year: 19                  | Enter a valid year (1900-<this year>)         | Next disabled |
        | month: 0                  | Enter 1-12                                    | Next disabled |
        | month: 13                 | Enter 1-12                                    | Next disabled |
        | month: 1                  | accepted                                      | accepted      |
        | month: 12                 | accepted                                      | accepted      |
      And collapsing a person card should keep its answers and its missing answers should still keep Next disabled

    @negative @validation
    Scenario: Household - Children must be under 16 and every detail of a child is required
      Given user is logged in with the profile account and on the Household children question
      Then a child without a name, gender, birth year or birth month should keep Next disabled
      And a child's birth year should give these results
        | Birth year          | Android result                                    | iOS result    |
        | this year           | accepted                                          | accepted      |
        | turns 15 this year  | accepted                                          | accepted      |
        | turns 16 this year  | Child age must be younger than 16 years of age.   | Next disabled |
        | next year           | Enter a valid year (1900-<this year>)             | Next disabled |

  @household_members
  Rule: Household members - Adding and removing people

    @functional
    Scenario: Household - Adding a person adds an empty card and the new adult can be picked as main shopper and chief income earner
      Given user is logged in with the profile account and on Household
      When user raises the household size and the number of adults by one
      Then question 4 should show a new empty person card and Next should stay disabled until it is filled in
      When user fills in the new adult
      Then the main shopper question should offer the new adult
      When user saves Household
      Then Employment should still be marked "Completed" and offer the new adult as chief income earner

    @functional
    Scenario: Household - Removing a person needs the right number of people marked for deletion
      Given user is logged in with the profile account and on Household
      When user lowers the household size and the number of adults by one
      Then every removable person card should show a delete button and Next should be disabled
      When user marks an adult for deletion
      Then the card should say the member will be removed and Next should be enabled
        | Android                                          | iOS                                               |
        | This member will be deleted from your household  | This member will be removed from your household.  |
      When user taps the delete button of the marked adult again
      Then no adult should be marked and Next should be disabled
      When user marks an adult for deletion and saves Household
      Then Household should no longer show that adult
      And the main shopper question and the Employment chief income earner question should no longer offer that adult

    @functional
    Scenario: Household - Removing and adding children works the same way and a new child is listed with the saved children
      Given user is logged in with the profile account and on Household
      When user raises the household size and the number of children by one
      Then the children question should show a new empty child card next to the saved children
      When user fills in the new child and saves Household
      Then the children question should list the saved children and the new child
      When user lowers the household size and the number of children by one
      Then every child card should show a delete button and Next should be disabled until one child is marked
      # iOS hides the other delete buttons once a child is marked: see the known defects below.
      When user marks one child and then another child for deletion on Android
      Then only the last marked child should stay marked on Android
      When user marks the new child for deletion and saves Household
      Then Household should show the saved children again

  @household_main_shopper
  Rule: Household main shopper - Changing the main shopper asks for their ethnicity

    @functional
    Scenario: Household - Keeping the same main shopper does not ask for the ethnicity again
      Given user is logged in with the profile account and on the Household main shopper question
      Then the main shopper question should be the last question and show Done
      When user taps Done on Household
      Then "Household completed" should be shown without the ethnicity question

    @functional
    Scenario: Household - A new main shopper must give an ethnicity and going back to the saved one removes the question
      Given user is logged in with the profile account and on the Household main shopper question
      When user picks another adult as main shopper
      Then the counter should show one more question and the button should change to Next
      When user taps Next on Household
      Then the ethnicity question should be empty with its sensitive information note and Done disabled
      And the ethnicity groups and their backgrounds should be
        | Group                        | Backgrounds                                                                                |
        | White                        | British, Irish, Any other white background                                                 |
        | Asian or Asian British       | Indian, Pakistani, Bangladeshi, Any other Asian background                                 |
        | Mixed                        | White and Black Caribbean, White and Black African, White and Asian, Any other mixed background |
        | Black or Black British       | Caribbean, African, Any other Black background                                             |
        | Chinese                      |                                                                                            |
        | Other ethnic groups          |                                                                                            |
        | I would prefer not to answer |                                                                                            |
      And a group with backgrounds should keep Done disabled until a background is picked
      And picking another group should clear the background
      When user goes back and picks the saved main shopper again
      Then the ethnicity question should be removed and the main shopper question should show Done
      When user picks another adult as main shopper, gives an ethnicity and saves Household
      Then reopening Household should not ask for the ethnicity again

    @functional
    Scenario: Household - Removing the main shopper makes the user the main shopper and asks for the ethnicity again
      Given user is logged in with the profile account and another adult is the main shopper
      When user removes that adult from Household
      Then the main shopper question should pick the user as main shopper and show one more question
      # iOS shows the removed adult's ethnicity: see the known defects below.
      And the ethnicity question should be empty on Android and must be answered to save Household

  @household_single
  Rule: Household single person - Living alone or not sharing ends the survey at once

    @functional
    Scenario Outline: Household - "<Answer>" saves Household at once and removes the other people
      Given user is logged in with the profile account and on Household
      When user picks "<Answer>"
      Then question 1 should show "Question 1 out of 1" with Done
      When user taps Done on Household
      Then "Household completed" should be shown
      And Employment should no longer ask for the chief income earner
      When user picks "Share household with a partner or family members" again
      # iOS fills in the size and age groups of the single household: see the known defects below.
      Then household size, age groups, people and children should all be empty, on iOS only people and children

      Examples:
        | Answer                                         |
        | I live alone                                   |
        | I live with others but do not share household  |

  @household_navigation
  Rule: Household navigation - Back keeps the answers and leaving asks first

    @functional
    Scenario: Household - Back keeps the answers and leaving with changes asks first
      Given user is logged in with the profile account and on Household
      Then Back on question 1 without changes should return to My Profile
      When user changes the household type
      Then Back on question 1 should ask "Leave this survey?"
      When user goes to question 3 and back to question 2 with Back
      Then question 2 should still show its answer
      And the top back arrow on question 3 should ask "Leave this survey?"
      When user confirms with Leave
      Then reopening Household should show the saved answers

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # Your details refuses dates of birth more than 100 years ago; Household accepts any adult birth year from 1900.
    @ignore @negative @validation
    Scenario: Known defects - An adult's birth year follows the same 100-year limit as Your details
      Given user is logged in with the profile account and on Household question 4
      Then an adult's birth year 1900 should be refused

    @ignore @negative @validation
    Scenario: Known defects - A person's name refuses digits, symbols and names longer than 50 letters
      Given user is logged in with the profile account and on Household question 4
      Then a person's name should refuse "@@", "D4d" and 51 letters

    # iOS (run dm_ios_hh1, 12/12/2026): after saving "I live alone" (or not sharing) and picking "Share household with a
    # partner or family members" again, the household size shows 1 and question 3 shows 1 adult and 0 children; Android
    # shows them empty.
    @ignore @functional @ios
    Scenario: Known defects - iOS shows an empty household size and age groups after a single household
      Given user is logged in with the profile account and on Household
      When user picks "I live alone"
      And user taps Done on Household
      Then "Household completed" should be shown
      When user picks "Share household with a partner or family members" again
      Then household size, age groups, people and children should all be empty

    # iOS (run dm_ios_hh1, 12/12/2026): when the main shopper is removed and the user becomes the main shopper, the
    # ethnicity question shows the removed adult's ethnicity ("Chinese") with Done enabled; Android shows it empty.
    @ignore @functional @ios
    Scenario: Known defects - iOS asks the new main shopper's ethnicity empty after the main shopper is removed
      Given user is logged in with the profile account and another adult is the main shopper
      When user removes that adult from Household
      Then the ethnicity question should be empty and must be answered to save Household

    # iOS (run dm_ios_hh2, 12/12/2026): once as many children are marked as the household lost, the other child cards show
    # no delete button, so the mark cannot be moved to another child without unmarking first; Android moves it.
    @ignore @functional @ios
    Scenario: Known defects - iOS moves the deletion mark to the last child tapped
      Given user is logged in with the profile account and on Household
      When user raises the household size and the number of children by one
      And user fills in the new child and saves Household
      And user lowers the household size and the number of children by one
      And user marks one child and then another child for deletion
      Then only the last marked child should stay marked
