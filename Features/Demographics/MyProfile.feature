# My Profile screen (hamburger menu > My Profile): the progress banner, the privacy note and the five profile sections
# (Your details, Household, Employment, Pets, Shopping details). Every section has its own feature in this folder.
#
# Accounts: [profile account] = the My Profile test account of the run target (artifacts/state/demographics_account.<target>.json),
# never the .env account, so Android and iOS can run at the same time. Every answer a scenario changes is put back at the end.
# [new account] = an account registered by the scenario itself and deleted at the end (skipped while the waiting list is on).
# Checks inside a scenario do not stop it: its last step reports every failed check.

@my_profile
Feature: My Profile

  @account_setup
  Rule: Profile account setup - The answers every My Profile feature starts from

    # [profile account] A new profile account (e.g. of a new run target) gets the answers the other features need: a
    # household shared with a partner and a child, Employment, Pets (no pets) and Shopping details (Tesco). Sections already
    # answered that way are left as they are. Your details must be completed (its own feature does it).
    @setup
    Scenario: Profile account setup - Every section the other features need is answered
      Given the profile account has every My Profile section answered

  @my_profile_screen
  Rule: My Profile screen - Progress banner, privacy note and the five sections

    # [profile account] All five sections completed.
    @ui @smoke @functional
    Scenario: My Profile screen - A completed profile shows "You're all set!" and every section as Completed
      Given user is logged in with the profile account and on My Profile
      Then My Profile should show the "You're all set!" banner with all five steps ticked
      And My Profile should show the privacy note with the "Privacy policy" link
      And My Profile should show the five sections in order, each marked "Completed"
      And every section should open its own screen and back should return to My Profile
      When user opens "Privacy policy" from My Profile
      Then Privacy Policy page should be displayed
      And back should return to My Profile

    # [new account] Nothing submitted yet: only Your details can be opened. Each section opens only after the one before it
    # is submitted. The first Household always asks the main shopper's ethnicity (the main shopper and the chief income
    # earner start empty on Android and as "Me" on iOS); Pets starts with 0 dogs and 0 cats; Shopping details starts with
    # nothing selected. One registration covers the whole journey.
    @functional
    Scenario: My Profile screen - A new account starts with only Your details open and the sections unlock one by one
      Given user is logged in with a new account and on My Profile
      Then My Profile should show the "Complete your profile" banner
      And My Profile should show every section with its subtitle
        | Section          | Subtitle                     |
        | Your details     | Let's get to know you        |
        | Household        | Tell us about your household |
        | Employment       | Tell us about your work      |
        | Pets             | Tell us about your pets      |
        | Shopping details | Tell us how you shop         |
      And only Your details should be open and the other four sections should be locked
      And tapping a locked section should keep the user on My Profile
      When user opens "Your details" from My Profile
      Then Your details should be empty with its placeholders and Done disabled
      When user leaves Your details without saving
      Then Your details should still be empty on the new account
      When user completes Your details
      Then Household should be unlocked and Employment, Pets and Shopping details should still be locked
      And My Profile should show the "You're almost there" banner with the first step ticked
      When user completes Household for the first time
      Then Employment should be unlocked and Pets and Shopping details should still be locked
      When user completes Employment for the first time
      Then Pets should be unlocked and Shopping details should still be locked
      When user completes Pets with no dogs and no cats
      Then Shopping details should be unlocked
      When user completes Shopping details for the first time
      Then My Profile should show the "You're all set!" banner with all five steps ticked
      And every section should be marked "Completed"

    # [profile account] Employment has to be answered again when its chief income earner leaves the household.
    # The banner keeps "You're all set!" meanwhile (known and accepted).
    @functional
    Scenario: My Profile screen - Employment asks to be reconfirmed when its chief income earner is removed from the household
      Given user is logged in with the profile account and on My Profile
      And another adult of the household is the chief income earner
      When user removes that adult from Household and saves it
      Then Employment should show "Reconfirm information about your work" instead of "Completed"
      When user answers Employment again
      Then Employment should be marked "Completed" again

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # My Profile shows "Back" at the top. The top bar should stay blank: no title and no "Back".
    @ignore
    Scenario: Known defects - My Profile shows nothing written at the top, not even "Back"
      Given user is logged in with the profile account and on My Profile
      Then the top bar of My Profile should have no text
