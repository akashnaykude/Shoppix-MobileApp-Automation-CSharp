@welcome
Feature: Welcome screen

  # Checks inside a scenario do not stop it: its last step reports every failed check.

  @ui @smoke @functional @resilience
  Scenario: Welcome - Screen content, login as existing user and back, background, resume, rotation and Android back
    Given user is on welcome screen
    Then welcome screen should display expected UI content
    And login as existing user should open login and the user should get back to welcome
    And a quick double tap on login as existing user should open login only once
    When app is sent to background
    And app is brought to foreground
    Then welcome screen should be displayed with its content
    When device orientation is changed
    Then welcome screen should be displayed with its content in landscape and back in portrait
    And Android back on welcome should leave the app and reopening it should show welcome or login

  @functional
  Scenario: Welcome - Facebook and email registration open and can be cancelled back to welcome
    Given user is on welcome screen
    Then Facebook registration should open and cancelling it should return to welcome
    And email registration should open and its back button and Android back should return to welcome
