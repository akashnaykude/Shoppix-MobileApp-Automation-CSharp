using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using static Shoppix.MobileApp.Automation.Pages.Rewards.RewardsPage;

namespace Shoppix.MobileApp.Automation.Steps.Rewards;

/// <summary>Tokens history: the entries and their balances, the type and date filters.</summary>
public sealed partial class RewardsSteps
{
    private static readonly string[] Types = { "All", "Redeemed", "Credited" };

    private static readonly (string Range, int Days)[] Ranges =
    {
        ("Last 24 hours", 1), ("Last 7 days", 7), ("Last 30 days", 30), ("Last 60 days", 60), ("Last 90 days", 90),
    };

    /// <summary>The date menu is open: it lists every range (a closed filter shows one at most).</summary>
    private static bool DateMenuOpen(RewardsSnapshot s) => Ranges.All(r => s.Has(r.Range));

    private int? _landingBalance;
    private List<HistoryEntry>? _allEntries;

    // The whole unfiltered list of an account as read this run: a later scenario reuses it while the list is unchanged
    // (same first screen and balance), instead of reading the whole paged list again (~35 s on iOS BrowserStack).
    private static (string Email, int? Balance, List<object> Top, List<HistoryEntry> All)? _historyCache;

    private List<HistoryEntry> ReadAllHistory(RewardsSnapshot first)
    {
        var top = HistoryEntries(first).Select(HistoryKey).ToList();
        if (_historyCache is { } cache && cache.Email == _account.Email && cache.Balance == Balance(first) && top.Count > 0 &&
            cache.Top.SequenceEqual(top))
        {
            return cache.All;
        }

        var all = ReadHistory(first);
        _historyCache = (_account.Email, Balance(first), top, all);
        return all;
    }

    private RewardsSnapshot? OpenTokensHistory()
    {
        var landing = OpenLanding();
        _landingBalance = Balance(landing);
        R.TapText("Token history", landing);
        return R.WaitFor(s => s.Screen == RewardsScreen.TokensHistory &&
                              (HistoryEntries(s).Count > 0 || s.Has("No results found!")), 12);
    }

    /// <summary>
    /// All entries of the list as filtered now, read from the top to the end. An entry cut at the top or bottom edge of a
    /// screen is left to the screen that shows it whole; an incomplete entry inside a screen is kept (and reported).
    /// </summary>
    // The running balance makes an entry unique; a read during a scroll can miss its subtitle.
    private static object HistoryKey(HistoryEntry e) => (e.Title, e.Date, e.Amount, e.BalanceAfter);

    private static List<HistoryEntry> ReadHistory(RewardsSnapshot first) =>
        R.ReadWholeList(first, s =>
        {
            var entries = HistoryEntries(s);
            return entries.Where((e, i) => e.Complete || (i > 0 && i < entries.Count - 1)).ToList();
        },
        HistoryKey, R.HistoryRowsOffScreen);

    /// <summary>Waits until the list shows the result of a filter change (two equal reads in a row, or no results).</summary>
    private static RewardsSnapshot WaitForStableList()
    {
        RewardsSnapshot? previous = null;
        var snapshot = R.WaitFor(s =>
        {
            var same = previous is not null && (s.Has("No results found!") ||
                                                HistoryEntries(s).SequenceEqual(HistoryEntries(previous)));
            previous = s;
            return same && s.Screen == RewardsScreen.TokensHistory;
        }, 8);
        return snapshot ?? R.Read();
    }

    /// <summary>Opens a filter menu (type or date) and waits for its <paramref name="option"/>.</summary>
    private static RewardsSnapshot? OpenFilterMenu(bool type, string option)
    {
        // A menu that is still closing would be taken for the filter row.
        var s = R.WaitFor(x => x.Screen == RewardsScreen.TokensHistory && !Types.All(t => x.Has(t)) && !DateMenuOpen(x), 4)
                ?? R.Read();
        var (typeButton, dateButton) = Filters(s);
        var button = type ? typeButton : dateButton;
        Require(button is not null, () => $"Tokens history shows no {(type ? "type" : "date")} filter (evidence {Evidence("no_filter")})");
        R.Tap(button!);
        // An open menu hides the label of the type button, so each option is shown once.
        bool Open(RewardsSnapshot x) => x.Has(option) && (type ? Types.All(t => x.Has(t)) : DateMenuOpen(x));

        // A tap right after the other menu closed can be lost: tapped once more.
        var menu = R.WaitFor(Open, 3);
        if (menu is null)
        {
            R.Tap(button!);
            menu = R.WaitFor(Open, 4);
        }

        return menu;
    }

    private static RewardsSnapshot SelectType(string type)
    {
        var menu = OpenFilterMenu(true, type);
        Require(menu is not null, () => $"The type filter did not open (evidence {Evidence("type_menu")})");
        R.Tap(menu!.Node(type)!);
        R.WaitFor(s => SelectedType(s) == type && !s.Has(Types.First(t => t != type)), 6);
        return WaitForStableList();
    }

    private static RewardsSnapshot SelectRange(string range)
    {
        var menu = OpenFilterMenu(false, range);
        Require(menu is not null, () => $"The date filter did not open (evidence {Evidence("date_menu")})");
        R.TapText(range, menu);
        R.WaitFor(s => SelectedDateRange(s) == range && !s.Has("Last 90 days" == range ? "Last 60 days" : "Last 90 days"), 6);
        return WaitForStableList();
    }

    // ---------- List ----------

    [Then("^Tokens history should show the same balance as Rewards$")]
    public void ThenHistoryBalance()
    {
        var balance = Balance(_current!);
        _checks.Check(balance is not null && balance == _landingBalance, () => $"Tokens history shows {balance} tokens, Rewards {_landingBalance}");
    }

    [Then("^every entry should show a title, a subtitle, a date as dd/MM/yyyy, \"\\+N tokens\" or \"-N tokens\" and a balance$")]
    public void ThenEveryEntry()
    {
        _allEntries = ReadAllHistory(_current!);
        var incomplete = _allEntries.Where(e => !e.Complete).ToList();
        _checks.Check(_allEntries.Count > 0, () => $"Tokens history shows no entry (evidence {Evidence("history_empty")})");
        _checks.Check(incomplete.Count == 0, () => $"{incomplete.Count} Tokens history entries miss a part: {string.Join("; ", incomplete.Take(5))}");
        _checks.Check(_allEntries.All(e => e.Amount != 0), () => "A Tokens history entry has 0 tokens");
    }

    [Then("^the entries should be newest first and each balance should be the one below it plus its tokens$")]
    public void ThenEntriesAddUp()
    {
        var entries = _allEntries!;
        for (var i = 0; i + 1 < entries.Count; i++)
        {
            var (entry, below) = (entries[i], entries[i + 1]);
            _checks.Check(entry.Day >= below.Day, () => $"Tokens history is not newest first: {entry} above {below}");
            _checks.Check(entry.BalanceAfter == below.BalanceAfter + entry.Amount,
                () => $"Tokens history balance does not add up: {entry} above {below}");
        }
    }

    [Then("^the top entry balance should be the account balance$")]
    public void ThenTopBalance()
    {
        var top = _allEntries!.FirstOrDefault();
        _checks.Check(top?.BalanceAfter == Balance(_current!), () => $"The top entry {top} does not end at the balance {Balance(_current!)}");
    }

    // ---------- Type filter ----------

    [Then("^the type filter should offer \"All\", \"Redeemed\" and \"Credited\"$")]
    public void ThenTypeOptions()
    {
        _checks.Check(SelectedType(R.Read()) == "All", () => $"The type filter starts at \"{SelectedType(R.Read())}\" instead of \"All\"");
        var menu = OpenFilterMenu(true, "Credited");
        _checks.Check(menu is not null, () => $"The type filter does not offer All, Redeemed and Credited (evidence {Evidence("type_options")})");
        if (menu is not null)
        {
            // Closes the menu without changing the filter.
            if (menu.Node("All") is { } all)
            {
                R.Tap(all);
                R.WaitFor(s => s.Screen == RewardsScreen.TokensHistory && !s.Has("Credited"), 4);
            }
        }
    }

    [Then("^\"Credited\" should show only \"\\+\" entries and \"Redeemed\" only \"-\" entries, such as \"Award Redeemed\"$")]
    public void ThenCreditedRedeemed()
    {
        var credited = ReadHistory(SelectType("Credited"));
        _checks.Check(credited.Count > 0 && credited.All(e => e.Amount > 0),
            () => $"\"Credited\" shows {credited.Count} entries, {credited.Count(e => e.Amount <= 0)} not credited: {string.Join("; ", credited.Where(e => e.Amount <= 0).Take(3))}");
        var redeemed = ReadHistory(SelectType("Redeemed"));
        _checks.Check(redeemed.Count > 0 && redeemed.All(e => e.Amount < 0),
            () => $"\"Redeemed\" shows {redeemed.Count} entries, {redeemed.Count(e => e.Amount >= 0)} not redeemed");
        _checks.Check(redeemed.Any(e => e.Title == "Award Redeemed"), () => "\"Redeemed\" shows no \"Award Redeemed\" entry");
        _creditedCount = credited.Count;
        _redeemedCount = redeemed.Count;
    }

    private int _creditedCount;
    private int _redeemedCount;

    [Then("^\"All\" should show both again$")]
    public void ThenAllAgain()
    {
        var all = ReadHistory(SelectType("All"));
        _checks.Check(all.Count == _creditedCount + _redeemedCount && all.Any(e => e.Amount > 0) && all.Any(e => e.Amount < 0),
            () => $"\"All\" shows {all.Count} entries, \"Credited\" {_creditedCount} + \"Redeemed\" {_redeemedCount}");
    }

    // ---------- Date filter ----------

    [Then("^the date filter should offer \"Last 24 hours\", \"Last 7 days\", \"Last 30 days\", \"Last 60 days\" and \"Last 90 days\"$")]
    public void ThenDateOptions()
    {
        _allEntries = ReadAllHistory(_current!);
        var menu = OpenFilterMenu(false, "Last 90 days");
        var missing = Ranges.Select(r => r.Range).Where(r => menu is null || !menu.Has(r)).ToList();
        _checks.Check(missing.Count == 0, () => $"The date filter does not offer {string.Join(", ", missing)} (evidence {Evidence("date_options")})");
        if (menu is not null && DateReset(menu) is { } reset)
        {
            // Closes the menu without choosing a range.
            R.Tap(reset);
            R.WaitFor(s => s.Screen == RewardsScreen.TokensHistory && !DateMenuOpen(s), 4);
        }
    }

    /// <summary>
    /// What removes the date filter in its open menu: the reset icon right of the "Date filter" title on Android, the
    /// "Date filter" option above "Last 24 hours" on iOS (probe ri/i17-i18).
    /// </summary>
    private static UiNode? DateReset(RewardsSnapshot menu)
    {
        foreach (var title in menu.Nodes.Where(n => n.Text == "Date filter"))
        {
            var icon = menu.Nodes.Where(n => n.Clickable && n.X1 >= title.X2 - 4 && n.Y1 < title.Y2 && n.Y2 > title.Y1)
                .OrderBy(n => n.X1).FirstOrDefault();
            if (icon is not null)
            {
                return icon;
            }
        }

        var first = menu.Node("Last 24 hours");
        return first is null ? null
            : menu.Nodes.LastOrDefault(n => n.Clickable && n.Text == "Date filter" && n.Y2 <= first.Y1 + 4 &&
                                            n.Y1 >= first.Y1 - (first.Height * 2));
    }

    [Then("^each date range should show only and all the entries dated inside it$")]
    public void ThenEachRange()
    {
        foreach (var (range, days) in Ranges)
        {
            var shown = ReadHistory(SelectRange(range));
            CheckRange(range, days, shown, _allEntries!);
        }
    }

    /// <summary>
    /// The entries of a range are the newest entries of the whole list down to the range start. Dates have no time, so the
    /// day the range starts on may be in or out.
    /// </summary>
    private void CheckRange(string range, int days, List<HistoryEntry> shown, List<HistoryEntry> all)
    {
        var start = Shoppix.MobileApp.Automation.Support.DeviceClock.UkNow.Date.AddDays(-days);
        var outside = shown.Where(e => e.Day < start).ToList();
        _checks.Check(outside.Count == 0, () => $"\"{range}\" shows entries before {start:dd/MM/yyyy}: {string.Join("; ", outside.Take(3))}");
        var prefix = all.Take(shown.Count).ToList();
        _checks.Check(prefix.Select(HistoryKey).SequenceEqual(shown.Select(HistoryKey)),
            () => $"\"{range}\" shows {shown.Count} entries that are not the newest {shown.Count} of the whole list");
        var missing = all.Skip(shown.Count).Where(e => e.Day > start).ToList();
        _checks.Check(missing.Count == 0,
            () => $"\"{range}\" leaves out {missing.Count} entries after {start:dd/MM/yyyy}, e.g. {string.Join("; ", missing.Take(3))}");
    }

    [Then("^resetting the date filter should remove it and show every entry again$")]
    public void ThenResetDate()
    {
        var menu = OpenFilterMenu(false, "Last 24 hours");
        Require(menu is not null, () => $"The date filter did not open (evidence {Evidence("date_menu_reset")})");
        var reset = DateReset(menu!);
        Require(reset is not null, () => $"The date filter has no reset (evidence {Evidence("no_reset")})");
        R.Tap(reset!);
        var after = R.WaitFor(s => SelectedDateRange(s) is null && !DateMenuOpen(s), 6) ?? R.Read();
        _checks.Check(SelectedDateRange(after) is null, () => $"After the reset the date filter still shows \"{SelectedDateRange(after)}\"");
        var all = ReadHistory(WaitForStableList());
        _checks.Check(all.Select(HistoryKey).SequenceEqual(_allEntries!.Select(HistoryKey)), () => $"After the reset Tokens history shows {all.Count} entries instead of all {_allEntries!.Count}");
    }

    // ---------- Combined filters ----------

    [When("^user filters \"(All|Redeemed|Credited)\"$")]
    public void WhenFilter(string type) => _current = SelectType(type);

    [When("^user filters \"(All|Redeemed|Credited)\" with \"(Last \\w+ \\w+)\"$")]
    public void WhenFilterWithRange(string type, string range)
    {
        SelectType(type);
        _current = SelectRange(range);
    }

    [Then("^only redeemed entries of the last 7 days should be shown$")]
    public void ThenRedeemedLast7()
    {
        var shown = ReadHistory(_current!);
        var start = Shoppix.MobileApp.Automation.Support.DeviceClock.UkNow.Date.AddDays(-7);
        var wrong = shown.Where(e => e.Amount >= 0 || e.Day < start).ToList();
        _checks.Check(wrong.Count == 0, () => $"\"Redeemed\" + \"Last 7 days\" shows {string.Join("; ", wrong.Take(3))}");
    }

    [When("^user leaves Tokens history and opens it again$")]
    public void WhenReopenHistory()
    {
        var landing = BackFrom(RewardsScreen.TokensHistory, RewardsScreen.Landing);
        Require(landing is not null, () => $"Back from Tokens history did not return to Rewards (evidence {Evidence("history_back")})");
        R.TapText("Token history", landing);
        _current = R.WaitFor(RewardsScreen.TokensHistory, 12);
        Require(_current is not null, () => $"Tokens history did not open again (evidence {Evidence("history_again")})");
    }

    [Then("^the filters should be back to \"All\" with no date range$")]
    public void ThenFiltersReset()
    {
        _checks.Check(SelectedType(_current!) == "All" && SelectedDateRange(_current!) is null,
            () => $"Tokens history opened again with \"{SelectedType(_current!)}\" and \"{SelectedDateRange(_current!)}\"");
    }

    [Then("^Tokens history should show \"No results found!\" and \"There is no data to display. Try changing your filters or date range to see more results.\"$")]
    public void ThenNoResults()
    {
        var s = R.Read();
        _checks.Check(s.Has("No results found!") &&
                      s.Has("There is no data to display. Try changing your filters or date range to see more results.") &&
                      HistoryEntries(s).Count == 0,
            () => $"The empty filter result shows [{string.Join(" | ", s.Texts)}] (evidence {Evidence("no_results")})");
    }
}
