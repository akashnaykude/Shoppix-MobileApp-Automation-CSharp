# My Profile > Your details: name, gender, date of birth, phone numbers and address of the user. One form with Back and Done;
# a valid Done shows "Your details completed" and returns to My Profile. Name, gender and date of birth are also shown,
# read-only, as "Person 1: You" in Household.
#
# Accounts: [profile account] = the My Profile test account of the run target (see MyProfile.feature). Every change is
# put back at the end of the scenario. Dates of birth are worked out from today's date when the scenario runs.
# "Android back" is the phone back button: it is checked on Android only (iPhones have no back button).
# Android and iOS were built separately: where their messages differ, the tables show both. Messages are matched without
# a trailing full stop (iOS ends them with one). Android checks dates while typing; iOS only when Done is tapped.
# iOS: a valid postcode opens "Select your address"; the picked address fills Address Line 1 and Address Line 4.
# Checks inside a scenario do not stop it: its last step reports every failed check.

@my_profile @your_details
Feature: My Profile - Your details

  @your_details_form
  Rule: Your details form - Fields, saved answers and saving

    @ui @functional
    Scenario: Your details - The form shows every field with the saved answers
      Given user is logged in with the profile account and on Your details
      Then Your details should show its fields in order with mandatory fields marked
        | Field                 | Mandatory |
        | First Name            | yes       |
        | Last Name             | yes       |
        | Gender                | yes       |
        | Date of Birth         | yes       |
        | Phone Number (Home)   | no        |
        | Phone Number (Mobile) | no        |
        | Postcode              | yes       |
        | Address Line 1        | yes       |
        | Address Line 2        | no        |
        | Address Line 3        | no        |
        | Address Line 4        | no        |
      And Your details should show the saved answers of the profile account
      And Gender should offer "Male", "Female", "Non Binary" and "Prefer not to say"
      And Date of Birth should be shown as DD/MM/YYYY

    @functional
    Scenario: Your details - Saving only the mandatory fields works and the optional fields can stay empty
      Given user is logged in with the profile account and on Your details
      When user fills only the mandatory fields and leaves the phone numbers and Address Lines 2 to 4 empty
      And user taps Done on Your details
      Then "Your details completed" should be shown and Continue should return to My Profile
      And Your details should show the new answers with the optional fields empty

    # Household shows name, gender and birth year and month of the user read-only and stays Completed.
    @functional
    Scenario: Your details - Changes are saved, kept after relaunch and a new login, and shown in Household
      Given user is logged in with the profile account and on Your details
      When user changes first name, gender and date of birth and taps Done
      Then "Your details completed" should be shown and Continue should return to My Profile
      And Your details should show the changed answers
      And Household should show the changed name, gender and birth year and month as "Person 1: You" without letting the user edit them
      And Household should still be marked "Completed"
      When app is relaunched and user opens Your details
      Then Your details should show the changed answers
      When user signs out, logs in again and opens Your details
      Then Your details should show the changed answers

  @your_details_validation
  Rule: Your details validation - Wrong or missing answers are never saved

    @negative @validation
    Scenario: Your details - Missing mandatory answers show a message or keep Done disabled and nothing is saved
      Given user is logged in with the profile account and on Your details
      Then emptying each mandatory field should give this result
        | Field          | Android result                                 | iOS result    |
        | First Name     | message "Please enter a valid first name"      | Done disabled |
        | Last Name      | message "Please enter a valid last name"       | Done disabled |
        | Date of Birth  | Done disabled                                  | Done disabled |
        | Postcode       | Done disabled                                  | Done disabled |
        | Address Line 1 | message "Please enter a valid address"         | Done disabled |
      And Address Line 1 with only spaces should keep Done disabled
      And reopening Your details should still show the saved answers

    @negative @validation
    Scenario: Your details - First and last name accept real names up to 50 letters and refuse anything else
      Given user is logged in with the profile account and on Your details
      Then first name and last name should accept these names
        | Name                     |
        | A                        |
        | O'Neil-Smith             |
        | 50 letters               |
      And first name and last name should refuse these names with these results
        | Name        | Android result                   | iOS result                                   |
        | 12345       | Please enter a valid <field>     | Please enter a valid <field>                 |
        | N@y         | Please enter a valid <field>     | Please enter a valid <field>                 |
        | only spaces | Please enter a valid <field>     | Done disabled                                |
        | 51 letters  | Please enter a valid <field>     | <Field> must be 50 characters or fewer       |

    @negative @validation
    Scenario: Your details - Date of birth accepts only real dates of users from 18 to 100 years old
      Given user is logged in with the profile account and on Your details
      # iOS accepts a 101st birthday today: see the known defect below.
      Then date of birth should give these results and an invalid date should never be saved
        | Date of birth                 | Android result                     | iOS result                               |
        | 18th birthday is today        | accepted                           | accepted                                 |
        | 18th birthday is tomorrow     | You must be at least 18 years old  | You must be 18 or older to use Shoppix   |
        | 101st birthday in three weeks | accepted                           | accepted                                 |
        | 101st birthday is today       | Please enter a valid date of birth | not checked                              |
        | a year in the future          | Please enter a valid year          | Done disabled                            |
        | year 1899                     | Please enter a valid year          | Done disabled                            |
        | day 00                        | Day must be between 01 and 31      | Done disabled                            |
        | month 00                      | Month must be between 01 and 12    | Done disabled                            |
        | 29/02/2000                    | accepted                           | accepted                                 |
        | 29/02/2001                    | February doesn't have 29 days      | Done disabled                            |
        | 31/02/2000                    | February doesn't have 31 days      | Done disabled                            |

    # Android takes up to 15 digits; iOS takes only 11 digits starting with 0. <phone> is "phone" for the home number
    # and "mobile" for the mobile number.
    @negative @validation
    Scenario: Your details - Phone numbers, postcode and address lines accept only valid values
      Given user is logged in with the profile account and on Your details
      Then both phone numbers should give these results
        | Number    | Android result                    | iOS result                          |
        | 123       | accepted                          | Please enter a valid <phone> number |
        | 11 digits | accepted                          | accepted                            |
        | 15 digits | accepted                          | Please enter a valid <phone> number |
        | 16 digits | Please enter a valid phone number | Please enter a valid <phone> number |
        | letters   | Please enter a valid phone number | Please enter a valid <phone> number |
        | "+"       | Please enter a valid phone number | Please enter a valid <phone> number |
        | "-"       | Please enter a valid phone number | Please enter a valid <phone> number |
      # iOS keeps a lower case postcode as typed: see the known defect below.
      And postcode should accept UK postcodes with and without a space and change lower case letters to capitals on Android
      And on iOS a valid postcode should list its addresses and the picked address should fill Address Lines 1 and 4
      And postcode should refuse "12345", "ABC", "E1@6AN" and "SW1A1AAX" with "Please enter a valid UK postcode"
      # iOS checks the length on Done; for Address Line 2 it shows its general app error alert (accepted, not a defect).
      And Address Lines 1 and 2 should accept 100 characters and refuse 101 with these results
        | Field          | Android result               | iOS result                                     |
        | Address Line 1 | Please enter a valid address | Address line 1 must be 100 characters or fewer |
        | Address Line 2 | Please enter a valid address | app error                                      |

  @your_details_leave
  Rule: Your details leave - Unsaved changes are only lost after the user confirms

    @functional
    Scenario: Your details - Leaving with unsaved changes asks first, and Continue or Leave work as expected
      Given user is logged in with the profile account and on Your details
      When user changes the last name without saving
      Then top back arrow, bottom Back and Android back should each ask "Leave this survey?"
      When user taps Continue on the leave question
      Then Your details should still show the unsaved change
      When user leaves Your details and confirms with Leave
      Then reopening Your details should show the saved answers
      When user types a field back to its saved value
      Then leaving Your details should not ask anything

    @resilience @functional
    Scenario: Your details - An unsaved change survives background and resume but not closing the app
      Given user is logged in with the profile account and on Your details
      When user changes the last name without saving
      And app is sent to background
      And app is brought to foreground
      Then Your details should still show the unsaved change
      When app is relaunched and user opens Your details
      Then Your details should show the saved answers

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    @ignore @negative @validation
    Scenario: Known defects - First name refuses letters mixed with digits
      Given user is logged in with the profile account and on Your details
      Then first name "Ak1sh" should be refused with "Please enter a valid first name"

    @ignore @negative @validation
    Scenario: Known defects - Address Line 1 refuses an address made only of symbols
      Given user is logged in with the profile account and on Your details
      Then Address Line 1 "@@@" should be refused with "Please enter a valid address"

    @ignore @validation
    Scenario: Known defects - Phone numbers accept the +44 format and refuse numbers that are too short
      Given user is logged in with the profile account and on Your details
      Then both phone numbers should accept "+447700900123"
      And both phone numbers should refuse "123" as too short

    @ignore @ui
    Scenario: Known defects - Your details shows "Please select an option" for an empty gender
      Given user is logged in with a new account and on Your details
      Then empty Gender should show "Please select an option"

    # Android writes "Non Binary" in Your details and "Non binary" in Household (iOS writes "Non Binary" in both).
    @ignore @ui @android
    Scenario: Known defects - Android writes the gender options the same in Your details and Household
      Given user is logged in with the profile account and on Your details
      Then Gender options should be written the same as in Household

    # iOS saves a date of birth more than 100 years ago; Android refuses it. To be discussed with the developers.
    @ignore @validation @ios
    Scenario: Known defects - iOS refuses a date of birth more than 100 years ago
      Given user is logged in with the profile account and on Your details
      Then date of birth "101st birthday is today" should be refused on Done

    # iOS keeps "sw1a 1aa" as typed, also after picking an address; Android changes it to "SW1A 1AA".
    @ignore @ui @ios
    Scenario: Known defects - iOS changes a lower case postcode to capitals
      Given user is logged in with the profile account and on Your details
      Then postcode "sw1a 1aa" should be shown as "SW1A 1AA"
