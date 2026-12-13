# My Profile > Employment: the household's chief income earner and their work. A question-by-question survey
# ("Question N out of M") with Back and Next, Done on the last question and "Employment completed" at the end.
# The chief income earner question is only asked when Household has two or more adults; its options are the adults of
# Household. The employment status decides how many questions follow. The answers belong to the chosen chief income earner.
#
# Accounts: [profile account] = the My Profile test account of the run target (see MyProfile.feature), whose household has
# two or more adults. Every change is put back at the end of the scenario.
# Question and option texts are matched whatever apostrophe (' or ’) and dash the app uses, and without a trailing full stop.
# iOS offers suggestions while typing the occupation and company type; a typed answer is accepted too.
# iOS keeps the question counter at "out of 11" for the shorter surveys: the number of questions is checked by the
# question that shows Done.
# Checks inside a scenario do not stop it: its last step reports every failed check.

@my_profile @employment
Feature: My Profile - Employment

  @employment_questions
  Rule: Employment questions - Every question and its options for an employed chief income earner

    @ui @functional
    Scenario: Employment - An employed chief income earner is asked all 11 questions with these options
      Given user is logged in with the profile account and on Employment
      When user answers Employment as an employed chief income earner
      Then Employment should ask these questions in order
        | Question                                                                            | Answer type  |
        | Who is the chief income earner in your household?                                   | adults       |
        | What is your combined household income per annum?                                   | one option   |
        | What is the Highest Earner's employment status?                                     | one option   |
        | Is the Highest Earner currently working, or have they worked in the last 6 months?  | Yes or No    |
        | Is the Highest Earner on state benefits or state pension only?                      | Yes or No    |
        | What is the Highest Earner's most recent or current occupation?                     | text         |
        | What type of company does the Highest Earner work for?                              | text         |
        | Is the Highest Earner's job manual or non-manual?                                   | one option   |
        | Does the Highest Earner have any qualifications?                                    | text         |
        | What is the size of the workforce at the Highest Earner's place of work?            | one option   |
        | How many staff is the Highest Earner responsible for?                               | one option   |
      And income should offer "£0 - £9,999" up to "£70,000+" and "Prefer not to say"
      And employment status should offer three "Employed" options, "Full time education", "Retired" and two "Not working" options
      And the other questions should offer their options
        | Question         | Options                                                  |
        | manual           | Manual, Non-manual                                       |
        | workforce        | 1 - 24, 25 - 199, 200 or more                            |
        | staff            | None, 1 - 4, 5 - 9, 10 - 24, 25 - 199, 200 or more       |
      When user taps Done on Employment
      Then "Employment completed" should be shown and Continue should return to My Profile

    @functional
    Scenario: Employment - Changes are saved and kept after relaunch and a new login
      Given user is logged in with the profile account and on Employment
      When user changes the income and the occupation and taps Done
      Then "Employment completed" should be shown and Continue should return to My Profile
      And Employment should show the changed answers
      When app is relaunched and user opens Employment
      Then Employment should show the changed answers
      When user signs out, logs in again and opens Employment
      Then Employment should show the changed answers

  @employment_status
  Rule: Employment status - The employment status decides which questions follow

    # Checked without saving: the survey is left with Leave after each status.
    @functional
    Scenario: Employment - The employment status decides how many questions follow
      Given user is logged in with the profile account and on Employment
      Then each employment status should show Done on this question
        | Status                              | State benefits only | Done on   |
        | Employed - over 30 hours a week     |                     | 11        |
        | Employed - 8-29 hours a week        |                     | 11        |
        | Employed - under 8 hours a week     |                     | 11        |
        | Full time education                 |                     | 3         |
        | Not working - looking for work      |                     | 3         |
        | Not working - not looking for work  |                     | 3         |
        | Retired                             | Yes                 | 4         |
        | Retired                             | No                  | 10        |
      And reopening Employment should show the saved answers

    @functional
    Scenario: Employment - Answers of skipped questions come back when an employed status is picked again before saving
      Given user is logged in with the profile account and Employment is saved as employed
      When user picks "Full time education" and then an "Employed" status again without saving
      Then the questions after the employment status should still show their saved answers
      And answering No to working in the last 6 months or to state benefits should not change the number of questions

  @employment_text
  Rule: Employment text answers - Occupation, company type and qualification need at least 2 characters

    @negative @validation
    Scenario: Employment - Occupation, company type and qualification need at least 2 characters
      Given user is logged in with the profile account and Employment is saved as employed
      # iOS uses a search field with suggestions for these questions: its placeholder is "Search".
      Then each text question should keep Next disabled when empty, refuse 1 character with "Please enter at least 2 characters" and accept 2 characters
        | Question                                                         | Android placeholder         | iOS placeholder |
        | What is the Highest Earner's most recent or current occupation?  | Enter occupation...         | Search          |
        | What type of company does the Highest Earner work for?           | Enter company type...       | Search          |
        | Does the Highest Earner have any qualifications?                 | Enter your qualification... | Search          |

  @employment_chief_earner
  Rule: Employment chief income earner - Depends on the adults of Household

    @functional
    Scenario: Employment - The chief income earner can be any adult of Household and changing it starts the answers again
      Given user is logged in with the profile account and on Employment
      Then the chief income earner question should offer the adults of Household in the same order
      When user picks another adult as chief income earner
      Then the questions after it should be empty
      When user picks the saved chief income earner again
      Then the questions after it should show their saved answers
      When user picks another adult as chief income earner, answers every question and saves Employment
      And user picks the first chief income earner again
      Then the questions after it should be empty

    @functional
    Scenario: Employment - Household changes that keep the chief income earner keep Employment completed
      Given user is logged in with the profile account and on My Profile
      When user adds an adult to Household
      Then Employment should still be marked "Completed"
      And the chief income earner question should offer the new adult and keep the saved chief income earner
      When user removes an adult who is not the chief income earner from Household
      Then Employment should still be marked "Completed"

  @employment_navigation
  Rule: Employment navigation - Back keeps the answers and leaving asks first

    @functional
    Scenario: Employment - Back keeps the answers and leaving with changes asks first
      Given user is logged in with the profile account and on Employment
      Then the top back arrow without changes should return to My Profile without asking
      When user changes the income and goes to the next question
      And user goes back with Back
      Then the income question should still show the changed answer
      And the top back arrow should ask "Leave this survey?"
      When user confirms with Leave
      Then reopening Employment should show the saved answers

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # Android: the button turns into "Done" as soon as a chief income earner is picked, although more questions follow.
    # iOS shows Next.
    @ignore @ui @android
    Scenario: Known defects - The chief income earner question shows Next when more questions follow
      Given user is logged in with the profile account and on Employment
      When user picks a chief income earner
      Then the button should show Next

    @ignore @negative @validation
    Scenario: Known defects - Text answers refuse only spaces and very long text
      Given user is logged in with the profile account and on the Employment question "What is the Highest Earner's most recent or current occupation?"
      Then an answer of only spaces should be refused
      And an answer of 300 characters should be refused

    # Saving "Full time education" must clear the answers of the employed questions. Android (run 10/12/2026): in the same
    # app session the old answers (even unsaved changes) come back when an employed status is picked again.
    @ignore @functional
    Scenario: Known defects - Saving a shorter survey clears the answers of the employed questions
      Given user is logged in with the profile account and Employment is saved as employed
      When user saves Employment with "Full time education"
      And user picks an "Employed" status again
      Then the questions after the employment status should be empty
