# Tokens history (Rewards > Token history or the Home token card): the balance, a type filter (All / Redeemed / Credited),
# a date filter (Last 24 hours / 7 / 30 / 60 / 90 days, with a reset icon) and the entries, newest first. An entry has a
# title, a subtitle, a date (dd/MM/yyyy), "+N tokens" or "-N tokens" and the balance after it.
#
# Accounts: [tokens history account] = an account with a confirmed email, a completed profile and a short history with credited
# and redeemed entries (artifacts/state History entry: iOS BrowserStack akashtesting@test.com, 24 entries on 18/12/2026);
# the rewards account of the run target when it has none (see RewardsLandingPage.feature). Read only.
# [empty account] = an account that never redeems (see Scratchcards.feature).
# Checks inside a scenario do not stop it: its last step reports every failed check.

@rewards @tokens_history
Feature: Rewards - Tokens history

  @tokens_history_list
  Rule: Tokens history list - Every entry is complete and the balances add up

    @ui @functional
    Scenario: Tokens history - Every entry shows its title, date, tokens and the balance after it
      Given user is logged in with the tokens history account and on Tokens history
      Then Tokens history should show the same balance as Rewards
      And every entry should show a title, a subtitle, a date as dd/MM/yyyy, "+N tokens" or "-N tokens" and a balance
      And the entries should be newest first and each balance should be the one below it plus its tokens
      And the top entry balance should be the account balance

  @tokens_history_filters
  Rule: Tokens history filters - Type and date filters show only the matching entries

    @functional
    Scenario: Tokens history - The type filter shows only credited or only redeemed entries
      Given user is logged in with the tokens history account and on Tokens history
      Then the type filter should offer "All", "Redeemed" and "Credited"
      And "Credited" should show only "+" entries and "Redeemed" only "-" entries, such as "Award Redeemed"
      And "All" should show both again

    @functional
    Scenario: Tokens history - The date filter shows only the entries inside the range
      Given user is logged in with the tokens history account and on Tokens history
      Then the date filter should offer "Last 24 hours", "Last 7 days", "Last 30 days", "Last 60 days" and "Last 90 days"
      And each date range should show only and all the entries dated inside it
      And resetting the date filter should remove it and show every entry again

    @functional
    Scenario: Tokens history - Filters combine and leaving the screen resets them
      Given user is logged in with the tokens history account and on Tokens history
      When user filters "Redeemed" with "Last 7 days"
      Then only redeemed entries of the last 7 days should be shown
      When user leaves Tokens history and opens it again
      Then the filters should be back to "All" with no date range

    # [empty account] It never redeems, so "Redeemed" always has no entries.
    @negative @empty_account
    Scenario: Tokens history - A filter without matching entries says so
      Given user is logged in with the empty account and on Tokens history
      When user filters "Redeemed"
      Then Tokens history should show "No results found!" and "There is no data to display. Try changing your filters or date range to see more results."
