using System.Globalization;
using System.Text.RegularExpressions;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile > Your details. Android checks the fields while typing; iOS only when Done is tapped, so on iOS a value is
/// refused by tapping Done (nothing is saved) and accepted by saving it. iOS messages stay until Done is tapped again, so
/// on iOS the form is opened again (without saving) after every refused value. A postcode typed on iOS opens the address
/// list, so saved postcodes are never changed.
/// </summary>
public sealed partial class DemographicsSteps
{
    private static YourDetailsPage Details => PageFactory.YourDetails();

    private static readonly DetailField[] OptionalFields =
    {
        DetailField.HomePhone, DetailField.MobilePhone, DetailField.Address2, DetailField.Address3, DetailField.Address4,
    };

    // The account's answers when the scenario started (put back after it), the answers saved now and answers typed for
    // the next Done.
    private Dictionary<DetailField, string> _detailsOriginal = new();
    private Dictionary<DetailField, string> _detailsSaved = new();
    private Dictionary<DetailField, string>? _detailsTyped;
    private string _unsavedLastName = "";

    private static string Label(DetailField field) => YourDetailsPage.Labels[field];

    private static string Show(IEnumerable<string> texts) => string.Join(" | ", texts.Select(t => $"'{t}'"));

    private void RememberSavedDetails()
    {
        _detailsOriginal = Details.Values();
        _detailsSaved = new Dictionary<DetailField, string>(_detailsOriginal);
    }

    /// <summary>Notes values saved by the scenario; the original answers are put back after it.</summary>
    private void NoteDetailsSaved(IReadOnlyDictionary<DetailField, string> values)
    {
        foreach (var (field, value) in values)
        {
            _detailsSaved[field] = value;
        }

        NeedsRestore("Your details", RestoreDetails);
    }

    /// <summary>
    /// Reads fields: the whole form from page sources (iOS: one, Android: one per screen), or field by field when only
    /// one or two are needed on Android.
    /// </summary>
    private Dictionary<DetailField, string> ReadDetails(IEnumerable<DetailField> fields)
    {
        var page = Details;
        var wanted = fields.ToList();
        return YourDetailsPage.IsAndroid && wanted.Count <= 2 ? wanted.ToDictionary(f => f, page.Value) : page.Values();
    }

    private void RestoreDetails()
    {
        // The form still open at the end of the scenario is used when it shows no dialog: every field is compared with
        // the original answers and typed back, so unsaved values are overwritten too. A typed postcode is not (it would
        // open the address list): then, as with any other screen, the form is opened from My Profile.
        var page = Details;
        var (section, leaveQuestion, completed) = page.SurveyState();
        if (section != "Your details" || leaveQuestion || completed is not null || _unsavedDetails.ContainsKey(DetailField.Postcode) ||
            !page.WaitUntilLoaded(5))
        {
            OpenSection("Your details");
        }

        var shown = ReadDetails(_detailsOriginal.Keys);
        var changed = _detailsOriginal.Where(o => !DemographicsPage.Same(shown[o.Key], o.Value)).ToList();
        if (changed.Count == 0)
        {
            return;
        }

        foreach (var (field, value) in changed)
        {
            page.Enter(field, value, readBack: false);
        }

        if (!SaveSection(page, "Your details", out var failure))
        {
            throw new InvalidOperationException(failure);
        }
    }

    /// <summary>Opens Your details again without saving (leaving with Leave when asked).</summary>
    private void ReopenDetails()
    {
        LeaveSections();
        OpenSection("Your details");
    }

    /// <summary>Compares every field with the expected values.</summary>
    private void CheckDetails(IReadOnlyDictionary<DetailField, string> expected, string context)
    {
        var page = Details;
        if (!page.IsDisplayed(1))
        {
            OpenSection("Your details");
        }

        var values = ReadDetails(expected.Keys);
        foreach (var (field, want) in expected)
        {
            var shown = values[field];
            _checks.Check(DemographicsPage.Same(shown, want), () =>
                $"{context}: {Label(field)} shows '{shown}' instead of '{want}' (evidence {page.SaveEvidence("details_value")})");
        }
    }

    // ---------- Form ----------

    [Then("^Your details should show its fields in order with mandatory fields marked$")]
    public void ThenDetailsFields(Table table)
    {
        var page = Details;
        var expected = table.Rows.Select(r => r["Field"]).ToList();
        var shown = page.LabelsInOrder();
        _checks.Check(shown.SequenceEqual(expected), () =>
            $"Your details shows the fields {Show(shown)} instead of {Show(expected)} (evidence {page.SaveEvidence("details_fields")})");

        var marks = page.MandatoryMarks();
        foreach (var row in table.Rows)
        {
            var field = YourDetailsPage.Labels.First(l => l.Value == row["Field"]).Key;
            var mandatory = row["Mandatory"] == "yes";
            var marked = marks[field];
            _checks.Check(marked == mandatory, () =>
                $"{row["Field"]} is {(marked ? "" : "not ")}marked with '*' although it is {(mandatory ? "" : "not ")}mandatory " +
                $"(evidence {page.SaveEvidence("details_star")})");
        }
    }

    [Then("^Your details should show the saved answers of the profile account$")]
    public void ThenDetailsSavedAnswers()
    {
        foreach (var field in YourDetailsPage.Mandatory)
        {
            _checks.Check(_detailsOriginal.GetValueOrDefault(field, "").Length > 0, () =>
                $"Your details of the profile account shows no saved {Label(field)} (evidence {Details.SaveEvidence("details_saved")})");
        }
    }

    [Then("^Gender should offer \"Male\", \"Female\", \"Non Binary\" and \"Prefer not to say\"$")]
    public void ThenGenderOptions()
    {
        var page = Details;
        var current = page.Value(DetailField.Gender);
        page.OpenGender();
        var shown = page.ShownGenderOptions();
        _checks.Check(shown.SequenceEqual(YourDetailsPage.GenderOptions), () =>
            $"Gender offers {Show(shown)} instead of {Show(YourDetailsPage.GenderOptions)} (evidence {page.SaveEvidence("details_gender")})");

        // Closes the list without a change.
        if (current.Length > 0 && shown.Contains(current))
        {
            page.ChooseShownGender(current);
        }
        else
        {
            page.CloseKeyboard();
        }
    }

    [Then("^Date of Birth should be shown as DD/MM/YYYY$")]
    public void ThenDobFormat()
    {
        var dob = Details.Value(DetailField.DateOfBirth);
        _checks.Check(Regex.IsMatch(dob, @"^\d{2}/\d{2}/\d{4}$"), $"Date of Birth shows '{dob}' instead of a DD/MM/YYYY date");
        _checks.AssertAll();
    }

    [Then("^Your details should be empty with its placeholders and Done disabled$")]
    public void ThenDetailsEmpty()
    {
        var page = Details;
        var values = page.Values();
        foreach (var (field, value) in values)
        {
            _checks.Check(value.Length == 0, () => $"{Label(field)} of a new account shows '{value}' instead of being empty");
        }

        var missing = YourDetailsPage.Placeholders.Where(p => !page.ShowsPlaceholder(p.Key)).Select(p => p.Value).ToList();
        _checks.Check(missing.Count == 0, () =>
            $"Your details does not show the placeholders {Show(missing)} (evidence {page.SaveEvidence("details_placeholders")})");
        _checks.Check(!page.IsEnabled("Done"), () => $"Done is enabled on an empty Your details (evidence {page.SaveEvidence("details_done")})");
    }

    // ---------- Saving ----------

    [When("^user fills only the mandatory fields and leaves the phone numbers and Address Lines 2 to 4 empty$")]
    public void WhenFillMandatoryOnly()
    {
        var page = Details;
        var typed = new Dictionary<DetailField, string>(_detailsSaved)
        {
            [DetailField.FirstName] = OtherName(_detailsSaved[DetailField.FirstName], "Mandy", "Molly"),
        };
        foreach (var field in OptionalFields)
        {
            typed[field] = "";
        }

        // The other mandatory answers are typed again (not the postcode on iOS: it would open the address list).
        foreach (var field in new[] { DetailField.FirstName, DetailField.LastName, DetailField.DateOfBirth, DetailField.Address1 })
        {
            page.Enter(field, typed[field], readBack: false);
        }

        if (YourDetailsPage.IsAndroid)
        {
            page.Enter(DetailField.Postcode, typed[DetailField.Postcode], readBack: false);
        }

        foreach (var field in OptionalFields)
        {
            page.Clear(field);
        }

        _detailsTyped = typed;
    }

    [When("^user changes first name, gender and date of birth and taps Done$")]
    public void WhenChangeNameGenderDob()
    {
        var page = Details;
        var gender = _detailsSaved[DetailField.Gender] == "Female" ? "Male" : "Female";
        var dob = _detailsSaved[DetailField.DateOfBirth] == "20/07/1991" ? "21/08/1992" : "20/07/1991";
        var typed = new Dictionary<DetailField, string>(_detailsSaved)
        {
            [DetailField.FirstName] = OtherName(_detailsSaved[DetailField.FirstName], "Changed", "Altered"),
            [DetailField.Gender] = gender,
            [DetailField.DateOfBirth] = dob,
        };
        var shown = page.Enter(DetailField.FirstName, typed[DetailField.FirstName]);
        Require(shown == typed[DetailField.FirstName],
            () => $"First Name shows '{shown}' after typing '{typed[DetailField.FirstName]}' (evidence {page.SaveEvidence("first_name_typed")})");
        page.SelectGender(gender);
        page.Enter(DetailField.DateOfBirth, dob, readBack: false);
        _detailsTyped = typed;
        WhenTapDone("Your details");
    }

    private static string OtherName(string current, string name, string otherwise) =>
        string.Equals(current, name, StringComparison.OrdinalIgnoreCase) ? otherwise : name;

    [When($"^user taps Done on ({Sections})$")]
    public void WhenTapDone(string section)
    {
        Section(section).Tap("Done");
        OnDoneTapped(section);
    }

    /// <summary>Answers typed for this Done count as saved (put back after the scenario).</summary>
    private void OnDoneTapped(string section)
    {
        if (section == "Your details" && _detailsTyped is { } typed)
        {
            NoteDetailsSaved(typed);
            _detailsTyped = null;
        }
        else if (section == "Employment")
        {
            OnEmploymentDone();
        }
        else if (section == "Pets")
        {
            OnPetsDone();
        }
        else if (section == "Shopping details")
        {
            OnShoppingDone();
        }
    }

    [Then("^Your details should show the new answers with the optional fields empty$")]
    public void ThenNewAnswersOptionalEmpty()
    {
        CheckDetails(_detailsSaved, "After saving only the mandatory fields");
        _checks.AssertAll();
    }

    [Then("^Your details should show the changed answers$")]
    public void ThenChangedAnswers()
    {
        CheckDetails(_detailsSaved, _persistenceContext);
        AssertIfLastPersistenceCheck();
    }

    [Then("^Household should show the changed name, gender and birth year and month as \"Person 1: You\" without letting the user edit them$")]
    public void ThenHouseholdPerson1()
    {
        OpenSection("Household");
        var page = PageFactory.Household();
        if (!page.GoToPeopleWithSavedAnswers())
        {
            _checks.Fail($"Household question 4 could not be reached with the saved answers (evidence {page.SaveEvidence("household_q4")})");
            return;
        }

        var person = page.Person1();
        var dob = DateTime.ParseExact(_detailsSaved[DetailField.DateOfBirth], "dd/MM/yyyy", CultureInfo.InvariantCulture);
        _checks.Check(person.Header.Length > 0, () => $"Household question 4 does not show '{page.Person1Header}' (evidence {page.SaveEvidence("person1")})");
        _checks.Check(DemographicsPage.Same(person.Name, _detailsSaved[DetailField.FirstName]), () =>
            $"'{page.Person1Header}' shows the name '{person.Name}' instead of '{_detailsSaved[DetailField.FirstName]}'");
        _checks.Check(DemographicsPage.Same(person.Gender, _detailsSaved[DetailField.Gender]), () =>
            $"'{page.Person1Header}' shows the gender '{person.Gender}' instead of '{_detailsSaved[DetailField.Gender]}'");
        _checks.Check(SameNumber(person.BirthYear, dob.Year), () => $"'{page.Person1Header}' shows the birth year '{person.BirthYear}' instead of {dob.Year}");
        _checks.Check(SameNumber(person.BirthMonth, dob.Month), () => $"'{page.Person1Header}' shows the birth month '{person.BirthMonth}' instead of {dob.Month}");
        _checks.Check(!person.Editable, () => $"'{page.Person1Header}' can be edited in Household (evidence {page.SaveEvidence("person1_editable")})");
        LeaveSections();
    }

    private static bool SameNumber(string shown, int expected) => int.TryParse(shown.Trim(), out var n) && n == expected;

    [Then($"^({Sections}) should still be marked \"Completed\"$")]
    public void ThenStillCompleted(string section)
    {
        OpenMyProfile();
        var status = Profile.SectionStatuses().FirstOrDefault(s => s.Title == section).Status ?? "";
        _checks.Check(DemographicsPage.Same(status, MyProfilePage.Completed), () =>
            $"{section} shows '{status}' instead of '{MyProfilePage.Completed}' (evidence {Profile.SaveEvidence("still_completed")})");
    }

    // ---------- Validation: shared checks ----------

    /// <summary>
    /// Types a value that must be refused with <paramref name="result"/> ("Done disabled" or a message) and checks that
    /// nothing is saved. The field is left with the refused value and noted: it is put back only when a later check
    /// needs it (<see cref="CleanDetails"/>), so a scenario that ends or reopens the form next does not pay for it, and
    /// the next value for the same field is typed over it.
    /// </summary>
    private void CheckDetailRefused(DetailField field, string value, string result, string what)
    {
        var page = Details;
        CleanDetails(includeValid: false, except: new[] { field });
        page.Enter(field, value, readBack: false, keepKeyboard: true);
        CheckRefusedResult(page, field, value, result, what);
        // A refused postcode must not list addresses: checked once after the result (the app had time to open the list).
        if (field == DetailField.Postcode && page.AddressListShown(0))
        {
            _checks.Fail($"{what}: the postcode opened the address list (evidence {page.SaveEvidence("refused_address_list")})");
            page.CloseAddressList();
        }
    }

    private void CheckRefusedResult(YourDetailsPage page, DetailField field, string value, string result, string what)
    {
        if (result == "Done disabled")
        {
            _checks.Check(!page.IsEnabled("Done", closeKeyboard: false), () => $"{what}: Done is enabled (evidence {page.SaveEvidence("refused_done")})");
        }
        else if (result == "app error")
        {
            // iOS Address Line 2 of 101 characters: the app refuses it with its general error alert (accepted by the user).
            page.Tap("Done");
            var outcome = page.WaitForAnyText(6, YourDetailsPage.AppError, "Your details completed");
            if (outcome == "Your details completed")
            {
                _checks.Fail($"{what}: Your details was saved instead of showing the app error");
                page.TapDialog("Continue");
                NoteDetailsSaved(new Dictionary<DetailField, string> { [field] = value });
                ReopenDetails();
                return;
            }

            _checks.Check(page.CloseAppError(), () => $"{what}: the app error '{YourDetailsPage.AppError}' is not shown (shown: {Show(page.Messages())}; evidence {page.SaveEvidence("refused_app_error")})");
        }
        else
        {
            var shown = page.ShowsMessage(result, 1);
            if (!shown && page.IsEnabled("Done", closeKeyboard: false))
            {
                // One wait for whichever comes: the message (refused on Done) or the completed dialog (saved).
                page.Tap("Done");
                var completed = $"Your details completed";
                var outcome = page.WaitForAnyText(4, result, completed);
                if (outcome == completed)
                {
                    _checks.Fail($"{what}: Your details was saved instead of showing '{result}'");
                    page.TapDialog("Continue");
                    NoteDetailsSaved(new Dictionary<DetailField, string> { [field] = value });
                    ReopenDetails();
                    return;
                }

                shown = outcome is not null || page.ShowsMessage(result, 0);
                if (!shown && page.CloseAppError())
                {
                    _checks.Fail($"{what}: the app error '{YourDetailsPage.AppError}' was shown instead of '{result}'");
                    _unsavedDetails[field] = true;
                    return;
                }
            }

            _checks.Check(shown, () => $"{what}: '{result}' is not shown (shown: {Show(page.Messages())}; evidence {page.SaveEvidence("refused_message")})");
        }

        _unsavedDetails[field] = true;
    }

    // Fields showing a typed value that is not saved: true = a refused value, false = a valid one.
    private readonly Dictionary<DetailField, bool> _unsavedDetails = new();

    /// <summary>
    /// Puts back the noted fields a check could be disturbed by: the refused ones (their message or disabled Done), and
    /// before a save also the valid ones. Android types them back. iOS types back two fields at most; the postcode (it
    /// opens the address list) or more fields are put back by opening the form again without saving.
    /// </summary>
    private void CleanDetails(bool includeValid, IEnumerable<DetailField> except)
    {
        var skip = except.ToHashSet();
        var fields = _unsavedDetails.Where(u => (u.Value || includeValid) && !skip.Contains(u.Key)).Select(u => u.Key).ToList();
        if (fields.Count == 0)
        {
            return;
        }

        if (!YourDetailsPage.IsAndroid && (fields.Contains(DetailField.Postcode) || fields.Count > 2))
        {
            ReopenDetails();
            return;
        }

        foreach (var field in fields)
        {
            Details.Enter(field, _detailsSaved[field], readBack: false);
            _unsavedDetails.Remove(field);
        }

        if (!YourDetailsPage.IsAndroid && _unsavedDetails.Count == 0 && Details.Messages().Count > 0)
        {
            ReopenDetails();
        }
    }

    /// <summary>
    /// Types values that must be accepted. Without <paramref name="save"/> the check is made while typing (no message and
    /// Done enabled; the values stay unsaved and are noted): both apps check names and phone numbers while typing (iOS
    /// probe 11/12/2026). With <paramref name="save"/> Done must save them and the form must show them again.
    /// </summary>
    private void CheckDetailsAccepted(IReadOnlyDictionary<DetailField, string> values, string what, bool save = false)
    {
        var page = Details;
        CleanDetails(includeValid: save, except: values.Keys);
        foreach (var (field, value) in values)
        {
            var shown = page.Enter(field, value);
            _checks.Check(DemographicsPage.Same(shown, value), () => $"{what}: {Label(field)} shows '{shown}' after typing '{value}'");
            _unsavedDetails[field] = false;
        }

        if (!save)
        {
            var messages = page.Messages();
            _checks.Check(messages.Count == 0, () => $"{what}: refused with {Show(messages)} (evidence {page.SaveEvidence("accepted_message")})");
            _checks.Check(page.IsEnabled("Done"), () => $"{what}: Done is disabled (evidence {page.SaveEvidence("accepted_done")})");
            return;
        }

        var messagesBefore = page.Messages();
        if (!page.IsEnabled("Done"))
        {
            _checks.Fail($"{what}: Done is disabled (shown: {Show(messagesBefore)}; evidence {page.SaveEvidence("accepted_done")})");
            ReopenDetails();
            return;
        }

        if (!SaveSection(page, "Your details", out _))
        {
            _checks.Fail($"{what}: Done did not save it (shown: {Show(page.Messages())}; evidence {page.SaveEvidence("accepted_not_saved")})");
            ReopenDetails();
            return;
        }

        NoteDetailsSaved(values);
        OpenSection("Your details");
        var savedValues = ReadDetails(values.Keys);
        foreach (var (field, value) in values)
        {
            var saved = savedValues[field];
            _checks.Check(DemographicsPage.Same(saved, value), () => $"{what}: {Label(field)} shows '{saved}' after saving '{value}'");
        }
    }

    // ---------- Validation: mandatory fields ----------

    [Then("^emptying each mandatory field should give this result$")]
    public void ThenEmptyMandatory(Table table)
    {
        foreach (var row in table.Rows)
        {
            var field = YourDetailsPage.Labels.First(l => l.Value == row["Field"]).Key;
            var cell = PlatformCell(row);
            if (cell == "not checked")
            {
                continue;
            }

            var result = Regex.Match(cell, "^message \"(.+)\"$") is { Success: true } m ? m.Groups[1].Value : cell;
            CheckDetailRefused(field, "", result, $"Empty {row["Field"]}");
        }
    }

    private static string PlatformCell(DataTableRow row) => row[YourDetailsPage.IsAndroid ? "Android result" : "iOS result"];

    [Then("^Address Line 1 with only spaces should keep Done disabled$")]
    public void ThenAddressSpaces() => CheckDetailRefused(DetailField.Address1, "   ", "Done disabled", "Address Line 1 with only spaces");

    [Then("^reopening Your details should still show the saved answers$")]
    public void ThenReopenStillSaved()
    {
        ReopenDetails();
        CheckDetails(_detailsSaved, "Opened again after the refused answers");
        _checks.AssertAll();
    }

    // ---------- Validation: names ----------

    private static string NameValue(string name) => name switch
    {
        "50 letters" => Letters(50),
        "51 letters" => Letters(51),
        "only spaces" => "   ",
        _ => name,
    };

    private static string Letters(int count) =>
        string.Concat(Enumerable.Repeat("Abcdefghij", count / 10 + 1))[..count];

    [Then("^first name and last name should accept these names$")]
    public void ThenNamesAccepted(Table table)
    {
        // Each name is typed over the previous one (checked while typing); the saved names are put back when needed.
        foreach (var row in table.Rows)
        {
            var name = NameValue(row["Name"]);
            CheckDetailsAccepted(new Dictionary<DetailField, string> { [DetailField.FirstName] = name, [DetailField.LastName] = name },
                $"First and last name '{row["Name"]}'");
        }
    }

    [Then("^first name and last name should refuse these names with these results$")]
    public void ThenNamesRefused(Table table)
    {
        // Name messages follow the typed name at once on both apps: the names of one field are typed over each other.
        foreach (var (field, name) in new[] { (DetailField.FirstName, "first name"), (DetailField.LastName, "last name") })
        {
            foreach (var row in table.Rows)
            {
                var message = PlatformCell(row).Replace("<field>", name).Replace("<Field>", char.ToUpperInvariant(name[0]) + name[1..]);
                CheckDetailRefused(field, NameValue(row["Name"]), message, $"{Label(field)} '{row["Name"]}'");
            }
        }

        _checks.AssertAll();
    }

    [Then("^first name \"(.+)\" should be refused with \"(.+)\"$")]
    public void ThenFirstNameRefused(string name, string message)
    {
        CheckDetailRefused(DetailField.FirstName, name, message, $"First name '{name}'");
        _checks.AssertAll();
    }

    // ---------- Validation: date of birth ----------

    /// <summary>The date of birth (DD/MM/YYYY) a table row stands for, worked out from today.</summary>
    private static string BirthDate(string row)
    {
        var today = DateTime.Today;
        DateTime? date = row switch
        {
            "18th birthday is today" => today.AddYears(-18),
            "18th birthday is tomorrow" => today.AddDays(1).AddYears(-18),
            "101st birthday in three weeks" => today.AddDays(21).AddYears(-101),
            "101st birthday is today" => today.AddYears(-101),
            "a year in the future" => today.AddYears(1),
            _ => null,
        };
        if (date is { } d)
        {
            return d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        return row switch
        {
            "year 1899" => "15/06/1899",
            "day 00" => "00/06/1990",
            "month 00" => "15/00/1990",
            _ => row,
        };
    }

    [Then("^date of birth should give these results and an invalid date should never be saved$")]
    public void ThenDobResults(Table table)
    {
        // Every date is typed over the previous one (each result follows the typed date: Android checks while typing, iOS
        // keeps Done disabled or checks on Done); the saved date is put back only when a later check needs it.
        // Accepted dates near an age limit are saved, as ages may only be checked on Done (Android probe dp/y22: the
        // 101st birthday today was refused only after Done; iOS checks the age of 18 only on Done). Calendar dates are
        // checked while typing on both apps (Android dp/y15-y16, iOS probe 11/12/2026), so 29/02/2000 is not saved.
        foreach (var row in table.Rows)
        {
            var result = PlatformCell(row);
            var date = BirthDate(row["Date of birth"]);
            var what = $"Date of birth '{row["Date of birth"]}' ({date})";
            switch (result)
            {
                case "not checked":
                    continue;
                case "accepted":
                    var name = row["Date of birth"];
                    var save = name.StartsWith("18th birthday", StringComparison.Ordinal) ||
                        (YourDetailsPage.IsAndroid && name.StartsWith("101st birthday", StringComparison.Ordinal));
                    CheckDetailsAccepted(new Dictionary<DetailField, string> { [DetailField.DateOfBirth] = date }, what, save: save);
                    break;
                default:
                    CheckDetailRefused(DetailField.DateOfBirth, date, result, what);
                    break;
            }
        }

        _checks.AssertAll();
    }

    [Then("^date of birth \"(.+)\" should be refused on Done$")]
    public void ThenDobRefusedOnDone(string row)
    {
        var page = Details;
        var date = BirthDate(row);
        page.Enter(DetailField.DateOfBirth, date, readBack: false);
        if (page.IsEnabled("Done"))
        {
            page.Tap("Done");
            if (page.IsCompletedDialogShown(3))
            {
                _checks.Fail($"Date of birth '{row}' ({date}) was saved");
                page.TapDialog("Continue");
                NoteDetailsSaved(new Dictionary<DetailField, string> { [DetailField.DateOfBirth] = date });
            }
        }

        _checks.AssertAll();
    }

    // ---------- Validation: phones, postcode and address ----------

    private static readonly DetailField[] Phones = { DetailField.HomePhone, DetailField.MobilePhone };

    private static string PhoneValue(string number) => number switch
    {
        "11 digits" => "07700900123",
        "15 digits" => "077009001234567",
        "16 digits" => "0770090012345678",
        "letters" => "0770abc",
        "\"+\"" => "+447700900",
        "\"-\"" => "0770-0900",
        _ => number,
    };

    [Then("^both phone numbers should give these results$")]
    public void ThenPhoneResults(Table table)
    {
        foreach (var row in table.Rows.Where(r => PlatformCell(r) == "accepted"))
        {
            var number = PhoneValue(row["Number"]);
            CheckDetailsAccepted(Phones.ToDictionary(p => p, _ => number), $"Phone numbers {row["Number"]} ('{number}')");
        }

        // Phone messages follow the typed value at once (iOS probe 11/12/2026): the refused values of one phone are
        // typed over each other; the phone is put back before the other one is checked (Android shows the same message).
        foreach (var phone in Phones)
        {
            foreach (var row in table.Rows.Where(r => PlatformCell(r) != "accepted"))
            {
                var number = PhoneValue(row["Number"]);
                var message = PlatformCell(row).Replace("<phone>", phone == DetailField.MobilePhone ? "mobile" : "phone");
                CheckDetailRefused(phone, number, message, $"{Label(phone)} {row["Number"]} ('{number}')");
            }
        }
    }

    [Then("^both phone numbers should accept \"(.+)\"$")]
    public void ThenPhonesAcceptedOne(string number) =>
        CheckDetailsAccepted(Phones.ToDictionary(p => p, _ => number), $"Phone numbers '{number}'");

    [Then("^both phone numbers should refuse \"(.+)\" as too short$")]
    public void ThenPhonesTooShort(string value)
    {
        foreach (var phone in Phones)
        {
            CheckDetailRefused(phone, value, "Please enter a valid phone number", $"{Label(phone)} '{value}'");
        }

        _checks.AssertAll();
    }

    [Then("^postcode should accept UK postcodes with and without a space and change lower case letters to capitals on Android$")]
    public void ThenPostcodesAccepted()
    {
        foreach (var (typed, expected) in new[] { ("sw1a 1aa", "SW1A 1AA"), ("SW1A1AA", "SW1A1AA") })
        {
            // iOS keeps the typed case (known defect): there only the acceptance is checked.
            CheckPostcodeShown(typed, YourDetailsPage.IsAndroid ? expected : typed);
        }
    }

    [Then("^postcode \"(.+)\" should be shown as \"(.+)\"$")]
    public void ThenPostcodeShownAs(string typed, string expected)
    {
        CheckPostcodeShown(typed, expected);
        _checks.AssertAll();
    }

    private void CheckPostcodeShown(string typed, string expected)
    {
        var page = Details;
        CleanDetails(includeValid: false, except: new[] { DetailField.Postcode });
        var shown = page.Enter(DetailField.Postcode, typed);
        if (page.AddressListShown(5))
        {
            // iOS: a valid postcode lists its addresses.
            page.CloseAddressList();
            shown = page.Value(DetailField.Postcode);
        }
        else
        {
            var messages = page.Messages();
            _checks.Check(messages.Count == 0, () => $"Postcode '{typed}' was refused with {Show(messages)} (evidence {page.SaveEvidence("postcode_accepted")})");
        }

        _checks.Check(shown.Length == 0 || shown == expected, () => $"Postcode '{typed}' shows '{shown}' instead of '{expected}'");
        // Only the postcode changed (iOS: the list was closed without picking). The next postcode is typed over it.
        _unsavedDetails[DetailField.Postcode] = false;
    }

    [Then("^on iOS a valid postcode should list its addresses and the picked address should fill Address Lines 1 and 4$")]
    public void ThenIosAddressLookup()
    {
        if (YourDetailsPage.IsAndroid)
        {
            return;
        }

        var page = Details;
        page.Enter(DetailField.Postcode, "E1 6AN", readBack: false);
        if (!page.AddressListShown(6))
        {
            _checks.Fail($"Postcode 'E1 6AN' did not list its addresses (evidence {page.SaveEvidence("address_list")})");
            ReopenDetails();
            return;
        }

        var picked = page.PickFirstAddress();
        var lines = page.Values();
        var line1 = lines[DetailField.Address1];
        var line4 = lines[DetailField.Address4];
        _checks.Check(picked.Length > 0, () => $"No address could be picked (evidence {page.SaveEvidence("address_pick")})");
        _checks.Check(line1.Length > 0 && picked.Contains(line1, StringComparison.OrdinalIgnoreCase), () =>
            $"The picked address '{picked}' filled Address Line 1 with '{line1}'");
        _checks.Check(line4.Length > 0, () => $"The picked address '{picked}' left Address Line 4 empty");
        // Not saved: put back when a later check needs it (before a save the form is opened again).
        foreach (var field in new[] { DetailField.Postcode, DetailField.Address1, DetailField.Address2, DetailField.Address3, DetailField.Address4 })
        {
            _unsavedDetails[field] = false;
        }
    }

    [Then("^postcode should refuse \"(.+)\", \"(.+)\", \"(.+)\" and \"(.+)\" with \"(.+)\"$")]
    public void ThenPostcodesRefused(string a, string b, string c, string d, string message)
    {
        // Postcode messages follow the typed value at once (iOS probe 11/12/2026): typed over each other.
        foreach (var value in new[] { a, b, c, d })
        {
            CheckDetailRefused(DetailField.Postcode, value, message, $"Postcode '{value}'");
        }
    }

    [Then("^Address Lines 1 and 2 should accept 100 characters and refuse 101 with these results$")]
    public void ThenAddressLength(Table table)
    {
        var fields = table.Rows.Select(r => YourDetailsPage.Labels.First(l => l.Value == r["Field"]).Key).ToList();
        // iOS checks the address length only on Done: the 100 characters are saved there, all lines in one save.
        CheckDetailsAccepted(fields.ToDictionary(f => f, _ => Letters(100)),
            $"{string.Join(" and ", fields.Select(Label))} of 100 characters", save: !YourDetailsPage.IsAndroid);
        foreach (var row in table.Rows)
        {
            var field = YourDetailsPage.Labels.First(l => l.Value == row["Field"]).Key;
            var result = PlatformCell(row);
            if (result != "not checked")
            {
                CheckDetailRefused(field, Letters(101), result, $"{Label(field)} of 101 characters");
            }
        }

        _checks.AssertAll();
    }

    [Then("^Address Line 1 \"(.+)\" should be refused with \"(.+)\"$")]
    public void ThenAddressRefused(string value, string message)
    {
        CheckDetailRefused(DetailField.Address1, value, message, $"Address Line 1 '{value}'");
        _checks.AssertAll();
    }

    // ---------- Leaving ----------

    [When("^user changes the last name without saving$")]
    public void WhenChangeLastNameUnsaved()
    {
        _unsavedLastName = OtherName(_detailsSaved[DetailField.LastName], "Unsaved", "Pending");
        Details.Enter(DetailField.LastName, _unsavedLastName, readBack: false);
    }

    [Then("^top back arrow, bottom Back and Android back should each ask \"Leave this survey\\?\"$")]
    public void ThenEveryBackAsks()
    {
        var page = Details;
        page.TapTopBack();
        CheckLeaveQuestion(page, "The top back arrow");
        page.TapBottomBack();
        CheckLeaveQuestion(page, "Bottom Back");
        if (page.TapPhoneBack())
        {
            CheckLeaveQuestion(page, "Android back");
        }
    }

    [When("^user taps Continue on the leave question$")]
    public void WhenContinueOnLeave()
    {
        var page = Details;
        page.TapTopBack();
        Require(page.IsLeaveDialogShown(4), () => $"The top back arrow did not ask '{DemographicsPage.LeaveTitle}' (evidence {page.SaveEvidence("leave_continue")})");
        page.TapDialog("Continue");
    }

    [Then("^Your details should still show the unsaved change$")]
    public void ThenUnsavedChangeKept()
    {
        var page = Details;
        if (!page.IsDisplayed(4))
        {
            _checks.Fail($"Your details is no longer shown (evidence {page.SaveEvidence("unsaved_change")})");
            return;
        }

        var shown = page.Value(DetailField.LastName);
        _checks.Check(shown == _unsavedLastName, () => $"Last Name shows '{shown}' instead of the unsaved '{_unsavedLastName}'");
    }

    [When("^user leaves Your details and confirms with Leave$")]
    public void WhenLeaveDetails() => LeaveWithLeave(Details, "Your details");

    [When("^user confirms with Leave$")]
    public void WhenConfirmLeave()
    {
        var (section, leaveQuestion, _) = Details.SurveyState();
        if (leaveQuestion)
        {
            Details.TapDialog("Leave");
            CheckOnMyProfile("Leave");
            return;
        }

        Require(section is not null, () => $"No section is open to leave (evidence {Details.SaveEvidence("confirm_leave")})");
        LeaveWithLeave(Section(section!), section!);
    }

    /// <summary>Top back arrow, then Leave on the leave question; checks that My Profile is shown.</summary>
    private void LeaveWithLeave(DemographicsPage page, string section)
    {
        page.TapTopBack();
        Require(page.IsLeaveDialogShown(4), () => $"Leaving {section} with unsaved changes did not ask '{DemographicsPage.LeaveTitle}' (evidence {page.SaveEvidence("leave")})");
        page.TapDialog("Leave");
        CheckOnMyProfile($"Leave on {section}");
    }

    [Then("^reopening Your details should show the saved answers$")]
    public void ThenReopenSaved()
    {
        OpenSection("Your details");
        CheckDetails(_detailsSaved, "Opened again after leaving");
    }

    [When("^user types a field back to its saved value$")]
    public void WhenTypeBack()
    {
        var page = Details;
        page.Enter(DetailField.LastName, OtherName(_detailsSaved[DetailField.LastName], "Unsaved", "Pending"), readBack: false);
        page.Enter(DetailField.LastName, _detailsSaved[DetailField.LastName], readBack: false);
    }

    [Then("^leaving Your details should not ask anything$")]
    public void ThenLeaveWithoutQuestion()
    {
        var page = Details;
        page.TapTopBack();
        _checks.Check(!page.AsksToLeave(), () =>
            $"Leaving Your details with its saved values typed back asked '{DemographicsPage.LeaveTitle}' (evidence {page.SaveEvidence("leave_no_change")})");
        LeaveSections();
        CheckOnMyProfile("Leaving Your details without changes");
        _checks.AssertAll();
    }

    [Then("^Your details should show the saved answers$")]
    public void ThenDetailsShowSaved()
    {
        CheckDetails(_detailsSaved, "After relaunching the app");
        _checks.AssertAll();
    }

    [When("^user leaves Your details without saving$")]
    public void WhenLeaveDetailsWithoutSaving() => LeaveSections();

    [Then("^Your details should still be empty on the new account$")]
    public void ThenDetailsStillEmpty()
    {
        OpenSection("Your details");
        foreach (var (field, value) in Details.Values())
        {
            _checks.Check(value.Length == 0, () => $"{Label(field)} shows '{value}' after leaving the new account's Your details without saving");
        }

        LeaveSections();
    }

    // ---------- Known defects ----------

    [Then("^empty Gender should show \"(.+)\"$")]
    public void ThenEmptyGenderPlaceholder(string placeholder)
    {
        var page = Details;
        _checks.Check(page.ShowsText(placeholder), () =>
            $"An empty Gender does not show '{placeholder}' (evidence {page.SaveEvidence("gender_placeholder")})");
        _checks.AssertAll();
    }
}
