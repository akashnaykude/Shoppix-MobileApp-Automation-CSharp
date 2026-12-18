using System.Text.RegularExpressions;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Rewards;

/// <summary>Scratchcards: the grid, winning / losing cards, a half-scratched card and no scratchcards.</summary>
public sealed partial class RewardsSteps
{
    private int? _prize;

    // Prizes of an account's open cards by grid position (top to bottom, left to right) as read this run, null = not read.
    // The grid keeps its order, so a later scenario opens a card with the wanted prize at once. Reset when the number of
    // cards changes in another way than a card scratched here.
    private static readonly Dictionary<string, List<int?>> GridPrizes = new(StringComparer.OrdinalIgnoreCase);

    private static List<int?> PrizesOf(string email, int count)
    {
        if (!GridPrizes.TryGetValue(email, out var prizes) || prizes.Count != count)
        {
            prizes = Enumerable.Repeat<int?>(null, count).ToList();
            GridPrizes[email] = prizes;
        }

        return prizes;
    }

    /// <summary>
    /// Finds a card whose prize fits <paramref name="wanted"/> and scratches it. A card shows its prize in the tree under
    /// the scratch layer, and that prize is what scratching gives (probe rd/k2-k3, 14/12/2026; again on 14.0.0, probe rwp
    /// 18/12/2026), so cards are opened and read without using them up: the ones already known to fit first, then the
    /// unread ones over the whole grid (the first screen can hold only losing cards). When none fits, up to 2 more cards
    /// are earned with surveys.
    /// </summary>
    private RewardsSnapshot ScratchCard(Func<int, bool> wanted, RewardsSnapshot list)
    {
        var seen = new List<int?>();
        for (var earned = 0; ; earned++)
        {
            // The header shows before the grid (run rw_and_full1: no card was tried).
            list = WaitForCards(list);
            if (!R.PrizeShownBeforeScratch)
            {
                var (found, after) = ScratchUntil(wanted, list, seen);
                if (found is not null)
                {
                    return found;
                }

                list = after;
            }
            else
            {
                var prizes = PrizesOf(_account.Email, Math.Max(_homeCards, RewardsPage.CardButtons(list).Count));
                var order = Enumerable.Range(0, prizes.Count).Where(i => prizes[i] is { } known && wanted(known))
                    .Concat(Enumerable.Range(0, prizes.Count).Where(i => prizes[i] is null)).ToList();
                foreach (var i in order)
                {
                    var card = OpenCardAt(list, i, prizes.Count);
                    Require(card is not null, () => $"Scratchcard {i + 1} of {prizes.Count} did not open (evidence {Evidence("card_open")})");
                    var prize = RewardsPage.CardPrize(card!)
                                ?? (R.WaitFor(s => RewardsPage.CardPrize(s) is not null, 5) is { } shown ? RewardsPage.CardPrize(shown) : null);
                    seen.Add(prize);
                    prizes[i] = prize;
                    if (prize is { } p && wanted(p))
                    {
                        _prize = p;
                        prizes.RemoveAt(i);
                        return ScratchOpenCard();
                    }

                    var back = BackFrom(RewardsScreen.ScratchCard, RewardsScreen.Scratchcards);
                    Require(back is not null, () => $"Back from a card did not return to Scratchcards (evidence {Evidence("card_back")})");
                    list = WaitForCards(back!);
                }
            }

            Require(_kind == RewardsAccountKind.Rewards && earned < 2,
                () => $"No scratchcard with the wanted prize: the {seen.Count} cards seen have {string.Join(", ", seen)} tokens (evidence {Evidence("no_card")})");
            GoHome();
            EnsureScratchcards(_homeCards + 1, R.Read());

            // Surveys add tokens too: the balance the scratch is compared with is the one after them.
            _balanceBefore = _homeBalance ?? _balanceBefore;
            list = OpenScratchcardsFromHome(GoHome())!;
        }
    }

    /// <summary>
    /// iOS: a card's prize is only known once it is scratched (probe ri/i21-i24), so cards are scratched one by one until
    /// one fits. A card used up for nothing moves the later checks' starting point (balance and number of cards).
    /// </summary>
    private (RewardsSnapshot? Found, RewardsSnapshot List) ScratchUntil(Func<int, bool> wanted, RewardsSnapshot list, List<int?> seen)
    {
        while (RewardsPage.CardButtons(list).Count > 0)
        {
            var card = OpenCard(list, 0);
            Require(card is not null, () => $"A scratchcard did not open (evidence {Evidence("card_open")})");
            var result = ScratchOpenCard();
            var tokens = RewardsPage.ResultTokens(result) ?? -1;
            seen.Add(tokens);
            if (wanted(tokens))
            {
                _prize = tokens;
                return (result, list);
            }

            _balanceBefore += Math.Max(tokens, 0);
            _homeCards--;
            var back = BackFrom(RewardsScreen.ScratchResult, RewardsScreen.Scratchcards, RewardsScreen.NoScratchcards);
            Require(back is not null, () => $"Back from a scratched card did not return to Scratchcards (evidence {Evidence("card_back")})");
            list = WaitForCards(back!);
        }

        return (null, list);
    }

    /// <summary>The Scratchcards list once its cards show (the list as it is when none shows within a few seconds).</summary>
    private static RewardsSnapshot WaitForCards(RewardsSnapshot list) =>
        RewardsPage.CardButtons(list).Count > 0 ? list
            : R.WaitFor(s => RewardsPage.CardButtons(s).Count > 0 || s.Screen == RewardsScreen.NoScratchcards, 8) ?? list;

    /// <summary>Opens the <paramref name="index"/>th visible card and waits for its prize.</summary>
    private static RewardsSnapshot? OpenCard(RewardsSnapshot list, int index)
    {
        var buttons = RewardsPage.CardButtons(list);
        if (index >= buttons.Count)
        {
            return null;
        }

        R.Tap(buttons[index]);
        return R.WaitFor(RewardsScreen.ScratchCard, 10);
    }

    /// <summary>
    /// Opens card <paramref name="index"/> (grid order, 2 per row) of <paramref name="count"/>. Back from a card shows the
    /// grid at its top (probe rwp, 18/12/2026). Rows of the first screen are tapped as they are; rows of the last screen
    /// after a fling to the end (counted from the bottom row); other rows after a slow drag that puts the row where the
    /// last full row of the first screen was.
    /// </summary>
    private static RewardsSnapshot? OpenCardAt(RewardsSnapshot list, int index, int count)
    {
        if (list.NodeStarting("Your scratchcards are here") is null)
        {
            list = WaitForCards(R.FlingToTop());
        }

        var rows = RowsOf(list);
        if (rows.Count == 0)
        {
            return null;
        }

        var (row, column) = (index / 2, index % 2);
        var lastRow = (count - 1) / 2;
        int? y = null;
        var grid = list;
        if (row < rows.Count)
        {
            y = rows[row];
        }
        else if (rows.Count >= 2)
        {
            var pitch = rows[1] - rows[0];
            if (row > lastRow - rows.Count)
            {
                grid = R.FlingToEnd();
                var end = RowsOf(grid);
                y = end.Count == 0 ? null : NearestRow(end, end[^1] - ((lastRow - row) * pitch), pitch);
            }
            else
            {
                var (w, h) = R.ScreenSize();
                var from = rows[^1];
                for (var distance = (row - (rows.Count - 1)) * pitch; distance > 0;)
                {
                    var step = Math.Min(distance, from - (h * 20 / 100));
                    R.Drag(w / 2, from, w / 2, from - step, 600, 250);
                    distance -= step;
                }

                grid = R.Read();
                y = NearestRow(RowsOf(grid), rows[^1], pitch);
            }
        }

        var button = y is null ? null
            : RewardsPage.CardButtons(grid).Where(b => b.Y1 == y).OrderBy(b => b.X1).ElementAtOrDefault(column);
        if (button is null)
        {
            return null;
        }

        R.Tap(button);
        return R.WaitFor(RewardsScreen.ScratchCard, 10);
    }

    private static List<int> RowsOf(RewardsSnapshot grid) =>
        RewardsPage.CardButtons(grid).Select(b => b.Y1).Distinct().OrderBy(y => y).ToList();

    private static int? NearestRow(List<int> rows, int y, int pitch) =>
        rows.Where(r => Math.Abs(r - y) < pitch / 2).Cast<int?>().FirstOrDefault();

    private static RewardsSnapshot ScratchOpenCard()
    {
        R.Scratch();
        var result = R.WaitFor(RewardsScreen.ScratchResult, 10);
        if (result is null)
        {
            R.Scratch();
            result = R.WaitFor(RewardsScreen.ScratchResult, 10);
        }

        Require(result is not null, () => $"Scratching did not show the result (evidence {Evidence("scratch")})");
        return result!;
    }

    // ---------- Grid ----------

    [Then("^Scratchcards should show \"Your scratchcards are here! 🎉\"$")]
    public void ThenScratchcardsHeader()
    {
        _checks.Check(_current!.Has("Your scratchcards are here! 🎉"),
            () => $"Scratchcards shows [{string.Join(" | ", _current!.Texts.Take(6))}] (evidence {Evidence("cards_header")})");
    }

    [Then("^every card should show \"Your reward\", \"Available until <date>\" and \"Scratch now\"$")]
    public void ThenEveryCard()
    {
        var buttons = RewardsPage.CardButtons(_current!);
        var until = new Regex(@"^Available until [A-Z][a-z]{2} \d{1,2}$");
        foreach (var button in buttons)
        {
            var above = _current!.Nodes.Where(n => n.Y2 <= button.Y1 + 2 && n.Y1 >= button.Y1 - (button.Height * 8) &&
                                                   n.CenterX > button.X1 - button.Height * 3 && n.CenterX < button.X2 + button.Height * 3)
                .Select(n => n.Text).ToList();
            _checks.Check(above.Contains("Your reward") && above.Any(until.IsMatch),
                () => $"A card shows [{string.Join(" | ", above.Where(t => t.Length > 0))}] instead of \"Your reward\", \"Available until <Mon d>\" (evidence {Evidence("card_texts")})");
        }

        _checks.Check(buttons.Count > 0, () => $"Scratchcards shows no card (evidence {Evidence("no_cards")})");
    }

    [Then("^the number of cards should match the Home scratchcard button$")]
    public void ThenCardCount()
    {
        var count = R.CountCards(_current!);
        _checks.Check(count == _homeCards, () => $"Scratchcards shows {count} cards, the Home button {_homeCards} (evidence {Evidence("card_count")})");
    }

    // ---------- Winning and losing ----------

    [When("^user scratches a winning card$")]
    public void WhenScratchWinning()
    {
        _balanceBefore = _homeBalance ?? -1;
        _current = ScratchCard(prize => prize > 0, _current!);
        _won = RewardsPage.ResultTokens(_current) ?? -1;
    }

    [When("^user scratches a losing card$")]
    public void WhenScratchLosing()
    {
        _balanceBefore = _homeBalance ?? -1;
        _current = ScratchCard(prize => prize == 0, _current!);
        _won = RewardsPage.ResultTokens(_current) ?? -1;
    }

    [Then("^the card should show \"You won!\", the tokens won and \"The tokens have been added to your balance.\"$")]
    public void ThenWon()
    {
        _checks.Check(_current!.Has("You won!") && _current.Has($"{_prize} tokens") && _current.Has("The tokens have been added to your balance."),
            () => $"The winning card ({_prize} tokens) shows [{string.Join(" | ", _current!.Texts)}] (evidence {Evidence("won")})");
    }

    [Then("^the card should show \"No luck!\" and \"0 token\"$")]
    public void ThenLost()
    {
        _checks.Check(_current!.Has("No luck!") && _current.Has("0 token"),
            () => $"The losing card shows [{string.Join(" | ", _current!.Texts)}] (evidence {Evidence("lost")})");
    }

    [Then("^\"View history\" should open Tokens history with a new top entry \"Scratch Card Win\" of the tokens won dated today$")]
    public void ThenViewHistory()
    {
        Require(R.TapText("View history", _current), () => $"The result has no \"View history\" (evidence {Evidence("view_history")})");
        var history = R.WaitFor(s => s.Screen == RewardsScreen.TokensHistory && RewardsPage.HistoryEntries(s).Count > 0, 12);
        Require(history is not null, () => $"\"View history\" did not open Tokens history (evidence {Evidence("view_history_open")})");
        var top = RewardsPage.HistoryEntries(history!)[0];
        _checks.Check(top.Title == "Scratch Card Win" && top.Amount == _won && top.Date == Today && top.BalanceAfter == _balanceBefore + _won,
            () => $"The top Tokens history entry is {top}, expected Scratch Card Win +{_won} on {Today} with a balance of {_balanceBefore + _won}");
    }

    [Then("^Home should show the balance plus the tokens won and one scratchcard less$")]
    public void ThenHomeAfterWin() => CheckHomeAfterScratch(_balanceBefore + _won);

    [Then("^Home should show the same balance and one scratchcard less$")]
    public void ThenHomeAfterLoss() => CheckHomeAfterScratch(_balanceBefore);

    private void CheckHomeAfterScratch(int expected)
    {
        GoHome();
        var home = R.WaitFor(s => R.HomeBalance(s) == expected && RewardsPage.CardsAnnounced(R.HomeScratchButton(s)) == _homeCards - 1, 8)
                   ?? R.Read();
        _checks.Check(R.HomeBalance(home) == expected, () => $"Home shows {R.HomeBalance(home)} tokens instead of {expected}");
        var cards = RewardsPage.CardsAnnounced(R.HomeScratchButton(home));
        _checks.Check(cards == _homeCards - 1, () => $"Home shows {cards} scratchcards instead of {_homeCards - 1}");
    }

    [Then("^Tokens history should have no new entry$")]
    public void ThenNoNewEntry()
    {
        var home = GoHome();
        R.TapHome(HomeEntry.TokenCard, home);
        var history = R.WaitFor(s => s.Screen == RewardsScreen.TokensHistory && RewardsPage.HistoryEntries(s).Count > 0, 12);
        Require(history is not null, () => $"Tokens history did not open (evidence {Evidence("history_after_loss")})");
        var top = RewardsPage.HistoryEntries(history!)[0];
        _checks.Check(top.Amount != 0 && top.BalanceAfter == _balanceBefore,
            () => $"After a losing card the top Tokens history entry is {top} (balance {_balanceBefore})");
    }

    // ---------- Half-scratched card ----------

    [When("^user scratches half of a card and goes back$")]
    public void WhenHalfScratch()
    {
        var card = OpenCard(_current!, 0);
        Require(card is not null, () => $"The first scratchcard did not open (evidence {Evidence("half_open")})");
        _prize = RewardsPage.CardPrize(card!);
        R.Scratch(2);
        R.Read();
        R.Back();
    }

    [Then("^Scratchcards should show the same number of cards$")]
    public void ThenSameCards()
    {
        var list = R.WaitFor(RewardsScreen.Scratchcards, 8);
        _checks.Check(list is not null, () => $"Back from a half-scratched card did not return to Scratchcards (evidence {Evidence("half_back")})");
        var home = GoHome();
        var cards = RewardsPage.CardsAnnounced(R.HomeScratchButton(home));
        _checks.Check(cards == _homeCards, () => $"After leaving a half-scratched card Home shows {cards} scratchcards instead of {_homeCards}");
        _current = OpenScratchcardsFromHome(home);
    }

    [Then("^opening the card again should show the same prize$")]
    public void ThenSamePrize()
    {
        var card = OpenCard(_current!, 0);
        if (!R.PrizeShownBeforeScratch)
        {
            // iOS shows the prize only when scratched: the card must open again, not used up.
            _checks.Check(card is not null && RewardsPage.ResultTokens(card) is null,
                () => $"The half-scratched card did not open again to be scratched (evidence {Evidence("half_prize")})");
            return;
        }

        var prize = card is null ? null : RewardsPage.CardPrize(card);
        _checks.Check(prize == _prize, () => $"The half-scratched card shows a prize of {prize} instead of {_prize} (evidence {Evidence("half_prize")})");
    }

    // ---------- No scratchcards ----------

    [Then("^Home should show no scratchcard button$")]
    public void ThenNoCardButton()
    {
        _checks.Check(R.HomeScratchButton(_current!) is null,
            () => $"Home shows \"{R.HomeScratchButton(_current!)}\" for an account without scratchcards");
    }

    [When("^user opens \"Check now\" on Rewards$")]
    public void WhenCheckNow()
    {
        _current = OpenFromLanding("Check now", RewardsScreen.Scratchcards, RewardsScreen.NoScratchcards);
        Require(_current is not null, () => $"\"Check now\" did not open Scratchcards (evidence {Evidence("check_now")})");
    }

    [Then("^Scratchcards should show \"No scratchcards available!\" and \"You have no scratchcards at the moment. You can get more by snapping receipts and completing surveys.\"$")]
    public void ThenNoScratchcards()
    {
        // iOS known defect (Rule Known defects): "you can" with a small "y".
        var iosDefect = TestHost.Platform == MobilePlatform.Ios && !_current!.Has(NoCardsText) &&
                        _current.Texts.Any(t => string.Equals(t, NoCardsText, StringComparison.OrdinalIgnoreCase));
        if (iosDefect)
        {
            Console.WriteLine("Known defect (iOS): the no-scratchcards text says \"you can\" with a small \"y\"");
        }

        _checks.Check(_current!.Has("No scratchcards available!") && (_current.Has(NoCardsText) || iosDefect),
            () => $"Scratchcards without cards shows [{string.Join(" | ", _current!.Texts)}] (evidence {Evidence("no_scratchcards")})");
    }

    private const string NoCardsText = "You have no scratchcards at the moment. You can get more by snapping receipts and completing surveys.";

    [Then("^Scratchcards should say exactly \"You have no scratchcards at the moment. You can get more by snapping receipts and completing surveys.\"$")]
    public void ThenNoScratchcardsExact()
    {
        _checks.Check(_current!.Has(NoCardsText),
            () => $"Scratchcards without cards shows [{string.Join(" | ", _current!.Texts)}] (evidence {Evidence("no_cards_text")})");
    }

    [Then("^\"(Submit receipt|Get snapping)\" should open the receipt camera$")]
    public void ThenOpensCamera(string button)
    {
        var screen = R.Read();
        Require(R.TapText(button, screen), () => $"\"{button}\" is not shown (evidence {Evidence("no_" + button.Replace(' ', '_'))})");
        var camera = R.WaitFor(s => s.Screen == RewardsScreen.Camera || s.Has("Snap your receipt"), 12);

        // iOS "Submit receipt" asks how to submit first (probe re2/e04).
        if (camera is not null && camera.Screen != RewardsScreen.Camera)
        {
            R.TapText("Snap your receipt", camera);
            camera = R.WaitFor(RewardsScreen.Camera, 12);
        }

        _checks.Check(camera is not null, () => $"\"{button}\" did not open the receipt camera (evidence {Evidence("camera")})");

        // Leave the camera without taking a photo.
        LeaveCamera();
    }

    /// <summary>
    /// Leaves the receipt camera: its camera permission question is answered with Allow (asked again after every Deny or
    /// back, run rw_and_8), then back until a Rewards screen shows.
    /// </summary>
    private static void LeaveCamera()
    {
        for (var i = 0; i < 6; i++)
        {
            var s = R.Read();
            if (s.Screen != RewardsScreen.Camera)
            {
                return;
            }

            var allow = s.Nodes.FirstOrDefault(n => n.Text is "ALLOW" or "Allow" or "While using the app" or "Allow only while using the app");
            if (allow is not null)
            {
                R.Tap(allow);
            }
            else
            {
                R.Back();
            }

            R.WaitFor(x => x.Texts.SequenceEqual(s.Texts) == false, 4);
        }
    }
}
