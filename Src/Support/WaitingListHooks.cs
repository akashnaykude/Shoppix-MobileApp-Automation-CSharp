using Reqnroll;
using Shoppix.MobileApp.Automation.ManageShoppix;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// The waiting list feature needs the stage waiting list ON: it is turned on (Manage Shoppix, threshold 2) before the
/// feature and always OFF again (2000) after it, also when scenarios fail. The switch is shared by the whole stage
/// environment, so it stays on only while this feature runs.
/// </summary>
[Binding]
public sealed class WaitingListHooks
{
    private static WaitingListScope? _scope;

    [BeforeFeature("waitlist_registration")]
    public static async Task TurnOnAsync() => _scope = await WaitingListApi.TurnOnForTestAsync();

    [AfterFeature("waitlist_registration")]
    public static async Task TurnOffAsync()
    {
        if (_scope is not null)
        {
            await _scope.DisposeAsync();
            _scope = null;
        }
    }
}
