# Prize draw (Rewards > "View prize draw" or the first Home banner slide): this week's prizes, how the draw works and last
# week's winners. The prizes change from week to week, so every prize is checked for its tokens and number of prizes.
#
# Accounts: [rewards account] = the Rewards test account of the run target (see RewardsLandingPage.feature). Read only.
# Checks inside a scenario do not stop it: its last step reports every failed check.

@rewards @prize_draw
Feature: Rewards - Prize draw

  @prize_draw_screen
  Rule: Prize draw screen - Prizes, rules and winners

    @ui
    Scenario: Prize draw - Shows this week's prizes, how the draw works and last week's winners
      Given user is logged in with the rewards account and on Prize draw
      Then Prize draw should show "See what's up for grabs this week" with every prize's tokens and number of prizes
      And Prize draw should explain "How the draw works": "Email receipts" give "2 entries" and "Camera or gallery receipts" "1 entry"
      And Prize draw should show "Last week's winners" with at least one winner
      And back should return to Rewards
