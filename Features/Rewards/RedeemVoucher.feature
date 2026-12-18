# Redeem voucher and Vouchers. Store > brand > value > "Redeem voucher" opens a dialog "We'll send your £5 Amazon.co.uk voucher
# to <email>." with Submit and Cancel. Submit spends the token cost and shows "Your redemption was successful! 🎉" with "View
# voucher", or a message when the account cannot redeem (email not confirmed, profile not completed).
# Vouchers (Rewards > View vouchers): the redeemed vouchers, newest first, each "£N", brand and "Redemption date: dd/MM/yyyy";
# a voucher opens its detail (token cost, "Sent to", redemption date, order reference, information; PayPal has no "View
# voucher"). With no vouchers: "No vouchers yet." and "Go to store".
# The 4-day lock after a device change is only reset (Incentive DB DeviceChangedDateTime = now - 5 days, the test account
# only) when its error appears.
#
# Accounts: [rewards account] = the Rewards test account of the run target (see RewardsLandingPage.feature); every run spends
# 3,200 tokens and adds a voucher, which cannot be put back. It keeps a PayPal voucher (redeemed once when missing).
# [unconfirmed email account] = an account whose email is never confirmed (a Gmail alias whose confirmation email nobody
# opens), registered once per run target by the test and kept in artifacts/state (registered again when it cannot log in or
# was not blocked); topped up to 3,400 tokens when lower; nothing is spent.
# [empty account] = see Scratchcards.feature: profile not completed, no vouchers, 3,200 to 11,500 tokens (topped up when lower).
# Checks inside a scenario do not stop it: its last step reports every failed check.

@rewards @redeem
Feature: Rewards - Redeem voucher and Vouchers

  @redeem_dialog
  Rule: Redeem dialog - Nothing is redeemed until the user submits

    @ui @functional
    Scenario: Redeem - Cancel or tapping outside the dialog redeems nothing
      Given user is logged in with the rewards account and on the £5 Amazon.co.uk voucher
      When user taps "Redeem voucher"
      Then the dialog should show "We'll send your £5 Amazon.co.uk voucher to <account email>." with Submit and Cancel
      When user taps Cancel
      Then the dialog should close and the voucher should still be shown
      When user taps "Redeem voucher" and then outside the dialog
      Then the dialog should close and the voucher should still be shown
      And the balance and the vouchers should not change

  @redeem_success
  Rule: Redeem success - The voucher is added and its tokens are spent

    @functional @smoke
    Scenario: Redeem - Redeeming a voucher spends its tokens and adds it to Vouchers
      Given user is logged in with the rewards account and on the £5 Amazon.co.uk voucher
      When user redeems the voucher
      Then "Your redemption was successful! 🎉" and "Check your email to claim your voucher." should be shown with "View voucher"
      And Vouchers should show "£5", "Amazon.co.uk" and today's redemption date at the top
      And the voucher detail should show the token cost 3,200, the account email, today's date and an order reference
      And Home and the refreshed Rewards balance should be 3,200 tokens lower
      And Tokens history should have a new top entry "Award Redeemed" "Amazon.co.uk" of "-3200 tokens" dated today

  @vouchers
  Rule: Vouchers - Every redeemed voucher with its details

    # The list grows with every redeem: its first and last screens are checked.
    @ui @functional
    Scenario: Vouchers - Lists the redeemed vouchers newest first with their details
      Given user is logged in with the rewards account and on Vouchers
      Then the vouchers should show "£<value>", the brand and "Redemption date: dd/MM/yyyy", newest first
      And an Amazon.co.uk voucher should show its value, the brand, the token cost, "Sent to" the account email, the redemption date, an order reference, the information and "View voucher"
      And "View voucher" should open the voucher page and back should return to the detail
      And a PayPal voucher should show the same details without "View voucher"

    @negative @empty_account
    Scenario: Vouchers - An account without vouchers is sent to the Store
      Given user is logged in with the empty account and on Vouchers
      Then Vouchers should show "No vouchers yet."
      And "Go to store" should open Store and back should return to Vouchers

  @redeem_blocked
  Rule: Redeem blocked - An account that cannot redeem keeps its tokens

    @negative @unconfirmed_account
    Scenario: Redeem - An unconfirmed email blocks the redeem
      Given user is logged in with the unconfirmed email account and on the £5 Amazon.co.uk voucher
      When user redeems the voucher
      Then "Please confirm the email address in the email we just sent you and come back here to get your voucher" should be shown
      And the balance and the vouchers should not change

    @negative @empty_account
    Scenario: Redeem - A profile that is not completed blocks the redeem
      Given user is logged in with the empty account and on the £5 Amazon.co.uk voucher
      When user redeems the voucher
      Then "Sorry, you cannot redeem a voucher as you have not completed your profile. Please complete your profile in the settings section then try again" should be shown
      And the balance and the vouchers should not change

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # Android (13/12/2026): the dialog says "To change your email address, go to Settings → My Account → Email for
    # Notifications, before placing your order", but Settings has no "My Account" or "Email for Notifications".
    # iOS (15/12/2026, artifacts/discovery/ri/i34, i57): "Settings → My Account → Change Email", Settings has no "My Account".
    @ignore @ui
    Scenario: Known defects - The redeem dialog only points to settings that exist
      Given user is logged in with the rewards account and on the £5 Amazon.co.uk voucher
      When user taps "Redeem voucher"
      Then every place the dialog points to for changing the email should exist in the app

    # Android (13/12/2026, artifacts/discovery/rw/s106_submitted.png): the message says "complete your profile in the settings
    # section", but the profile is in the menu under My Profile.
    @ignore @ui @empty_account
    Scenario: Known defects - The profile-not-completed redeem message points to My Profile
      Given user is logged in with the empty account and on the £5 Amazon.co.uk voucher
      When user redeems the voucher
      Then the message should tell the user to complete the profile in My Profile

    # iOS (15/12/2026, artifacts/discovery/ri/i36-i38): taps outside the redeem dialog leave it open (Android closes it).
    # Until the fix, the redeem dialog scenario closes it with Cancel on iOS.
    @ignore @ui @ios
    Scenario: Known defects - Tapping outside the redeem dialog closes it
      Given user is logged in with the rewards account and on the £5 Amazon.co.uk voucher
      When user taps "Redeem voucher"
      Then tapping outside the dialog should close it

    # iOS (15/12/2026, artifacts/discovery/ri/i34): the dialog says "We'll send your £5 Amazon voucher to ...", the Store
    # and Android say "Amazon.co.uk". Until the fix, the redeem dialog scenario accepts "Amazon" on iOS.
    @ignore @ui @ios
    Scenario: Known defects - The redeem dialog names the voucher as the Store does
      Given user is logged in with the rewards account and on the £5 Amazon.co.uk voucher
      When user taps "Redeem voucher"
      Then the dialog should name the voucher as the Store does: "We'll send your £5 Amazon.co.uk voucher to <account email>."
