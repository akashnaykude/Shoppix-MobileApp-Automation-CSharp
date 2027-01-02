# Store (Rewards > Store): category chips (Food, Home, Shopping, Wallet) and the voucher brands, alphabetical, each "From <lowest
# price> tokens". A brand shows "<NN> vouchers" and its values (£) with token prices; a value opens its voucher with the token
# cost and "Redeem voucher" (see RedeemVoucher.feature) or "Get snapping" when the balance is too low.
#
# Accounts: [rewards account] = the Rewards test account of the run target (see RewardsLandingPage.feature). Read only.
# [empty account] = see Scratchcards.feature; its balance stays between 3,200 and 11,500 tokens (topped up when lower).
# Love2Shop was disabled in Manage Shoppix on 18/12/2026 morning and enabled again with 3 vouchers from 3,200 tokens (user,
# 18/12/2026): 13 brands, 38 vouchers.
# Checks inside a scenario do not stop it: its last step reports every failed check.

@rewards @store
Feature: Rewards - Store

  @store_brands
  Rule: Store brands - Every brand, the category chips and the voucher values

    @ui @functional
    Scenario: Store - Shows every voucher brand in alphabetical order with its lowest price
      Given user is logged in with the rewards account and on Store
      Then Store should show these brands in this order
        | Brand        | From   |
        | Amazon.co.uk | 3,200  |
        | Apple        | 11,500 |
        | Argos        | 3,200  |
        | B&Q          | 3,200  |
        | Caffè Nero   | 6,000  |
        | Costa        | 3,200  |
        | Deliveroo    | 8,800  |
        | Ikea         | 3,200  |
        | Just Eat     | 8,800  |
        | Love2Shop    | 3,200  |
        | PayPal       | 3,400  |
        | Starbucks    | 3,200  |
        | Uber Eats    | 8,800  |
      And Store should say "38 vouchers", the vouchers of all its brands

    @functional
    Scenario: Store - Category chips show the brands of any selected category
      Given user is logged in with the rewards account and on Store
      Then the category chips should show these brands
        | Chips      | Brands                                                                   | Vouchers    |
        | Home       | B&Q, Ikea                                                                | 6 vouchers  |
        | Shopping   | Amazon.co.uk, Apple, Argos, Love2Shop                                    | 11 vouchers |
        | Wallet     | PayPal                                                                   | 5 vouchers  |
        | Food       | Caffè Nero, Costa, Deliveroo, Just Eat, Starbucks, Uber Eats             | 16 vouchers |
        | Food, Home | B&Q, Caffè Nero, Costa, Deliveroo, Ikea, Just Eat, Starbucks, Uber Eats  | 22 vouchers |
        | none       | all 13 brands                                                            | 38 vouchers |

    # The brand's own voucher count ("05 vouchers") is checked in the known defects rule (Android shows the Store total).
    @functional
    Scenario: Store - A brand shows its voucher values and "From" is the lowest price
      Given user is logged in with the rewards account and on Store
      Then the brands should show these voucher values
        | Brand        | Values                                                  |
        | Amazon.co.uk | £5 3,200, £10 6,000, £15 8,800, £20 11,500, £25 14,200  |
        | PayPal       | £5 3,400, £10 6,300, £15 9,200, £20 12,000, £25 14,700  |
        | Apple        | £20 11,500                                              |
      And a voucher value should show the brand, the value, the token cost, "Terms & Conditions" and "Redeem voucher"

    @negative @empty_account
    Scenario: Store - A voucher that costs more than the balance offers "Get snapping" instead of redeeming
      Given user is logged in with the empty account and on the £20 Apple voucher
      Then the voucher should show "Get snapping" and no "Redeem voucher"
      And "Get snapping" should open the receipt camera

  # Fixed app defect (Android counted the brands; passed on Android 14.0.0 in the A-Z regression 01/01/2027).
  Rule: Store count

    @ui
    Scenario: Store - The Store counts the vouchers of its brands, not the brands
      Given user is logged in with the rewards account and on Store
      Then Store should say exactly "38 vouchers"

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # Android 14.0.0 (1798614205) (defect confirmed by the user 01/01/2027, seen 2x: runs rg_L_rewards, rr_B_rewards): every
    # brand page says "38 vouchers" (the Store total) instead of its own count; iOS shows the brand's count.
    @ignore @ui @android
    Scenario: Known defects - A brand page counts its own vouchers, not all the vouchers of the Store
      Given user is logged in with the rewards account and on Store
      Then the brands should show these voucher values
        | Brand        | Vouchers    |
        | Amazon.co.uk | 05 vouchers |
        | PayPal       | 05 vouchers |
        | Apple        | 01 vouchers |
