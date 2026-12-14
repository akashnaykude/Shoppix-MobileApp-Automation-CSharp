using Microsoft.Playwright;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>
/// The Worldpanel/Numerator Microsoft sign-in pages shared by Manage Shoppix and Tivian: email, "Use my password",
/// password, MFA number matching (printed for the user) and "Stay signed in?".
/// </summary>
internal static class MicrosoftLogin
{
    /// <summary>Does the next action the Microsoft page needs; returns the MFA number already shown to the user.</summary>
    public static async Task<string?> StepAsync(IPage page, ManageShoppixSettings settings, string? shownMfaNumber,
        Action<string> log)
    {
        var (email, password) = (settings.Email, settings.Password);
        var mfaNumber = page.Locator("#idRichContext_DisplaySign:visible");
        if (await mfaNumber.CountAsync() > 0)
        {
            if (!settings.AllowMfa)
            {
                throw new InvalidOperationException(
                    "Microsoft asks for MFA (the saved login expired). Run once by hand and approve it: " +
                    @".\Tools\manage-shoppix.ps1 assign-survey --appid <id> --count 1");
            }

            var number = (await mfaNumber.InnerTextAsync()).Trim();
            // "Don't ask again for N days" is only shown when the tenant allows remembering MFA.
            var rememberMfa = page.Locator("#idChkBx_SAOTCAS_TD:visible");
            if (await rememberMfa.CountAsync() > 0 && !await rememberMfa.IsCheckedAsync())
            {
                await rememberMfa.CheckAsync();
            }

            if (number != shownMfaNumber)
            {
                log($">>> MFA: open Microsoft Authenticator and enter number {number} (waiting up to 4 min) <<<");
            }

            return number;
        }

        if (await page.Locator("input[type=email]:visible").CountAsync() > 0)
        {
            await page.FillAsync("input[type=email]:visible", email);
            await page.Keyboard.PressAsync("Enter");
            return shownMfaNumber;
        }

        var accountTile = page.Locator($"[data-test-id='{email}']:visible");
        if (await accountTile.CountAsync() > 0)
        {
            await accountTile.First.ClickAsync();
            return shownMfaNumber;
        }

        var usePassword = page.GetByText("Use my password");
        if (await usePassword.CountAsync() > 0 && await usePassword.First.IsVisibleAsync())
        {
            await usePassword.First.ClickAsync();
            return shownMfaNumber;
        }

        if (await page.Locator("input[type=password]:visible").CountAsync() > 0)
        {
            await page.FillAsync("input[type=password]:visible", password);
            await page.Keyboard.PressAsync("Enter");
            return shownMfaNumber;
        }

        if (await page.GetByText("Stay signed in?").CountAsync() > 0)
        {
            var dontShowAgain = page.Locator("#KmsiCheckboxField:visible");
            if (await dontShowAgain.CountAsync() > 0 && !await dontShowAgain.IsCheckedAsync())
            {
                await dontShowAgain.CheckAsync();
            }

            log("Microsoft 'Stay signed in?': Yes (keeps the session, so later logins skip MFA).");
            await page.ClickAsync("#idSIButton9");
        }

        return shownMfaNumber;
    }
}
