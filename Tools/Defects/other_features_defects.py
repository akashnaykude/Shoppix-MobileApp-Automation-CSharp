"""Shoppix defect sheet for developers: features other than My Profile (Demographics).

Final list agreed with the user on 18/12/2026 (the other items of the 17/12/2026 sheet are not defects and are left out).
Only open, valid defects; IDs numbered OF-01, OF-02, ... in this sheet's own order.
"""
import os, shutil
from openpyxl import Workbook
from openpyxl.styles import Alignment, Font, PatternFill, Border, Side

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(os.path.dirname(REPO), "Defects")
SHOTS = os.path.join(REPO, "artifacts", "screenshots")
DATE = "2026-12-18"
# One folder per date, as the reports (e.g. Defects\02-Jan-2027\; user, 02/01/2027).
DATE_FOLDER = __import__("datetime").datetime.strptime(DATE, "%Y-%m-%d").strftime("%d-%b-%Y")
OUT_DIR = os.path.join(OUT_DIR, DATE_FOLDER)
os.makedirs(OUT_DIR, exist_ok=True)
EV_NAME = f"OtherFeatures_evidence_{DATE}"
EV_DIR = os.path.join(OUT_DIR, EV_NAME)

AND = "Found on: Android app 13.0.0 (1796633504), Xiaomi Redmi 9A, Android 10"
IOS = "Found on: iOS app 13.0.0 (261209114313), iPhone 17, iOS 26 (BrowserStack)"
BOTH = AND + "\n" + IOS
OPEN = "Open (final list agreed 18/12/2026)"

LOGIN = "1. Open the Shoppix app (stage) and log in with the account described in 'Preconditions'.\n"
STORE_5 = ("2. On Home tap Rewards (bottom bar).\n"
           "3. Tap 'View store'.\n"
           "4. Tap the brand 'Amazon.co.uk', then the value '£5' (3,200 tokens).\n"
           "5. Tap 'Redeem voucher'.\n")

D = [
 dict(t="Redeem: the 'profile not completed' message sends the user to the Settings section, but the profile is in My Profile",
  s="Rewards - Redeem", p="Both", sev="Medium",
  d="A user whose My Profile is not completed cannot redeem a voucher (correct). The message tells them to complete the "
    "profile 'in the settings section', but Settings has no profile option: the profile is in Menu > My Profile. The user "
    "does not know where to go and cannot redeem.",
  pre="An account with at least 3,200 tokens whose My Profile is NOT completed (e.g. a new account: only 'Your details' "
      "enabled and empty). Tokens can be added with Manage Shoppix (Bulk load > tokens).",
  st=LOGIN + STORE_5 +
     "6. In the dialog \"We'll send your £5 Amazon.co.uk voucher to <email>.\" tap Submit.\n"
     "7. Read the message shown.\n"
     "8. Open Menu > Settings and look for a profile option. Then open Menu > My Profile.",
  a="'Sorry, you cannot redeem a voucher as you have not completed your profile. Please complete your profile in the settings "
    "section then try again.' Settings has no profile option; the profile is only under Menu > My Profile.",
  e="The message names the right place, e.g. 'Please complete your profile in My Profile then try again', ideally with a "
    "button that opens My Profile. No tokens are spent.",
  ev=[], b=BOTH, rep="Android 3x: rw_and_full1, fr_and_rest3, fr_and_rw4. iOS 2x: fr_ios_rest2, rt_ios_rw."),

 dict(t="Redeem: the confirmation dialog points to a Settings path that does not exist ('Settings → My Account → ...')",
  s="Rewards - Redeem", p="Both", sev="Medium",
  d="The redeem confirmation dialog tells the user how to change the email address the voucher is sent to. The path it "
    "gives does not exist: Settings has no 'My Account' (and on Android no 'Email for Notifications' under it). The two "
    "platforms also give different paths.",
  pre="An account with at least 3,200 tokens, My Profile completed and the email confirmed.",
  st=LOGIN + STORE_5 +
     "6. Read the text of the confirmation dialog. Do NOT tap Submit; tap Cancel.\n"
     "7. Open Menu > Settings and look for 'My Account'.",
  a="Android: 'To change your email address, go to Settings → My Account → Email for Notifications, before placing your "
    "order'.\niOS: 'To change your email address, go to Settings → My Account → Change Email before placing your order.'\n"
    "Settings has no 'My Account' on either platform.",
  e="The dialog names the real place (Menu > Settings > Change email) and both platforms show the same text.",
  ev=["rw_dialog_brand_122327.png"], b=BOTH,
  rep="Android 3x: rw_and_full1, fr_and_rest3, fr_and_rw4. iOS 2x: fr_ios_rest2, rt_ios_rw."),

 dict(t="Store: the header counts brands instead of vouchers ('13 vouchers' for 13 brands)",
  s="Rewards - Store", p="Android", sev="Low",
  d="The Store header shows the number of brands but calls them vouchers. On 17/12/2026 the 13 brands offered 37 vouchers "
    "in total and Android showed '13 vouchers'. (Since 18/12/2026, after the Love2Shop change in Manage Shoppix, the "
    "13 brands offer 38 vouchers.) iOS shows the right number. The category chips have the same problem on Android.",
  pre="Any account.",
  st=LOGIN +
     "2. On Home tap Rewards (bottom bar), then 'View store'.\n"
     "3. Read the count at the top of the Store (no category chip selected).\n"
     "4. Open every brand and add up its 'NN vouchers' (e.g. Amazon.co.uk '05 vouchers', PayPal '05 vouchers', Apple "
     "'01 vouchers', ...).\n"
     "5. Optional: select the chip 'Food' and read the count again (6 brands, 16 vouchers).",
  a="The header shows '13 vouchers' (the number of brands). With 'Food' selected it shows the number of Food brands.",
  e="The header shows the number of vouchers of all listed brands (today '38 vouchers', as on iOS), or says '13 brands'.",
  ev=[], b=AND, rep="Android 2x: fr_and_rw4, rt_and. iOS correct (fr_ios_rest2, rt_ios_rw)."),

 dict(t="Redeem: the dialog names the voucher 'Amazon' instead of 'Amazon.co.uk' as in the Store",
  s="Rewards - Redeem", p="iOS", sev="Low",
  d="The Store lists the brand as 'Amazon.co.uk', but the iOS redeem confirmation dialog calls it 'Amazon'. Android uses "
    "'Amazon.co.uk' (correct).",
  pre="An account with at least 3,200 tokens and the email confirmed.",
  st=LOGIN + STORE_5 +
     "6. Read the first line of the confirmation dialog, then tap Cancel (nothing is redeemed).",
  a="\"We'll send your £5 Amazon voucher to <email>.\"",
  e="\"We'll send your £5 Amazon.co.uk voucher to <email>.\" (as on Android and in the Store).",
  ev=["rw_dialog_brand_122327.png"], b=IOS, rep="iOS 2x: fr_ios_rest2, rt_ios_rw. Android correct (fr_and_rw4, rt_and)."),

 dict(t="Rewards: 'You're eligible for a voucher' has no exclamation mark",
  s="Rewards - Landing page", p="iOS", sev="Low",
  d="With enough tokens for a voucher, Rewards shows a message about the next voucher. Android writes 'You're eligible for a "
    "voucher!', iOS writes it without the '!'.",
  pre="An account with at least 3,200 tokens (the price of the cheapest voucher).",
  st=LOGIN + "2. On Home tap Rewards (bottom bar).\n3. Read the voucher message under the token balance.",
  a="'You're eligible for a voucher'",
  e="'You're eligible for a voucher!' (as on Android).",
  ev=["rw_eligible_message_121524.png"], b=IOS, rep="iOS 2x: fr_ios_rest2, rt_ios_rw. Android correct."),

 dict(t="Scratchcards: the second sentence of the 'no scratchcards' text starts with a lower case letter",
  s="Rewards - Scratchcards", p="iOS", sev="Low",
  d="Grammar: on the empty Scratchcards screen the sentence after the full stop starts with 'you' instead of 'You'. Android "
    "is correct.",
  pre="An account without scratchcards (all scratchcards already scratched, none waiting).",
  st=LOGIN +
     "2. On Home tap Rewards (bottom bar).\n"
     "3. Tap 'Check now' (scratchcards). If the 'Get rewards' introduction is shown (first visit), close it.\n"
     "4. Read the text under 'No scratchcards available!'.",
  a="'You have no scratchcards at the moment. you can get more by snapping receipts and completing surveys.'",
  e="'You have no scratchcards at the moment. You can get more by snapping receipts and completing surveys.'",
  ev=["rw_no_cards_text_123538.png"], b=IOS, rep="iOS 2x: fr_ios_rest2, rt_ios_rw. Android correct."),
]

for i, x in enumerate(D, 1):
    x["id"] = f"OF-{i:02d}"

shutil.rmtree(EV_DIR, ignore_errors=True)
os.makedirs(EV_DIR, exist_ok=True)
thin = Side(style="thin", color="999999")
fill = {"High": "F8CBAD", "Medium": "FFE699", "Low": "E2EFDA"}

wb = Workbook()
ws = wb.active
ws.title = "Other features defects"
ws.append(["ID", "Title", "Feature", "Platform", "Severity", "Description", "Preconditions / test data",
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
for c, w in enumerate([8, 40, 16, 10, 9, 55, 40, 75, 45, 40, 32, 36, 38, 24], 1):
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
ws.auto_filter.ref = ws.dimensions

s = wb.create_sheet("Summary", 0)
s.append(["Shoppix - defects of other features (Rewards)"])
s.append(["Environment: stage. Found by the automated regression of 17/12/2026; final list agreed 18/12/2026."])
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

path = os.path.join(OUT_DIR, f"Shoppix_OtherFeatures_Defects_{DATE}.xlsx")
wb.save(path)
print(path, "open:", len(D), "evidence files:", len(os.listdir(EV_DIR)))
