using System.Text.RegularExpressions;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Pages.Rewards.RewardsPage;

namespace Shoppix.MobileApp.Automation.Steps.Rewards;

/// <summary>Store, redeeming a voucher, Vouchers and Prize draw.</summary>
public sealed partial class RewardsSteps
{
    private static readonly string[] Chips = { "Food", "Home", "Shopping", "Wallet" };
    private static readonly Regex VoucherCount = new(@"^(\d+) vouchers?$");
    private static readonly Regex OrderReference = new(@"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$", RegexOptions.IgnoreCase);

    private readonly HashSet<string> _selectedChips = new();
    private List<VoucherRow>? _vouchersBefore;
    private RewardsSnapshot? _redeemResult;
    private string _voucherBrand = "";
    private string _voucherValue = "";

    // ---------- Store ----------

    private static List<(string Brand, int From)> ReadBrands(RewardsSnapshot first) =>
        R.ReadWholeList(first, s => BrandTiles(s).Select(t => (t.Brand, t.From)).ToList());

    /// <summary>Opens a brand from the Store (scrolls to it; searches from the top again when it was above).</summary>
    private static RewardsSnapshot OpenBrand(string brand)
    {
        var s = R.Read();
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < 8; i++)
            {
                // A tile at the bottom edge is scrolled up first: a tap there is lost on iOS (run rw_ios_full1, PayPal);
                // one under the nav header is hidden by it (rw_brand_open_185822).
                var (_, height) = R.ScreenSize();
                var tile = BrandTiles(s).FirstOrDefault(t => t.Brand == brand && t.Price.Y2 < height * 88 / 100 && t.Price.Y1 > height * 16 / 100);
                if (tile is not null)
                {
                    R.Tap(tile.Price);
                    var opened = R.WaitFor(x => x.Screen == RewardsScreen.Brand && x.Has(brand), 10);
                    Require(opened is not null, () => $"{brand} did not open from the Store (evidence {Evidence("brand_open")})");
                    return opened!;
                }

                var before = s.Texts;
                R.ScrollListDown();
                s = R.Read();
                if (s.Texts.SequenceEqual(before))
                {
                    break;
                }
            }

            s = R.FlingToTop();
        }

        Require(false, () => $"The Store shows no {brand} (evidence {Evidence("no_brand")})");
        return s;
    }

    /// <summary>Opens a value of the brand that is open.</summary>
    private static RewardsSnapshot OpenValue(string value, RewardsSnapshot brand)
    {
        var row = BrandValues(brand).FirstOrDefault(v => v.Value == value);
        Require(row is not null, () => $"The brand shows no {value} voucher (evidence {Evidence("no_value")})");
        R.Tap(row!.Node);

        // The button loads after the rest of the voucher (a spinner first).
        var voucher = R.WaitFor(s => s.Screen == RewardsScreen.Voucher && (s.Has("Redeem voucher") || s.Has("Get snapping")), 15)
                      ?? R.WaitFor(RewardsScreen.Voucher, 1);
        Require(voucher is not null, () => $"The {value} voucher did not open (evidence {Evidence("value_open")})");
        return voucher!;
    }

    /// <summary>The vouchers on the first screen of Vouchers (empty when there are none).</summary>
    private static List<VoucherRow> FirstVouchers()
    {
        var vouchers = OpenFromLanding("View vouchers", RewardsScreen.Vouchers, RewardsScreen.NoVouchers);
        Require(vouchers is not null, () => $"Vouchers did not open (evidence {Evidence("vouchers_open")})");
        return vouchers!.Screen == RewardsScreen.NoVouchers ? new List<VoucherRow>() : VoucherRows(vouchers);
    }

    [Given($"^user is logged in with the ({Accounts}) account and on the (£\\d+) (.+) voucher$")]
    public void GivenOnVoucher(string account, string value, string brand)
    {
        UseAccount(KindOf(account));
        EnsureTokens(LoginAndGoHome());

        // Only the redeem dialog scenario compares the rewards account's vouchers afterwards; the other accounts cannot
        // redeem, so they have none (any voucher shown afterwards is a change).
        _vouchersBefore = _kind == RewardsAccountKind.Rewards && _scenario.ScenarioInfo.CombinedTags.Contains("redeem_dialog")
            ? FirstVouchers()
            : new List<VoucherRow>();
        var store = OpenFromLanding(R.StoreSection, RewardsScreen.Store);
        Require(store is not null, () => $"The Store did not open (evidence {Evidence("store_open")})");
        (_voucherBrand, _voucherValue) = (brand, value);
        _current = OpenValue(value, OpenBrand(brand));
    }

    [Then("^Store should show these brands in this order$")]
    public void ThenBrandOrder(Table table)
    {
        var expected = table.Rows.Select(r => (r["Brand"], ParseNumber(r["From"]))).ToList();
        var shown = ReadBrands(_current!);
        _checks.Check(shown.SequenceEqual(expected),
            () => $"The Store shows [{string.Join(", ", shown.Select(b => $"{b.Brand} {b.From}"))}] instead of [{string.Join(", ", expected.Select(b => $"{b.Item1} {b.Item2}"))}]");
        _storeBrandCount = shown.Count;
        _storeTop = _current;
        R.FlingToTop();
    }

    private int _storeBrandCount;
    private RewardsSnapshot? _storeTop;

    [Then("^Store should say \"(\\d+ vouchers)\", the vouchers of all its brands$")]
    public void ThenStoreCount(string expected) =>
        CheckVoucherCount(_storeTop ?? R.FlingToTop(), expected, _storeBrandCount, "The Store", exact: false);

    [Then("^Store should say exactly \"(\\d+ vouchers)\"$")]
    public void ThenStoreCountExact(string expected) =>
        CheckVoucherCount(_current!, expected, 0, "The Store", exact: true);

    /// <summary>
    /// The "N vouchers" label counts the vouchers of the brands shown. Android known defect (Rule Known defects): it counts
    /// the brands; accepted there unless <paramref name="exact"/>.
    /// </summary>
    private void CheckVoucherCount(RewardsSnapshot snapshot, string expected, int brands, string where, bool exact)
    {
        var label = snapshot.Nodes.Select(n => VoucherCount.Match(n.Text)).FirstOrDefault(m => m.Success)?.Value;
        var androidDefect = !exact && TestHost.Platform == MobilePlatform.Android && brands > 0 && label == $"{brands} vouchers"
            && label != expected;
        if (androidDefect)
        {
            Console.WriteLine($"Known defect (Android): {where} says \"{label}\" (the brands) instead of \"{expected}\"");
        }

        _checks.Check(label == expected || androidDefect, () => $"{where} says \"{label}\" instead of \"{expected}\"");
    }

    [Then("^the category chips should show these brands$")]
    public void ThenChips(Table table)
    {
        var all = new List<string>();
        foreach (var row in table.Rows)
        {
            var wanted = row["Chips"] == "none" ? new HashSet<string>() : row["Chips"].Split(", ").ToHashSet();
            var top = R.FlingToTop();
            foreach (var chip in Chips.Where(c => wanted.Contains(c) != _selectedChips.Contains(c)))
            {
                R.TapText(chip, top);
                if (!_selectedChips.Remove(chip))
                {
                    _selectedChips.Add(chip);
                }

                Thread.Sleep(400);
            }

            var first = R.WaitFor(s => BrandTiles(s).Count > 0, 6) ?? R.Read();
            var shown = ReadBrands(first).Select(b => b.Brand).ToList();
            if (row["Chips"] == "none")
            {
                all = shown;
                var count = int.Parse(Regex.Match(row["Brands"], @"\d+").Value);
                _checks.Check(shown.Count == count, () => $"No category chip shows {shown.Count} brands instead of all {count}: {string.Join(", ", shown)}");
                CheckVoucherCount(first, row["Vouchers"], shown.Count, "No category chip", exact: false);
                continue;
            }

            var expected = row["Brands"].Split(", ").ToList();
            _checks.Check(shown.SequenceEqual(expected),
                () => $"Chips {row["Chips"]} show [{string.Join(", ", shown)}] instead of [{string.Join(", ", expected)}]");
            CheckVoucherCount(first, row["Vouchers"], expected.Count, $"Chips {row["Chips"]}", exact: false);
        }

        R.FlingToTop();
    }

    [Then("^the brands should show these voucher values$")]
    public void ThenBrandValues(Table table)
    {
        foreach (var row in table.Rows)
        {
            var brand = OpenBrand(row["Brand"]);
            var count = brand.Nodes.FirstOrDefault(n => Regex.IsMatch(n.Text, @"^\d\d vouchers$"))?.Text;
            if (table.ContainsColumn("Vouchers"))
            {
                _checks.Check(count == row["Vouchers"], () => $"{row["Brand"]} says \"{count}\" instead of \"{row["Vouchers"]}\"");
            }

            if (table.ContainsColumn("Values"))
            {
                var shown = string.Join(", ", BrandValues(brand).Select(v => $"{v.Value} {v.Tokens:#,0}"));
                _checks.Check(shown == row["Values"], () => $"{row["Brand"]} shows [{shown}] instead of [{row["Values"]}]");
            }

            Require(BackFrom(RewardsScreen.Brand, RewardsScreen.Store) is not null, () => $"Back from {row["Brand"]} did not return to the Store (evidence {Evidence("brand_back")})");
        }
    }

    [Then("^a voucher value should show the brand, the value, the token cost, \"Terms & Conditions\" and \"Redeem voucher\"$")]
    public void ThenVoucherValue()
    {
        var voucher = OpenValue("£5", OpenBrand("Amazon.co.uk"));
        var missing = new[] { "£5", "Amazon.co.uk", "Token cost", "3,200 tokens", "Terms & Conditions", "Redeem voucher" }
            .Where(t => !voucher.Has(t)).ToList();
        _checks.Check(missing.Count == 0, () => $"The £5 Amazon.co.uk voucher does not show {string.Join(", ", missing)} (evidence {Evidence("voucher_value")})");
    }

    [Then("^the voucher should show \"Get snapping\" and no \"Redeem voucher\"$")]
    public void ThenGetSnapping()
    {
        _checks.Check(_current!.Has("Get snapping") && !_current.Has("Redeem voucher"),
            () => $"A voucher above the balance ({_homeBalance} tokens) shows [{string.Join(" | ", _current!.Texts)}] (evidence {Evidence("get_snapping")})");
    }

    // ---------- Redeem dialog ----------

    [When("^user taps \"Redeem voucher\"$")]
    public void WhenTapRedeem()
    {
        Require(R.TapText("Redeem voucher", R.Read()), () => $"The voucher has no \"Redeem voucher\" (evidence {Evidence("no_redeem")})");
        _current = R.WaitFor(RewardsScreen.RedeemDialog, 8);
        Require(_current is not null, () => $"\"Redeem voucher\" did not open the dialog (evidence {Evidence("redeem_dialog")})");
    }

    [Then("^the dialog should show \"We'll send your £5 Amazon.co.uk voucher to <account email>.\" with Submit and Cancel$")]
    public void ThenDialog()
    {
        var text = DialogText(_voucherBrand);
        _checks.Check(DialogShows(_voucherBrand) && _current!.Has("Submit") && _current.Has("Cancel"),
            () => $"The redeem dialog shows [{string.Join(" | ", _current!.Texts)}] instead of \"{text}\" with Submit and Cancel (evidence {Evidence("redeem_dialog_text")})");
    }

    private string DialogText(string brand) => $"We'll send your {_voucherValue} {brand} voucher to {_account.Email}.";

    /// <summary>The redeem dialog names this voucher and the account email: the old one-line text, or since 14.0.0
    /// (1798455111) "Your £5 Amazon.co.uk voucher will be emailed to:" above an email row the user can change.</summary>
    private bool DialogShows(string brand) =>
        _current!.Has(DialogText(brand)) ||
        (_current.Has($"Your {_voucherValue} {brand} voucher will be emailed to:") && _current.Has(_account.Email));

    /// <summary>Top of the dialog's first text (old or new dialog).</summary>
    private int DialogTextTop() =>
        (_current!.NodeStarting("We'll send your") ?? _current.NodeStarting($"Your {_voucherValue} "))?.Y1 ?? 200;

    [When("^user taps Cancel$")]
    public void WhenCancel() => R.TapText("Cancel", _current);

    [When("^user taps \"Redeem voucher\" and then outside the dialog$")]
    public void WhenTapOutside()
    {
        WhenTapRedeem();
        TapAbove(DialogTextTop());

        // iOS known defect (Rule Known defects): the dialog stays open, so Cancel closes it for the rest of the scenario.
        if (TestHost.Platform == MobilePlatform.Ios && R.WaitFor(s => s.Screen != RewardsScreen.RedeemDialog, 3) is null)
        {
            Console.WriteLine("Known defect (iOS): tapping outside the redeem dialog does not close it; closed with Cancel");
            R.TapText("Cancel", R.Read());
        }
    }

    private static void TapAbove(int dialogTextTop)
    {
        var (w, _) = R.ScreenSize();
        R.Drag(w / 2, dialogTextTop / 3, w / 2, dialogTextTop / 3, 50);
    }

    [Then("^the dialog should close and the voucher should still be shown$")]
    public void ThenDialogClosed()
    {
        var voucher = R.WaitFor(RewardsScreen.Voucher, 6);
        _checks.Check(voucher is not null, () => $"The redeem dialog did not close back to the voucher (evidence {Evidence("dialog_closed")})");
    }

    // ---------- Redeem ----------

    [When("^user redeems the voucher$")]
    public void WhenRedeem() => _redeemResult = Redeem();

    /// <summary>Redeem voucher, Submit, and the result (success page or message). A device-change lock is reset once.</summary>
    private RewardsSnapshot Redeem(bool retried = false)
    {
        WhenTapRedeem();
        R.TapText("Submit", Settled(_current!, "Submit"));
        var result = R.WaitFor(s => s.NodeStarting("Your redemption was successful") is not null || s.Screen == RewardsScreen.Message ||
                                    s.Has(ProfileGate), 25);
        Require(result is not null, () => $"Submit showed no result (evidence {Evidence("redeem_result")})");
        // 14.0.0 (1798455111): an account with an incomplete My Profile cannot redeem (popup with "View profile" / Cancel).
        // Only the empty account (profile never completed) is expected to get it: its Then step checks the gate.
        Require(_kind == RewardsAccountKind.Empty || !result!.Has(ProfileGate),
            () => $"Redeem blocked: \"{ProfileGate}\" - the account's My Profile is not complete (evidence {Evidence("redeem_profile_gate")})");
        var message = string.Join(" ", result!.Texts);
        if (!retried && result.Screen == RewardsScreen.Message && !message.Contains("confirm the email") &&
            !message.Contains("not completed your profile"))
        {
            // The 4-day lock after a device change (BrowserStack gives a new device per session): only reset when it shows.
            Console.WriteLine($"Redeem blocked with \"{message}\" (evidence {Evidence("redeem_blocked")}): resetting the device change");
            RewardsData.ResetDeviceChange(_account.Email);
            R.TapOk(result);

            // iOS leaves the voucher for the Store after this message (probe ri/i40); Android 14.0.0 for the Rewards page
            // (run rv_abs1): back to the voucher through the Store.
            var back = R.WaitForAny(6, RewardsScreen.Voucher, RewardsScreen.Store, RewardsScreen.Brand, RewardsScreen.Landing);
            if (back?.Screen == RewardsScreen.Landing)
            {
                R.TapText("Store", back);
                back = R.WaitForAny(8, RewardsScreen.Store);
                Require(back is not null, () => $"The Store did not open from the Rewards page (evidence {Evidence("store_after_lock")})");
            }

            if (back?.Screen is RewardsScreen.Store or RewardsScreen.Brand)
            {
                _current = OpenValue(_voucherValue, back.Screen == RewardsScreen.Brand ? back : OpenBrand(_voucherBrand));
            }

            return Redeem(true);
        }

        return result;
    }

    private const string ProfileGate = "Complete your profile to redeem your voucher";

    /// <summary>A dialog sliding in: read until <paramref name="text"/> is at the same place twice (fast reads catch it moving).</summary>
    private static RewardsSnapshot Settled(RewardsSnapshot s, string text)
    {
        for (var i = 0; i < 8; i++)
        {
            Thread.Sleep(120);
            var next = R.Read();
            var (a, b) = (s.NodeStarting(text), next.NodeStarting(text));
            s = next;
            if (a is not null && b is not null && a.Y1 == b.Y1 && a.X1 == b.X1)
            {
                break;
            }
        }

        return s;
    }

    [Then("^\"Your redemption was successful! 🎉\" and \"Check your email to claim your voucher.\" should be shown with \"View voucher\"$")]
    public void ThenRedeemSuccess()
    {
        var success = _redeemResult!.NodeStarting("Your redemption was successful! 🎉");
        Require(success is not null,
            () => $"The redeem did not succeed: [{string.Join(" | ", _redeemResult!.Texts)}] (evidence {Evidence("redeem_failed")})");
        _checks.Check(success!.Text.Contains("Check your email to claim your voucher.") && _redeemResult.Has("View voucher"),
            () => $"The redeem success shows [{string.Join(" | ", _redeemResult!.Texts)}]");
    }

    [Then("^Vouchers should show \"£5\", \"Amazon.co.uk\" and today's redemption date at the top$")]
    public void ThenNewVoucherOnTop()
    {
        var rows = FirstVouchers();
        var top = rows.FirstOrDefault();
        _checks.Check(top is not null && top.Value == _voucherValue && top.Brand == _voucherBrand && top.Date == Today,
            () => $"The top voucher is {top}, expected {_voucherValue} {_voucherBrand} on {Today} (evidence {Evidence("new_voucher")})");
        _current = R.Read();
    }

    [Then("^the voucher detail should show the token cost 3,200, the account email, today's date and an order reference$")]
    public void ThenNewVoucherDetail()
    {
        var top = VoucherRows(_current!).FirstOrDefault();
        Require(top is not null, () => $"Vouchers shows no voucher (evidence {Evidence("no_voucher_row")})");
        R.Tap(top!.Row);
        var detail = R.WaitFor(RewardsScreen.VoucherDetail, 10);
        Require(detail is not null, () => $"The voucher detail did not open (evidence {Evidence("voucher_detail")})");
        _checks.Check(detail!.Has("3,200 tokens"), () => $"The new voucher's token cost is not 3,200: [{string.Join(" | ", detail.Texts)}]");
        _checks.Check(DetailValue(detail, "Sent to:") == _account.Email, () => $"The new voucher was sent to \"{DetailValue(detail, "Sent to:")}\"");
        _checks.Check(DetailValue(detail, "Redemption date:") == Today, () => $"The new voucher's date is \"{DetailValue(detail, "Redemption date:")}\"");
        _checks.Check(OrderReference.IsMatch(DetailValue(detail, "Order reference:") ?? ""),
            () => $"The new voucher's order reference is \"{DetailValue(detail, "Order reference:")}\"");
    }

    [Then("^Home and the refreshed Rewards balance should be 3,200 tokens lower$")]
    public void ThenBalanceLower()
    {
        var expected = (_homeBalance ?? 0) - 3200;
        var landing = OpenLanding();
        R.TapRefresh(landing);
        landing = R.WaitFor(s => Balance(s) == expected, 10) ?? R.Read();
        _checks.Check(Balance(landing) == expected, () => $"The refreshed Rewards balance is {Balance(landing)} instead of {expected}");
        var home = GoHome();

        // Home shows the new balance a moment after it is shown again (the lean iOS reads are fast enough to see the old one).
        if (R.HomeBalance(home) != expected)
        {
            home = R.WaitFor(s => R.HomeBalance(s) == expected, 10) ?? home;
        }

        _checks.Check(R.HomeBalance(home) == expected, () => $"Home shows {R.HomeBalance(home)} tokens instead of {expected}");
    }

    [Then("^Tokens history should have a new top entry \"Award Redeemed\" \"Amazon.co.uk\" of \"-3200 tokens\" dated today$")]
    public void ThenRedeemEntry()
    {
        var history = OpenTokensHistory();
        Require(history is not null, () => $"Tokens history did not open (evidence {Evidence("redeem_history")})");
        var top = HistoryEntries(history!).FirstOrDefault();
        _checks.Check(top is { Title: "Award Redeemed", Subtitle: "Amazon.co.uk", Amount: -3200 } && top.Date == Today &&
                      top.BalanceAfter == (_homeBalance ?? 0) - 3200,
            () => $"The top Tokens history entry is {top}, expected Award Redeemed Amazon.co.uk -3200 on {Today}");
    }

    [Then("^\"Complete your profile to redeem your voucher\" should be shown with \"View profile\" and \"Cancel\"$")]
    public void ThenProfileGate()
    {
        var shown = string.Join(" | ", _redeemResult!.Texts);
        ScenarioEvidence.AttachScreen("2. Result: the redeem of an incomplete profile");
        _checks.Check(_redeemResult.Has(ProfileGate) && _redeemResult.Has("View profile") && _redeemResult.Has("Cancel"),
            () => $"The redeem showed [{shown}] instead of \"{ProfileGate}\" with \"View profile\" and \"Cancel\" (evidence {Evidence("redeem_profile_gate")})");
    }

    [Then("^\"View profile\" should open My Profile$")]
    public void ThenViewProfileOpensMyProfile() => ViewProfileOpensMyProfile(strict: false);

    [Then("^\"View profile\" should open My Profile \\(known defect\\)$")]
    public void ThenViewProfileOpensMyProfileStrict() => ViewProfileOpensMyProfile(strict: true);

    private void ViewProfileOpensMyProfile(bool strict)
    {
        // The popup can still slide in: a tap at a moving button's old place lands outside and closes it.
        var popup = Settled(R.Read(), "View profile");
        Require(R.TapText("View profile", popup), () => $"The popup has no \"View profile\" (evidence {Evidence("view_profile")})");
        var opened = PageFactory.MyProfile().IsDisplayed(10);
        ScenarioEvidence.AttachScreen("3. After: \"View profile\" tapped");
        if (!opened && TestHost.Platform == MobilePlatform.Android && !strict)
        {
            // Android 14.0.0 (1798614205): "View profile" only closes the popup (known defect AN-20, user 02/01/2027), checked
            // by its own known-defect scenario.
            Console.WriteLine($"KNOWN DEFECT AN-20: Android \"View profile\" closed the popup and did not open My Profile (evidence {Evidence("view_profile_open")})");
            return;
        }

        _checks.Check(opened, () => $"\"View profile\" did not open My Profile (evidence {Evidence("view_profile_open")})");
    }

    [Then("^\"(Please confirm the email address in the email we just sent you and come back here to get your voucher)\" should be shown$")]
    public void ThenRedeemMessage(string message)
    {
        // iOS shows "Sorry" as a title above "You cannot redeem...".
        var shown = string.Join(", ", _redeemResult!.Texts);
        var passed = _redeemResult.Screen == RewardsScreen.Message &&
                     (_redeemResult.Has(message) || shown.Contains(message, StringComparison.OrdinalIgnoreCase));
        if (!passed && _kind == RewardsAccountKind.Unconfirmed)
        {
            // Its email may have been confirmed: the next run registers a new unconfirmed account.
            RewardsAccounts.SaveUnconfirmed(null, null);
            Console.WriteLine($"The unconfirmed-email account {_account.Email} was not blocked: it is forgotten");
        }

        _checks.Check(passed,
            () => $"The redeem showed [{string.Join(" | ", _redeemResult!.Texts)}] instead of \"{message}\" (evidence {Evidence("redeem_message")})");
    }

    [Then("^the balance and the vouchers should not change$")]
    public void ThenNothingChanged()
    {
        var home = GoHome();
        _checks.Check(R.HomeBalance(home) == _homeBalance, () => $"Home shows {R.HomeBalance(home)} tokens instead of {_homeBalance}");
        var rows = FirstVouchers();
        _checks.Check(rows.Count == _vouchersBefore!.Count && rows.Zip(_vouchersBefore).All(p => p.First.SameVoucher(p.Second)),
            () => $"Vouchers changed: [{string.Join("; ", rows.Take(3))}] instead of [{string.Join("; ", _vouchersBefore!.Take(3))}]");
    }

    // ---------- Vouchers ----------

    private static readonly Regex DateText = new(@"^\d\d/\d\d/\d{4}$");

    [Then("^the vouchers should show \"£<value>\", the brand and \"Redemption date: dd/MM/yyyy\", newest first$")]
    public void ThenVoucherList()
    {
        var first = VoucherRows(_current!);
        var last = VoucherRows(R.FlingToEnd());
        foreach (var row in first.Concat(last))
        {
            _checks.Check(Regex.IsMatch(row.Value, @"^£\d+$") && row.Brand.Length > 0 && DateText.IsMatch(row.Date),
                () => $"A voucher shows \"{row.Value}\" \"{row.Brand}\" \"{row.Date}\"");
        }

        bool NewestFirst(List<DateTime> d) => d.Zip(d.Skip(1)).All(p => p.First >= p.Second);
        List<DateTime> Dates(List<VoucherRow> rows) => rows.Select(r => DateTime.ParseExact(r.Date, "dd/MM/yyyy", null)).ToList();
        var (top, bottom) = (Dates(first), Dates(last));
        _checks.Check(top.Count > 0, () => $"Vouchers shows no voucher (evidence {Evidence("vouchers_empty")})");

        // The two screens are the same when the list fits one screen, so each is checked on its own.
        _checks.Check(NewestFirst(top) && NewestFirst(bottom) && (bottom.Count == 0 || top.Count == 0 || top[0] >= bottom[^1]),
            () => $"Vouchers are not newest first: first screen {string.Join(", ", top.Select(d => d.ToString("dd/MM/yyyy")))}, last screen {string.Join(", ", bottom.Select(d => d.ToString("dd/MM/yyyy")))}");
        _current = R.FlingToTop();
    }

    /// <summary>Opens the first voucher of <paramref name="brand"/> in the first screens of Vouchers (null when not there).</summary>
    private static RewardsSnapshot? OpenVoucherOf(string brand, int screens = 4)
    {
        var s = R.FlingToTop();
        for (var i = 0; i < screens; i++)
        {
            var row = VoucherRows(s).FirstOrDefault(r => r.Brand == brand);
            if (row is not null)
            {
                R.Tap(row.Row);
                return R.WaitFor(RewardsScreen.VoucherDetail, 10);
            }

            R.ScrollListDown();
            s = R.Read();
        }

        return null;
    }

    [Then("^an Amazon.co.uk voucher should show its value, the brand, the token cost, \"Sent to\" the account email, the redemption date, an order reference, the information and \"View voucher\"$")]
    public void ThenAmazonDetail()
    {
        var detail = OpenVoucherOf("Amazon.co.uk");
        Require(detail is not null, () => $"No Amazon.co.uk voucher near the top of Vouchers (evidence {Evidence("no_amazon")})");
        CheckVoucherDetail(detail!, "Amazon.co.uk", true);
        _current = detail;
    }

    private void CheckVoucherDetail(RewardsSnapshot detail, string brand, bool viewVoucher)
    {
        var problems = new List<string>();
        if (!detail.Nodes.Any(n => Regex.IsMatch(n.Text, @"^£\d+$")))
        {
            problems.Add("no value");
        }

        if (!detail.Has(brand))
        {
            problems.Add("no brand");
        }

        if (!detail.Has("Token cost") || !detail.Nodes.Any(n => Regex.IsMatch(n.Text, @"^\d[\d,]* tokens$")))
        {
            problems.Add("no token cost");
        }

        if (DetailValue(detail, "Sent to:") != _account.Email)
        {
            problems.Add($"sent to \"{DetailValue(detail, "Sent to:")}\"");
        }

        if (!DateText.IsMatch(DetailValue(detail, "Redemption date:") ?? ""))
        {
            problems.Add($"redemption date \"{DetailValue(detail, "Redemption date:")}\"");
        }

        if (!OrderReference.IsMatch(DetailValue(detail, "Order reference:") ?? ""))
        {
            problems.Add($"order reference \"{DetailValue(detail, "Order reference:")}\"");
        }

        if (!detail.Has("Information") || string.IsNullOrEmpty(DetailValue(detail, "Information")))
        {
            problems.Add("no information");
        }

        if (detail.Has("View voucher") != viewVoucher)
        {
            problems.Add(viewVoucher ? "no \"View voucher\"" : "a \"View voucher\"");
        }

        _checks.Check(problems.Count == 0, () => $"The {brand} voucher detail has {string.Join(", ", problems)} (evidence {Evidence("detail_" + brand)})");
    }

    [Then("^\"View voucher\" should open the voucher page and back should return to the detail$")]
    public void ThenViewVoucher()
    {
        Require(R.TapText("View voucher", _current), () => "The voucher detail has no \"View voucher\"");
        var page = R.WaitFor(s => s.Screen != RewardsScreen.VoucherDetail && s.Texts.Count > 0, 12);
        _checks.Check(page is not null, () => $"\"View voucher\" did not open the voucher page (evidence {Evidence("view_voucher")})");

        // iOS opens the voucher page in Safari (runs fr_ios_rest2 and rw_ios_f1): the user goes back with the status bar's
        // "◀ Shoppix", which brings the app to the front.
        if (page is not null && page.Source.Contains("com.apple.mobilesafari", StringComparison.Ordinal))
        {
            StepHelpers.ActivateApp();
            _checks.Check(R.WaitFor(RewardsScreen.VoucherDetail, 8) is not null,
                () => $"Back to Shoppix from the voucher page in Safari did not show the detail (evidence {Evidence("view_voucher_back")})");
            return;
        }

        _checks.Check(BackFrom(page?.Screen ?? RewardsScreen.Unknown, RewardsScreen.VoucherDetail) is not null,
            () => $"Back from the voucher page did not return to the detail (evidence {Evidence("view_voucher_back")})");
    }

    [Then("^a PayPal voucher should show the same details without \"View voucher\"$")]
    public void ThenPayPalDetail()
    {
        BackTo(RewardsScreen.Vouchers);
        var detail = OpenVoucherOf("PayPal");
        if (detail is null)
        {
            // The account keeps a PayPal voucher: redeemed once when none is near the top any more.
            var store = OpenFromLanding(R.StoreSection, RewardsScreen.Store);
            Require(store is not null, () => $"The Store did not open (evidence {Evidence("store_paypal")})");
            _current = OpenValue("£5", OpenBrand("PayPal"));
            var result = Redeem();
            Require(result.NodeStarting("Your redemption was successful") is not null,
                () => $"Redeeming a PayPal voucher failed: [{string.Join(" | ", result.Texts)}] (evidence {Evidence("paypal_redeem")})");
            FirstVouchers();
            detail = OpenVoucherOf("PayPal", 1);
        }

        Require(detail is not null, () => $"No PayPal voucher in Vouchers (evidence {Evidence("no_paypal")})");
        CheckVoucherDetail(detail!, "PayPal", false);
    }

    [Then("^Vouchers should show \"No vouchers yet.\"$")]
    public void ThenNoVouchers()
    {
        _checks.Check(_current!.Screen == RewardsScreen.NoVouchers,
            () => $"Vouchers without vouchers shows [{string.Join(" | ", _current!.Texts)}] (evidence {Evidence("no_vouchers")})");
    }

    [Then("^\"Go to store\" should open Store and back should return to Vouchers$")]
    public void ThenGoToStore()
    {
        Require(R.TapText("Go to store", _current), () => $"Vouchers has no \"Go to store\" (evidence {Evidence("go_to_store")})");
        _checks.Check(R.WaitFor(RewardsScreen.Store, 10) is not null, () => $"\"Go to store\" did not open the Store (evidence {Evidence("go_to_store_open")})");
        _checks.Check(BackFrom(RewardsScreen.Store, RewardsScreen.NoVouchers) is not null, () => $"Back from the Store did not return to Vouchers (evidence {Evidence("store_back")})");
    }

    // ---------- Known defects ----------

    [Then("^every place the dialog points to for changing the email should exist in the app$")]
    public void ThenDialogPathsExist()
    {
        var text = _current!.Texts.FirstOrDefault(t => t.StartsWith("To change your email", StringComparison.Ordinal)) ?? "";
        R.TapText("Cancel", _current);
        var places = Regex.Matches(text, @"go to (.+?),? before").Cast<Match>()
            .SelectMany(m => m.Groups[1].Value.Split('→').Select(p => p.Trim())).Skip(1).ToList();
        GoHome();
        Home.OpenSettingsFromHome();
        var settings = R.WaitFor(s => s.Has("Change password") || s.Has("Change email"), 10) ?? R.Read();
        var missing = places.Where(p => !settings.Has(p)).ToList();
        _checks.Check(missing.Count == 0, () => $"The redeem dialog says \"{text}\", but Settings has no {string.Join(", ", missing)}");
    }


    // ---------- Prize draw ----------

    [Then("^Prize draw should show \"See what's up for grabs this week\" with every prize's tokens and number of prizes$")]
    public void ThenPrizes()
    {
        var s = _current!;
        var amounts = s.Nodes.Where(n => Regex.IsMatch(n.Text, @"^\d[\d,]*$") &&
                                         s.Nodes.Any(t => t.Text == "tokens" && Math.Abs(t.CenterY - n.CenterY) < n.Height * 2)).ToList();
        var counts = s.Texts.Where(t => Regex.IsMatch(t, @"^\d+x prizes up for grabs$|^\d+x$")).ToList();
        _checks.Check(s.Has("See what's up for grabs this week") && amounts.Count > 0 && counts.Count == amounts.Count,
            () => $"Prize draw shows [{string.Join(" | ", s.Texts)}]: {amounts.Count} prizes with tokens, {counts.Count} numbers of prizes (evidence {Evidence("prizes")})");
    }

    [Then("^Prize draw should explain \"How the draw works\": \"Email receipts\" give \"2 entries\" and \"Camera or gallery receipts\" \"1 entry\"$")]
    public void ThenHowItWorks()
    {
        _current = R.Read() is { } top && top.Has("Camera or gallery receipts") ? top : ScrollRead();
        var s = _current;
        _checks.Check(s.Has("How the draw works") && s.Has("Email receipts") && s.Has("2 entries") &&
                      s.Has("Camera or gallery receipts") && s.Has("1 entry"),
            () => $"Prize draw explains [{string.Join(" | ", s.Texts)}] (evidence {Evidence("how_it_works")})");
    }

    [Then("^Prize draw should show \"Last week's winners\" with at least one winner$")]
    public void ThenWinners()
    {
        var s = R.FlingToEnd();
        var title = s.Node("Last week's winners");
        var winners = title is null ? new List<string>() : s.Nodes.Where(n => n.Y1 > title.Y2 && n.Text.Length > 0).Select(n => n.Text).ToList();
        _checks.Check(winners.Count > 0, () => $"Prize draw shows no winner under \"Last week's winners\" (evidence {Evidence("winners")})");
    }

    private static RewardsSnapshot ScrollRead()
    {
        R.ScrollListDown();
        return R.Read();
    }
}
