"""Shoppix defect sheet for developers: Passive (inbox connection), discovery + automated runs of 20/12/2026.

Only issues reproduced 2 or more times are defects (copilot-instructions "Defect reports for developers"); the rest is in
the sheet "Observed once - questions". User decisions 20/12/2026: MSAL alert (iOS) and MM/dd/yy (Android) are by design.
Run: python Tools/Defects/passive_defects.py
"""
import os
import shutil

from openpyxl import Workbook
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(os.path.dirname(REPO), "Defects")
DATE = "2026-12-20"
# One folder per date, as the reports (e.g. Defects\02-Jan-2027\; user, 02/01/2027).
DATE_FOLDER = __import__("datetime").datetime.strptime(DATE, "%Y-%m-%d").strftime("%d-%b-%Y")
OUT_DIR = os.path.join(OUT_DIR, DATE_FOLDER)
os.makedirs(OUT_DIR, exist_ok=True)
EV_NAME = f"Passive_evidence_{DATE}"
EV_DIR = os.path.join(OUT_DIR, EV_NAME)

AND = "Android app 14.0.0 (1797582205) Stage: Xiaomi Redmi (Android 10, local device OZ4L75ORKZ5DH6ZL)"
IOS = "iOS app 13.0.0 (261209114313) Stage: iPhone 17, iOS 26 (BrowserStack)"
STATUS = "Open"

LOGIN = ("1. Open the Shoppix app (stage) and log in with an account that has passive switched on "
         "(Android: akashtesting@test.com, iOS: passive@test.com).\n"
         "2. On Home, tap the banner 'Inbox connection receipt submission'. The screen 'Connect your inbox' opens.\n")

D = [
    dict(id="PV-01", t="Passive Gmail / Yahoo form accepts an address of another provider",
         s="Passive - connect form", p="Android", sev="Medium",
         d="The 'Connect your Gmail' form accepts a Yahoo address and the 'Connect your Yahoo Mail' form accepts a Gmail "
           "address: the app password field opens as for a valid address. iOS refuses them on the form with 'Please use a "
           "supported Gmail address (gmail.com, googlemail.com).' / 'Please use a supported Yahoo address (yahoo.com, "
           "ymail.com, rocketmail.com).'. A Yahoo inbox that is already connected, typed in the Gmail form, shows the "
           "server text 'Provider does not match the existing connection'.",
         pre="Any account with passive and fewer than 2 Gmail inboxes. Test data: shoppix.nobody.test@yahoo.com, shoppix.nobody.test@gmail.com.",
         st=LOGIN + "3. Tap 'Gmail', then 'Already enabled!', then 'I have my app password!'.\n"
            "4. In 'Email address' type shoppix.nobody.test@yahoo.com and tap 'Connect inbox'.\n"
            "5. Go back to 'Connect your inbox', tap 'Yahoo', then 'I have my app password!'.\n"
            "6. Type shoppix.nobody.test@gmail.com and tap 'Connect inbox'.",
         a="Steps 4 and 6: the 'App password' field opens (the address is accepted).",
         e="The form refuses the address with the iOS messages (Gmail form: only gmail.com / googlemail.com; Yahoo form: "
           "yahoo.com / ymail.com / rocketmail.com).",
         ev=["artifacts/discovery/pa/a75_shoppix_nobody_test_yahoo_com.png"],
         b=AND, rep="Gmail form: discovery twice (a75, a76); Yahoo form: runs pv_and2, pv_and3, pv_and4."),
    dict(id="PV-02", t="Passive banner missing on Home after the first login on a new install (shows after app restart)",
         s="Passive - Home banner", p="Android", sev="Medium",
         d="After installing the app and logging in with an account that has passive switched on, Home does not show the "
           "banner 'Inbox connection receipt submission' (and the passive entry is not reachable). When the app is closed "
           "(swiped away) and opened again, the banner shows. The Statsig gate Inbox_Connection is TRUE for the account. "
           "iOS shows the banner right after the login. A user who just installed the app will not see passive.",
         pre="Account with passive switched on: passive@test.com (or akashtesting@test.com). The app freshly installed (not opened before).",
         st="1. Install the Shoppix stage app and open it.\n2. Tap 'Login as existing user' and log in with passive@test.com.\n"
            "3. On Home, scroll through the whole page and look for 'Inbox connection receipt submission'.\n"
            "4. Close the app from the recent apps and open it again.\n5. Look at Home again.",
         a="Step 3: no passive banner. Step 5: the banner 'Inbox connection receipt submission / You can now add your account here' shows.",
         e="The banner shows right after the login (step 3), as on iOS.",
         ev=["artifacts/discovery/pe/e01_home.png", "artifacts/discovery/pe/e03_relaunch.png"],
         b="Android app 14.0.0 (1797496376) Stage: Samsung Galaxy S23 (Android 13) and Google Pixel 8 (Android 14), BrowserStack",
         rep="Every new install on 20/12/2026: discovery (S23, Pixel 8), probe pe (restart shows it), runs pv_abs1-pv_abs9."),
]

ONCE = [
    ("iOS 'Last scanned: Few second ago' (Android: 'Few seconds ago').", "iOS", "Grammar; question."),
    ("Android button 'Connect with microsoft' (lower case m); iOS 'Connect with Outlook'.", "Android", "Text; question."),
    ("Android shows no message after Decline (iOS '1 email(s) declined.'); after Submit both show one.", "Android", "By design?"),
    ("Android limit text 'Limit reached. You can connect up to 3 accounts in total.' vs iOS 'You've reached the 3-account "
     "limit. Disconnect an account to connect another.'", "Both", "Different texts; by design?"),
    ("Android 'Last scanned' kept 'Today, 4:50 PM' after a later Scan now that listed a new mail.", "Android", "Seen once."),
    ("iOS hides 'Can't find your email? Forward to ...' on the scan result right after a connection.", "iOS", "Seen; by design?"),
]
os.makedirs(EV_DIR, exist_ok=True)
thin = Side(style="thin", color="999999")
fill = {"High": "F8CBAD", "Medium": "FFE699", "Low": "E2EFDA"}
wb = Workbook()
ws = wb.active
ws.title = "Passive defects"
ws.append(["ID", "Title", "Area", "Platform", "Severity", "Description", "Preconditions / test data", "Steps to reproduce",
           "Actual result", "Expected result", "Build / device", "Reproduced (times / runs)",
           f"Evidence ({EV_NAME} folder)", "Status"])
for x in D:
    files = []
    for f in x["ev"]:
        src = os.path.join(REPO, *f.split("/"))
        if os.path.exists(src):
            name = f"{x['id']}_{os.path.basename(f)}"
            shutil.copy2(src, os.path.join(EV_DIR, name))
            files.append(name)
    ws.append([x["id"], x["t"], x["s"], x["p"], x["sev"], x["d"], x["pre"], x["st"], x["a"], x["e"], x["b"], x["rep"],
               "\n".join(files) if files else "Automated test run log", STATUS])
for c, w in enumerate([8, 40, 18, 10, 9, 55, 40, 75, 40, 40, 34, 36, 38, 22], 1):
    ws.column_dimensions[ws.cell(1, c).column_letter].width = w
for row in ws.iter_rows():
    for cell in row:
        cell.alignment = Alignment(wrap_text=True, vertical="top")
        cell.border = Border(left=thin, right=thin, top=thin, bottom=thin)
for cell in ws[1]:
    cell.font = Font(bold=True, color="FFFFFF")
    cell.fill = PatternFill("solid", fgColor="305496")
for r in range(2, ws.max_row + 1):
    ws.cell(r, 5).fill = PatternFill("solid", fgColor=fill[ws.cell(r, 5).value])
ws.freeze_panes = "C2"

o = wb.create_sheet("Observed once - questions")
o.append(["Observation", "Platform", "Seen / question"])
for row in ONCE:
    o.append(list(row))
for c, w in zip("ABC", [80, 14, 60]):
    o.column_dimensions[c].width = w
for row in o.iter_rows():
    for cell in row:
        cell.alignment = Alignment(wrap_text=True, vertical="top")
for cell in o[1]:
    cell.font = Font(bold=True)

fixed = wb.create_sheet("Fixed")
fixed.append(["ID", "Title", "Fixed in build", "Verified by"])

s = wb.create_sheet("Summary", 0)
s.append(["Shoppix - Passive (inbox connection) defects"])
s.append(["Environment: stage. Found by discovery and the automated runs of 20/12/2026 (Passive)."])
s.append(["Rule: an issue is listed only when it was reproduced 2 or more times (column 'Reproduced')."])
s.append([AND])
s.append([IOS])
s.append([])
s.append(["Severity", "Android only", "iOS only", "Both", "Total"])
for sev in ["High", "Medium", "Low"]:
    rows = [x for x in D if x["sev"] == sev]
    s.append([sev] + [sum(x["p"] == p for x in rows) for p in ("Android", "iOS", "Both")] + [len(rows)])
s.append(["Total"] + [sum(x["p"] == p for x in D) for p in ("Android", "iOS", "Both")] + [len(D)])
s.column_dimensions["A"].width = 30
for c in "BCDE":
    s.column_dimensions[c].width = 14
s["A1"].font = Font(bold=True, size=13)
for cell in s[7]:
    cell.font = Font(bold=True)

path = os.path.join(OUT_DIR, f"Shoppix_Passive_Defects_{DATE}.xlsx")
wb.save(path)
print(path, "defects:", len(D), "evidence files:", len(os.listdir(EV_DIR)))

