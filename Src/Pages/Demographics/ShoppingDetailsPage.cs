using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// My Profile &gt; Shopping details (discovery dp/s01_shopping, s12; ip/ji0-jl2): one page "What loyalty cards do you own?"
/// with a check box per store and "None of them" last, Back and Done (no question counter). "None of them" clears the
/// stores and a store clears "None of them"; nothing picked keeps Done disabled.
/// </summary>
public abstract class ShoppingDetailsPage : DemographicsPage
{
    public const string Question = "What loyalty cards do you own?";
    public const string NoneOfThem = "None of them";

    protected ShoppingDetailsPage(AppiumDriver driver) : base(driver)
    {
    }

    protected override string Title => "Shopping details";

    protected override By TopMarker => ByText(Question);

    protected override string? LastOption => NoneOfThem;

    /// <summary>Every option in order with the picked ones, from one read of the list.</summary>
    public abstract (List<string> Options, List<string> Picked) Cards();

    public List<string> Picked() => Cards().Picked;

    /// <summary>Taps the check box of an option (picks or unpicks it).</summary>
    public abstract void Toggle(string option);

    /// <summary>Picks exactly these options (tapping only the ones that change).</summary>
    public void PickOnly(IReadOnlyCollection<string> options)
    {
        var picked = Picked();
        if (options.Contains(NoneOfThem))
        {
            if (!picked.Contains(NoneOfThem))
            {
                Toggle(NoneOfThem);
            }

            return;
        }

        foreach (var option in options.Where(o => !picked.Contains(o)))
        {
            Toggle(option);
        }

        foreach (var option in picked.Where(p => !options.Contains(p)))
        {
            Toggle(option);
        }
    }

    /// <summary>Picks these options and saves; false (with the reason) when Shopping details was not saved.</summary>
    public bool Apply(IReadOnlyCollection<string> options, out string failure)
    {
        failure = "";
        PickOnly(options);
        if (!IsPrimaryEnabled())
        {
            failure = $"Done stays disabled with {string.Join(", ", options)} (evidence {SaveEvidence("shopping_done")})";
            return false;
        }

        Tap("Done");
        if (!IsCompletedDialogShown(SaveTimeout))
        {
            failure = $"Shopping details was not saved: no 'Shopping details completed' after Done (evidence {SaveEvidence("shopping_save")})";
            return false;
        }

        TapDialog("Continue");
        return true;
    }
}
