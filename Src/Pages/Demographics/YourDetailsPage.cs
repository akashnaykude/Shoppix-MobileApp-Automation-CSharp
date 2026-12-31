using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

public enum DetailField
{
    FirstName,
    LastName,
    Gender,
    DateOfBirth,
    HomePhone,
    MobilePhone,
    Postcode,
    Address1,
    Address2,
    Address3,
    Address4,
}

/// <summary>
/// My Profile > Your details (discovery dp/y01-y53, f05-f06; ip/i10-ii0): one form, Back and Done. Android checks the
/// fields while typing; iOS only on Done (one generic date message) and opens "Select your address" for a postcode.
/// </summary>
public abstract class YourDetailsPage : DemographicsPage
{
    public static readonly IReadOnlyDictionary<DetailField, string> Labels = new Dictionary<DetailField, string>
    {
        [DetailField.FirstName] = "First Name",
        [DetailField.LastName] = "Last Name",
        [DetailField.Gender] = "Gender",
        [DetailField.DateOfBirth] = "Date of Birth",
        [DetailField.HomePhone] = "Phone Number (Home)",
        [DetailField.MobilePhone] = "Phone Number (Mobile)",
        [DetailField.Postcode] = "Postcode",
        [DetailField.Address1] = "Address Line 1",
        [DetailField.Address2] = "Address Line 2",
        [DetailField.Address3] = "Address Line 3",
        [DetailField.Address4] = "Address Line 4",
    };

    /// <summary>Placeholder of each empty field (Android and iOS).</summary>
    public static readonly IReadOnlyDictionary<DetailField, string> Placeholders = new Dictionary<DetailField, string>
    {
        [DetailField.FirstName] = "Enter First Name",
        [DetailField.LastName] = "Enter Last Name",
        [DetailField.Gender] = "Please select an option",
        [DetailField.DateOfBirth] = "DD/MM/YYYY",
        [DetailField.HomePhone] = "Phone Number (Home)",
        [DetailField.MobilePhone] = "Phone Number (Mobile)",
        [DetailField.Postcode] = "Postcode",
        [DetailField.Address1] = "Address Line 1",
        [DetailField.Address2] = "Address Line 2",
        [DetailField.Address3] = "Address Line 3",
        [DetailField.Address4] = "Address Line 4",
    };

    public static readonly DetailField[] Mandatory =
    {
        DetailField.FirstName, DetailField.LastName, DetailField.Gender, DetailField.DateOfBirth, DetailField.Postcode, DetailField.Address1,
    };

    public static readonly string[] GenderOptions = { "Male", "Female", "Non Binary", "Prefer not to say" };

    public static readonly DetailField[] TextFields = Enum.GetValues<DetailField>().Where(f => f != DetailField.Gender).ToArray();

    protected YourDetailsPage(AppiumDriver driver) : base(driver)
    {
    }

    protected override string Title => "Your details";

    public static bool IsAndroid => TestHost.Platform == MobilePlatform.Android;

    // ---------- Locators per platform ----------

    protected abstract By FieldLocator(DetailField field);

    protected abstract By LabelLocator(string label);

    protected abstract By StarLocator { get; }

    protected abstract By GenderOptionLocator(string option);

    /// <summary>Types the date of birth digits (DDMMYYYY) into its masked field.</summary>
    /// <summary>
    /// Types the digits of a date (DD/MM/YYYY without slashes) over what the field shows. <paramref name="focused"/>: the
    /// keyboard is still open on the field with the cursor after the last digit.
    /// </summary>
    protected abstract void TypeDate(AppiumElement field, string digits, bool focused);

    // iOS: the date field element while the keyboard stays open on it (no lookup for the next date).
    private static AppiumElement? _focusedDob;

    /// <summary>Value shown by the gender field ("" when empty).</summary>
    protected abstract string GenderValue(AppiumElement field);

    // ---------- Fields ----------

    /// <summary>Brings a field (and its label) on screen.</summary>
    public void Reveal(DetailField field)
    {
        CloseKeyboard();
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            ScrollIntoViewIos(LabelLocator(Labels[field]));
            return;
        }

        if (FindAll(FieldLocator(field)).Any())
        {
            return;
        }

        if ((int)field >= (int)DetailField.Postcode)
        {
            SwipeUpUntilShown(FieldLocator(field), 3);
        }
        else
        {
            // UiScrollable.scrollToBeginning sometimes stops short of the top (phase 1 run 3: First Name stayed hidden).
            ScrollListToTop();
            SwipeDownUntilShown(FieldLocator(field), 3);
        }
    }

    /// <summary>iOS: the field the keyboard was left open on by <see cref="Enter"/> (null when closed).</summary>
    private static DetailField? KeyboardOpenOn { get; set; }

    /// <summary>A new screen was opened: no field is focused any more.</summary>
    public static void ForgetFocusedField()
    {
        KeyboardOpenOn = null;
        _focusedDob = null;
        ForgetFocusedElement();
    }

    /// <summary>The form is drawn as grey placeholders until the saved answers arrive (iOS BrowserStack: over 8 s).</summary>
    public override bool WaitUntilLoaded(double timeout) =>
        WaitForCondition(() => Present(LabelLocator(Labels[DetailField.FirstName])), timeout);

    public AppiumElement Field(DetailField field)
    {
        Reveal(field);
        return Find(FieldLocator(field), 8);
    }

    /// <summary>Value of a field as shown ("" when empty: the placeholder is not a value).</summary>
    public string Value(DetailField field)
    {
        var element = Field(field);
        var value = field == DetailField.Gender ? GenderValue(element) : FieldValue(element);
        return Same(value, Placeholders[field]) ? "" : value;
    }

    /// <summary>
    /// The empty field shows its placeholder (Android: a text inside the field; iOS: the field's value is the placeholder).
    /// </summary>
    public bool ShowsPlaceholder(DetailField field)
    {
        var element = Field(field);
        if (IsIos)
        {
            // An empty iOS text field has its placeholder as value (FieldValue turns that into "").
            return Same(field == DetailField.Gender ? GenderValue(element) : Attr(element, "value") ?? "", Placeholders[field]);
        }

        return field == DetailField.Gender ? Same(GenderValue(element), Placeholders[field]) || ShowsText(Placeholders[field]) : ShowsText(Placeholders[field]);
    }

    /// <summary>Placeholders that are not shown, in field order.</summary>
    public virtual List<string> MissingPlaceholders() =>
        Placeholders.Where(p => !ShowsPlaceholder(p.Key)).Select(p => p.Value).ToList();

    /// <summary>Every field with its value, top to bottom.</summary>
    public virtual Dictionary<DetailField, string> Values() =>
        Enum.GetValues<DetailField>().ToDictionary(f => f, Value);

    /// <summary>
    /// Types a value into a text field and closes the keyboard; the date of birth takes DD/MM/YYYY or its digits.
    /// Returns the value the field shows afterwards ("" without <paramref name="readBack"/>).
    /// <paramref name="keepKeyboard"/> (iOS): the keyboard stays open, so the next value for the same field is typed at
    /// once (no reveal, no keyboard close in between: ~2 s a value on BrowserStack).
    /// </summary>
    public string Enter(DetailField field, string text, bool readBack = true, bool keepKeyboard = false)
    {
        if (field == DetailField.Gender)
        {
            SelectGender(text);
            return readBack ? Value(field) : "";
        }

        var focused = IsIos && KeyboardOpenOn == field && KeyboardMayBeOpen;
        KeyboardOpenOn = null;
        if (field == DetailField.DateOfBirth)
        {
            var element = focused && _focusedDob is { } dob ? dob : focused ? Find(FieldLocator(field), 8) : Field(field);
            // The masked date takes key presses, which need the field focused (keyboard opens).
            NoteKeyboardMayOpen();
            TypeDate(element, text.Replace("/", ""), focused);
            _focusedDob = element;
        }
        else
        {
            if (!focused)
            {
                Reveal(field);
            }

            // A value the app cuts or filters (e.g. 51 letters) is not a failure; a field that never showed up is.
            if (!TypeText(FieldLocator(field), text) && !FindAll(FieldLocator(field)).Any())
            {
                Reveal(field);
                if (!TypeText(FieldLocator(field), text) && !FindAll(FieldLocator(field)).Any())
                {
                    throw new InvalidOperationException(
                        $"Could not find {Labels[field]} to type '{text}' (evidence {SaveEvidence("type_failed")})");
                }
            }
        }

        if (keepKeyboard && IsIos && !readBack)
        {
            KeyboardOpenOn = field;
            return "";
        }

        CloseKeyboard();
        if (!readBack)
        {
            return "";
        }

        // iOS: the value was read from the field right after typing (the postcode may open its address list instead).
        if (IsIos && field != DetailField.DateOfBirth && field != DetailField.Postcode && LastTypedIos is { } typed)
        {
            return typed;
        }

        return AddressListShown() ? "" : Value(field);
    }

    public void Clear(DetailField field) => Enter(field, "");

    /// <summary>The field labels in the order they are shown, top to bottom.</summary>
    public virtual List<string> LabelsInOrder()
    {
        ScrollListToTop();
        var seen = new List<string>();
        for (var pass = 0; pass < 3; pass++)
        {
            foreach (var text in PageTexts().Where(t => Labels.Values.Contains(t)))
            {
                if (!seen.Contains(text))
                {
                    seen.Add(text);
                }
            }

            if (seen.Contains(Labels[DetailField.Address4]))
            {
                break;
            }

            FastSwipeUp();
            Thread.Sleep(400);
        }

        ScrollListToTop();
        return seen;
    }

    /// <summary>Whether each field is marked with a "*".</summary>
    public virtual Dictionary<DetailField, bool> MandatoryMarks() =>
        Enum.GetValues<DetailField>().ToDictionary(f => f, IsMarkedMandatory);

    /// <summary>True when a "*" is shown right after the field's label.</summary>
    public bool IsMarkedMandatory(DetailField field)
    {
        Reveal(field);
        var label = FindAll(LabelLocator(Labels[field])).FirstOrDefault(l => l.Displayed);
        if (label is null)
        {
            return false;
        }

        var right = label.Location.X + label.Size.Width;
        var middle = label.Location.Y + label.Size.Height / 2;
        return FindAll(StarLocator).Any(s =>
            Math.Abs(s.Location.Y + s.Size.Height / 2 - middle) < 20 && s.Location.X >= right - 5 && s.Location.X < right + 60);
    }

    // ---------- Gender ----------

    public void OpenGender()
    {
        CloseKeyboard();
        Field(DetailField.Gender).Click();
        // Open list: every option is shown (a closed one shows at most the picked value). Was a fixed 600 ms.
        WaitForCondition(() => GenderOptionsShown() >= GenderOptions.Length, 3);
    }

    /// <summary>Gender option texts on screen, repeats counted (the field's own value is one of them).</summary>
    private int GenderOptionsShown() => Texts().Count(t => GenderOptions.Contains(t));

    /// <summary>Gender options offered by the open dropdown, in order.</summary>
    public List<string> ShownGenderOptions() =>
        GenderOptions.Where(o => FindAll(GenderOptionLocator(o)).Any(e => e.Displayed))
            .OrderBy(o => FindAll(GenderOptionLocator(o)).Last().Location.Y)
            .ToList();

    public void SelectGender(string option)
    {
        OpenGender();
        ChooseShownGender(option);
    }

    /// <summary>Picks an option of the open gender dropdown.</summary>
    public void ChooseShownGender(string option)
    {
        var choice = FindAll(GenderOptionLocator(option)).LastOrDefault()
                     ?? throw new NoSuchElementException($"Gender option '{option}' not shown");
        choice.Click();
        WaitForCondition(() => GenderOptionsShown() <= 1, 3);
    }

    // ---------- iOS address lookup ----------

    /// <summary>iOS: "Select your address" opened by a postcode. Always false on Android.</summary>
    public virtual bool AddressListShown(double timeout = 0) => false;

    /// <summary>iOS: picks the first listed address; returns its text. Android: "".</summary>
    public virtual string PickFirstAddress() => "";

    /// <summary>iOS: leaves the address list with its back arrow.</summary>
    public virtual void CloseAddressList()
    {
    }

    // ---------- Messages ----------

    /// <summary>
    /// True when the message (compared loosely) is shown. iOS keeps off-screen texts in the tree, so it is read there
    /// without scrolling; Android scrolls the whole form once.
    /// </summary>
    public bool ShowsMessage(string message, double timeout = 2)
    {
        if (IsIos)
        {
            // One small lookup per poll instead of a page source (~0.25 s against ~0.7-1 s on BrowserStack, run
            // dm_ios_yd10); the page texts are read once when the label is written differently (apostrophe, full stop).
            var quoted = message.TrimEnd('.').Replace("\\", "\\\\").Replace("\"", "\\\"");
            var locator = new ByIosNSPredicate($"type == 'XCUIElementTypeStaticText' AND label BEGINSWITH \"{quoted}\" AND visible == 1");
            return WaitForCondition(() => FindAll(locator).Count > 0, timeout) || ShowsText(message);
        }

        if (ShowsText(message, timeout))
        {
            return true;
        }

        for (var pass = 0; pass < 2; pass++)
        {
            FastSwipeUp();
            Thread.Sleep(300);
            if (ShowsText(message))
            {
                ScrollListToTop();
                return true;
            }
        }

        ScrollListToTop();
        return ShowsText(message);
    }

    public const string AppError = "We apologize but an error occured within the application. Please try again later.";

    /// <summary>Closes the app error alert with OK; true when it was shown.</summary>
    public bool CloseAppError()
    {
        if (!ShowsText(AppError))
        {
            return false;
        }

        Tap("OK");
        WaitForCondition(() => !ShowsText(AppError), 3);
        return true;
    }
}
