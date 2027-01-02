# Receipt history (History tab): the balance card (Redeem now, Token history), status chips All / Approved / Not approved /
# Pending (several can be selected), "Search by store name", a date filter (Last 24 hours / 7 / 30 / 60 / 90 days) and the
# receipts, newest submission first. A row is an approved receipt (store, dd/MM/yyyy, £ total, +N tokens), a pending one
# ("Processing..." or, after a challenge, "Being reviewed") or a rejected one ("Not approved" + the reason). Tapping a row
# opens its details. Discovery: Docs/Receipts/discovery_android.md (iOS: Docs/Receipts/discovery_ios.md).
#
# Accounts: [history account] = the old account with receipts of every status, reason and submit type
# (akash.naykude@wp.numerator.com) - the "History" entry of artifacts/state/receipts_accounts.<RUN_PROFILE>.json.
# [empty account] = an account that never submitted a receipt (the "Empty" entry). Never upload with it.
# Speed (budget 5 min, BrowserStack 7): each scenario walks one screen through all its checks ("one trip, many checks"),
# so the screen is opened and its filters set once. Checks inside a scenario do not stop it: its last step reports every
# failed check.
#
# By design (user, 19/12/2026), so no known defects: Challenge submits at once on a reason tap; the search text is cleared
# when coming back from a receipt (chips and date range stay); search and filters work on the loaded list.

@receipts @receipt_history
Feature: Receipt history

  @history_screen @history_list
  Rule: History screen - The History tab shows the balance, its links, the filters and complete receipts

    @ui @smoke @functional
    Scenario: History screen - Balance card, chips, search, date filter and complete receipts; every link opens its screen
      Given user is logged in with the history account and on History
      Then History should show "My Balance" with the same balance as Home, "Redeem now" and "Token history"
      And History should show the chips "All", "Approved", "Not approved" and "Pending", "Search by store name" and the date filter
      And every receipt on the first 3 screens should be approved, pending or rejected with all its parts
      When user taps "Info" on History
      Then "Sending receipts" should show "Snap receipts", "Email forward", "Upload digital" and "Get Tokens"
      When user goes back
      Then History should be shown
      When user taps "Redeem now" on History
      Then the Store should be shown
      When user goes back
      Then History should be shown
      When user taps "Token history" on History
      Then Tokens history should be shown
      When user goes back
      Then History should be shown
      When user taps "Info" on History
      And user taps "Get Tokens"
      Then Online should show the account's forward address
      When user opens the History tab
      And user taps the back arrow of History
      Then Home should be shown

  @history_status
  Rule: Status chips - Each chip shows only its receipts, chips combine and none selected means All

    @functional
    Scenario: Status chips - Each chip shows only its receipts, two chips show both and unselecting every chip goes back to All
      Given user is logged in with the history account and on History
      When user selects only the "Approved" chip
      Then only approved receipts should be listed
      When user selects only the "Pending" chip
      Then only pending receipts should be listed
      When user selects only the "Not approved" chip
      Then only rejected receipts should be listed
      When user also selects the "Pending" chip
      Then only rejected and pending receipts should be listed
      When user unselects the "Not approved" and "Pending" chips
      Then all receipts should be listed again

  @history_search
  Rule: Search - Search by store name finds a store by part of its name in any case

    @functional @negative
    Scenario: Search - Part of a store name in any case finds the store, an unknown store shows "No Results Found!" and clearing lists all
      Given user is logged in with the history account and on History
      When user searches "tes"
      Then only "Tesco" receipts should be listed
      When user searches "TESCO"
      Then only "Tesco" receipts should be listed
      When user searches "zzq"
      Then History should show "No Results Found!" and "We couldn't find anything matching your search. Please check your spelling and try again."
      When user clears the search
      Then all receipts should be listed again

  @history_date_filter
  Rule: Date filter - A date range lists only the receipts dated inside it, combines with chips and search, and resets

    @functional
    Scenario: Date filter - Each range lists only receipts inside it, combines with a chip and search, survives a receipt and resets
      Given user is logged in with the history account and on History
      Then the date filter should offer "Last 24 hours", "Last 7 days", "Last 30 days", "Last 60 days" and "Last 90 days"
      When user picks the date range "Last 7 days"
      Then the date filter should show "Last 7 days"
      And every approved receipt listed should be dated in the last 7 days
      When user picks the date range "Last 30 days"
      Then the date filter should show "Last 30 days"
      And every approved receipt listed should be dated in the last 30 days
      When user resets the date filter
      Then the date filter should show no range
      And History should list the same receipts as before the date range
      When user selects only the "Approved" chip
      And user picks the date range "Last 90 days"
      And user searches "Amazon"
      Then only "Amazon" receipts should be listed
      And every approved receipt listed should be dated in the last 90 days
      When user picks the date range "Last 24 hours"
      Then History should show "No Results Found!" and "We couldn't find anything matching your search. Please check your spelling and try again."
      When user picks the date range "Last 90 days"
      And user opens the first receipt
      And user goes back
      Then the "Approved" chip and "Last 90 days" should still be selected and the search should be empty
      When user goes to Home and back to History
      Then the "All" chip should be selected, the search empty and the date filter without a range

  @history_details
  Rule: Receipt details - A receipt opens its details: status, store, dates, total, token summary and what can be done

    @functional
    Scenario: Receipt details - An approved snapped or uploaded receipt shows its token summary, image and Challenge reasons
      Given user is logged in with the history account and on History
      When user opens an approved receipt that has a Challenge button
      Then the details should show "Approved", "Your receipt has been approved." and the same store, date and total as its row
      And the token summary should add up to "Total tokens earned" and match the row's tokens
      And the details should show "Receipt sent on:" with a date, "Challenge" and "Receipt image preview"
      When user taps the receipt image
      Then the receipt image should be shown full screen
      When user goes back
      Then the receipt details should show "Approved"
      When user taps "Challenge" on the details
      Then the challenge screen should ask "Why are you disputing the review of this receipt?" with "Date wrong", "Rejected", "Total wrong", "Tokens wrong", "Shop name wrong" and "Other"
      When user goes back
      Then the receipt details should show "Approved"
      And the details should show "Receipt sent on:" with a date, "Challenge" and "Receipt image preview"

    @functional
    Scenario: Receipt details - A pending receipt shows "Pending approval", a rejected one 0 tokens and its reason, and Snap again opens the camera
      Given user is logged in with the history account and on History
      When user selects only the "Pending" chip
      And user opens the first receipt
      Then the receipt details should show "Pending approval"
      And the details should show "Your receipt is being reviewed. We'll notify you once it's approved." and "Receipt image preview"
      When user goes back
      Then the "Pending" chip should still be selected
      When user selects only the "Not approved" chip
      And user opens the first receipt
      Then the details should show "Not approved", "Your receipt has been rejected." and the same reason as its row
      And the token summary should show "Receipt rejected" and 0 tokens in total
      When user taps "Snap again" on the details
      Then the camera should open

  @history_empty
  Rule: Empty history - An account without receipts is pointed to its ways of submitting one

    # [empty account] It never submitted a receipt: never upload with it.
    @ui @functional @empty_account
    Scenario: Empty history - "No Receipts Yet!" offers Submit receipt now with snap, forward and connect
      Given user is logged in with the empty account and on History
      Then History should show "No Receipts Yet!" and "Your receipt will appear here once you get started. Submit a receipt to earn tokens!"
      When user taps "Submit receipt now"
      Then the sheet "Submit a receipt" should offer "Snap your receipt", "Forward your e-receipt" and "Connect retailer"
      When user taps "Connect retailer"
      Then Online should show the account's forward address
      When user opens the History tab
      And user taps "Submit receipt now"
      And user taps "Snap your receipt"
      Then the camera should open

    # iOS: the Android side is known defect RC-01 below.
    @functional @empty_account @ios
    Scenario: Empty history - "Forward your e-receipt" in the Submit a receipt sheet opens the forward screen
      Given user is logged in with the empty account and on History
      When user taps "Submit receipt now"
      And user taps "Forward your e-receipt"
      Then Online should show the account's forward address

  @history_known_defects
  Rule: Known defects - Confirmed by the user, kept until fixed (not run)

    # RC-01 (Android 14.0.0, 2/2 in discovery 19/12/2026; confirmed a defect by the user): the sheet closes, nothing opens.
    # iOS opens the forward screen (passed in the A-Z regression 01/01/2027): checked by the empty history rule.
    @ignore @known_defect @empty_account @android
    Scenario: Known defect - "Forward your e-receipt" in the Submit a receipt sheet opens the forward screen
      Given user is logged in with the empty account and on History
      When user taps "Submit receipt now"
      And user taps "Forward your e-receipt"
      Then Online should show the account's forward address
