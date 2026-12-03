@forgotpassword
Feature: Forgot password screen

  # ---------- UI content (consolidated) ----------
  @ui @smoke
  Scenario: Forgot password screen displays all expected UI content
    Given user is on forgot password screen
    Then forgot password screen should display expected UI content

  # ---------- Functional / validation ----------
  # Platform behaviour differs by design: Android keeps Send disabled for an invalid email;
  # iOS enables Send and shows an error when it is tapped. Empty email: Send disabled on both.
  @validation
  Scenario: Invalid or empty email cannot request a password reset
    Given user is on forgot password screen
    When user enters an invalid email for reset
    Then invalid reset email should be rejected
    When user leaves reset email field empty
    Then user cant tap forgot password Send button

  @functional
  Scenario: Email field accepts a valid email on reset screen
    Given user is on forgot password screen
    When user enters a valid registered email for reset
    Then forgot password email input should show entered value
    And Send button should get enabled

  @functional
  Scenario: Reset with unregistered email is handled gracefully
    Given user is on forgot password screen
    When user enters an unregistered email for reset
    And user taps forgot password Send button
    Then unregistered reset email behavior should be handled

  @critical @slow_backend
  Scenario: User can reset password via emailed temporary password
    Given user is on forgot password screen
    When user enters a registered email for reset
    And user taps forgot password Send button
    Then reset link confirmation message should be displayed
    When user retrieves the temporary password from email
    And user logs in with the temporary password
    Then user should be logged in successfully
    When user logs out from home menu
    Then user should be on login screen

  # ---------- Navigation ----------
  @functional
  Scenario: User can go back from forgot password screen to login
    Given user is on forgot password screen
    When user taps forgot password back button
    Then login screen should be displayed

  @android @functional
  Scenario: Android back from forgot password returns to login
    Given user is on forgot password screen
    When user presses Android back
    Then login screen should be displayed
