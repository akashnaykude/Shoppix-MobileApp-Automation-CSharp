using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android locators for the Registration screen.</summary>
public sealed class RegistrationPageAndroid : RegistrationPage
{
    public RegistrationPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    // 14.0.0 (1798614205) names the logo by test id (signup_image_logo); older builds "Kantar Logo".
    protected override By Logo => AppiumBy.XPath(
        "//android.widget.ImageView[@content-desc='Kantar Logo' or @content-desc='signup_image_logo' or @resource-id='signup_image_logo']");

    protected override By Heading => AppiumBy.XPath("//android.widget.TextView[@text='Welcome to Shoppix!']");

    protected override By Subtitle => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'Start snapping receipts') and contains(@text, 'earning rewards')]");

    protected override By BackButton => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back' or contains(@content-desc, '_button_back')]");

    protected override By EmailLabel => AppiumBy.XPath("//android.widget.TextView[@text='Email']");

    protected override By CreatePasswordLabel => AppiumBy.XPath("//android.widget.TextView[@text='Create password']");

    protected override By ConfirmPasswordLabel => AppiumBy.XPath("//android.widget.TextView[@text='Confirm Password']");

    protected override By ReferralLabel => AppiumBy.XPath("//android.widget.TextView[@text='Have a referral code?']");

    // 14.0.0 (1798614205) gives the fields resource-ids (signup_textfield_*): the id wins when it is on screen (it stays
    // right when the form is scrolled); older builds fall back to the field's position.
    protected override By EmailInput => Field("signup_textfield_email", 1);

    protected override By CreatePasswordInput => Field("signup_textfield_password", 2);

    protected override By ConfirmPasswordInput => Field("signup_textfield_confirm_password", 3);

    protected override By ReferralInput => Field("signup_textfield_referral_code", 4);

    private static By Field(string id, int position) =>
        AppiumBy.XPath($"(//android.widget.EditText[@resource-id='{id}'] | (//android.widget.EditText)[{position}])[1]");

    protected override By EmailPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter your email']");

    protected override By CreatePasswordPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Create your password']");

    protected override By ConfirmPasswordPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Confirm your password']");

    protected override By ReferralPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter referral code']");

    protected override By CreatePasswordToggle => AppiumBy.XPath(
        "(//android.widget.Button[@resource-id='signup_button_password_visibility'] | (//android.widget.EditText)[2]//android.widget.Button)[1]");

    protected override By ConfirmPasswordToggle => AppiumBy.XPath(
        "(//android.widget.Button[@resource-id='signup_button_confirm_password_visibility'] | (//android.widget.EditText)[3]//android.widget.Button)[1]");

    protected override By AgeCheckbox => AppiumBy.XPath("//android.widget.CheckBox");

    protected override By ConsentText => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'Terms') and contains(@text, 'Privacy Policy')]");

    protected override By ContinueText => AppiumBy.XPath("//android.widget.TextView[@text='Continue']");

    protected override By ContinueCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='Continue']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By ContinueButton => AppiumBy.XPath(
        "//android.widget.Button[ancestor::*[.//android.widget.TextView[@text='Continue']]]");

    protected override By SocialRegText => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'or register with')]");

    protected override By FacebookButton => AppiumBy.XPath(
        "//android.widget.ImageView[@content-desc='Connect with Facebook' or @content-desc='Register with Facebook' or @content-desc='signup_button_facebook' or @resource-id='signup_button_facebook']");

    protected override By TermsScreenTitle => AppiumBy.XPath("//android.widget.TextView[@text='Terms and Conditions']");

    protected override By PrivacyScreenTitle => AppiumBy.XPath("//android.widget.TextView[@text='Privacy Policy']");

    protected override By LegalWebview => AppiumBy.XPath("//android.webkit.WebView");

    protected override By PasswordWeakError => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Please check your password')]");

    protected override By PasswordPolicyError => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'at least 8 characters') or contains(@text, 'upper case')]");

    protected override By PasswordMismatchError => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'confirm password are different')]");

    protected override By EmailRequiredError => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Please enter an email')]");

    protected override By EmailInvalidError => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'valid email') or contains(@text, 'Invalid')]");

    protected override By ConsentRequiredError => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'Please confirm you are aged 18 or older')]");

    protected override By OopsTitle => AppiumBy.XPath("//android.widget.TextView[@text='Oops']");

    protected override By AlreadyRegisteredMessage => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'already registered')]");

    protected override By OopsOkText => AppiumBy.XPath("//android.widget.TextView[@text='OK']");
}
