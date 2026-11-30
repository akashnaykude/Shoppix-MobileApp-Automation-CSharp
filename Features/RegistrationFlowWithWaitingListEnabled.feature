@waitlist_registration
Feature: Registration flow with waiting list enabled

  # ---- UI content (consolidated) --------------------------------------
  @ui @smoke
  Scenario: Waiting list screen displays all expected UI content
    Given user is on waiting list registration screen
    Then waiting list registration screen should display expected UI content

  # ---- Email -----------------------------------------------------------
  @validation
  Scenario: Email field accepts valid input and trims spaces
    Given user is on waiting list registration screen
    When user enters valid email address
    Then email input should show entered value
    When user enters email address with leading and trailing spaces
    Then email input should trim spaces correctly

  @validation
  Scenario: Email field shows required validation when empty
    Given user is on waiting list registration screen
    When user leaves email field empty and tries to continue
    Then email required validation message should be displayed

  @validation
  Scenario: Email field shows invalid format validation
    Given user is on waiting list registration screen
    When user enters invalid email address
    And user tries to continue
    Then email format validation message should be displayed

  # ---- Postcode (UK only) ---------------------------------------------
  @validation
  Scenario: Postcode field accepts valid input and trims spaces
    Given user is on waiting list registration screen
    When user enters postcode
    Then postcode input should show entered value
    And postcode should be accepted without validation error
    When user enters postcode with leading and trailing spaces
    Then postcode input should trim spaces correctly

  @validation
  Scenario: Postcode field shows required validation when empty
    Given user is on waiting list registration screen
    When user leaves postcode field empty and tries to continue
    Then postcode required validation message should be displayed

  @validation
  Scenario Outline: Postcode is rejected for an invalid format
    Given user is on waiting list registration screen
    When user enters postcode value "<postcode>"
    And user tries to continue
    Then valid postcode validation message should be displayed

    Examples:
      | postcode |
      | 12345    |
      | QW       |

  # ---- Age range -------------------------------------------------------
  @functional
  Scenario: Age range dropdown opens and shows all expected options
    Given user is on waiting list registration screen
    When user taps age range dropdown
    Then age range options should be displayed
    And all age range options should be visible

  @validation
  Scenario: Age range field shows required validation when not selected
    Given user is on waiting list registration screen
    When user leaves age range unselected and tries to continue
    Then age range required validation message should be displayed

  @functional
  Scenario Outline: Age range option is selectable
    Given user is on waiting list registration screen
    When user taps age range dropdown
    And user selects "<age>" age range
    Then selected age range should be "<age>"

    Examples:
      | age   |
      | 18-24 |
      | 25-34 |
      | 35-44 |
      | 45-54 |
      | 55-64 |
      | 65+   |

  # ---- Referral code (UI / input only) --------------------------------
  @functional
  Scenario: Referral code field accepts input and is optional
    Given user is on waiting list registration screen
    When user enters referral code
    Then referral code input should show entered value
    When user leaves referral code empty
    Then referral code field should remain optional

  # ---- Consent ---------------------------------------------------------
  @functional
  Scenario: Consent checkbox can be selected and deselected
    Given user is on waiting list registration screen
    When user taps consent checkbox
    Then consent checkbox should be selected
    When user taps consent checkbox again
    Then consent checkbox should be deselected

  # ---- Submit-time validation -----------------------------------------
  # Grounded in page_source: Continue stays enabled and validates on tap.
  @validation
  Scenario: Continue with empty required fields shows validation errors
    Given user freshly reopens waiting list registration screen
    When user taps continue button
    Then required field validation messages should be displayed

  @validation
  Scenario: Continue without consent shows consent validation
    Given user is on waiting list registration screen
    When user enters valid email address
    And user enters valid UK postcode
    And user selects an age range option
    And user taps continue button
    Then consent validation message should be displayed

  # ---- Success (business critical) ------------------------------------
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

  # ---- Duplicate waitlist email ---------------------------------------
  @slow_backend
  Scenario: Duplicate waitlist alert shows message and can be dismissed
    Given user is on waiting list registration screen
    When user submits a valid form using an email already on the waitlist
    Then duplicate waitlist alert should be displayed
    Then alert message should be "This email address is already on the waitlist."
    And OK button should be visible on alert
    When user taps OK button
    Then alert should be dismissed
    And user should remain on waiting list registration screen

  @slow_backend
  Scenario: Submitting duplicate email twice quickly shows a single alert
    Given user is on waiting list registration screen
    When user submits a valid form using an email already on the waitlist tapping continue twice quickly
    Then only one duplicate waitlist alert should be displayed

  # ---- Resilience ------------------------------------------------------
  @resilience
  Scenario: Waiting list registration screen remains stable after background, resume and orientation change
    Given user is on waiting list registration screen
    When app is sent to background
    And app is brought to foreground
    Then waiting list registration screen should be displayed
    When device orientation is changed
    Then waiting list registration screen should be displayed correctly

  # ---- Accessibility & rendering --------------------------------------
  @accessibility
  Scenario: Key elements expose accessibility labels
    Given user is on waiting list registration screen
    Then key elements should have accessibility labels

  @ui
  Scenario: Waiting list registration screen renders core content without clipping
    Given user is on waiting list registration screen
    Then waiting list registration screen should render core content correctly
