@registration
Feature: Registration screen

  # ---------- UI content (consolidated) ----------
  @ui @smoke
  Scenario: Registration screen displays all expected UI content
    Given user is on registration screen
    Then registration screen should display expected UI content

  # ---------- Email ----------
  @validation
  Scenario: Email field handles valid and invalid input
    Given user is on registration screen
    When user enters valid email address
    Then email input should show entered value
    When user enters invalid email address
    Then email format validation message should be displayed

  @validation
  Scenario: Email field shows required validation when empty
    Given user is on registration screen
    When user leaves email field empty
    And user enters valid create password
    And user enters matching confirm password
    And user taps age confirmation checkbox
    And user taps continue button
    Then email required validation message should be displayed

  # ---------- Create password ----------
  @validation
  Scenario: Create password masking and visibility toggle work correctly
    Given user is on registration screen
    Then create password should be hidden by default
    When user enters create password
    Then create password input should show masked value
    When user taps create password visibility toggle icon
    Then create password should be visible
    When user taps create password visibility toggle icon again
    Then create password should be hidden

  @validation
  Scenario: Create password field rejects weak password
    Given user is on registration screen
    When user enters valid email address
    When user enters weak create password
    And user enters matching confirm password
    And user taps age confirmation checkbox
    And user taps continue button
    Then password strength validation message should be displayed

  @validation
  Scenario: Create password field shows required validation when empty
    Given user is on registration screen
    When user enters valid email address
    When user leaves create password field empty
    And user enters confirm password
    And user taps age confirmation checkbox
    And user taps continue button
    Then create password required validation message should be displayed

  # ---------- Confirm password ----------
  @validation
  Scenario: Confirm password masking and visibility toggle work correctly
    Given user is on registration screen
    Then confirm password should be hidden by default
    When user enters confirm password
    Then confirm password input should show masked value
    When user taps confirm password visibility toggle icon
    Then confirm password should be visible
    When user taps confirm password visibility toggle icon again
    Then confirm password should be hidden

  @validation
  Scenario: Confirm password matches create password successfully
    Given user is on registration screen
    When user enters create password
    And user enters matching confirm password
    Then passwords should match successfully

  @validation
  Scenario: Confirm password mismatch validation is shown
    Given user is on registration screen
    When user enters valid email address
    And user enters create password
    And user enters non matching confirm password
    And user taps age confirmation checkbox
    And user taps continue button
    Then password mismatch validation message should be displayed

  # ---------- New password rules ----------
  # The age checkbox stays unticked: only the on-device validation runs, no account is created. {space} = a space.
  @validation @critical
  Scenario: Create password rules are enforced and special character passwords are accepted
    Given user is on registration screen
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

  # One real registration (stage limits are waited out); the account is deleted after the scenario.
  @critical @functional
  Scenario: Account registered with a special character and spaces password can log in again
    When user registers a new account with password "{space}Reg Pass1*~{space}"
    Then the new account should reach the home screen
    When user signs out and logs in with the registered password
    Then user should be logged in on the home screen with the registered password

  # ---------- Referral & age ----------
  @functional
  Scenario: User can enter referral code
    Given user is on registration screen
    When user enters referral code
    Then referral code input should show entered value

  @functional
  Scenario: Age confirmation checkbox can be selected and deselected
    Given user is on registration screen
    When user taps age confirmation checkbox
    Then age confirmation checkbox should be selected
    When user taps age confirmation checkbox again
    Then age confirmation checkbox should be deselected

  # ---------- Terms & privacy ----------
  @functional
  Scenario: Terms and Conditions link opens correctly
    Given user is on registration screen
    When user taps terms and conditions link
    Then terms and conditions screen should be displayed

  @functional
  Scenario: Privacy Policy link opens correctly
    Given user is on registration screen
    When user taps privacy policy link
    Then privacy policy screen should be displayed

  # ---------- Registration submission (business critical) ----------
  @critical @functional
  Scenario: User can continue with valid registration data
    Given user is on registration screen
    When user enters valid email address
    And user enters valid create password
    And user enters matching confirm password
    And user taps age confirmation checkbox
    And user taps continue button
    Then user should proceed to next registration step

  @functional
  Scenario: Registration shows already registered email alert
    Given user is on registration screen
    When user enters already registered email address
    And user enters valid create password
    And user enters matching confirm password
    And user taps age confirmation checkbox
    And user taps continue button
    Then already registered alert should be displayed
    When user taps already registered alert OK button

  # ---------- Facebook ----------
  @functional
  Scenario: User can open and cancel Facebook registration flow
    Given user is on registration screen
    When user taps Facebook registration button
    Then Facebook auth flow should be displayed
    When user cancels Facebook registration
    Then registration screen should be displayed

  # ---------- Resilience ----------
  @resilience
  Scenario: Registration screen remains stable after background, resume and orientation change
    Given user is on registration screen
    When app is sent to background
    And app is brought to foreground
    Then registration screen should be displayed
    When device orientation is changed
    Then registration screen should be displayed correctly

  @android @resilience
  Scenario: Registration screen back press behavior is handled correctly
    Given user is on registration screen
    When user presses Android back
    Then user should be navigated as per expected back behavior

  # ---------- Accessibility & rendering ----------
  @accessibility
  Scenario: Registration screen elements are accessible
    Given user is on registration screen
    Then all visible elements should have accessibility labels

  @ui
  Scenario: Registration screen renders correctly across screen sizes
    Given user is on registration screen
    Then registration screen should render correctly on small screen device
    And registration screen should render correctly on large screen device
