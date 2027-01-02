"""Shoppix defect sheet for developers: Home and Weekly challenge (discovery + automated runs of 20/12/2026).

Only issues reproduced 2 or more times are defects (copilot-instructions "Defect reports for developers"); the rest is in
the sheet "Observed once - questions". Decisions confirmed by the user on 20/12/2026 are reflected here.
Run: python Tools/Defects/weekly_challenge_defects.py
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
EV_NAME = f"WeeklyChallenge_evidence_{DATE}"
EV_DIR = os.path.join(OUT_DIR, EV_NAME)

AND = "Android app 14.0.0 (1797496376) Stage: Xiaomi Redmi 9A (Android 10, local) and Samsung Galaxy S23 (Android 13, BrowserStack)"
IOS = "iOS app 13.0.0 (261209114313) Stage: iPhone 17, iOS 26 (BrowserStack)"
STATUS = "Open"

LOGIN = ("1. Open the Shoppix app (stage) and log in with an account that has Weekly challenge switched on "
         "(e.g. akashtesting@test.com).\n")
OPEN_WC = "2. On Home, in the 'Weekly challenge' card, tap 'View challenge' (tap 'Start the challenge' if the guide opens).\n"

D = [
    dict(id="WC-01", t="Weekly challenge: the week header says '1 Days left' on the last day of the week",
         s="Weekly challenge", p="Android", sev="Low",
         d="On Sunday, the last day of the challenge week, the badge at the top right of the Weekly challenge says '1 Days "
           "left' (plural). iOS shows '1 Day left'.",
         pre="Any account with Weekly challenge. The date on the device must be a Sunday (e.g. 20/12/2026).",
         st=LOGIN + OPEN_WC + "3. Read the badge at the top right of the blue week header (left of it: 'SUN', 'Dec 14 - Dec 20').",
         a="'1 Days left'.",
         e="'1 Day left' (as on iOS); other days 'N Days left'.",
         ev=["artifacts/discovery/wa/c03_start.png", "artifacts/discovery/wb/b02_wc.png", "artifacts/discovery/wi/c03_wc.png"],
         b=AND, rep="Every Android open on 20/12/2026: discovery (Redmi and Samsung) and runs hc_and2-hc_and5."),

    dict(id="WC-06", t="Weekly challenge: iOS card labels say 'award' instead of 'reward'",
         s="Weekly challenge", p="iOS", sev="Low",
         d="The Email and Paper scratchcard labels use 'award' instead of 'reward'. The user confirmed the labels should say 'reward'.",
         pre="An account with Weekly challenge and locked or ready Email and Paper cards (e.g. wc@test.com on 20/12/2026).",
         st=LOGIN.replace("akashtesting@test.com", "wc@test.com") + OPEN_WC +
            "3. Read the labels in 'Email receipt scratchcards:'.\n"
            "4. Scroll down to 'Paper receipt scratchcards:' and read the card labels.",
         a="The labels say 'Email award' and 'Paper award'.",
         e="The labels say 'Email reward' and 'Paper reward'.",
         ev=["artifacts/discovery/wi/c03_wc.png", "artifacts/discovery/wi/c04_wc_down.png",
             "artifacts/discovery/wi/d01_wc_again.png"],
         b=IOS, rep="Repeated challenge views in iOS discovery 20/12/2026 (c03, c04, d01); page sources contain the labels."),
]

ONCE = [
    ("Scratch result 'No luck! 0 token' (singular).", "Android", "Seen once (wc@test.com earlier card)."),
    ("Home 'Receipt approved!' card > 'See receipt': back goes to the History tab (with the store name searched), not Home.",
     "Android", "Question: by design?"),
]

os.makedirs(EV_DIR, exist_ok=True)
thin = Side(style="thin", color="999999")
fill = {"High": "F8CBAD", "Medium": "FFE699", "Low": "E2EFDA"}
wb = Workbook()
ws = wb.active
ws.title = "Weekly challenge defects"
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
s.append(["Shoppix - Weekly challenge and Home defects"])
s.append(["Environment: stage. Found by discovery and the automated runs of 20/12/2026 (Home + Weekly challenge)."])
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

path = os.path.join(OUT_DIR, f"Shoppix_WeeklyChallenge_Defects_{DATE}.xlsx")
wb.save(path)
print(path, "defects:", len(D), "evidence files:", len(os.listdir(EV_DIR)))
