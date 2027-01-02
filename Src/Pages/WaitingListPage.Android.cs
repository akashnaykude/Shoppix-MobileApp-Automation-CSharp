using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android locators for the Waiting List registration screen.</summary>
public sealed class WaitingListPageAndroid : WaitingListPage
{
    public WaitingListPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By BackButton => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back' or contains(@content-desc, '_button_back')]");

    // 14.0.0 (1798614205) names the logo by test id (waitlist_image_logo); older builds "Kantar Logo".
    protected override By Logo => AppiumBy.XPath(
        "//android.widget.ImageView[@content-desc='Kantar Logo' or @content-desc='waitlist_image_logo' or @resource-id='waitlist_image_logo']");

    protected override By Heading => AppiumBy.XPath("//android.widget.TextView[@text='Thank you for your interest in Shoppix!']");

    protected override By DescriptionText => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'high demand')]");

    protected override By ReferralInstruction => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Have a valid referral code')]");

    protected override By EmailLabel => AppiumBy.XPath("//android.widget.TextView[@text='Email']");

    protected override By PostcodeLabel => AppiumBy.XPath("//android.widget.TextView[@text='Postcode']");

    protected override By AgeLabel => AppiumBy.XPath("//android.widget.TextView[@text='Age range']");

    protected override By ReferralLabel => AppiumBy.XPath("//android.widget.TextView[@text='Have a referral code?']");

    protected override By EmailInput => AppiumBy.AndroidUIAutomator("new UiSelector().className(\"android.widget.EditText\").instance(0)");

    protected override By PostcodeInput => AppiumBy.AndroidUIAutomator("new UiSelector().className(\"android.widget.EditText\").instance(1)");

    protected override By ReferralInput => AppiumBy.AndroidUIAutomator("new UiSelector().className(\"android.widget.EditText\").instance(3)");

    protected override By EmailPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter your email']");

    protected override By PostcodePlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter your postcode']");

    protected override By AgePlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Select your age']");

    protected override By ReferralPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter referral code']");

    protected override By AgeDropdown => AppiumBy.XPath(
        "//android.view.View[@clickable='true' and .//android.widget.EditText[@enabled='false']]");

    protected override By AgeValue => AppiumBy.AndroidUIAutomator("new UiSelector().className(\"android.widget.EditText\").instance(2)");

    protected override By ConsentCheckbox => AppiumBy.XPath("//android.widget.CheckBox");

    protected override By ConsentText => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'consent to Worldpanel')]");

    protected override By PrivacyNote => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'personal information will only be used')]");

    protected override By ContinueText => AppiumBy.XPath("//android.widget.TextView[@text='Continue']");

    protected override By ContinueCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='Continue']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By EmailRequiredError => AppiumBy.XPath("//android.widget.TextView[@text='Please enter an email address']");

    protected override By EmailInvalidError => AppiumBy.XPath("//android.widget.TextView[@text='Please enter a valid email address']");

    protected override By PostcodeRequiredError => AppiumBy.XPath("//android.widget.TextView[@text='Please enter a postcode']");

    protected override By PostcodeInvalidError => AppiumBy.XPath("//android.widget.TextView[@text='Please enter a valid postcode']");

    protected override By AgeRequiredError => AppiumBy.XPath("//android.widget.TextView[@text='Please select age']");

    protected override By ConsentRequiredError => AppiumBy.XPath(
        "//android.widget.TextView[@text='Please confirm that you are over 18 years old']");

    protected override By SuccessAlertMessage => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'registered successfully')]");

    protected override By DoneText => AppiumBy.XPath("//android.widget.TextView[@text='Done']");

    protected override By DoneCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='Done']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By OopsTitle => AppiumBy.XPath("//android.widget.TextView[@text='Oops']");

    protected override By DuplicateAlertMessage => AppiumBy.XPath(
        "//android.widget.TextView[@text='This email address is already on the waitlist.']");

    protected override By OkText => AppiumBy.XPath("//android.widget.TextView[@text='OK']");

    protected override By OkCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='OK']/ancestor::android.view.View[@clickable='true'][1]");
}
