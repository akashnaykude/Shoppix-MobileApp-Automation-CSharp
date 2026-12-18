@waitlist_registration
Feature: Registration flow with waiting list enabled

  # The waiting list is turned ON in Manage Shoppix before this feature and put back to its previous threshold after it
  # (WaitingListHooks); since 17/12/2026 stage keeps it ON (threshold 2).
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

  # Android observations 2 and 3, fixed in Android 14.0.0 (1797496376) (verified manually 17/12/2026): before the fix the
  # registration form opened empty and submitting it went back to the waiting list form with no account created
  # (13.0.0 (1796637813), runs wlref_and1-3). The account is deleted after the scenario.
  @critical @functional
  Scenario: Waiting list - A valid referral code opens registration with the email and code filled in and creates the account
    Given user is on waiting list registration screen
    When user submits the waiting list form with a new email and referral code "SHOPTEST"
    Then registration should open with that email and the referral code filled in
    When user completes the registration with a valid password
    Then the new account should be created and reach the tutorial or home

  # Ticket 225314 (17/12/2026): the server refuses temporary email domains (euploading, 10minutemail, 20minutemail,
  # 1secmail, dispostable, getnada, grr, guerrillamail, maildrop, mailinator, mailinater, mailinator2, mailnesia,
  # sharklasers, tempmail, throwawaymail, yopmail; any ending, also with a subdomain) with HTTP 400
  # {"statusCode":"INVALID_EMAIL","description":"Temporary email domains are not allowed"}. Out of scope: Apple, Facebook,
  # invites. The waiting list form allows 3 requests per IP every 5 minutes, so these 3 requests prove that the check runs
  # on the waiting list and on registration; every domain of the list is checked on Change email (Settings.feature, no
  # such limit), which uses the same server check. {id} becomes a unique name per email.
  @temporary_email
  Rule: Temporary email domains - Emails from temporary email services cannot join the waiting list or register

    @critical @negative
    Scenario: Temporary email domains - A blocked domain, also with a subdomain, another ending and capitals, is refused on the waiting list form
      Given user is on waiting list registration screen
      When user submits the waiting list form with each of these emails
        | email                 |
        | {id}@mailinator.com   |
        | {id}@Sub.YopMail.FR   |
      Then every email should be refused with "Temporary email domains are not allowed" and the form should stay open

    @critical @negative
    Scenario: Temporary email domains - The referral code SHOPTEST does not let a temporary email register
      Given user is on waiting list registration screen
      When user tries to register each of these emails with referral code "SHOPTEST"
        | email                   |
        | {id}@guerrillamail.com  |
      Then every registration should be refused with "Temporary email domains are not allowed" and no account should be created

    @critical @negative
    Scenario: Temporary email domains - A subdomain of a blocked domain cannot register with SHOPTEST
      Given user is on waiting list registration screen
      When user tries to register each of these emails with referral code "SHOPTEST"
        | email                     |
        | {id}@sub.mailinator.com   |
      Then every registration should be refused with "Temporary email domains are not allowed" and no account should be created

    # The rule must not catch domains that only look like a blocked one (grr-shop.com is not grr.com).
    @positive
    Scenario: Temporary email domains - A lookalike domain can still join the waiting list
      Given user is on waiting list registration screen
      When user submits the waiting list form with each of these emails
        | email               |
        | {id}@grr-shop.com   |
      Then every email should be accepted on the waiting list

    @positive
    Scenario: Temporary email domains - A lookalike domain can still register with SHOPTEST
      Given user is on waiting list registration screen
      When user tries to register each of these emails with referral code "SHOPTEST"
        | email               |
        | {id}@grr-shop.com   |
      Then every registration should create an account