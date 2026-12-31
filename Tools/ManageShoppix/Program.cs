using System.Globalization;
using Shoppix.MobileApp.Automation.ManageShoppix;

// Manage Shoppix (admin website) from the command line. Run through Tools\manage-shoppix.ps1.
var argList = args.ToList();
if (argList.Count == 0 || argList[0] is "-h" or "--help" or "help")
{
    PrintHelp();
    return 0;
}

var command = argList[0].ToLowerInvariant();
var root = ManageShoppixSettings.FindRepoRoot(Directory.GetCurrentDirectory());
var settings = ManageShoppixSettings.FromEnvironment(root, showBrowser: HasFlag("--show-browser"));
using var client = new ManageShoppixClient(settings, message => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}"));
var appIds = OptionAll("--appid");
var emails = OptionAll("--email");
var qb = int.Parse(Option("--qb") ?? (appIds.Count + emails.Count > 0 ? "5465" : "5498"), CultureInfo.InvariantCulture);
if (!TivianParticipants.AllowedProjectIds.Contains(qb))
{
    Console.Error.WriteLine($"Only surveys {string.Join(", ", TivianParticipants.AllowedProjectIds)} may be used.");
    return 2;
}

try
{
    switch (command)
    {
        case "login":
            await client.LoginAsync(force: true);
            break;

        case "surveys":
            var surveys = (await client.Surveys.ListAsync())
                .Where(s => Option("--qb") is null || s.QuestbackSurveyId == qb)
                .Take(int.Parse(Option("--top") ?? "10", CultureInfo.InvariantCulture));
            foreach (var s in surveys)
            {
                Console.WriteLine($"{s.DateCreated:yyyy-MM-dd HH:mm}  {s.QuestbackSurveyId}  {s.Status,-18} " +
                                  $"users {s.UserCount,-4} {s.Token,-10} expiry {s.SurveyExpiryDateTime:yyyy-MM-dd HH:mm}  " +
                                  $"launched {s.SurveyLaunchDate:yyyy-MM-dd HH:mm}  duration {s.SurveyDurationDays}d {s.SurveyDurationHours}h  {s.SurveyInAppName}");
            }

            break;

        case "assign-survey":
            var tokens = int.Parse(Option("--tokens") ?? "10", CultureInfo.InvariantCulture);
            var expiryDays = int.Parse(Option("--expiry-days") ?? "3", CultureInfo.InvariantCulture);
            var minutes = int.Parse(Option("--minutes") ?? "1", CultureInfo.InvariantCulture);
            var durationDays = int.Parse(Option("--duration-days") ?? "1", CultureInfo.InvariantCulture);
            var durationHours = int.Parse(Option("--duration-hours") ?? "1", CultureInfo.InvariantCulture);
            var expiryMinutes = Option("--expiry-minutes") is { } em ? int.Parse(em, CultureInfo.InvariantCulture) : (int?)null;
            if (tokens is < 1 or > 1000 || expiryDays is < 1 or > 60 || minutes is < 1 or > 120
                || durationDays is < 0 or > 60 || durationHours is < 0 or > 23 || expiryMinutes is < 1 or > 1440)
            {
                throw new ArgumentException("--tokens 1-1000, --expiry-days 1-60, --expiry-minutes 1-1440, --minutes 1-120, --duration-days 0-60, --duration-hours 0-23.");
            }

            if (appIds.Count + emails.Count > 0)
            {
                var count = int.Parse(Option("--count") ?? "5", CultureInfo.InvariantCulture);
                var assignment = await new SurveyAssigner(settings, client).AssignAsync(emails, appIds, count, tokens,
                    expiryDays, sendPush: !HasFlag("--no-push"), inAppName: Option("--name"), qb: qb,
                    surveyMinutes: minutes, durationDays: durationDays, durationHours: durationHours, expiryMinutes: expiryMinutes);
                client.Log($"Total {assignment.Elapsed.TotalSeconds:0.0} s: {assignment.CountPerUser} surveys each for " +
                           string.Join(", ", assignment.AppIds) + ".");
                break;
            }

            await client.Surveys.AssignAsync(new AssignSurveyOptions
            {
                QuestbackSurveyId = qb,
                InAppName = Option("--name") ?? (qb == 5465 ? SurveyAssigner.InAppName : "Survey for automation by AkashNaykude"),
                Tokens = tokens,
                Expiry = expiryMinutes is { } em2 ? DateTime.UtcNow.AddMinutes(em2) : DateTime.UtcNow.AddDays(expiryDays),
                SurveyMinutes = minutes,
                DurationDays = durationDays,
                DurationHours = durationHours,
                SendPushNotifications = !HasFlag("--no-push"),
                DeactivateActive = !HasFlag("--keep-active"),
            });
            break;

        case "deactivate":
            await client.Surveys.DeactivateActiveAsync(qb);
            break;

        case "appid":
            if (emails.Count == 0)
            {
                throw new ArgumentException("appid needs --email <email>.");
            }

            foreach (var email in emails)
            {
                Console.WriteLine($"{email} = {await AppUserLookup.AppUserIdAsync(email)}");
            }

            break;

        case "add-tokens":
            var rows = new List<(string AppUserId, long Tokens)>();
            if (Option("--file") is { } file)
            {
                // Same file as the website: header "AppUserId,TransactionValue", then one row per user.
                rows.AddRange(File.ReadAllLines(file).Skip(1).Where(l => l.Trim().Length > 0)
                    .Select(l => l.Split(',', StringSplitOptions.TrimEntries))
                    .Select(c => c.Length >= 2
                        ? (c[0], long.Parse(c[1], CultureInfo.InvariantCulture))
                        : throw new FormatException($"{file}: every row needs AppUserId,TransactionValue.")));
            }

            if (appIds.Count + emails.Count > 0)
            {
                var amount = long.Parse(Option("--tokens") ?? throw new ArgumentException("add-tokens needs --tokens N."),
                    CultureInfo.InvariantCulture);
                rows.AddRange((await ResolveUsersAsync()).Select(id => (id, amount)));
            }

            if (rows.Count == 0)
            {
                throw new ArgumentException("add-tokens needs --email / --appid with --tokens N, or --file <csv>.");
            }

            await client.BulkLoad.AddTokensAsync(rows, Option("--reason") ?? "Lottery By Akash",
                Option("--description") ?? "Token Bonus By Akash");
            break;

        case "send-notification":
            var screens = OptionAll("--screen") is { Count: > 0 } picked ? picked : ["home"];
            await client.BulkLoad.SendNotificationsAsync(await ResolveUsersAsync(),
                screens.Contains("all", StringComparer.OrdinalIgnoreCase) ? BulkLoadApi.AppScreens : screens,
                Option("--heading") ?? throw new ArgumentException("send-notification needs --heading \"...\"."),
                Option("--message") ?? throw new ArgumentException("send-notification needs --message \"...\"."),
                push: !HasFlag("--no-push"));
            break;

        case "waiting-list":
            var wl = client.WaitingList;
            switch ((argList.ElementAtOrDefault(1) ?? "status").ToLowerInvariant())
            {
                case "on":
                    await wl.SetThresholdAsync(Option("--threshold") is { } t ? int.Parse(t, CultureInfo.InvariantCulture) : WaitingListApi.OnThreshold);
                    break;
                case "off":
                    await wl.SetThresholdAsync(WaitingListApi.OffThreshold);
                    break;
                case "status":
                    var st = await wl.GetStatusAsync();
                    Console.WriteLine($"Waiting list {(st.WaitingListOn ? "ON" : "OFF")}: threshold {st.ThresholdCount}, live buyers {st.LiveBuyersCount}.");
                    break;
                default:
                    throw new ArgumentException("waiting-list needs on | off | status.");
            }

            break;

        case "invite":
            var from = Option("--registered-from") is { } f ? DateOnly.Parse(f, CultureInfo.InvariantCulture) : (DateOnly?)null;
            var found = await client.WaitingList.GetInviteIdsAsync(Option("--age") ?? "AllAges", Option("--postcode"), from);
            client.Log($"Waiting list users found (not registered): {found.Count}.");
            var given = OptionAll("--invite-id");
            List<string> toInvite;
            if (given.Count > 0)
            {
                var missing = given.Where(id => !found.Contains(id, StringComparer.OrdinalIgnoreCase)).ToList();
                toInvite = missing.Count == 0
                    ? given
                    : throw new ArgumentException($"Not in the waiting list result: {string.Join(", ", missing)}.");
            }
            else if (Option("--count") is { } c)
            {
                var n = int.Parse(c, CultureInfo.InvariantCulture);
                toInvite = n >= 1 && n <= found.Count
                    ? found.OrderBy(_ => Random.Shared.Next()).Take(n).ToList()
                    : throw new ArgumentException($"--count must be 1-{found.Count} (users found).");
            }
            else
            {
                foreach (var id in found)
                {
                    Console.WriteLine(id);
                }

                break; // list only
            }

            await client.WaitingList.InviteAsync(toInvite);
            break;

        default:
            Console.Error.WriteLine($"Unknown command '{command}'.");
            PrintHelp();
            return 2;
    }

    return 0;
}
catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TimeoutException or ArgumentException
                               or FormatException or Microsoft.Playwright.PlaywrightException
                               or Microsoft.Data.SqlClient.SqlException)
{
    Console.Error.WriteLine($"FAILED: {e.Message}");
    return 1;
}

string? Option(string name)
{
    var i = argList.IndexOf(name);
    return i >= 0 && i + 1 < argList.Count ? argList[i + 1] : null;
}

// --appid values plus the app user ids of --email values (Profile DB, read-only), without duplicates.
Task<List<string>> ResolveUsersAsync() => appIds.Count + emails.Count > 0
    ? AppUserLookup.ResolveAsync(appIds.Concat(emails), client.Log)
    : throw new ArgumentException("Give the users with --email <email> or --appid <id> (comma-separated for several).");

bool HasFlag(string name) => argList.Contains(name);

List<string> OptionAll(string name) =>
    argList.Select((a, i) => (a, i)).Where(x => x.a == name && x.i + 1 < argList.Count)
        .SelectMany(x => argList[x.i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

static void PrintHelp() => Console.WriteLine("""
    Manage Shoppix tool (stage). Usage: .\Tools\manage-shoppix.ps1 <command> [options]

      assign-survey   Deactivate the active copy, add the survey again, refresh users and launch it.
                      --qb 5498  --name "..."  --tokens 10 (1-1000)  --expiry-days 3 (1-60) or --expiry-minutes N (1-1440)  --no-push  --keep-active
                      --minutes 1 (survey time, 1-120)  --duration-days 1 (0-60)  --duration-hours 1 (0-23)
                      --appid <id>[,<id2>] --count 5 : the survey (default 5465, --qb 5495 / 5498 for the
                      user's other surveys) for these app users. Deletes ALL Tivian participants of that survey,
                      adds <count> per app id (akashnaykude<N>@test.com, tester), then assigns.
                      --email <email>[,<email2>] : same as --appid; the app user id is read from the Profile DB.
                      --appid and --email can be mixed. Only surveys 5465, 5495 and 5498 may be used.
      appid           Print the app user id of an email (Profile DB, read-only).  --email <email>
      add-tokens      Give tokens (Bulk Load > Incentives).  --email/--appid <users> --tokens N
                      or --file <csv with header AppUserId,TransactionValue>
                      --reason "Lottery By Akash" (max 200)  --description "Token Bonus By Akash" (max 400)
      send-notification  Send a notification (Bulk Load > Notifications).  --email/--appid <users>
                      --heading "..." (max 100)  --message "..." (max 400)  --no-push (in-app only; push is on by default)
                      --screen home | <screen1>,<screen2> | all : one notification per screen, sent in parallel.
                      {screen} and {n} in heading / message are replaced per notification.
                      Screens: active_submission faq home invite_screen my_account my_vouchers receipts_list
                      see_vouchers shoppix_online step_tutorials surveys_list points_list tutorials video_tutorials
      waiting-list    on | off | status. on = live buyers threshold 2 (app shows the waiting list), off = 2000
                      (normal; always leave it off).  on --threshold N for another value.
      invite          Waiting List > Invitations. Filters: --age AllAges|Age18To24|...|Age65Plus  --postcode AB
                      --registered-from 2026-12-14. Without --invite-id / --count it only lists the invite ids.
                      --invite-id <id>[,<id2>] invites these; --count N invites N random users of the result.

      surveys         List surveys (newest first).  --qb 5498  --top 10
      deactivate      Deactivate the active copy of a survey.  --qb 5498
      login           Log in again (MFA number is printed if Microsoft asks for it).

      --show-browser  Show the Chrome window during login.
    """);
