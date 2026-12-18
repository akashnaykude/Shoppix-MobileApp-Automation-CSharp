@registration
Feature: Registration screen

  # Checks inside a scenario do not stop it: its last step reports every failed check.

  # One real registration (stage limits are waited out); the account is deleted after the scenario. It runs first
  # (scenarios run alphabetically), before the already registered check also arms the stage registration limit.
  # Known defect (15/12/2026, user-confirmed; runs and_auth5, and_reg_wl1, ios_auth5c): stage refuses this password
  # (passed 05-07/12). Android 14.0.0: "Oops | Invalid registration"; iOS 13.1.0: "Sorry | Something went wrong, please try
  # again later". No on-form validation message. Remove @ignore once fixed and run it on every target.
  @ignore @critical @functional
  Scenario: Account registered with a special character and spaces password can log in again
    When user registers a new account with password "{space}Reg Pass1*~{space}"
    Then the new account should reach the home screen
    When user signs out and logs in with the registered password
    Then user should be logged in on the home screen with the registered password

  @ui @smoke @functional @resilience
  Scenario: Registration - Screen content, fields, links, Facebook, background, resume, rotation and back
    Given user is on registration screen
    Then registration screen should display expected UI content
    And email and referral code fields should keep the typed values
    And create and confirm password should be masked and their toggles should show and hide them
    And age checkbox should be selected and deselected
    And terms and privacy policy links should open their screens and back should return to registration
    And Facebook registration should open and cancelling it should return to registration
    When app is sent to background
    And app is brought to foreground
    Then registration screen should be displayed with its content
    When device orientation is changed
    Then registration screen should be displayed with its content in landscape and back in portrait
    And back button and Android back should leave registration

  # The age checkbox stays unticked: only the on-device validation runs, nothing is sent. Messages: email_required,
  # email_format, password_rule, mismatch, age; a message that is not expected must not be shown (both email messages
  # share one copy on iOS, so they are checked as one). {unique_email} = a new address, {space} = a space.
  @validation @critical
  Scenario: Registration - On-device validation of every field, every password rule and an already registered email
    Given user is on registration screen
    When user submits each form without the age confirmation
      | case                   | email          | create password | confirm password | expected messages                |
      | all fields empty       |                |                 |                  | email_required, password_rule, age |
      | invalid email and weak | invalid-email  | weak            | weak             | email_format, password_rule, age |
      | passwords differ       | {unique_email} | Valid*Pass1     | Mismatch*Pass2   | mismatch, age                    |
      | all valid              | {unique_email} | Valid*Pass1     | Valid*Pass1      | age                              |
    Then each form should show exactly the expected validation messages
    When user checks each create password without submitting
      | case                       | password                  | expected |
      | shorter than 8 characters  | Ab1*xyz                   | rejected |
      | no upper case              | abcd123*                  | rejected |
      | no lower case              | ABCD123*                  | rejected |
      | no number                  | Abcdefg*                  | rejected |
      | no special character       | Abcdefg1                  | rejected |
      | contains email local part  | {email_local_part}A1*     | rejected |
      | contains full email        | {email}A1                 | rejected |
      | asterisk                   | Star*Pass1                | accepted |
      | symbols = \\ ; " < > /     | Aa1=\\;"<>/               | accepted |
      | symbols ! @ # $ % ^ & ( )  | Aa1!@#$%^&()_+-           | accepted |
      | symbols . , ? ~ [ ] { } \| | Aa1.,?~[]{}\|:'`          | accepted |
      | spaces inside              | Space Pass 1*             | accepted |
      | leading/trailing spaces    | {space}Edge Pass1*{space} | accepted |
    Then each create password should get the expected validation result
    And an already registered email should get the already registered alert and stay on registration
