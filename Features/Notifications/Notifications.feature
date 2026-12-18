# Notifications (Home bell): the bell shows how many notifications are unread; its list shows them newest first, each with
# an icon (read / unread), a heading, a message and its age ("Just now", "2 min ago"). A notification can open an app
# screen (its link) and some cards have a button (View voucher, Scratch now, Start now). Opening the list marks every
# notification read (the list shows it the next time it opens; a voucher card stays unread until "View voucher").
#
# Accounts: [notifications account] = the Notifications test account of the run target
# (artifacts/state/notifications_account.<RUN_PROFILE>.json: Email, Password, AppUserId). The scenarios send it their
# notifications through Manage Shoppix (Bulk Load > Notifications, by app user id); heading and message carry the run time
# so each scenario finds its own. [empty account] = the account of the Empty list rule (nothing is sent to it).
# [rewards account] = the Rewards test account of the run target: Rewards runs give it
# voucher, scratchcard and survey cards. Only their read state changes.
# Push (the phone's notification) cannot reach the BrowserStack iOS build (re-signed, no APNs): see the push rule.
# Checks inside a scenario do not stop it: its last step reports every failed check.

@notifications
Feature: Notifications

  @notifications_empty
  Rule: Empty list - An account that never got a notification shows no badge and is pointed to snapping a receipt

    # [empty account] = the Notifications empty account of the run target (registered once, waiting list with referral
    # code SHOPTEST, saved in artifacts/state/notifications_empty_account.<RUN_PROFILE>.json); nothing is ever sent to it.
    # The notification sent to the rewards account first must not show here (notifications are per account).
    # Android: back from the camera goes to Home on the Redmi (runs nt_and1, nt_and2, probe np_c 18/12/2026) but to
    # Notifications on BrowserStack (run nt_abs3): both pass here until it is clear; see the known defects.
    @ui @functional
    Scenario: Empty list - An account without notifications shows no badge, "No notifications yet" and Start snapping, not another account's notification
      Given a notification was just sent to the rewards account
      And user is logged in with the empty account and on Home
      Then the bell should show no unread count
      When user opens Notifications
      Then Notifications should show "No notifications yet", "Notifications will appear here when there's something new to see." and "Start snapping"
      When user taps "Start snapping"
      Then the camera should open, with its tips the first times
      And back from the camera should return to "Notifications / Notifications or Home"

  @notifications_new @notifications_refresh @notifications_links
  Rule: New notifications, refresh and links - New notifications are counted on the bell, listed unread, refreshed by a pull, open their links and are read after

    # One batch of 14 notifications (one per Manage Shoppix link) checks the bell (a two-digit count), the list (heading,
    # message, age, unread icon), every link and the read state; one long notification with emoji and special characters
    # is sent while the list is open and shows after a pull down, on top (newest first).
    # The bell count is refreshed when Home shows again after another tab; see the known defects for a count that does
    # not change while Home stays open (iOS) or when the app comes back from the background (Android).
    # "iOS / Android" in a cell: the platforms differ. Back goes to "-": the screen is a tab or Home, it has no back; the
    # scenario returns with the Home tab. Taps follow the table order: FAQ comes before History (receipts_list), see the
    # known defect "Back from FAQ goes to History".
    # By design (18/12/2026): iOS invite_screen keeps Notifications open (Android opens Home, whose back leaves the app,
    # like the home link); iOS active_submission /
    # shoppix_online come back to the Shoppix online tab, some times with the "Send your email receipts" guide on top
    # first (both count as "Shoppix online"). Android tutorials opens How-To, surveys_list may show the surveys intro.
    # Android back from Tokens history (points_list) goes to Home: defect candidate (discovery 15/12/2026), see the known
    # defects.
    @functional @ui
    Scenario: New notifications, refresh and links - 14 new notifications are counted and listed unread, a long one shows after a pull, each opens its screen and all are read after
      Given user is logged in with the notifications account and on Home
      When a notification for each link below is sent to the account
        | Link              | Opens                 | Back goes to                    |
        | faq               | FAQ                   | Notifications                   |
        | my_account        | Settings              | Notifications                   |
        | my_vouchers       | Vouchers              | Notifications                   |
        | see_vouchers      | Store                 | Notifications                   |
        | points_list       | Token History         | Notifications / Home            |
        | tutorials         | Tutorials / How-To    | Notifications                   |
        | step_tutorials    | How-To                | Notifications                   |
        | video_tutorials   | Watch videos          | Notifications                   |
        | invite_screen     | Notifications / Home  | -                               |
        | active_submission | Shoppix online        | Shoppix online / Notifications  |
        | shoppix_online    | Shoppix online        | Shoppix online / Notifications  |
        | receipts_list     | History               | - / Notifications               |
        | surveys_list      | Surveys               | -                               |
        | home              | Home                  | -                               |
      And user opens another tab and comes back to Home
      Then the bell should count 14 more unread notifications
      When user opens Notifications
      Then the new notifications should be listed with their heading, message, "Just now" or "1 min ago" and the unread icon
      And the bell count should have been the number of unread notifications in the list
      When a notification with a 100-character heading and a 400-character message with emoji and special characters is sent to the account
      And user pulls the list down
      Then the new notification should be on top with the whole heading and message
      And each notification should open its screen and back should go to the screen in the table
      When user goes back to Home, opens another tab and comes back to Home
      Then the bell should show no unread count
      When user opens Notifications
      Then the new notifications should show the read icon

  @notifications_cards
  Rule: Card buttons - A card's button opens its screen; the card text itself does nothing

    # [rewards account] It needs one card of each button (Rewards runs make them: a redeem, a survey and its scratchcard).
    # Start now opens the survey popup; its Cancel returns to Notifications. Android opens the popup over Home, so Cancel
    # leaves Home: defect candidate (discovery 15/12/2026, run nt_abs1), see the known defects.
    @functional
    Scenario: Card buttons - View voucher, Scratch now and Start now open their screen and back returns to Notifications
      Given user is logged in with the rewards account and on Notifications
      Then each card button should open its screen and back should go to the screen in the table
        | Button       | Opens          | Back goes to         |
        | View voucher | Voucher detail | Notifications        |
        | Scratch now  | Scratchcards   | Notifications        |
        | Start now    | Survey popup   | Notifications / Home |
      And tapping the text of a card with a button should keep Notifications open

  @notifications_push
  Rule: Push - A notification also shows on the phone and opens its link

    # Needs a build that can receive push: the BrowserStack iOS build is re-signed (no APNs; resignApp=false needs an
    # enterprise-signed build) and the Android Redmi showed no Shoppix push on 15/12/2026 (not tried on another phone).
    @ignore @push
    Scenario: Push - A notification sent while the app is in the background shows on the phone and opens its link
      Given user is logged in with the notifications account and on Home
      When the app is in the background and a notification with the "faq" link is sent to the account
      Then the phone should show the notification with its heading and message
      When user taps the phone notification
      Then FAQ should open

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # iOS 13.1.0 (261214103901): the count stays the same while Home is open (15/12 and 18/12/2026).
    @ignore @ios
    Scenario: Known defects - The bell counts a new notification while Home stays open
      Given user is logged in with the notifications account and on Home
      When a notification is sent to the account and user stays on Home for 30 seconds
      Then the bell should count 1 more unread notification

    # iOS 13.1.0 (261214103901): after the list was opened, Home still shows the old count until another tab (18/12/2026: 7).
    @ignore @ios
    Scenario: Known defects - Back from Notifications shows no unread count on the bell
      Given user is logged in with the notifications account and on Home
      When a notification is sent to the account
      And user opens another tab and comes back to Home
      And user opens Notifications and goes back to Home
      Then the bell should show no unread count

    # iOS 13.1.0 (261214103901): once History was opened, back from a FAQ notification goes to History (14/12, 15/12/2026).
    @ignore @ios
    Scenario: Known defects - Back from FAQ opened by a notification returns to Notifications after History was visited
      Given user is logged in with the notifications account and on Home
      When a notification for each link below is sent to the account
        | Link          | Opens   | Back goes to  |
        | receipts_list | History | -             |
        | faq           | FAQ     | Notifications |
      Then each notification should open its screen and back should go to the screen in the table

    # iOS 13.1.0 (261214103901): an old "We've already seen this receipt" card links to the receipt of another user
    # (receipts/{id}); tapping it logs the user out (prod issue RECEIPT_MISMATCH_WITH_ANOTHERUSER; new cards open Home).
    @ignore @ios
    Scenario: Known defects - An old "We've already seen this receipt" card does not log the user out
      Given user is logged in with the rewards account and on Notifications
      When user taps the card "We've already seen this receipt 🧾"
      Then the user should still be logged in

    # iOS 13.1.0 (261214103901): at the end of a long list "Loading more notifications..." stays forever (15/12/2026).
    @ignore @ios
    Scenario: Known defects - The end of a long list stops showing "Loading more notifications..."
      Given user is logged in with the rewards account and on Notifications
      When user scrolls to the end of the list
      Then "Loading more notifications..." should not show after 10 seconds

    # Android 14.0.0 (discovery 15/12/2026, runs nt_and1 and nt_abs1; defect candidate waiting for the user's decision):
    # back from Tokens history (points_list notification) goes to Home and Start now opens the survey popup over Home;
    # every other screen goes back to Notifications.
    @ignore @android
    Scenario: Known defects - Tokens history and the survey popup opened from Notifications return to Notifications
      Given user is logged in with the notifications account and on Home
      When a notification for each link below is sent to the account
        | Link        | Opens         | Back goes to  |
        | points_list | Token History | Notifications |
      Then each notification should open its screen and back should go to the screen in the table
      Given user is logged in with the rewards account and on Notifications
      Then each card button should open its screen and back should go to the screen in the table
        | Button    | Opens        | Back goes to  |
        | Start now | Survey popup | Notifications |

    # Android 14.0.0 (runs nt_and1, nt_and2 and probe np_c 18/12/2026): back from the camera opened by "Start snapping"
    # goes to Home, not to Notifications (iOS goes back to Notifications).
    @ignore @android
    Scenario: Known defects - Back from the camera opened by Start snapping returns to Notifications
      Given user is logged in with the empty account and on Home
      When user opens Notifications
      And user taps "Start snapping"
      Then the camera should open, with its tips the first times
      And back from the camera should return to "Notifications"

    # Android 14.0.0 (runs nt_and1, nt_abs1 and probe np_a 18/12/2026): the bell count stays the same when the app comes
    # back from the background; only another tab refreshes it (iOS refreshes it).
    @ignore @android
    Scenario: Known defects - The bell counts a new notification when the app comes back from the background
      Given user is logged in with the notifications account and on Home
      When a notification is sent to the account
      And the app goes to the background and comes back
      Then the bell should count 1 more unread notification

    # Both platforms (server text): "You Shoppix pro!" misses "'re a".
    @ignore
    Scenario: Known defects - The Next Shelf notification says "You're a Shoppix pro!"
      Given user is logged in with the rewards account and on Notifications
      Then no notification should say "You Shoppix pro!"
