@login
Feature: Login screen

  # Checks inside a scenario do not stop it: its last step reports every failed check.

  @ui @smoke @validation @resilience
  Scenario: Login - Screen content and on-device validation, also after background, resume and rotation
    Given user is on login screen
    Then email field should keep a valid email and an invalid email should block login
    And password should be masked and the visibility toggle should show and hide it
    And login should be blocked while email or password is empty
    And login screen should display expected UI content
    When app is sent to background
    And app is brought to foreground
    Then login screen should be displayed with its content
    When device orientation is changed
    Then login screen should be displayed with its content in landscape and back in portrait

  @smoke @critical @validation @functional
  Scenario: Login - Wrong password and unregistered email are rejected and valid credentials log in and out
    Given user is on login screen
    When user logs in with a wrong password and with an unregistered email
    Then each login should be rejected with the invalid credentials alert
    When user logs in with valid credentials
    Then home screen should be displayed
    When user logs out from home menu
    Then login screen should be displayed after logout

  @functional
  Scenario: Login - Forgot password, Sign up, Facebook and Android back leave the login screen and return to it
    Given user is on login screen
    Then forgot password link should open the forgot password screen and its back button should return to login
    And sign up link should leave the login screen for sign up and the user should get back to login
    And Facebook login should open and cancelling it should return to login
    And Android back should open the welcome screen and login as existing user should return to login
