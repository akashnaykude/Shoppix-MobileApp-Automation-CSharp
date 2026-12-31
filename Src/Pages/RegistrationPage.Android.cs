using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android locators for the Registration screen.</summary>
public sealed class RegistrationPageAndroid : RegistrationPage
{
    public RegistrationPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By Logo => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Kantar Logo']");

    protected override By Heading => AppiumBy.XPath("//android.widget.TextView[@text='Welcome to Shoppix!']");

    protected override By Subtitle => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'Start snapping receipts') and contains(@text, 'earning rewards')]");

    protected override By BackButton => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back' or contains(@content-desc, '_button_back')]");

    protected override By EmailLabel => AppiumBy.XPath("//android.widget.TextView[@text='Email']");

    protected override By CreatePasswordLabel => AppiumBy.XPath("//android.widget.TextView[@text='Create password']");

    protected override By ConfirmPasswordLabel => AppiumBy.XPath("//android.widget.TextView[@text='Confirm Password']");

    protected override By ReferralLabel => AppiumBy.XPath("//android.widget.TextView[@text='Have a referral code?']");

    protected override By EmailInput => AppiumBy.XPath("(//android.widget.EditText)[1]");

    protected override By CreatePasswordInput => AppiumBy.XPath("(//android.widget.EditText)[2]");

    protected override By ConfirmPasswordInput => AppiumBy.XPath("(//android.widget.EditText)[3]");

    protected override By ReferralInput => AppiumBy.XPath("(//android.widget.EditText)[4]");

    protected override By EmailPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter your email']");

    protected override By CreatePasswordPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Create your password']");

    protected override By ConfirmPasswordPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Confirm your password']");

    protected override By ReferralPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter referral code']");

    protected override By CreatePasswordToggle => AppiumBy.XPath("(//android.widget.EditText)[2]//android.widget.Button");

    protected override By ConfirmPasswordToggle => AppiumBy.XPath("(//android.widget.EditText)[3]//android.widget.Button");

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
        "//android.widget.ImageView[@content-desc='Connect with Facebook' or @content-desc='Register with Facebook']");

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
