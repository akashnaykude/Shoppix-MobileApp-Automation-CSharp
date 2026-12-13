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
var qb = int.Parse(Option("--qb") ?? (appIds.Count > 0 ? "5465" : "5498"), CultureInfo.InvariantCulture);
if (qb is not (5465 or 5498))
{
    Console.Error.WriteLine("Only surveys 5465 and 5498 may be used.");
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
                                  $"users {s.UserCount,-4} {s.Token,-10} expiry {s.SurveyExpiryDateTime:yyyy-MM-dd HH:mm}  {s.SurveyInAppName}");
            }

            break;

        case "assign-survey":
            var tokens = int.Parse(Option("--tokens") ?? "10", CultureInfo.InvariantCulture);
            var expiryDays = int.Parse(Option("--expiry-days") ?? "3", CultureInfo.InvariantCulture);
            if (tokens is < 1 or > 100 || expiryDays is < 1 or > 30)
            {
                throw new ArgumentException("--tokens must be 1-100 and --expiry-days 1-30.");
            }

            if (appIds.Count > 0)
            {
                var count = int.Parse(Option("--count") ?? "5", CultureInfo.InvariantCulture);
                if (qb != TivianParticipants.AllowedProjectId || count is < 1 or > 50
                    || appIds.Any(id => !Guid.TryParse(id, out _)))
                {
                    throw new ArgumentException("--appid needs survey 5465, a GUID app user id and --count 1-50.");
                }

                // Tivian login runs while Manage Shoppix deactivates 5465; Tivian changes start only after both are done.
                await using var tivian = new TivianParticipants(settings, client.Log);
                await Task.WhenAll(tivian.LoginAsync(), DeactivateActiveAsync());
                await tivian.ReplaceAllAsync(appIds, count);
            }

            await client.Surveys.AssignAsync(new AssignSurveyOptions
            {
                QuestbackSurveyId = qb,
                InAppName = Option("--name") ?? (qb == 5465 ? "Shoppix Naykude Dummy Survey" : "Survey for automation by AkashNaykude"),
                Tokens = tokens,
                Expiry = DateTime.Now.AddDays(expiryDays),
                SendPushNotifications = !HasFlag("--no-push"),
                DeactivateActive = !HasFlag("--keep-active"),
            });
            break;

        case "deactivate":
            await DeactivateActiveAsync();
            break;

        default:
            Console.Error.WriteLine($"Unknown command '{command}'.");
            PrintHelp();
            return 2;
    }

    return 0;
}
catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TimeoutException or ArgumentException
                               or FormatException or Microsoft.Playwright.PlaywrightException)
{
    Console.Error.WriteLine($"FAILED: {e.Message}");
    return 1;
}

async Task DeactivateActiveAsync()
{
    foreach (var active in (await client.Surveys.ListAsync())
                 .Where(s => s.QuestbackSurveyId == qb && s.Status != SurveysApi.Deactivated))
    {
        await client.Surveys.DeactivateAsync(active.Id);
        client.Log($"Deactivated {qb} ({active.Status}, created {active.DateCreated:yyyy-MM-dd HH:mm}).");
    }
}

string? Option(string name)
{
    var i = argList.IndexOf(name);
    return i >= 0 && i + 1 < argList.Count ? argList[i + 1] : null;
}

bool HasFlag(string name) => argList.Contains(name);

List<string> OptionAll(string name) =>
    argList.Select((a, i) => (a, i)).Where(x => x.a == name && x.i + 1 < argList.Count)
        .SelectMany(x => argList[x.i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

static void PrintHelp() => Console.WriteLine("""
    Manage Shoppix tool (stage). Usage: .\Tools\manage-shoppix.ps1 <command> [options]

      assign-survey   Deactivate the active copy, add the survey again, refresh users and launch it.
                      --qb 5498  --name "..."  --tokens 10 (1-100)  --expiry-days 3  --no-push  --keep-active
                      --appid <id>[,<id2>] --count 5 : survey 5465 for these app users. Deletes ALL Tivian 5465
                      participants, adds <count> per app id (akashnaykude<N>@test.com, tester), then assigns.
                      Only surveys 5465 and 5498 may be used.
      surveys         List surveys (newest first).  --qb 5498  --top 10
      deactivate      Deactivate the active copy of a survey.  --qb 5498
      login           Log in again (MFA number is printed if Microsoft asks for it).

      --show-browser  Show the Chrome window during login.
    """);
