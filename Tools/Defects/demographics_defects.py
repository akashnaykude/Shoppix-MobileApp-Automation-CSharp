"""Shoppix My Profile (Demographics) defect sheet for developers.

Status after the QA review of 18/12/2026 against the v14 builds. Only confirmed defects are listed (2+ reproductions);
items closed as "not a defect / by design" and fixed ones are left out on purpose.
IDs are numbered DM-01, DM-02, ... in this sheet's own order (no gaps).
"""
import os, shutil
from openpyxl import Workbook
from openpyxl.styles import Alignment, Font, PatternFill, Border, Side

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(os.path.dirname(REPO), "Defects")
SHOTS = os.path.join(REPO, "artifacts", "screenshots")
DATE = "2026-12-18"
EV_NAME = f"Demographics_evidence_{DATE}"
EV_DIR = os.path.join(OUT_DIR, EV_NAME)

AND = "Found on: Android app 13.0.0 (1796633504), Xiaomi Redmi 9A, Android 10"
IOS = "Found on: iOS app 13.0.0 (261209114313), iPhone 17, iOS 26 (BrowserStack)"
BOTH = AND + "\n" + IOS
OPEN = "Open - still valid on the v14 build (QA review 18/12/2026)"

LOGIN = ("1. Open the Shoppix app (stage) and log in with an account whose My Profile is fully completed "
         "(all 5 sections show 'Completed').\n")
TO = "2. Tap the menu icon (top left) > My Profile > {0}.\n"


def steps(section, *rest, login=LOGIN):
    text = login + TO.format(section)
    for i, s in enumerate(rest, 3):
        text += f"{i}. {s}\n"
    return text.strip()


D = [
 dict(id="DM-01",
  t="Household: after removing the main shopper, the user's ethnicity is pre-filled with the removed person's ethnicity",
  s="Household", p="iOS", sev="High",
  d="When the person who is the main shopper is removed from the household, the app makes the user ('Me') the main shopper "
    "and asks 'What is the main shopper's ethnicity?' again. On iOS this question is already filled with the ethnicity of "
    "the person who was removed, and Done is enabled. The user can tap Done without noticing and their ethnicity is saved "
    "wrong. Ethnicity is sensitive personal data. Android shows the question empty (correct).",
  pre="Account with My Profile completed and this Household: 'Share household with a partner or family members', household "
      "size 3, 2 adults (Me + 'Partner'), 1 child. Main shopper = Me, with ethnicity 'Asian or Asian British > Indian'.",
  st=LOGIN + "Part A - make Partner the main shopper:\n"
     "2. Menu > My Profile > Household.\n"
     "3. Tap Next on every question without changing anything until 'Who is mainly responsible for the grocery shopping?'.\n"
     "4. Select 'Partner' and tap Next.\n"
     "5. On 'What is the main shopper's ethnicity?' select 'Chinese' and tap Done. 'Household completed' is shown; tap Continue.\n"
     "Part B - remove Partner:\n"
     "6. Open Household again. Question 1 ('What type of household do you live in?'): tap Next.\n"
     "7. Question 2 ('Household size'): change 3 to 2, tap Next and confirm the new size with Yes.\n"
     "8. Question 3: 'Aged 16 years or older?' 2 -> 1 (keep 'Under 16 years old?' = 1), tap Next.\n"
     "9. Question 4 ('Who's who in your household?'): tap the trash icon on the 'Partner' card. The card shows 'This member will be removed from your household.'\n"
     "10. Tap Next until 'Who is mainly responsible for the grocery shopping?'. 'Me' is selected automatically. Tap Next.\n"
     "11. Look at 'What is the main shopper's ethnicity?' (Question 7 out of 7).",
  a="The ethnic group field already shows 'Chinese' (Partner's ethnicity, not the user's own 'Indian') and Done is enabled. "
    "Tapping Done saves 'Chinese' as the user's ethnicity although the user never chose it.",
  e="The ethnicity question is empty and Done stays disabled until the user picks their own ethnicity (as on Android).",
  ev=["household_ethnicity_value_120007.png", "household_ethnicity_done_120008.png", "household_ethnicity_value_100832.png"],
  b=IOS, rep="iOS 3x: 12/12 dm_ios_hh1, 17/12 fr_ios_dm, 17/12 dm01_ios (retest). Android: not reproducible (dm01_and passed)."),

 dict(id="DM-02",
  t="Employment: answers of the employed questions come back after 'Full time education' was saved",
  s="Employment", p="Android", sev="Medium",
  d="When the chief income earner's status is changed from an 'Employed' status to 'Full time education' and saved, only 3 "
    "questions are asked, so the 8 employed questions should be cleared. On Android, when the user opens Employment again "
    "(same app session) and picks an 'Employed' status again, all 8 follow-up questions still show the old answers with Next "
    "enabled. The user can save these old answers without looking at them. Not checked: whether the old answers are also "
    "still stored on the server.",
  pre="Account with Employment saved with status 'Employed - over 30 hours a week' and these answers: working in the last 6 "
      "months 'Yes', state benefits only 'Yes', occupation 'Engineer', company type 'Retail', 'Non-manual', qualifications "
      "'Degree', workforce '25 - 199', staff responsible for '1 - 4'.",
  st=steps("Employment",
     "Tap Next until 'What is the Highest Earner's employment status?'.",
     "Select 'Full time education'. The button changes to Done. Tap Done; 'Employment completed' is shown; tap Continue.",
     "Without closing the app, open Employment again and tap Next until the employment status question.",
     "Select 'Employed - over 30 hours a week' and tap Next through the following questions, reading each answer."),
  a="Every follow-up question shows the old answer: 'Yes', 'Yes', 'Engineer', 'Retail', 'Non-manual', 'Degree', '25 - 199', "
    "'1 - 4', with Next enabled.",
  e="After 'Full time education' is saved, the employed questions are empty and must be answered again.",
  ev=["employment_not_empty_100609.png", "employment_not_empty_100619.png", "employment_not_empty_100641.png"],
  b=AND, rep="Android 2x: dm_employment2 (10/12), fr_and_dm (17/12). iOS: not reproducible."),

 dict(id="DM-03",
  t="Your details: UK phone numbers in +44 format are refused",
  s="Your details", p="Both", sev="Medium",
  d="A valid UK mobile number written in international format (+44...) cannot be saved in either phone field. Many users "
    "store their number as +44 in their phone. They must rewrite it as 07... to save the form.",
  pre="Any account with Your details completed. Write down the current 'Phone Number (Mobile)' and 'Phone Number (Home)'.",
  st=steps("Your details",
     "Tap 'Phone Number (Mobile)', clear the value and type +447700900123.",
     "Tap 'Phone Number (Home)', clear the value and type +447700900123.",
     "Tap Done.",
     "Read the messages under both phone fields.",
     "Put the original phone numbers back and tap Done."),
  a="Android: 'Please enter a valid phone number' is shown and Done is disabled.\n"
    "iOS: 'Please enter a valid phone number' (home) / 'Please enter a valid mobile number' (mobile) is shown.\n"
    "The number cannot be saved on either platform.",
  e="+447700900123 is accepted and saved (or converted to 07700900123).",
  ev=["accepted_message_092206.png", "accepted_done_092208.png", "accepted_message_092624.png"],
  b=BOTH, rep="Android 3x: dm_phase1, dm_phase1_run2, fr_and_dm. iOS 2x: fr_ios_dm, rt_ios."),

 dict(id="DM-05",
  t="Your details: a date of birth more than 100 years ago cannot be saved on Android",
  s="Your details", p="Android", sev="Medium",
  d="A user older than 100 years cannot save Your details on Android: a date of birth more than 100 years before today is "
    "refused with 'Please enter a valid date of birth'. Agreed rule (QA review 18/12/2026): such a date must be accepted and "
    "saved. iOS saves the same date (correct).",
  pre="Any account with Your details completed. Write down the current 'Date of Birth' to put it back at the end.",
  st=steps("Your details",
     "Tap the 'Date of Birth' field and clear it.",
     "Type the date exactly 101 years before today in DD/MM/YYYY (example: on 18/12/2026 type 18/12/1925).",
     "Tap Done.",
     "Read the message under 'Date of Birth' and look at the Done button.",
     "Put the original Date of Birth back and tap Done."),
  a="'Please enter a valid date of birth' is shown under Date of Birth and Your details is not saved.",
  e="The date is accepted: 'Your details completed' is shown and, when Your details is opened again, Date of Birth shows "
    "18/12/1925 (as on iOS).",
  ev=[], b=AND,
  rep="Android 4x: dm_phase1 (11/12), dm_phase1_run2, dm_phase1_run3, fr_and_dm (17/12). iOS saves it (correct): fr_ios_dm, rt_ios."),

 dict(id="DM-08",
  t="Pets: on Android the youngest dog cannot be 'From 1 to 3 years' when a dog is under 18 months",
  s="Pets", p="Android", sev="Medium",
  d="'How many of your dogs are less than 18 months old?' counts dogs up to 17 months. A dog of 12 to 17 months is under 18 "
    "months AND 'From 1 to 3 years' old. When 1 or more dogs are under 18 months, Android offers only 'Less than 1 year' for "
    "'What is the age of your youngest dog?', so the owner of a 12-17 month old dog cannot give the right age and has to save "
    "a wrong one. iOS offers 'Less than 1 year' and 'From 1 to 3 years' (correct, confirmed in the QA review 18/12/2026).",
  pre="Any account with Pets completed. Write down the current Pets answers to put them back at the end.",
  st=steps("Pets",
     "In 'How many dogs are in your household?' clear the value and type 3.",
     "In 'How many of your dogs are less than 18 months old?' clear the value and type 1.",
     "Tap 'What is the age of your youngest dog?' to open its list and read every option.",
     "Close the list, put the original Pets answers back and tap Done (or leave Pets without saving)."),
  a="The youngest dog list shows only 'Less than 1 year'.",
  e="The youngest dog list shows 'Less than 1 year' and 'From 1 to 3 years' (as on iOS).",
  ev=[], b=AND,
  rep="Android 9x: dm_pets2, dm_pets4 (10/12), dm_full1, dm_full2, dm_and_ps1 (11/12), dm_and_full5, dm_abs_a1, dm_abs_pt2 "
      "(12/12, also Android BrowserStack), fr_and_dm (17/12). iOS correct: dm_ios_pt1, fr_ios_dm, rt_ios."),

 dict(id="DM-12",
  t="Your details: a first name containing a digit (Ak1sh) is saved",
  s="Your details", p="Both", sev="Low",
  d="The First Name field refuses a name made only of digits ('12345') or symbols, but a name that mixes letters and digits "
    "is saved. A real first name never contains a digit.",
  pre="Any account with Your details completed. Write down the current 'First Name'.",
  st=steps("Your details",
     "Tap 'First Name', clear it and type Ak1sh.",
     "Look under the field: no error message is shown.",
     "Tap Done.",
     "Tap Continue, open Your details again and read 'First Name'.",
     "Put the original first name back and tap Done."),
  a="'Your details completed' is shown and First Name is saved as 'Ak1sh'.",
  e="'Please enter a valid first name' is shown under First Name and nothing is saved.",
  ev=[], b=BOTH, rep="Android 3x: dm_phase1, dm_phase1_run2, fr_and_dm. iOS 2x: fr_ios_dm, rt_ios."),

 dict(id="DM-13",
  t="Your details: Address Line 1 made only of symbols (@@@) is saved",
  s="Your details", p="Both", sev="Low",
  d="Address Line 1 accepts a value that has no letter and no digit, so an address that cannot exist is saved.",
  pre="Any account with Your details completed. Write down the current 'Address Line 1'.",
  st=steps("Your details",
     "Tap 'Address Line 1', clear it and type @@@.",
     "Tap Done.",
     "Tap Continue, open Your details again and read 'Address Line 1'.",
     "Put the original Address Line 1 back and tap Done."),
  a="'Your details completed' is shown and Address Line 1 is saved as '@@@'.",
  e="'Please enter a valid address' is shown under Address Line 1 and nothing is saved.",
  ev=[], b=BOTH, rep="Android 3x: dm_phase1, dm_phase1_run2, fr_and_dm. iOS 2x: fr_ios_dm, rt_ios."),

 dict(id="DM-14",
  t="Household: a person's name accepts digits, symbols and more than 50 letters",
  s="Household", p="Both", sev="Low",
  d="The 'Name or alias' field of a household member does not follow the Your details name rules (letters only, at most 50 "
    "letters). Android accepts digits, symbols and 51+ letters; iOS refuses symbols but accepts digits and 51+ letters.",
  pre="Account with Household 'Share household with a partner or family members' and at least 2 adults (Me + 1 more).",
  st=steps("Household",
     "Tap Next (without changing anything) until question 4 'Who's who in your household?'.",
     "On the 'Person 2' card tap 'Name or alias', clear it and type @@. Look under the field and at the Next button.",
     "Clear it and type D4d. Look under the field and at the Next button.",
     "Clear it and type a name of 51 letters (e.g. 51 times the letter a). Look under the field and at the Next button.",
     "Tap the back arrow and leave without saving, so the original name stays."),
  a="Android: all three values are accepted (no message, Next enabled).\n"
    "iOS: '@@' is refused, 'D4d' and the 51-letter name are accepted.",
  e="Names with digits or symbols and names longer than 50 letters are refused with a message, as in Your details.",
  ev=["household_refused_094927.png", "household_refused_094932.png", "household_refused_100711.png"],
  b=BOTH, rep="Android 2x: dm_household1, fr_and_dm. iOS 2x: fr_ios_dm, rt_ios."),

 dict(id="DM-15",
  t="Employment: text answers accept only spaces and 300 characters",
  s="Employment", p="Android", sev="Low",
  d="The occupation, company type and qualification answers need at least 2 characters, but an answer made only of spaces "
    "counts as valid, and there is no maximum length (300 characters are accepted).",
  pre="Account with Employment saved with an 'Employed' status (e.g. 'Employed - over 30 hours a week').",
  st=steps("Employment",
     "Tap Next (without changing anything) until 'What is the Highest Earner's most recent or current occupation?'.",
     "Clear the answer and type 3 spaces only. Look under the field and at the Next button.",
     "Clear it and type a text of 300 characters. Look under the field and at the Next button.",
     "Tap the back arrow and leave without saving, so the original answer stays."),
  a="Both answers are accepted: no message is shown and Next is enabled.",
  e="Only spaces are refused ('Please enter at least 2 characters') and the answer has a sensible maximum length.",
  ev=["employment_spaces_100710.png", "employment_300_100712.png"], b=AND,
  rep="Android 3x: dm_employment1, dm_employment2, fr_and_dm."),

 dict(id="DM-16",
  t="Your details: spelling mistake 'Please select a option' in the empty Gender field",
  s="Your details", p="Android", sev="Low",
  d="On a new account the empty Gender dropdown shows the placeholder 'Please select a option' (grammar mistake: 'a' must be "
    "'an'). The same text was seen once on iOS (17/12/2026) but could not be retested there.",
  pre="A newly registered account (Your details not submitted yet). With the waiting list ON, register through the waiting "
      "list form with the referral code SHOPTEST.",
  st="1. Register a new account in the Shoppix app (stage) and log in.\n"
     "2. Tap the menu icon (top left) > My Profile > Your details.\n"
     "3. Look at the empty Gender field before choosing anything.",
  a="The Gender field shows 'Please select a option'.",
  e="The Gender field shows 'Please select an option'.",
  ev=["gender_placeholder_092321.png", "gender_placeholder_092812.png"], b=AND,
  rep="Android 3x: dm_phase1, dm_phase1_run2, fr_and_dm. iOS: seen once (fr_ios_dm), not retested."),

 dict(id="DM-20",
  t="Gender option written differently in Your details ('Non Binary') and Household ('Non binary')",
  s="Your details / Household", p="Android", sev="Low",
  d="The same gender option is written with different capitalisation on two screens of My Profile. iOS writes 'Non Binary' "
    "in both places.",
  pre="Any account with Your details and Household completed; Household with at least 2 adults.",
  st=steps("Your details",
     "Tap the Gender dropdown and read the options: 'Non Binary'. Close it and tap the back arrow (leave without saving).",
     "Open My Profile > Household and tap Next until question 4 'Who's who in your household?'.",
     "On the 'Person 2' card tap the Gender dropdown and read the options: 'Non binary'.",
     "Tap the back arrow and leave without saving."),
  a="Your details shows 'Non Binary'; Household shows 'Non binary'.",
  e="The same text in both places ('Non Binary', as on iOS).",
  ev=[], b=AND, rep="Android 2x: fr_and_dm, rt_and."),

 dict(id="DM-21",
  t="Shopping details: the completed message has no full stop",
  s="Shopping details", p="Android", sev="Low",
  d="Every other My Profile section, and Shopping details on iOS, end the completed message with a full stop; Android "
    "Shopping details does not.",
  pre="Any account with Shopping details completed.",
  st=steps("Shopping details",
     "Do not change anything; tap Done.",
     "Read the message on the 'Shopping details completed' screen."),
  a="'Thanks for sharing your responses' (no full stop).",
  e="'Thanks for sharing your responses.' (with a full stop, as in the other sections and on iOS).",
  ev=["shopping_message_101420.png"], b=AND, rep="Android 2x: dm_shop1, fr_and_dm."),
]

for i, x in enumerate(D, 1):
    x["id"] = f"DM-{i:02d}"

shutil.rmtree(EV_DIR, ignore_errors=True)
os.makedirs(EV_DIR, exist_ok=True)
thin = Side(style="thin", color="999999")
fill = {"High": "F8CBAD", "Medium": "FFE699", "Low": "E2EFDA"}


def style(ws, widths):
    for c, w in enumerate(widths, 1):
        ws.column_dimensions[ws.cell(1, c).column_letter].width = w
    for row in ws.iter_rows():
        for cell in row:
            cell.alignment = Alignment(wrap_text=True, vertical="top")
            cell.border = Border(left=thin, right=thin, top=thin, bottom=thin)
    for cell in ws[1]:
        cell.font = Font(bold=True, color="FFFFFF")
        cell.fill = PatternFill("solid", fgColor="305496")
    ws.freeze_panes = "C2"
    ws.auto_filter.ref = ws.dimensions


wb = Workbook()
ws = wb.active
ws.title = "Demographics defects"
ws.append(["ID", "Title", "Section", "Platform", "Severity", "Description", "Preconditions / test data",
           "Steps to reproduce", "Actual result", "Expected result", "Build / device", "Reproduced (times / runs)",
           f"Evidence ({EV_NAME} folder)", "Status"])
for x in D:
    files = []
    for f in x["ev"]:
        src = os.path.join(SHOTS, f)
        if os.path.exists(src):
            name = f"{x['id']}_{f}"
            shutil.copy2(src, os.path.join(EV_DIR, name))
            files.append(name)
    ws.append([x["id"], x["t"], x["s"], x["p"], x["sev"], x["d"], x["pre"], x["st"], x["a"], x["e"], x["b"], x["rep"],
               "\n".join(files) if files else "Automated test run log (no screenshot)", OPEN])
style(ws, [8, 40, 14, 10, 9, 55, 40, 75, 45, 40, 32, 36, 38, 28])
for r in range(2, ws.max_row + 1):
    ws.cell(r, 5).fill = PatternFill("solid", fgColor=fill[ws.cell(r, 5).value])

s = wb.create_sheet("Summary")
s.append(["Shoppix - My Profile (Demographics) defects"])
s.append(["Environment: stage. Found by the automated regression (10-17/12/2026); status reviewed against the v14 builds on 18/12/2026."])
s.append(["Rule: an issue is listed only when it was reproduced 2 or more times (column 'Reproduced')."])
s.append([AND])
s.append([IOS])
s.append([])
s.append(["Severity", "Android only", "iOS only", "Both", "Total"])
for sev in ["High", "Medium", "Low"]:
    rows = [x for x in D if x["sev"] == sev]
    s.append([sev] + [sum(x["p"] == p for x in rows) for p in ("Android", "iOS", "Both")] + [len(rows)])
s.append(["Total open"] + [sum(x["p"] == p for x in D) for p in ("Android", "iOS", "Both")] + [len(D)])
s.column_dimensions["A"].width = 30
for c in "BCDE":
    s.column_dimensions[c].width = 14
s["A1"].font = Font(bold=True, size=13)
for cell in s[7]:
    cell.font = Font(bold=True)
wb.move_sheet("Summary", offset=-1)

path = os.path.join(OUT_DIR, f"Shoppix_Demographics_Defects_{DATE}.xlsx")
wb.save(path)
print(path, "open:", len(D), "evidence files:", len(os.listdir(EV_DIR)))
