@forgotpassword
Feature: Forgot password screen

  # Checks inside a scenario do not stop it: its last step reports every failed check.
  # Platform behaviour differs by design: Android keeps Send disabled for an invalid email; iOS enables Send and shows
  # an error when it is tapped. Empty email: Send disabled on both.

  @ui @smoke @validation @functional
  Scenario: Forgot password - Screen content, email validation, back navigation and an unregistered email
    Given user is on forgot password screen
    Then forgot password screen should display expected UI content
    And an invalid or empty email should not request a password reset
    And a registered email should be kept and enable Send
    And back button and Android back should return to login
    And an unregistered email should get the generic confirmation and Go to Login should open login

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
