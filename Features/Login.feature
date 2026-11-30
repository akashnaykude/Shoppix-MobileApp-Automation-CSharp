@login
Feature: Login screen

  # ---------- UI content (consolidated) ----------
  @ui @smoke
  Scenario: Login screen displays all expected UI content
    Given user is on login screen
    Then login screen should display expected UI content

  # ---------- Field behaviour ----------
  @validation
  Scenario: Email field handles valid and invalid input
    Given user is on login screen
    When user enters valid email address
    Then email input should show entered value
    When user enters invalid email address
    Then email format validation message should be displayed

  @validation
  Scenario: Password field masking and visibility toggle work correctly
    Given user is on login screen
    Then password should be hidden by default
    When user enters dummy password for visibility check
    Then password input should show masked value
    When user taps password visibility toggle icon
    Then password should be visible
    When user taps password visibility toggle icon again
    Then password should be hidden

  @validation
  Scenario: Login button enables only with valid email and password
    Given user is on login screen
    Then login button should be disabled
    When user enters valid email address
    And user leaves password field empty
    Then login button should be disabled
    When user leaves email field empty
    And user enters valid password
    Then login button should be disabled
    When user enters valid email address
    Then login button should be enabled

  # ---------- Successful login (business critical) ----------
  @smoke @critical @functional
  Scenario: User can login with valid credentials
    Given user is on login screen
    When user enters valid email address
    And user enters valid password
    And user taps login button
    Then user should be logged in successfully
    When user logs out from home menu
    Then user should be on login screen

  # ---------- Failed login (distinct validations kept separate) ----------
  @validation
  Scenario: Login fails with incorrect password
    Given user is on login screen
    When user enters valid email address
    And user enters invalid password
    And user taps login button
    Then invalid credentials message should be displayed

  @validation
  Scenario: Login fails with unregistered email
    Given user is on login screen
    When user enters unregistered email address
    And user enters valid password
    And user taps login button
    Then invalid credentials message should be displayed

  @validation
  Scenario: Login fails when email format is invalid and password is entered
    Given user is on login screen
    When user enters invalid email address
    And user enters valid password
    And user taps login button
    Then email format validation message should be displayed

  @validation
  Scenario: Login fails when email field is empty and password is entered
    Given user is on login screen
    When user leaves email field empty
    And user enters valid password
    And user taps login button
    Then email required validation message should be displayed

  @validation
  Scenario: Login fails when password field is empty and email is entered
    Given user is on login screen
    When user enters valid email address
    And user leaves password field empty
    And user taps login button
    Then password required validation message should be displayed

  # ---------- Navigation ----------
  @functional
  Scenario: Forgot password link opens forgot password screen
    Given user is on login screen
    When user taps forgot password link
    Then forgot password screen should be displayed
    When user presses Android back
    Then login screen should be displayed

  @functional
  Scenario: User can open and cancel Facebook login flow
    Given user is on login screen
    When user taps Facebook login button
    Then Facebook auth flow should be displayed
    When user cancels Facebook login
    Then login screen should be displayed

  @functional
  Scenario: Sign up link opens registration screen
    Given user is on login screen
    When user taps sign up link
    Then sign up screen should be displayed
    When user presses Android back
    Then login screen should be displayed quickly

  # ---------- Resilience ----------
  @resilience
  Scenario: Login screen remains stable after background, resume and orientation change
    Given user is on login screen
    When app is sent to background
    And app is brought to foreground
    Then login screen should be displayed
    When device orientation is changed
    Then login screen should be displayed correctly

  @android @resilience
  Scenario: Login screen back press behavior is handled correctly
    Given user is on login screen
    When user presses Android back
    Then user should be navigated as per expected back behavior

  # ---------- Accessibility ----------
  @accessibility
  Scenario: Login screen elements are accessible
    Given user is on login screen
    Then all visible elements should have accessibility labels
