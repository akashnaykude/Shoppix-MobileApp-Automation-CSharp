"""Shoppix My Profile (Demographics) defect sheet for developers.

Status on Android 14.0.0 (1798445344), retested 28-29/12/2026 (iOS: QA review 18/12/2026; the iOS Household ethnicity pre-fill is fixed in iOS 13.1.0 (261224124644), run tk_ios1 30/12/2026). Only confirmed defects are listed (2+ reproductions);
items closed as "not a defect / by design" and fixed ones are left out on purpose.
IDs are numbered DM-01, DM-02, ... in this sheet's own order (no gaps).
"""
import os, shutil
from openpyxl import Workbook
from openpyxl.styles import Alignment, Font, PatternFill, Border, Side

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(os.path.dirname(REPO), "Defects")
SHOTS = os.path.join(REPO, "artifacts", "screenshots")
DATE = "2026-12-29"
# One folder per date, as the reports (e.g. Defects\02-Jan-2027\; user, 02/01/2027).
DATE_FOLDER = __import__("datetime").datetime.strptime(DATE, "%Y-%m-%d").strftime("%d-%b-%Y")
OUT_DIR = os.path.join(OUT_DIR, DATE_FOLDER)
os.makedirs(OUT_DIR, exist_ok=True)
EV_NAME = f"Demographics_evidence_{DATE}"
EV_DIR = os.path.join(OUT_DIR, EV_NAME)

AND = ("Found on: Android app 13.0.0 (1796633504), Xiaomi Redmi 9A, Android 10\n"
       "Still on: Android app 14.0.0 (1798445344), Xiaomi Redmi 9A (Android 10) and Samsung Galaxy S23 (BrowserStack)")
IOS = "Found on: iOS app 13.0.0 (261209114313), iPhone 17, iOS 26 (BrowserStack)"
BOTH = AND + "\n" + IOS
OPEN = "Open - still valid on Android 14.0.0 (1798445344) (retest 28-29/12/2026)"
FUTURE = "Open - the fix is planned for a future build (29/12/2026)"

LOGIN = ("1. Open the Shoppix app (stage) and log in with an account whose My Profile is fully completed "
         "(all 5 sections show 'Completed').\n")
TO = "2. Tap the menu icon (top left) > My Profile > {0}.\n"


def steps(section, *rest, login=LOGIN):
    text = login + TO.format(section)
    for i, s in enumerate(rest, 3):
        text += f"{i}. {s}\n"
    return text.strip()


D = [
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
  status=FUTURE,
  b=BOTH, rep="Android 3x: dm_phase1, dm_phase1_run2, fr_and_dm; Android 14.0.0 (1798445344): dm_abs_v14_full3 (28/12). "
              "iOS 2x: fr_ios_dm, rt_ios."),

 dict(id="DM-EMP",
  t="Employment: 'Full time education' is saved as 'Retired' and 'Retired' as 'Full time education'",
  s="Employment", p="Android", sev="High",
  d="The two answers 'Full time education' and 'Retired' of 'What is the Highest Earner's employment status?' are swapped "
    "when they are saved. The Android app sends option id 14 for 'Full time education' and id 15 for 'Retired' (the app's "
    "own test ids are employment_workingSituation_option_14 = 'Full time education' and _option_15 = 'Retired'), but the "
    "server lookup table stage-shoppix-d-db dbo.WorkingSituation and the backend enum say 14 = 'Retired' and "
    "15 = 'Full time education'. So every user who answers 'Full time education' is stored as retired and every retired "
    "user as a student. In the last 30 days id 15 was never saved from 'Full time education'. The app still shows the "
    "answer the user picked, so the user does not notice. iOS: not checked yet.",
  pre="Any account with My Profile completed (test account used: akashshoppix+dm1796805396439@gmail.com, AppUserId "
      "FDCF0F4E-DD9B-4CAA-8F93-04420BF22F4E). Read access to stage-shoppix-d-db to check the saved value.",
  st=steps("Employment",
     "Tap Next until 'What is the Highest Earner's employment status?' (Question 3).",
     "Select 'Full time education'. The button changes to Done. Tap Done; 'Employment completed' is shown; tap Continue.",
     "In the database run: SELECT WorkingSituationId FROM dbo.Employment WHERE AppUserId = '<AppUserId>'; and compare with "
     "SELECT * FROM dbo.WorkingSituation.",
     "Open Employment again, tap Next until the status question, select 'Retired' and tap Next.",
     "On 'Is the Highest Earner on state benefits or state pension only?' select 'Yes'; 'Employment completed' is shown.",
     "Run the same SELECT again."),
  a="After 'Full time education': WorkingSituationId = 14, which dbo.WorkingSituation names 'Retired'.\n"
    "After 'Retired': WorkingSituationId = 15, which dbo.WorkingSituation names 'Full time education'.",
  e="'Full time education' is saved as 15 and 'Retired' as 14 (as in dbo.WorkingSituation and the backend enum), or the "
    "app and the server use the same ids.",
  ev=[r"artifacts\discovery\lp\l23.png"],
  status=FUTURE,
  b=AND, rep="Android 14.0.0 (1798445344) 3x: 'Full time education' saved as 14 on 2 accounts (28/12, runs dm_and_v14_full1 "
             "and dm_abs_v14_full3), 'Retired' saved as 15 (29/12, manual check on the Redmi 9A)."),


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
        src = os.path.join(REPO, f) if "\\" in f else os.path.join(SHOTS, f)
        if os.path.exists(src):
            name = f"{x['id']}_{os.path.basename(f)}"
            shutil.copy2(src, os.path.join(EV_DIR, name))
            files.append(name)
    ws.append([x["id"], x["t"], x["s"], x["p"], x["sev"], x["d"], x["pre"], x["st"], x["a"], x["e"], x["b"], x["rep"],
               "\n".join(files) if files else "Automated test run log (no screenshot)", x.get("status", OPEN)])
style(ws, [8, 40, 14, 10, 9, 55, 40, 75, 45, 40, 32, 36, 38, 28])
for r in range(2, ws.max_row + 1):
    ws.cell(r, 5).fill = PatternFill("solid", fgColor=fill[ws.cell(r, 5).value])

s = wb.create_sheet("Summary")
s.append(["Shoppix - My Profile (Demographics) defects"])
s.append(["Environment: stage. Found by the automated regression (10-17/12/2026); Android retested on 14.0.0 (1798445344) on 28-29/12/2026, iOS reviewed on 18/12/2026."])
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
