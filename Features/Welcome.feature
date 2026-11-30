@welcome
Feature: Welcome screen

  # ---------- UI content (consolidated) ----------
  @ui @smoke
  Scenario: Welcome screen displays all expected UI content
    Given user is on welcome screen
    Then welcome screen loads with expected UI content

  # ---------- Navigation ----------
  @functional
  Scenario: Existing user can navigate from welcome to login
    Given user is on welcome screen
    When user taps Login as existing User
    Then login screen should be displayed
    When user presses Android back from login screen

  @functional
  Scenario: Double tap on existing user CTA still opens login
    Given user is on welcome screen
    When user taps Login as existing User twice quickly
    Then login screen should be displayed
    When user presses Android back from login screen

  @android @functional
  Scenario: Back from login returns user to welcome
    Given user is on welcome screen
    When user taps Login as existing User
    Then login screen should be displayed
    When user presses Android back from login screen
    Then welcome screen should be displayed again

  # ---------- Registration entry points (open + cancel) ----------
  @functional
  Scenario: User can open and cancel Facebook registration flow
    Given user is on welcome screen
    When user taps Facebook registration icon
    Then Facebook login flow should be displayed
    When user cancels Facebook login
    Then user should return to welcome screen

  @functional
  Scenario: User can open and cancel email registration flow
    Given user is on welcome screen
    When user taps Email registration icon
    Then email registration flow should be displayed
    When user cancels email registration
    Then user should return to welcome screen

  # ---------- Resilience ----------
  @resilience
  Scenario: Welcome screen remains stable after background, resume and orientation change
    Given user is on welcome screen
    When app is sent to background
    And app is brought to foreground
    Then welcome screen should be displayed
    When device orientation is changed
    Then welcome screen should be displayed correctly

  @android @resilience
  Scenario: Welcome screen supports back press without crashing
    Given user is on welcome screen
    When user presses Android back
    Then app should handle back press gracefully
