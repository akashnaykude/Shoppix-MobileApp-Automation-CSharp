using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>
/// Participant administration of the Tivian EFS survey site (outside organisation). Only the user's own projects
/// (<see cref="AllowedProjectIds"/>) may be used; every request targets that pid and every response is checked to belong to it.
/// Chrome (persistent profile = silent Microsoft login) is used only to log in; the forms are then posted directly with
/// the browser's cookies, which is about 7x faster than filling them in the page.
/// </summary>
public sealed class TivianParticipants : IAsyncDisposable
{
    public const int DefaultProjectId = 5465;

    /// <summary>The user's own Tivian projects (5465 "Shoppix Naykude Dummy Survey", 5480, 5495, 5498); never any other.</summary>
    public static readonly IReadOnlySet<int> AllowedProjectIds = new HashSet<int> { 5465, 5480, 5495, 5498 };
    private const int FirstEmailNumber = 135;

    private readonly ManageShoppixSettings _settings;
    private readonly Action<string> _log;
    private readonly int _pid;
    private IPlaywright? _playwright;
    private IBrowserContext? _context;

    public TivianParticipants(ManageShoppixSettings settings, Action<string> log, int projectId = DefaultProjectId)
    {
        if (!AllowedProjectIds.Contains(projectId))
        {
            throw new ArgumentException($"Tivian project {projectId} is not ours: only {string.Join(", ", AllowedProjectIds)} may be used.");
        }

        _settings = settings;
        _log = log;
        _pid = projectId;
    }

    private string Www => _settings.TivianUrl + "/www/";
    private string ListUrl => $"{Www}ct42partadm.php?pid={_pid}&__menu_node=ct42partadm";
    private IAPIRequestContext Http => (_context ?? throw new InvalidOperationException("Call LoginAsync first.")).APIRequest;

    /// <summary>Opens Chrome with the saved profile and logs in (silent unless Microsoft asks for MFA).</summary>
    public async Task LoginAsync()
    {
        var started = DateTime.Now;
        _playwright = await Playwright.CreateAsync();
        _context = await _playwright.Chromium.LaunchPersistentContextAsync(_settings.TivianBrowserProfileDir,
            new BrowserTypeLaunchPersistentContextOptions { Channel = "chrome", Headless = !_settings.ShowBrowser });
        var page = _context.Pages.Count > 0 ? _context.Pages[0] : await _context.NewPageAsync();
        await page.GotoAsync(Www + "main.php", new() { WaitUntil = WaitUntilState.DOMContentLoaded });

        string? shownMfaNumber = null;
        var deadline = DateTime.Now.AddMinutes(4);
        while (true)
        {
            if (DateTime.Now > deadline)
            {
                throw new TimeoutException($"Tivian login did not finish in 4 minutes (page: {page.Url}).");
            }

            try
            {
                if (page.Url.StartsWith(Www, StringComparison.OrdinalIgnoreCase)
                    && !page.Url.Contains("controller=login", StringComparison.Ordinal)
                    && await page.Locator("a[href*='act=logout']").CountAsync() > 0)
                {
                    break;
                }

                var oktaUser = page.Locator("input[name=identifier]:visible, input[name=username]:visible");
                if (page.Url.Contains("access.tivian.com", StringComparison.OrdinalIgnoreCase) && await oktaUser.CountAsync() > 0)
                {
                    await oktaUser.First.FillAsync(_settings.Email, new() { Timeout = 10000 });
                    await page.Locator("input[type=submit]:visible, button[type=submit]:visible").First.ClickAsync(new() { Timeout = 10000 });
                }
                else if (page.Url.Contains("login.microsoftonline.com", StringComparison.OrdinalIgnoreCase))
                {
                    shownMfaNumber = await MicrosoftLogin.StepAsync(page, _settings, shownMfaNumber, _log);
                }
            }
            catch (Exception ex) when (ex is PlaywrightException or System.TimeoutException)
            {
                // The page navigated or was not ready while we looked at it (Playwright timeouts are
                // System.TimeoutException, run sanity_v14_1230); look again until the 4-minute deadline.
            }

            await Task.Delay(500);
        }

        _log($"Logged in to Tivian ({(DateTime.Now - started).TotalSeconds:0.0} s).");
    }

    /// <summary>Deletes all participants of the project, then adds <paramref name="countPerAppId"/> per app user id.</summary>
    public async Task ReplaceAllAsync(IReadOnlyList<string> appIds, int countPerAppId)
    {
        var list = await GetListAsync();
        await DeleteAllAsync(list);

        foreach (var appId in appIds)
        {
            for (var i = 0; i < countPerAppId; i++)
            {
                await AddAsync(list, $"akashnaykude{ReserveEmailNumber()}@test.com", appId);
            }
        }

        var html = (await GetListAsync()).Html;
        var expected = appIds.Count * countPerAppId;
        var total = TotalRecords(html);
        if (total != expected)
        {
            throw new InvalidOperationException($"Tivian {_pid} has {total} participants, expected {expected}.");
        }

        foreach (var appId in appIds)
        {
            var found = Regex.Matches(html, $@"<td[^>]*>\s*{Regex.Escape(appId)}\s*</td>", RegexOptions.IgnoreCase).Count;
            if (found != countPerAppId)
            {
                throw new InvalidOperationException(
                    $"Tivian {_pid} list shows {found} participants for app id {appId}, expected {countPerAppId}.");
            }
        }

        _log($"Tivian {_pid}: {total} participants ready ({Regex.Matches(html, "Not yet invited").Count} not yet invited).");
    }

    private async Task<ListPage> GetListAsync()
    {
        // The first page of a new session can land on main.php; the second try opens the list.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var html = await (await Http.GetAsync(ListUrl)).TextAsync();
            var csrf = Regex.Match(html, "name=\"csrfToken\" value=\"([0-9a-f]+)\"");
            var search = Regex.Match(html, $@"pid={_pid}&search=([0-9a-f]+)&act=edit'");
            if (csrf.Success && search.Success && html.Contains($"name=\"pid\" value=\"{_pid}\"", StringComparison.Ordinal))
            {
                var ids = Regex.Matches(html, "name=\"ct42_table_view_ids\\[\\]\" value=\"(\\d+)\"").Select(m => m.Groups[1].Value).ToList();
                return new ListPage(html, csrf.Groups[1].Value, search.Groups[1].Value, ids);
            }
        }

        throw new InvalidOperationException($"Could not open the participant list of {_pid}.");
    }

    private async Task DeleteAllAsync(ListPage list)
    {
        var total = TotalRecords(list.Html);
        if (total == 0)
        {
            _log($"Tivian {_pid}: no participants to delete.");
            return;
        }

        var form = new List<KeyValuePair<string, string>>
        {
            new("csrfToken", list.Csrf), new("pid", $"{_pid}"), new("search", list.Search), new("act", "list"),
        };
        form.AddRange(list.Ids.Select(id => new KeyValuePair<string, string>("ct42_table_view_ids[]", id)));
        form.Add(new("ct42_table_view_action_mark_all", "1"));
        form.Add(new("ct42_table_view_action", "delete"));
        var confirm = await PostAsync($"{Www}ct42partadm.php", form);

        var match = Regex.Match(confirm, @"about to delete (\d+) participants?");
        if (!match.Success || int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) != total
            || !confirm.Contains($"name=\"pid\" value=\"{_pid}\"", StringComparison.Ordinal)
            || !confirm.Contains("name=\"act\" value=\"proc_delete\"", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Unexpected delete confirmation (expected {total} participants of {_pid}).");
        }

        await PostAsync(ProjectFormUrl(list), [
            new("csrfToken", list.Csrf), new("pid", $"{_pid}"), new("search", list.Search),
            new("act", "proc_delete"), new("submit", "Continue"),
        ]);

        var left = TotalRecords((await GetListAsync()).Html);
        if (left != 0)
        {
            throw new InvalidOperationException($"Tivian {_pid} still has {left} participants after delete.");
        }

        _log($"Tivian {_pid}: deleted all {total} old participants.");
    }

    private async Task AddAsync(ListPage list, string email, string appId)
    {
        var response = await PostAsync(ProjectFormUrl(list), [
            new("csrfToken", list.Csrf), new("pid", $"{_pid}"), new("search", list.Search), new("id", "0"),
            new("padm[u_title]", "Shoppix Naykude Dummy Survey"), new("padm[u_gender]", "1"),
            new("padm[u_firstname]", "AkashTester"), new("padm[u_name]", "Akash Naykude"),
            new("padm[u_email]", email), new("padm[gen_pw]", "1"), new("padm[u_appid]", appId),
            new("padm[tester]", "1"), new("act", "proc_edit"), new("submit", "Save"),
        ]);

        var error = Regex.Match(response, "class=\"[^\"]*(?:xi-message--error|errorMessage)[^\"]*\"[^>]*>\\s*([^<]{0,200})");
        if (error.Success || !response.Contains("<title>Participant administration</title>", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Tivian refused participant {email}: {error.Groups[1].Value.Trim()}");
        }

        _log($"Tivian {_pid}: added {email} (app id {appId[..8]}..., tester).");
    }

    private string ProjectFormUrl(ListPage list) => $"{Www}ct42partadm.php?pid={_pid}&search={list.Search}";

    private async Task<string> PostAsync(string url, IEnumerable<KeyValuePair<string, string>> fields)
    {
        if (!url.StartsWith($"{Www}ct42partadm.php", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Refusing to post outside participant administration: {url}");
        }

        var data = string.Join("&", fields.Select(f => $"{Uri.EscapeDataString(f.Key)}={Uri.EscapeDataString(f.Value)}"));
        var response = await Http.PostAsync(url, new()
        {
            Data = data,
            Headers = new Dictionary<string, string> { ["content-type"] = "application/x-www-form-urlencoded" },
        });
        if (!response.Ok)
        {
            throw new InvalidOperationException($"Tivian answered {response.Status} to {url}.");
        }

        return await response.TextAsync();
    }

    private static int TotalRecords(string html)
    {
        var match = Regex.Match(html, @"<b>(\d+)</b> data records?");
        return match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
    }

    /// <summary>
    /// Next never-used email number (akashnaykude&lt;N&gt;@test.com); saved before use so it is never reused. The file is
    /// opened exclusively, so assignments of different projects running at once never get the same number.
    /// </summary>
    private int ReserveEmailNumber()
    {
        var path = _settings.TivianEmailCounterPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                using var reader = new StreamReader(file, leaveOpen: true);
                var next = int.TryParse(reader.ReadToEnd().Trim(), out var saved) ? saved : FirstEmailNumber;
                file.SetLength(0);
                using var writer = new StreamWriter(file);
                writer.Write((next + 1).ToString(CultureInfo.InvariantCulture));
                return next;
            }
            catch (IOException) when (attempt < 50)
            {
                Thread.Sleep(100);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_context is not null)
        {
            await _context.DisposeAsync();
        }

        _playwright?.Dispose();
    }

    private sealed record ListPage(string Html, string Csrf, string Search, IReadOnlyList<string> Ids);
}
