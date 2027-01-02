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

    # Since Android 14.0.0 (1798455111) / iOS 13.1.0 a popup replaces the old "complete your profile in the settings
    # section" message (that known defect is fixed: "View profile" opens My Profile).
    @negative @empty_account
    Scenario: Redeem - A profile that is not completed blocks the redeem and "View profile" opens My Profile
      Given user is logged in with the empty account and on the £5 Amazon.co.uk voucher
      When user redeems the voucher
      Then "Complete your profile to redeem your voucher" should be shown with "View profile" and "Cancel"
      And "View profile" should open My Profile
      And the balance and the vouchers should not change

  # Fixed app defect (the dialog pointed to "My Account" settings that do not exist; passed on every target 01/01/2027).
  Rule: Redeem dialog

    @ui
    Scenario: Redeem - The redeem dialog only points to settings that exist
      Given user is logged in with the rewards account and on the £5 Amazon.co.uk voucher
      When user taps "Redeem voucher"
      Then every place the dialog points to for changing the email should exist in the app

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # AN-20 Android 14.0.0 (1798614205) (runs kd_L1, kd_L2, kd_L4 and probe vp, 02/01/2027; defect confirmed by the user):
    # "View profile" on "Complete your profile to redeem your voucher" only closes the popup; iOS opens My Profile.
    # The normal redeem scenario logs it and goes on.
    @ignore @ui @empty_account @android
    Scenario: Known defects - Android "View profile" on the profile popup opens My Profile
      Given user is logged in with the empty account and on the £5 Amazon.co.uk voucher
      When user redeems the voucher
      Then "Complete your profile to redeem your voucher" should be shown with "View profile" and "Cancel"
      And "View profile" should open My Profile (known defect)
