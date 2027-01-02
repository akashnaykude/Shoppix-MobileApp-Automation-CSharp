# Settings screen: an existing password (login, old password, change email, deactivate, delete) is never
# validated or filtered; only a new password (registration, change password) must follow the password rules.
#
# Accounts: [any] = whichever account is logged in, nothing is changed; [fresh] = the shared fresh account, kept between
# runs (FreshAccountPool). Checks inside a scenario do not stop it: its last step reports every failed check.
# Scenarios run alphabetically by title: the destructive delete scenario ("Your account ...") runs last of its Rule.

@settings
Feature: Settings screen

  @settings_options
  Rule: Settings options - Settings screen content and navigation to every option

    # [any] iOS: the option texts are not readable by automation; each option is opened instead. The Apple sheet needs an
    # Apple ID (none on BrowserStack): only the option and the screen after the tap are checked.
    @ui @smoke @functional
    Scenario: Settings options - Every option is shown, opens its screen and back returns to settings
      Given user is logged in and on settings screen
      Then settings screen should display expected UI content
      And Apple login option should be visible and tappable on iOS and absent on Android
      And each settings option should open its screen and back should return to settings

    # [any] Nothing is signed in: Facebook login is cancelled.
    @functional
    Scenario: Settings options - Facebook connect flow can be cancelled and left with back
      Given user is logged in and on settings screen
      When user taps the Facebook option on settings
      Then Facebook auth flow should be displayed
      When user cancels Facebook login
      Then settings screen should be displayed again
      And Android back from the Facebook login should return to settings

    # [any] Android resumes from Recents.
    @resilience @functional
    Scenario: Settings options - Screen survives background, resume and rotation and back returns to menu and home
      Given user is logged in and on settings screen
      When app is sent to background
      And app is brought to foreground
      Then settings screen should be displayed
      When device orientation is changed
      Then settings screen should be displayed correctly
      When user taps settings back button
      Then menu should be displayed
      When user taps menu back button
      Then home screen should be displayed

  @login_password
  Rule: Login password - An existing password is never validated or filtered at login

    @validation
    Scenario: Login password - Password field keeps every character typed
      Given user is on login screen
      Then login password field should keep every character typed

    # Each attempt uses a new unregistered email, so no account gets locked.
    @validation
    Scenario: Login password - Wrong login password with special characters shows server error not format validation
      Given user is on login screen
      When user logs in with a wrong password containing special characters and spaces
      Then invalid credentials message should be displayed

  @change_password
  Rule: Change password - Old password is not validated; the new password must follow the password rules

    # [any]
    @ui @smoke
    Scenario: Change password - Screen displays all expected UI content
      Given user is logged in and on change password screen
      Then change password screen should display expected UI content

    # [any]
    @validation
    Scenario: Change password - Fields are masked and visibility toggles work
      Given user is logged in and on change password screen
      When user enters dummy values in old, new and confirm password fields
      Then all change password fields should be masked
      When user taps each change password visibility toggle
      Then each change password field should show its value
      When user taps each change password visibility toggle again
      Then all change password fields should be masked

    # [any]
    @validation
    Scenario: Change password - Old password field keeps every character typed
      Given user is logged in and on change password screen
      Then old password field should keep every character typed

    # [any]
    @validation
    Scenario: Change password - Cannot be submitted with empty or partially filled fields
      Given user is logged in and on change password screen
      Then change password should not be submitted with empty fields
      And change password should not be submitted with only old password
      And change password should not be submitted without confirm password

    # [any]
    @validation
    Scenario: Change password - Wrong old password is rejected and password stays unchanged
      Given user is logged in and on change password screen
      When user submits change password with a wrong old password
      Then incorrect old password error should be displayed
      And user should still be able to log in with the current password

    # [fresh]
    @validation @critical
    Scenario: Change password - New password rules are enforced
      Given a fresh account is registered and user is on change password screen
      When user tries to change to each invalid new password
        | case                      | password              |
        | shorter than 8 characters | Ab1*xyz               |
        | no upper case             | abcd123*              |
        | no lower case             | ABCD123*              |
        | no number                 | Abcdefg*              |
        | no special character      | Abcdefg1              |
        | contains email local part | {email_local_part}A1* |
        | contains full email       | {email}A1             |
        And user tries to change to the current password as new password
        And user enters a non matching confirm password on change password
      Then each invalid new password should be rejected with the password rule message
      And same as current password message should be displayed
      And password mismatch validation message should be displayed
      And user should still be able to log in with the current password

    # [fresh] {space} = a space (table cells trim surrounding whitespace).
    @critical @functional
    Scenario: Change password - Password with special characters can be set and used to log in again
      Given a fresh account is registered and user is on change password screen
      When user changes password and logs in again with each special character password
        | password                    |
        | Star*Pass1                  |
        | Aa1=\\;"<>/                 |
        | Aa1!@#$%^&()_+-             |
        | Aa1.,?~[]{}\|:'`            |
        | Space Pass 1*               |
        | {space}Edge Pass1*{space}   |
      Then every special character password should be accepted and work for login

    # [fresh] The password from before the reset keeps working until the password is changed.
    @critical @functional @slow_backend
    Scenario: Change password - User can set a new password after logging in with a forgot password temporary password
      Given a fresh account is registered and user is logged out
      When user requests a password reset email
      Then the current password should still log in after the reset request
      When user logs in with the emailed temporary password
      # The full password rules are covered by "New password rules are enforced"; one case shows they apply here too.
      And user tries to change to each invalid new password
        | case                 | password    |
        | no special character | ResetPass12 |
      Then each invalid new password should be rejected with the password rule message
      When user changes password from the temporary password to "Reset*Pass1"
      Then user should be signed out and only "Reset*Pass1" should log in

  @change_email
  Rule: Change email - The current password is not validated when changing email

    # [any]
    @ui @smoke
    Scenario: Change email - Screen displays all expected UI content
      Given user is logged in and on change email screen
      Then change email screen should display expected UI content

    # [any]
    @validation
    Scenario: Change email - Invalid, empty and current email are rejected
      Given user is logged in and on change email screen
      When user enters an invalid new email
      Then change email invalid email message should be displayed
      When user leaves new email empty and enters a password
      Then change email should not be submitted
      When user submits change email with the current email as new email
      Then same as current email message should be displayed
      And current email should be unchanged

    # [any]
    @validation
    Scenario: Change email - Confirm password field keeps every character typed
      Given user is logged in and on change email screen
      Then change email confirm password field should keep every character typed

    # [fresh]
    @validation
    Scenario: Change email - Already registered email and wrong password are rejected
      Given a fresh account is registered and user is on change email screen
      When user submits change email with an already registered email
      Then change email already registered error should be displayed
      When user submits change email with a valid new email and a wrong current password
      Then change email incorrect password error should be displayed
      And current email should be unchanged

    # [fresh]
    @critical @functional @slow_backend
    Scenario: Change email - Email can be changed with a current password containing special characters
      Given a fresh account is registered and user is on change email screen
      When user changes email to a new address with the current password
      Then change email success should be displayed
      And verify email should be received on the new email and its link should open
      And email change alert should be received on the old email
      And change email screen should show the new email as current email
      When user logs out and logs in with the new email and the current password
      Then login with the old email should fail

    # [fresh] Ticket 225314: the server refuses temporary email domains (any ending, also with a subdomain) with
    # "Temporary email domains are not allowed". Change email has no per-IP request limit, so every domain of the list is
    # checked here (the waiting list and registration check 3 emails, RegistrationFlowWithWaitingListEnabled.feature).
    # The emails are typed one after the other on the same screen; all failures are reported together.
    @temporary_email @critical @negative
    Scenario: Change email - Every temporary email domain, also with a subdomain, another ending or capitals, is refused
      Given a fresh account is registered and user is on change email screen
      When user tries to change email to each of these temporary emails
        | email                   |
        | {id}@euploading.com     |
        | {id}@10minutemail.com   |
        | {id}@20minutemail.com   |
        | {id}@1secmail.com       |
        | {id}@dispostable.com    |
        | {id}@getnada.com        |
        | {id}@grr.com            |
        | {id}@guerrillamail.com  |
        | {id}@maildrop.com       |
        | {id}@mailinator.com     |
        | {id}@mailinater.com     |
        | {id}@mailinator2.com    |
        | {id}@mailnesia.com      |
        | {id}@sharklasers.com    |
        | {id}@tempmail.com       |
        | {id}@throwawaymail.com  |
        | {id}@yopmail.com        |
        | {id}@mailinator.net     |
        | {id}@10minutemail.co.uk |
        | {id}@sub.mailinator.com |
        | {id}@a.b.yopmail.com    |
        | {id}@YopMail.COM        |
      Then each temporary email should be refused with "Temporary email domains are not allowed"
      And current email should be unchanged

    # [fresh] The rule must not catch other domains that only look like a blocked one. The account gets a new Gmail alias
    # afterwards so its emails can still be read.
    @temporary_email @positive
    Scenario: Change email - A domain that only looks like a temporary one is accepted
      Given a fresh account is registered and user is on change email screen
      When user changes email to "{id}@grr-shop.com" with the current password
      Then change email success should be displayed
      And the account email is put back to a new Gmail alias

  @deactivate_account
  Rule: Deactivate account - The account password is not validated when deactivating

    # [any]
    @ui @smoke
    Scenario: Deactivate account - Screen displays all expected UI content
      Given user is logged in and on deactivate account screen
      Then deactivate account screen should display expected UI content

    # [any] iOS: the show-password toggle is checked for presence only, not tapped (automation limitation).
    @validation
    Scenario: Deactivate account - Password field keeps every character, toggles visibility and blocks an empty password
      Given user is logged in and on deactivate account screen
      Then deactivate password field should keep every character typed
      And deactivate password visibility toggle should show and mask the password
      And deactivate should not continue with an empty password

    # [any] One wrong attempt only: ~3 failed password checks lock the account for 5 minutes.
    @validation
    Scenario: Deactivate account - Wrong passwords are rejected by the server without format validation
      Given user is logged in and on deactivate account screen
      When user submits deactivate with each wrong password
        | password           |
        | {space}a b~{space} |
      Then each wrong deactivate password should show the incorrect password error
      And deactivate account screen should still be displayed

    # [fresh]
    @functional
    Scenario: Deactivate account - Cancelling on the confirmation page or the alert keeps the account active
      Given a fresh account is registered and user is on deactivate account screen
      When user submits deactivate with the current password
      Then deactivate confirmation page should display expected content
      When user taps Cancel on deactivate confirmation page
      Then settings screen should be displayed
      When user opens deactivate account, submits the current password and taps Deactivate my account
      Then deactivate alert should display expected content
      When user taps Cancel on deactivate alert
      Then deactivate alert should close without logging out
      And the account should still be active at the next login

    # [fresh]
    @critical @functional
    Scenario: Deactivate account - Account can be deactivated with a special character password and reactivated
      Given a fresh account with password "{space}Shop Pass1*~{space}" is on deactivate account screen
      When user deactivates the account with the current password
      Then user should be logged out to the login screen
      When user tries to register again with the deactivated account email
      Then registration should be rejected as already registered
      When user logs in to the deactivated account with a wrong password
      Then login should be rejected without opening the reactivate screen
      When user logs in with the deactivated account
      Then reactivate screen should display expected content
      When user taps Reactivate without ticking the terms checkbox
      Then reactivate screen should still be displayed
      When user leaves the reactivate screen using back
      Then login screen should be displayed
      When user logs in with the deactivated account
      Then reactivate screen should be displayed
      When user ticks the terms checkbox and taps Reactivate
      Then user should be logged in on the home screen

  @delete_account
  Rule: Delete account - The account password is not validated when deleting

    # [any]
    @ui @smoke
    Scenario: Delete account - Screen displays all expected UI content
      Given user is logged in and on delete account screen
      Then delete account screen should display expected UI content

    # [any] iOS: the show-password toggle is checked for presence only, not tapped (automation limitation).
    @validation
    Scenario: Delete account - Password field keeps every character, toggles visibility and blocks an empty password
      Given user is logged in and on delete account screen
      Then delete password field should keep every character typed
      And delete password visibility toggle should show and mask the password
      And delete should not continue with an empty password

    # [any] One wrong attempt only: ~3 failed password checks lock the account for 5 minutes.
    @validation
    Scenario: Delete account - Wrong passwords are rejected by the server without format validation
      Given user is logged in and on delete account screen
      When user submits delete with each wrong password
        | password           |
        | {space}a b~{space} |
      Then each wrong delete password should show the incorrect password error
      And delete account screen should still be displayed

    # [fresh]
    @functional
    Scenario: Delete account - Cancelling on the confirmation page or the alert keeps the account
      Given a fresh account is registered and user is on delete account screen
      When user submits delete with the current password
      Then delete confirmation page should display expected content
      When user taps Cancel on delete confirmation page
      Then settings screen should be displayed
      When user opens delete account, submits the current password and taps Delete my account
      Then delete alert should display expected content
      When user taps Cancel on delete alert
      Then delete alert should close without logging out
      And the account should still be active at the next login

    # [fresh] Runs last of this Rule (title order). The email is registered again with the same password and becomes the
    # kept fresh account.
    @critical @functional
    Scenario: Delete account - Your account with a special character password is deleted permanently and its email can be registered again
      Given a fresh account with password "{space}Shop Pass1*~{space}" is on delete account screen
      When user deletes the account with the current password
      Then user should be logged out to the welcome screen
      When user logs in with the deleted account
      Then login should be rejected as invalid credentials
      When user registers again with the deleted account email
      Then the deleted email should be registered as a new account

  # A Facebook-only account (registered with Facebook) adds an email login; once that email is verified the account has two
  # emails and chooses the one for notifications. Discovery: Docs/Settings/ContinueWithEmail_discovery.md (30/12/2026).
  # [facebook] One new account per run with the only test Facebook account (FB_EMAIL): the Facebook email is the Android local
  # rewards account's login email, so that account gets a + alias for the time of the test and gets it back once this account
  # is deleted (approved by the user 30/12/2026). Runs on Android local (Facebook app logged in) and iOS BrowserStack
  # (Facebook web login, new device code from Gmail); Android BrowserStack gets a Facebook captcha (not automatable).
  # Never run two targets at the same time (one Facebook account). The scenarios share the account in title order; the second
  # one deletes it. Behaviours that look wrong are recorded as OBSERVED in the log (known defects rule below).
  @continue_with_email @facebook
  Rule: Continue with email - A Facebook-only account adds an email login and chooses its email for notifications

    @functional @validation @critical
    Scenario: Continue with email 1 - A Facebook-only account is offered continue with email and the form refuses every invalid value
      Given a new Facebook-only account is registered and user is on settings screen
      Then settings should offer continue with email but no change email or change password
      When user opens continue with email
      Then continue with email screen should display expected UI content
      And continue with email should not be submitted with empty fields
      And continue with email should refuse an invalid email, a weak password and a not matching confirm password at once
      And continue with email should refuse each password that breaks the password rules
        | case                      | password              |
        | shorter than 8 characters | Ab1*xyz               |
        | no upper case             | abcd123*              |
        | no lower case             | ABCD123*              |
        | no number                 | Abcdefg*              |
        | no special character      | Abcdefg1              |
        | contains email local part | {email_local_part}A1* |
      And continue with email password visibility toggles should show and mask the passwords
      And continue with email should refuse a temporary email domain
      And continue with email should refuse an email already registered to another account
      And continue with email back should discard the typed values

    @functional @critical
    Scenario: Continue with email 2 - The email is connected and verified, chosen for notifications and logs in, then the account is deleted
      Given the Facebook-only account is on continue with email screen
      When user connects a new email with a special character password
      Then the email should be connected and continue with email should not be offered again
      When the verify email link of the new email is opened
      Then email for notifications should list the new email selected and the Facebook email
      When user chooses the Facebook email for notifications and cancels the confirmation
      Then the notification email should stay unchanged
      When user chooses the Facebook email for notifications and confirms
      Then the Facebook email should be saved as the notification email and shown selected
      And leaving email for notifications with back should not save another choice
      When user chooses the new email for notifications and confirms
      Then the new email should be saved as the notification email
      When user logs out and logs in with Facebook
      Then the same account should be logged in
      When user logs out and logs in with the new email and its password
      Then settings should offer change email with the new email and change password
      When user deletes the account from its email login
      Then the account should be deleted and Facebook freed for the next run

  # Defects confirmed by the user (31/12/2026). The scenarios above check them on every run and log them as OBSERVED
  # (A-Z regression: rg_I_cwe iOS both, fx7_L_cwe Android row), so these stay @ignore: each would register one more
  # Facebook-only account (extra Facebook logins). Remove @ignore when a fixed build comes.
  @continue_with_email @known_defects @ignore
  Rule: Continue with email known defects - waiting for the user's decision

    # Android 14.0.0 (1798614205): the row says "Connect with email" while its screen says "Continue with email" (user: to be
    # fixed soon).
    Scenario: Continue with email known defect - Android settings row text matches its screen title
      Given a new Facebook-only account is registered and user is on settings screen
      Then the continue with email row should say "Continue with email"

    # iOS 13.1.0: a temporary email domain gets "This account is already linked to a Shoppix account..." (Android: "Temporary
    # email domains are not allowed"; reproduced 31/12/2026 with mailinator.com and yopmail.com); the form closes. Also iOS: a
    # password containing the email's local part is not flagged while typing and the server connects the email with it
    # (cwe_ios9; Android refuses it). Not defects (retest 31/12/2026): Settings rows after connect / verify update once Home is
    # opened again (Android, iOS) or refreshed (Email for notifications after the verification).
    Scenario: Continue with email known defect - iOS temporary email domain shows the temporary domain message
      Given a new Facebook-only account is registered and user is on settings screen
      When user opens continue with email
      Then continue with email should refuse a temporary email domain with "Temporary email domains are not allowed"

    # iOS 13.1.0 (runs cwe_ios9, cwe_ios11): no live error and the server connects the email with that password.
    Scenario: Continue with email known defect - iOS refuses a password that contains the email local part
      Given a new Facebook-only account is registered and user is on settings screen
      When user opens continue with email
      Then continue with email should not connect the email with a password containing its local part