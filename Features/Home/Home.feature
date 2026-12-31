# Home: the first screen after login (a new account sees the onboarding tutorial "We are Shoppix!" first). From the top:
# the header (bell with the unread count, shoppix logo, Rewards, menu), the Weekly challenge card (only for accounts with
# the feature available for the account), the token card (balance, progress bar, next-voucher message), the scratchcard
# button, the passive banner "Inbox connection receipt submission" (passive is not automated yet: only its presence is
# checked, it is not tapped), the banner (3 image slides: Prize draw, Shelves, Rewards), the info cards (voucher ready,
# PayPal voucher on its way, "Receipt approved!" after an approval, Shoppix Online with the account's forward address,
# "Remember to snap...") and the tabs.
# Discovery: Docs/Home/discovery.md.
#
# Old and new accounts show different data (user, 20/12/2026): an old account has voucher cards, its unread bell count and
# (here) the Weekly challenge card and the passive banner; a new one has 100 tokens, one welcome scratchcard, no voucher card.
# Accounts: [challenge account] an old account with Weekly challenge on, one per RUN_PROFILE
# (artifacts/state/challenge_accounts.<RUN_PROFILE>.json): Android local akashtesting@test.com, iOS BrowserStack
# wc@test.com, Android BrowserStack akash.naykude@wp.numerator.com. [new account] registered by the scenario (waiting
# list + referral code SHOPTEST) and deleted at the end.
# Speed: each scenario walks Home once from the top to the bottom; every screen is read with one page source.
# Checks inside a scenario do not stop it: its last step reports every failed check.
# Also checked elsewhere: the bell list (Notifications), the Rewards screens (Rewards), the challenge (Weekly challenge).
# Shelves are out of scope (only the banner slide that opens them is tapped).

@home
Feature: Home

  @home_screen
  Rule: Home screen - An old account sees every part of Home from the top to the bottom

    @ui @smoke @functional
    Scenario: Home screen - Header, Weekly challenge card, token card, scratchcard button, passive banner, banner, info cards and tabs
      Given user is logged in with the challenge account and on Home
      Then Home should show the bell, "Rewards" and the menu at the top and the tabs "Home", "History", "Receipt", "Online" and "Surveys"
      And the Weekly challenge card should show "Weekly challenge", a message of the challenge and "View challenge"
      And the token card should show the balance and the next-voucher message of that balance
      And the scratchcard button should show the number of scratchcards
      And the passive banner should show "Inbox connection receipt submission" and "You can now add your account here"
      And the banner should have 3 slides
      And every info card should show its title, its text and its button
      And the "Shoppix Online" card should show the account's forward address, the same as Online
      And Home should end with "Remember to snap your receipts to get tokens!"

  @home_links
  Rule: Home links - Every part of Home opens its screen and back returns to Home

    # Only "View challenge" opens the challenge: the rest of its card does nothing, like the "Remember to snap" card.
    # The voucher cards open the newest voucher of their kind; back goes to Vouchers first (Android), then Home.
    # "Receipt approved!" (shown after a receipt approval) opens the receipt; back goes to History, its Home tab to Home.
    # A part this account's Home does not show now (e.g. no voucher) is listed in the output, not failed.
    @functional
    Scenario: Home links - Each part of Home opens its screen and back returns to Home
      Given user is logged in with the challenge account and on Home
      Then each part of Home should open its screen and back should return to Home:
        | Part                | Screen           |
        | bell                | Notifications    |
        | Rewards             | Rewards          |
        | menu                | Menu             |
        | View challenge      | Weekly challenge |
        | token card          | Tokens history   |
        | scratchcard button  | Scratchcards     |
        | banner slide 1      | Prize draw       |
        | banner slide 2      | Shelves          |
        | banner slide 3      | Rewards          |
        | voucher ready card  | Voucher details  |
        | PayPal voucher card | Voucher details  |
        | receipt approved card | Receipt details |
        | Shoppix Online card | Online           |
        | History tab         | History          |
        | Receipt tab         | Camera           |
        | Online tab          | Online           |
        | Surveys tab         | Surveys          |
      And tapping the Weekly challenge card outside "View challenge" and the "Remember to snap" card should keep Home

  @home_refresh
  Rule: Home refresh - Pulling Home down loads the newest data

    @functional
    Scenario: Home refresh - Tokens given to the account show on Home after pulling it down
      Given user is logged in with the challenge account and on Home
      When 5 tokens are given to the account through Manage Shoppix
      And user pulls Home down
      Then the token card should show 5 tokens more

  @home_new_account
  Rule: Home for a new account - The onboarding tutorial, then Home with a new account's data

    # [new account] The tutorial shows only after a registration, so a new account is registered for every run. Sanity
    # walks the tutorial with Next; this scenario skips it. New registrations showed the Weekly challenge card on
    # 20/12/2026; the user accepts this. Availability can vary by account.
    @functional @new_account
    Scenario: Home for a new account - Skip closes the tutorial and Home shows 100 tokens, the welcome scratchcard and no vouchers
      Given a new account is registered
      Then the onboarding tutorial should show "We are Shoppix!", "Skip" and "Next" on its first page
      When user skips the tutorial
      Then Home should show 100 tokens, "You need 3100 tokens for your next voucher" and "You have a scratchcard"
      And Home should show no voucher card and no unread count on the bell
      And the "Shoppix Online" card should show the account's forward address, the same as Online
      And the new account is deleted
