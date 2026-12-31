using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Features.Demographics;

// My Profile runs after the Hamburger menu (70); the sections follow the app's unlock order.

[Order(80)]
public partial class MyProfileFeature
{
}

[Order(81)]
public partial class MyProfile_YourDetailsFeature
{
}

[Order(82)]
public partial class MyProfile_HouseholdFeature
{
}

[Order(83)]
public partial class MyProfile_EmploymentFeature
{
}

[Order(84)]
public partial class MyProfile_PetsFeature
{
}

[Order(85)]
public partial class MyProfile_ShoppingDetailsFeature
{
}

[Order(86)]
public partial class MyProfile_UpdateReminderPopupFeature
{
}
