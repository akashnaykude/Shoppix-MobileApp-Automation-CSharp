using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Features;

// Forces the end-to-end feature execution order that the Python suite enforced
// via conftest.py's pytest_collection_modifyitems:
//   Welcome (10) -> WaitingList (20) -> Registration (30) -> Login (40)
//   -> ForgotPassword (50) -> Settings (60) -> Hamburger menu (70)
//   -> My Profile (80) -> Your details (81) -> Household (82) -> Employment (83)
//   -> Pets (84) -> Shopping details (85) (see Demographics/DemographicsExecutionOrder.cs).
// The feature classes are generated as `partial` by Reqnroll, so the NUnit
// [Order] attribute is attached here without touching the generated .feature.cs.

[Order(10)]
public partial class WelcomeScreenFeature
{
}

[Order(20)]
public partial class RegistrationFlowWithWaitingListEnabledFeature
{
}

[Order(30)]
public partial class RegistrationScreenFeature
{
}

[Order(40)]
public partial class LoginScreenFeature
{
}

[Order(50)]
public partial class ForgotPasswordScreenFeature
{
}

[Order(60)]
public partial class SettingsScreenFeature
{
}

[Order(70)]
public partial class HamburgerMenuFeature
{
}
