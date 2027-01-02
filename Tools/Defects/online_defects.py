"""Shoppix defect sheet for developers: Online tab and Nulink (retailer linking), discovery + automated runs of 21/12/2026.

Only issues reproduced 2 or more times are defects (copilot-instructions "Defect reports for developers"); the rest is in
the sheet "Observed once - questions". These are defect candidates until the user decides (Features/Online/Online.feature,
rule "Online known defects").
Run: python Tools/Defects/online_defects.py
"""
import os
import shutil

from openpyxl import Workbook
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(os.path.dirname(REPO), "Defects")
DATE = "2026-12-21"
# One folder per date, as the reports (e.g. Defects\02-Jan-2027\; user, 02/01/2027).
DATE_FOLDER = __import__("datetime").datetime.strptime(DATE, "%Y-%m-%d").strftime("%d-%b-%Y")
OUT_DIR = os.path.join(OUT_DIR, DATE_FOLDER)
os.makedirs(OUT_DIR, exist_ok=True)
EV_NAME = f"Online_evidence_{DATE}"
EV_DIR = os.path.join(OUT_DIR, EV_NAME)

AND = "Android app 14.0.0 (1797582205) Stage: Xiaomi Redmi (Android 10, local device OZ4L75ORKZ5DH6ZL)"
AND_BS = "Android app 14.0.0 (1797582205) Stage: Samsung Galaxy S23 (Android 13, BrowserStack)"
IOS = "iOS app 13.0.0 (261209114313) Stage: iPhone 17, iOS 26 (BrowserStack)"
STATUS = "Open"

LOGIN = ("1. Open the Shoppix app (stage) and log in with akashtesting@test.com (an account invited to Amazon, Marks & Spencer "
         "and Walmart in UserInvitations).\n"
         "2. Tap the 'Online' tab at the bottom and scroll down to 'Link your account'.\n")

D = [
    dict(id="OL-01", t="M&S sign-in sheet accepts the email 'abc'; Connect fails at once with a technical message",
         s="Online - Link your account (sign-in sheet)", p="Android", sev="Low",
         d="On the store sign-in sheet ('Use the same details you use to log in to Marks & Spencer') the Connect button is "
           "enabled for an email without '@' (e.g. 'abc') once a password is typed. Tapping it closes the sheet and the store "
           "page shows 'Could not create store connection for user' (stage DB: UserConnections ConnectionFailed at once). "
           "iOS keeps Connect disabled for 'abc'.",
         pre="Marks & Spencer not connected on the account. Test data: email 'abc', password 'Dummy123' (not a real login).",
         st=LOGIN + "3. Next to 'Marks & Spencer' tap 'Connect' (or 'Reconnect').\n"
            "4. On 'Connect your Marks & Spencer account' tap 'Accept & Connect' (not shown after 'Reconnect').\n"
            "5. In 'Email' type abc, in 'Password' type Dummy123.\n"
            "6. Look at the 'Connect' button, then tap it.",
         a="Step 6: 'Connect' is enabled; after the tap the sheet closes and the page shows 'Could not create store connection for user'.",
         e="'Connect' stays disabled (or the sheet shows 'Enter a valid email address') until the email is a valid address, as on iOS.",
         ev=["artifacts/discovery/oa/a11_abc_pw.png", "artifacts/discovery/oa/a13_abc_connect.png"],
         b=AND, rep="Discovery 21/12 (a11/a13) and run ol_and1 (Online 9 known defect, 'Connect' enabled)."),
    dict(id="OL-02", t="Online tab shows the old connection state after Back from a store page",
         s="Online - Link your account (list)", p="Android", sev="Medium",
         d="After disconnecting (or connecting) a store on its page and tapping Back, the Online tab still lists the store in "
           "its old section (e.g. 'Active' with 'View' after a disconnect, 'Available to connect' after a connect). Only after "
           "opening another tab and Online again does it show the new state ('Disconnected' with 'Reconnect'). iOS shows the "
           "new state right after Back.",
         pre="Marks & Spencer connected on the account (section 'Active').",
         st=LOGIN + "3. Next to 'Marks & Spencer' (section 'Active') tap 'View'.\n"
            "4. Tap 'Disconnect account', then 'Disconnect' in 'Are you sure you want to disconnect?'.\n"
            "5. The page shows 'Account disconnected'. Tap Back (top left).\n"
            "6. Look at Marks & Spencer in 'Link your account'.\n"
            "7. Tap 'Home', then 'Online' again and look again.",
         a="Step 6: Marks & Spencer is still under 'Active' with 'View'. Step 7: it is under 'Disconnected' with 'Reconnect'.",
         e="Step 6 already shows Marks & Spencer under 'Disconnected' with 'Reconnect'.",
         ev=["artifacts/discovery/oa/a43_list_disc.png", "artifacts/discovery/oa/a44_list_disc2.png", "artifacts/discovery/ob/b15_list.png"],
         b=AND + "; " + AND_BS,
         rep="Discovery on Redmi (a43) and Galaxy S23 (b15), runs ol_and1 (Online 6 and Online 9 known defect) and ol_and2."),
    dict(id="OL-03", t="Info > 'Link account' tab shows the email receipts text",
         s="Online - Info", p="Both", sev="Low",
         d="On the Online tab, Info (i) has two tabs. The 'Link account' tab shows the title 'Link your store account' and "
           "'Unlock even more tokens!' and then the text of the email tab: 'Send us email receipts for your online purchases: "
           "online stores, groceries, deliveries - anything goes!'. The steps below are about linking a store.",
         pre="Any account.",
         st="1. Log in and tap the 'Online' tab.\n2. Tap Info (i) at the top right.\n3. Tap the tab 'Link account'.\n"
            "4. Read the text under 'Unlock even more tokens!'.",
         a="'Send us email receipts for your online purchases: online stores, groceries, deliveries - anything goes!'",
         e="A text about linking a store account (e.g. 'Connect your shopping accounts and earn tokens automatically from your purchases.').",
         ev=["artifacts/discovery/oa/a65_info_link.png", "artifacts/discovery/oi/i51_info_link.png"],
         b=AND + "; " + IOS, rep="Discovery on Android (a65) and iOS (i51), run ol_and1 (Online 9 known defect)."),
    dict(id="OL-05", t="Info > 'Link account' opens scrolled down (title hidden) after the email tab was scrolled",
         s="Online - Info", p="Android", sev="Low",
         d="On Online > Info, after scrolling the 'Email receipts' tab down, tapping the 'Link account' tab shows that tab at "
           "the same scroll position: the picture is cut at the top and 'Link your store account' / 'Unlock even more "
           "tokens!' are hidden until the user scrolls up. When 'Link account' is opened without scrolling the email tab "
           "first, it opens at its top.",
         pre="Any account.",
         st="1. Log in and tap the 'Online' tab.\n2. Tap Info (i) at the top right ('Email receipts' tab opens).\n"
            "3. Scroll the 'Email receipts' tab down to its end.\n4. Tap the tab 'Link account'.",
         a="Step 4: the tab starts with the cut picture and 'Step 1'; the title is above the screen.",
         e="'Link account' opens at its top with 'Link your store account' and 'Unlock even more tokens!'.",
         ev=["artifacts/discovery/oa/p2.png", "artifacts/discovery/ob/q4.png", "artifacts/discovery/oa/a65_info_link.png"],
         b=AND + "; " + AND_BS, rep="Runs ol_and1-3, ol_abs1-3, probes p1/p2 (Redmi) and q1-q5 (Galaxy S23), 21/12/2026."),
    dict(id="OL-04", t="Nulink purchases still arrive and make receipts after the store is disconnected",
         s="Online - Nulink (server)", p="Both", sev="High",
         d="After 'Disconnect account' (page: 'Automatic purchase tracking has been turned off for this retailer.') Nulink "
           "purchases of the store keep arriving for the account: stage-shoppix-r-db RetailerLinkingReceiptLog gets new rows "
           "every ~2 minutes and some become new rejected receipts in History (with a 'Snap receipts within 7 days' "
           "notification). Seen while UserConnections.ConnectionStatus was 'Disconnected'.",
         pre="Marks & Spencer connected on akashtesting@test.com with an M&S login that has past purchases (backscrape 365 days).",
         st=LOGIN + "3. Next to 'Marks & Spencer' (section 'Active') tap 'View', then 'Disconnect account' and 'Disconnect'.\n"
            "4. Note the time (stage DB: UserConnections.ConnectionStatusDateTime of the row, status 'Disconnected').\n"
            "5. Wait 3 minutes.\n"
            "6. Stage DB: SELECT * FROM RetailerLinkingReceiptLog WHERE AppUserId='C338F8EA-0937-47FA-AEC2-52288F533A62' AND "
            "CreatedDateTime > <time of step 4> (stage-shoppix-r-db). Check History in the app.",
         a="New purchases arrive after the disconnection (05:13:34-05:19:30 UTC: 9 rows, 3 new rejected receipts; after "
           "05:53:41 UTC: rows at 05:55:00, 05:55:30, 05:57:00, 05:57:30).",
         e="No purchase is collected for the store after it was disconnected.",
         ev=["artifacts/discovery/oa/OL-04_purchases_after_disconnect.txt"],
         b="Stage Nulink / Shoppix server; apps " + AND + " and " + IOS,
         rep="Discovery (05:13-05:19 UTC) and run ol_and1 (Online 9 known defect, from 05:53:41 UTC)."),
]

ONCE = [
    ("Disconnected page: 'Your tokens are on hold.' right above 'All earned rewards remain in your account — nothing is "
     "lost.' (confusing: on hold or not lost?).", "Both", "Text; question."),
    ("A rejected Nulink purchase sends 'Snap receipts within 7 days ⏰ We can only reward receipts snapped within 7 days...' "
     "though the receipt was not snapped.", "Both", "Text for linked receipts; question."),
    ("Amazon's 'Information about account connection' shows 'About M&S Sparks Linking' (StoreInformation.FaqDetailsRelativeUrl "
     "of Amazon and most stores is online/retailerlinking/faq/marksandspencer.json).", "Both", "Stage DB configuration; question."),
    ("The notification 'Marks & Spencer connection not established' opens the store page with the sign-in sheet already open.",
     "Android", "By design?"),
    ("iOS: after tapping Copy next to the forward address the page ignores taps for ~4-5 s (e.g. 'Learn more!' does "
     "nothing, then works).", "iOS", "Probe lm4/lm5 and runs ol_ios7-9; question (a toast without text?)."),
    ("Walmart (Hybrid): 'Accept & Connect' creates the connection at once (stage DB ConnectionInProgress) before any login; "
     "leaving the web sign-in shows 'in progress ... up to 24 hours' until it fails ~10 min later (run ol_and5).", "Android",
     "Seen once (not repeated on purpose: creates connection rows); question."),
    ("A reconnect ~7 min after the previous connection got no 'Your Marks & Spencer account is now connected!' notification "
     "(run ol_and8); reconnects 20 min apart got one.", "Android", "Seen once; by design (no repeat within minutes)?"),
]
os.makedirs(EV_DIR, exist_ok=True)
thin = Side(style="thin", color="999999")
fill = {"High": "F8CBAD", "Medium": "FFE699", "Low": "E2EFDA"}
wb = Workbook()
ws = wb.active
ws.title = "Online defects"
ws.append(["ID", "Title", "Area", "Platform", "Severity", "Description", "Preconditions / test data", "Steps to reproduce",
           "Actual result", "Expected result", "Build / device", "Reproduced (times / runs)",
           f"Evidence ({EV_NAME} folder)", "Status"])
for x in D:
    files = []
    for f in x["ev"]:
        src = os.path.join(REPO, *f.split("/"))
        if os.path.exists(src):
            name = f"{x['id']}_{os.path.basename(f)}" if not os.path.basename(f).startswith(x["id"]) else os.path.basename(f)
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
s.append(["Shoppix - Online tab and Nulink defects"])
s.append(["Environment: stage. Found by discovery and the automated runs of 21/12/2026 (Online)."])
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

path = os.path.join(OUT_DIR, f"Shoppix_Online_Defects_{DATE}.xlsx")
wb.save(path)
print(path, "defects:", len(D), "evidence files:", len(os.listdir(EV_DIR)))
