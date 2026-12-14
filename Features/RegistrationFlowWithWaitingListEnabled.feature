@waitlist_registration
Feature: Registration flow with waiting list enabled

  # The waiting list is turned ON in Manage Shoppix before this feature and OFF again after it (WaitingListHooks).
  # Checks inside the first two scenarios do not stop them: their last step reports every failed check.

  # Fresh (cold relaunch) form: the app keeps entered values and the selected age when the form is reopened.
  @ui @smoke @validation @functional @resilience
  Scenario: Waiting list - Screen content, fields, age options, consent, background, resume and rotation
    Given user freshly reopens waiting list registration screen
    Then waiting list registration screen should display expected UI content
    When user enters valid email address
    Then email input should show entered value
    When user enters email address with leading and trailing spaces
    Then email input should trim spaces correctly
    When user enters postcode
    Then postcode input should show entered value
    And postcode should be accepted without validation error
    When user enters postcode with leading and trailing spaces
    Then postcode input should trim spaces correctly
    When user enters referral code
    Then referral code input should show entered value
    When user leaves referral code empty
    Then referral code field should remain optional
    When user taps consent checkbox
    Then consent checkbox should be selected
    When user taps consent checkbox again
    Then consent checkbox should be deselected
    When user taps age range dropdown
    Then age range options should be displayed
    And all age range options should be visible
    And each age range option should be selectable
    When app is sent to background
    And app is brought to foreground
    Then waiting list registration screen should be displayed
    When device orientation is changed
    Then waiting list registration screen should be displayed correctly

  # Continue stays enabled and validates on tap. A fresh screen is needed: the app keeps a selected age across back.
  @validation
  Scenario: Waiting list - Continue validates required fields, email and postcode formats and consent
    Given user freshly reopens waiting list registration screen
    When user taps continue button
    Then required field validation messages should be displayed
    When user enters invalid email address
    And user tries to continue
    Then email format validation message should be displayed
    When user enters postcode value "12345"
    And user tries to continue
    Then valid postcode validation message should be displayed
    When user enters postcode value "QW"
    And user tries to continue
    Then valid postcode validation message should be displayed
    When user enters valid email address
    And user enters valid UK postcode
    And user selects an age range option
    And user taps continue button
    Then consent validation message should be displayed

  @critical @functional
  Scenario: User can submit valid waiting list registration successfully
    Given user is on waiting list registration screen
    When user enters valid email address
    And user enters valid UK postcode
    And user selects an age range option
    And user taps consent checkbox
    And user taps continue button
    Then success alert should be displayed
    And success alert message should be shown
    And Done button should be visible on success alert
    When user taps Done button
    Then user should be redirected to welcome screen

  @slow_backend
  Scenario: Duplicate waitlist email shows one alert that can be dismissed, also when Continue is tapped twice
    Given user is on waiting list registration screen
    When user submits a valid form using an email already on the waitlist
    Then duplicate waitlist alert should be displayed
    Then alert message should be "This email address is already on the waitlist."
    And OK button should be visible on alert
    When user taps OK button
    Then alert should be dismissed
    And user should remain on waiting list registration screen
    When user submits a valid form using an email already on the waitlist tapping continue twice quickly
    Then only one duplicate waitlist alert should be displayed
