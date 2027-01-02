"""Known defects of the A-Z regression of 31/12/2026 - 01/01/2027 (runs rg1231, rr1231, rr2-rr5, fx1-fx9) and the
retests of 02/01/2027 (kd_L1/kd_L2, kd_I1): one sheet per platform with the steps to reproduce by hand, the known-defect
scenarios that still cannot be verified, new candidates and resolved candidates. Known-defect scenarios that passed were
moved to normal tests and the ones the user called by design / not a defect were deleted (user, 02/01/2027), so they are
not listed here.

A known-defect scenario that fails in a retest confirms the defect again (2+ reproductions in total), so these are not
rerun (user, 01/01/2027: "known defects fail ho gaye he retesting me to unhe run me include mat karo").
Run: python Tools/Defects/regression_kd_defects.py
"""
import glob
import os
import shutil

from openpyxl import Workbook
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(os.path.dirname(REPO), "Defects")
SHOTS = os.path.join(REPO, "artifacts", "screenshots")
DATE = "2027-01-02"
# One folder per date, as the reports (e.g. Defects\02-Jan-2027\; user, 02/01/2027).
DATE_FOLDER = __import__("datetime").datetime.strptime(DATE, "%Y-%m-%d").strftime("%d-%b-%Y")
OUT_DIR = os.path.join(OUT_DIR, DATE_FOLDER)
os.makedirs(OUT_DIR, exist_ok=True)
EV_NAME = f"Regression_evidence_{DATE}"
EV_DIR = os.path.join(OUT_DIR, EV_NAME)

AND_L = "Android app 14.0.0 (1798614205) stage: Xiaomi Redmi (Android 10, local device OZ4L75ORKZ5DH6ZL)"
AND_B = "Android app 14.0.0 (1798614205) stage: Samsung Galaxy S23 (Android 13, BrowserStack)"
IOS = "iOS app 13.1.0 (261224124644) stage: iPhone 17, iOS 26 (BrowserStack)"
OPEN = "Open - failed again in the A-Z regression 01/01/2027"

LOGIN = "1. Open the Shoppix app (stage) and log in with the account in 'Preconditions'.\n"


def steps(*rest, login=LOGIN):
    text = login
    for i, s in enumerate(rest, 2):
        text += f"{i}. {s}\n"
    return text.strip()


ONLINE_PRE = ("akashtesting@test.com (invited to Amazon, Marks & Spencer and Walmart in UserInvitations). "
              "M&S login: see artifacts/state/online_accounts.json (not ours: only connect / disconnect).")
ONLINE_GO = "Tap the 'Online' tab at the bottom and scroll down to 'Link your account'."

# ---------------------------------------------------------------- Android
ANDROID = [
    dict(id="AN-01", t="Every brand page says '38 vouchers' (the Store total) instead of its own count",
         s="Rewards - Store - brand page", sev="Low",
         d="On Rewards > Store every brand page shows the number of vouchers of the whole Store ('38 vouchers') under its "
           "name. It should show the brand's own count: Amazon.co.uk and PayPal have 5 values, Apple has 1. iOS shows the "
           "brand's own count ('05 vouchers', '01 vouchers').",
         pre="Any logged-in account (used: the Rewards account of the run target). Store has 13 brands with 38 vouchers.",
         st=steps("Tap 'Rewards' on Home (or the menu > Rewards), then 'Store'.",
                  "Tap the brand 'Amazon.co.uk'. Read the text under the brand name.",
                  "Tap Back, tap 'PayPal' and read the same text.",
                  "Tap Back, tap 'Apple' and read the same text."),
         a="Steps 3-5: every brand says '38 vouchers'.",
         e="Amazon.co.uk '05 vouchers', PayPal '05 vouchers', Apple '01 vouchers' (as on iOS).",
         ev=[], b=AND_L + "\n" + AND_B, rep="2x: rg_L_rewards (Redmi), rr_B_rewards (S23); confirmed a defect by the user 01/01/2027."),
    dict(id="AN-02", t="Your details: a UK mobile number in +44 format is refused",
         s="My Profile - Your details", sev="Medium",
         d="'+447700900123' in 'Phone Number (Mobile)' / 'Phone Number (Home)' shows 'Please enter a valid phone number' "
           "and Done is disabled. Known as DM-03 (fix planned for a future build).",
         pre="Any account with Your details completed. Note the current phone numbers first.",
         st=steps("Tap the menu (top left) > My Profile > Your details.",
                  "Clear 'Phone Number (Mobile)' and type +447700900123.",
                  "Look at the message under the field and at Done.",
                  "Put the original number back and tap Done."),
         a="'Please enter a valid phone number' is shown and Done is disabled.",
         e="+447700900123 is accepted and saved (or turned into 07700900123).",
         ev=["accepted_message_002429", "accepted_done_002431", "accepted_message_194041"],
         b=AND_L + "\n" + AND_B, rep="rr_L_your_details, rg_B_your_details (+ earlier dm_phase1, fr_and_dm ...)."),
    dict(id="AN-03", t="Passive: the Gmail form accepts a Yahoo address and the Yahoo form a Gmail address",
         s="Passive - Connect inbox", sev="Low",
         d="On the Gmail connect form a Yahoo address goes on to the app password step (and the Yahoo form takes a Gmail "
           "address). iOS refuses an address of another provider. Known as PV-01.",
         pre="Account with passive on: akashtesting@test.com (Android local) or passive@test.com.",
         st=steps("On Home tap the passive banner 'Link your email account' (or menu > Passive).",
                  "Tap 'Gmail'. In the email field type shoppix.testuser5@yahoo.com and tap Continue.",
                  "Go back, tap 'Yahoo', type a Gmail address (e.g. akashnaykude207@gmail.com) and tap Continue."),
         a="Steps 3 and 4: no error; the app password screen opens.",
         e="An error like 'Please enter a Gmail address' / 'Please enter a Yahoo address' (as on iOS).",
         ev=["pv_yahoo_in_gmail_012823", "pv_gmail_in_yahoo_012832"],
         b=AND_L + "\n" + AND_B, rep="rr_L_passive, rg_B_passive (+ earlier pv_and runs)."),
    dict(id="AN-05", t="Online: the M&S sign-in sheet enables Connect for the email 'abc'",
         s="Online - Link your account", sev="Low",
         d="Connect is enabled for an email without '@'; tapping it fails at once with 'Could not create store connection "
           "for user'. iOS keeps Connect disabled. Known as OL-01.",
         pre=ONLINE_PRE + " Marks & Spencer not connected.",
         st=steps(ONLINE_GO, "Next to 'Marks & Spencer' tap 'Connect' (or 'Reconnect'), then 'Accept & Connect'.",
                  "Type Email abc and Password Dummy123. Look at 'Connect', then tap it."),
         a="'Connect' is enabled; after the tap the page shows 'Could not create store connection for user'.",
         e="'Connect' stays disabled until the email is a valid address (as on iOS).",
         ev=[], b=AND_L + "\n" + AND_B, rep="rg_L_online, rg_B_online (+ earlier ol_and1)."),
    dict(id="AN-07", t="Online Info: 'Link account' opens scrolled down after the 'Email receipts' tab was scrolled",
         s="Online - Info", sev="Low",
         d="On the Online Info screen, after scrolling the 'Email receipts' tab, the 'Link account' tab opens at the same "
           "scroll position: its title 'Link your store account' / 'Unlock even more tokens!' is hidden. Known as OL-05.",
         pre=ONLINE_PRE,
         st=steps("Tap the 'Online' tab, then 'Info' (top right).", "On 'Email receipts' scroll down to the end.",
                  "Tap the 'Link account' tab and look at the top of the page."),
         a="The page is scrolled down; the title is not visible until the user scrolls up.",
         e="'Link account' opens at its top.",
         ev=[], b=AND_L + "\n" + AND_B, rep="rg_L_online, rg_B_online (+ earlier ol_and runs)."),
    dict(id="AN-09", t="Nulink purchases still arrive after Marks & Spencer is disconnected",
         s="Online - Nulink (backend)", sev="High",
         d="After disconnecting Marks & Spencer, Nulink keeps sending the login's purchases for minutes (stage-shoppix-rl-db: "
           "new Nulink purchases after the disconnect time). Both platforms (backend). Known as OL-04.",
         pre=ONLINE_PRE + " Marks & Spencer connected. Read access to stage-shoppix-rl-db.",
         st=steps(ONLINE_GO, "Next to 'Marks & Spencer' tap 'View', 'Disconnect account', 'Disconnect'. Note the time (UTC).",
                  "Wait 5 minutes. Run: python Tools\\Online\\nulink_tool.py receipts --email akashtesting@test.com "
                  "(read only: it lists the purchases Nulink sent for the account, table RetailerLinkingReceiptLog, with the "
                  "receipt each made; it creates nothing). Or open History in the app after 5 minutes."),
         a="Purchases with a time after the disconnect are listed (e.g. invoices 1250, 1251, 1264 within 3 minutes) and new "
           "Marks & Spencer receipts show in History.",
         e="No Nulink purchase after the disconnect time.",
         ev=[], b=AND_L + "\n" + AND_B, rep="rg_L_online, rg_B_online, rr2_I_online."),
    dict(id="AN-10", t="'Forward your e-receipt' in the 'Submit a receipt' sheet opens nothing",
         s="Receipts - History (empty)", sev="Medium",
         d="On an empty History, 'Submit receipt now' > 'Forward your e-receipt' closes the sheet and stays on History. "
           "It should open the Online tab with the forward address. iOS works. Known as RC-01.",
         pre="An account without receipts (History empty), e.g. a new account.",
         st=steps("Tap the 'History' tab.", "Tap 'Submit receipt now'.", "Tap 'Forward your e-receipt'."),
         a="The sheet closes; History stays open.", e="The Online tab opens with the account's forward address.",
         ev=["rc_Online_010422", "rc_Online_015044"], b=AND_L + "\n" + AND_B, rep="rr_L_receipts, rr_B_receipts (+ discovery 19/12 2x)."),
    dict(id="AN-11", t="'Thanks for your receipt!' says '... approved. this may take a day or so.' (lower case t)",
         s="Receipts - Upload", sev="Low",
         d="After a gallery upload the Thanks screen says 'Your tokens are pending until the receipt is approved. this may "
           "take a day or so.': 'this' starts with a lower case letter after a full stop. Both platforms. Known as RC-02.",
         pre="Any account (used: akash.naykude@wp.numerator.com). A receipt JPG in the phone gallery.",
         st=steps("Tap the 'Receipt' tab (middle). In the scanner tap 'Gallery' and pick the receipt JPG.",
                  "Tap 'Finish', confirm the receipt shows all of it and answer the trip survey.",
                  "Read the text on 'Thanks for your receipt!'."),
         a="'... approved. this may take a day or so.'", e="'... approved. This may take a day or so.'",
         ev=["rc_thanks_text_010203", "rc_thanks_text_014847"], b=AND_L + "\n" + AND_B, rep="rr_L_receipts, rr_B_receipts, rg_I_receipts."),
    dict(id="AN-12", t="Back from Tokens history opened by a notification goes to Home, not to Notifications",
         s="Notifications", sev="Low",
         d="A 'points_list' notification opens Tokens history; Back goes to Home. 'Start now' of a survey notification "
           "opens the survey popup over Home. Every other notification screen goes back to Notifications.",
         pre="Any account. Send a notification: .\\Tools\\manage-shoppix.ps1 send-notification --email <email> --heading "
             "\"Test points\" --message \"Tokens\" --screen points_list",
         st=steps("Tap the bell (top right on Home).", "Tap the notification 'Test points'. Tokens history opens.",
                  "Tap Back (top left) or the phone Back."),
         a="Home is shown.", e="Notifications is shown again.",
         ev=["nt_back_points_list_004652", "nt_back_points_list_032046"], b=AND_L + "\n" + AND_B,
         rep="rr_L_notifications, rr2_B_notifications (+ nt_and1, nt_abs1)."),
    dict(id="AN-13", t="Back from the camera opened by 'Start snapping' goes to Home, not to Notifications",
         s="Notifications (empty list)", sev="Low",
         d="On an empty Notifications list 'Start snapping' opens the camera; Back goes to Home. iOS goes back to "
           "Notifications.",
         pre="An account without notifications (e.g. a new account).",
         st=steps("Tap the bell (top right on Home). 'No notifications yet' is shown.", "Tap 'Start snapping'. The camera opens.",
                  "Tap Back (top left) or the phone Back."),
         a="Home is shown.", e="Notifications is shown again.",
         ev=["nt_camera_back_031831", "nt_camera_back_112322"], b=AND_L + "\n" + AND_B,
         rep="rr2_B_notifications, kd_L1 (Redmi, 02/01/2027) (+ nt_and1, nt_and2)."),
    dict(id="AN-14", t="The bell does not count a new notification when the app comes back from the background",
         s="Home - bell", sev="Low",
         d="With the app in the background a new notification arrives; back in the app the bell still shows the old "
           "count. Only another tab refreshes it. iOS refreshes it.",
         pre="Any account. Note the number on the bell.",
         st=steps("On Home note the bell count (e.g. 1).", "Press the phone Home button (app in the background).",
                  "Send a notification: .\\Tools\\manage-shoppix.ps1 send-notification --email <email> --heading \"Test bell\" --message \"x\"",
                  "Wait 30 s, open Shoppix again from the recent apps and look at the bell."),
         a="The bell still shows the old count (1).", e="The bell shows one more (2).",
         ev=["nt_bell_004519", "nt_bell_031920"], b=AND_L + "\n" + AND_B, rep="rr_L_notifications, rr2_B_notifications (+ nt_and1, nt_abs1)."),
    dict(id="AN-15", t="App Notifications toggle is on although the phone blocks Shoppix notifications",
         s="Menu - App Notifications", sev="Low",
         d="With Shoppix notifications blocked in the phone settings, the menu toggle 'App Notifications' shows on, and "
           "switching it on does not ask for the permission.",
         pre="Any account. Phone Settings > Apps > Shoppix > Notifications: off.",
         st=steps("Tap the menu (top left) and look at 'App Notifications'.",
                  "Switch it off and on again."),
         a="The toggle is on; switching it on asks nothing.", e="The toggle is off; switching it on shows the Android permission dialog.",
         ev=["menu_notifications_234915"], b=AND_B,
         rep="rg_B_menu (+ earlier runs). Needs Android 13+ (notification permission): the Redmi (Android 10) cannot show it."),
    dict(id="AN-16", t="A notification with the screen 'surveys_list' opens a blank screen instead of the Surveys list",
         s="Notifications - links", sev="Medium",
         d="Manage Shoppix lets a notification open the app screen 'surveys_list'. Tapping such a notification in the app "
           "opens an empty white screen (nothing in it); the Surveys list is expected. Confirmed by hand by the user. iOS opens Surveys.",
         pre="Any account (used: akashtesting@test.com / winter rain F5728A97-68D8-4EE6-98D8-230FCA0524CC).",
         st=steps("Send the notification. Website: Manage Shoppix > Bulk Load > Notifications: upload a CSV file with the app "
                  "user id on one line (e.g. F5728A97-68D8-4EE6-98D8-230FCA0524CC), Heading 'Test surveys', Message 'x', "
                  "Link to app screen 'surveys_list', OS level (push) on, Submit. Or the tool: .\\Tools\\manage-shoppix.ps1 "
                  "send-notification --email <email> --heading \"Test surveys\" --message \"x\" --screen surveys_list",
                  "On Home tap the bell (top right).", "Tap the notification 'Test surveys'."),
         a="A blank white screen opens.", e="The Surveys tab with the survey list opens; Back returns to Notifications.",
         ev=["nt_open_surveys_list_123937"], b=AND_L + "\n" + AND_B, rep="fx1_L, fx1_B, fx4_L notifications (+ the user by hand on winter rain)."),
    dict(id="AN-17", t="A Nulink (Marks & Spencer) receipt says 'Invalid receipt' and shows purchase date and total '--'",
         s="History - Nulink receipts", sev="Medium",
         d="After Marks & Spencer is connected (Online tab > Link your account), Nulink sends the login's old purchases. In "
           "History their rows say 'Not approved | Invalid receipt' and the receipt details show Purchase date '--/--/----' and "
           "Receipt total '--'. The stage DB has the purchase dates and totals (e.g. 09/07/2026 £6.90, rejected as older than 7 "
           "days). iOS shows 'From more than 7 days ago' with the date and total. On 01/01/2027 15:05 (run fx7_L_online) the "
           "newest row already said 'From more than 7 days ago', but its details still showed '--' for date and total and "
           "no reason. The details also show no store name (Marks & Spencer). Retest 02/01/2027 (probe vp, Redmi): the same "
           "receipts a day later show correctly on akashtesting@test.com (09/07/2026, £6.90, 'From more than 7 days ago') and "
           "on winter rain (17/05/2026, £13.00): the '--' shows only in the first minutes after Nulink sends the purchase "
           "(the app shows the receipt before the backend has finished it). Still a defect (user, 02/01/2027).",
         pre=ONLINE_PRE + " Marks & Spencer just connected (the '--' shows only for receipts that arrived minutes ago).",
         st=steps(ONLINE_GO, "Connect Marks & Spencer and wait until it says connected (60-80 s), then 2-3 minutes more.",
                  "Tap the 'History' tab at the bottom and type 'Marks' in the search.",
                  "Read the newest row, then tap it and read 'Purchase date' and 'Receipt total'.",
                  "Come back a few hours later and open the same receipt again."),
         a="Right after it arrives: row 'Not approved | Invalid receipt', details Purchase date '--/--/----', Receipt total '--'. "
           "Hours later: correct.",
         e="Row: 'Not approved | From more than 7 days ago'. Details: the purchase date and total of the purchase (as iOS).",
         ev=[], b=AND_L + "\n" + AND_B, rep="rg_L, rg_B, fx1_L, fx1_B, fx7_L online. Not seen on day-old receipts (probe vp 02/01/2027)."),
    dict(id="AN-19", t="Settings row says 'Connect with email' but its screen says 'Continue with email'",
         s="Settings - Continue with email", sev="Low",
         d="For an account made with Facebook only, the Settings row reads 'Connect with email' while the screen it opens is "
           "titled 'Continue with email'. iOS uses 'Continue with email' for both. Confirmed by the user 31/12/2026.",
         pre="An account registered with Facebook only (no email login).",
         st=steps("Tap Settings (top right on Home).", "Read the row above 'Change password' / the email rows.",
                  "Tap it and read the screen title.",
                  login="1. Log in to Shoppix with 'Continue with Facebook' (an account that has no email login).\n"),
         a="Row: 'Connect with email'; screen: 'Continue with email'.", e="Both say 'Continue with email'.",
         ev=[], b=AND_L, rep="fx7_L_cwe, cwe_and runs (logged as OBSERVED by Continue with email 1 on every run)."),
    dict(id="AN-20", t="'View profile' on the 'Complete your profile' redeem popup only closes the popup",
         s="Rewards - Redeem voucher", sev="Medium",
         d="An account whose My Profile is not complete tries to redeem a voucher. The popup 'Complete your profile to redeem your "
           "voucher' offers 'View profile' and 'Cancel'. 'View profile' only closes the popup; the voucher screen stays and My "
           "Profile does not open. iOS opens My Profile. Confirmed a defect by the user 02/01/2027.",
         pre="An account with enough tokens (3,200+) whose My Profile is not complete (used: rewards@test.com).",
         st=steps("Tap 'Rewards' on Home, then 'Store'.", "Tap 'Amazon.co.uk', then the '£5' voucher.",
                  "Tap 'Redeem voucher', then 'Submit'.",
                  "The popup 'Complete your profile to redeem your voucher' shows. Tap 'View profile'."),
         a="The popup closes and the voucher screen stays; My Profile does not open.",
         e="My Profile opens, so the user can complete the profile (as on iOS).",
         ev=["rw_view_profile_open_113619", "rw_view_profile_open_120143"], b=AND_L,
         rep="4x: kd_L1, kd_L2, kd_L4 and probe vp2-vp4 (02/01/2027)."),
]

# ---------------------------------------------------------------- iOS
IOS_D = [
    dict(id="IO-01", t="Your details: a UK mobile number in +44 format is refused",
         s="My Profile - Your details", sev="Medium",
         d="'+447700900123' shows 'Please enter a valid mobile number' (mobile) / 'Please enter a valid phone number' "
           "(home) and cannot be saved. Known as DM-03.",
         pre="Any account with Your details completed. Note the current phone numbers first.",
         st=steps("Tap the menu (top left) > My Profile > Your details.",
                  "Clear 'Phone Number (Mobile)' and type +447700900123.", "Read the message under the field and tap Done.",
                  "Put the original number back and tap Done."),
         a="'Please enter a valid mobile number'; the number is not saved.", e="+447700900123 is accepted and saved.",
         ev=["accepted_message_204300", "refused_message_204330"], b=IOS, rep="rg_I_your_details (+ fr_ios_dm, rt_ios)."),
    dict(id="IO-03", t="Nulink purchases still arrive after Marks & Spencer is disconnected",
         s="Online - Nulink (backend)", sev="High",
         d="After the disconnect Nulink purchases keep arriving (2 within 3 minutes). Backend issue, see AN-09. Known as OL-04.",
         pre=ONLINE_PRE + " Marks & Spencer connected.",
         st=steps(ONLINE_GO, "Tap 'View' next to Marks & Spencer, 'Disconnect account', 'Disconnect'. Note the time (UTC).",
                  "Wait 5 minutes. Run: python Tools\\Online\\nulink_tool.py receipts --email akashtesting@test.com"),
         a="Invoices 1339, 1340 arrived after the disconnect.", e="No purchase after the disconnect.",
         ev=[], b=IOS, rep="rr2_I_online (+ Android runs)."),
    dict(id="IO-04", t="'Thanks for your receipt!' says 'this may take a day or so' (lower case) and a gallery receipt says 'Your paper receipt is being reviewed.'",
         s="Receipts - Upload / History", sev="Low",
         d="Thanks screen: '... approved. this may take a day or so.' (RC-02). In History the new gallery receipt says "
           "'Your paper receipt is being reviewed.' although it is not a paper (camera) receipt (RC-03).",
         pre="Any account (used: akash.naykude@wp.numerator.com). A receipt JPG in the Photos app.",
         st=steps("Tap the 'Receipt' tab. In the scanner tap 'Gallery' and pick the JPG.",
                  "Tap 'Finish', confirm and answer the trip survey. Read the Thanks text.",
                  "Tap 'See receipts' and open the newest pending receipt."),
         a="'this may take a day or so.'; 'Your paper receipt is being reviewed.'",
         e="'This may take a day or so.'; a text that fits a gallery receipt.",
         ev=["rc_thanks_text_195709", "rc_pending_text_195721"], b=IOS, rep="rg_I_receipts (+ Android runs)."),
    dict(id="IO-05", t="Back from a FAQ opened by a notification goes to History after History was visited",
         s="Notifications", sev="Low",
         d="Once History was opened from a notification, Back from a FAQ notification goes to History, not to Notifications.",
         pre="Any account. Send two notifications: --screen receipts_list and --screen faq (manage-shoppix.ps1 send-notification).",
         st=steps("Tap the bell. Tap the receipts_list notification: History opens. Tap Back.",
                  "Tap the faq notification: the FAQ opens.", "Tap Back."),
         a="History is shown.", e="Notifications is shown.",
         ev=["nt_back_faq_040332"], b=IOS, rep="rr2_I_notifications (+ 14/12, 15/12/2026)."),
    dict(id="IO-07", t="Rewards says 'You're eligible for a voucher' without '!'",
         s="Rewards - landing page", sev="Low",
         d="With enough tokens for a voucher the Rewards page says 'You're eligible for a voucher'; Android says "
           "'You're eligible for a voucher!'.",
         pre="An account with 3,200+ tokens (used: wc@test.com).",
         st=steps("Tap 'Rewards' on Home.", "Read the message under the balance."),
         a="'You're eligible for a voucher'", e="'You're eligible for a voucher!'",
         ev=["rw_eligible_message_000858"], b=IOS, rep="rg_I_rewards (+ discovery ri/i11 15/12/2026)."),
    dict(id="IO-08", t="Weekly challenge cards say 'Email award' / 'Paper award' instead of 'reward'",
         s="Weekly challenge", sev="Low",
         d="The four challenge cards are labelled 'Email award' and 'Paper award'. Confirmed by the user: 'reward'. Known as WC-06.",
         pre="An account with the Weekly challenge (used: wc@test.com).",
         st=steps("Tap the Weekly challenge card on Home.", "Read the labels of the four cards."),
         a="'Email award', 'Paper award'.", e="'Email reward', 'Paper reward'.",
         ev=["hc_reward_label_042311", "hc_reward_label_042313"], b=IOS, rep="rr2_I_home_wc (+ earlier hc_ios runs)."),
    dict(id="IO-09", t="Continue with email: a temporary email domain says 'already linked to a Shoppix account'",
         s="Settings - Continue with email", sev="Medium",
         d="On 'Continue with email' an address of a temporary email domain (mailinator.com, yopmail.com) shows 'Thank you for "
           "your interest in Shoppix. This account is already linked to a Shoppix account...'. Android shows 'Temporary email "
           "domains are not allowed'. Confirmed by the user 31/12/2026.",
         pre="An account registered with Facebook only (no email login).",
         st=steps("Tap Settings > 'Continue with email'.", "Type a new address like test123@mailinator.com and a valid password "
                  "twice, tap the button.", "Read the message.",
                  login="1. Log in to Shoppix with 'Continue with Facebook' (an account that has no email login).\n"),
         a="'This account is already linked to a Shoppix account. For further info please contact Shoppix support'.",
         e="'Temporary email domains are not allowed' (as Android).", ev=[], b=IOS, rep="rg_I_cwe, cwe_ios5, cwe_ios9 (logged as OBSERVED)."),
    dict(id="IO-10", t="Continue with email accepts a password that contains the email's local part",
         s="Settings - Continue with email", sev="Medium",
         d="iOS does not flag a password that contains the part of the email before '@' while typing, and the server connects "
           "the email with it. Android refuses such a password. Confirmed by the user 31/12/2026.",
         pre="An account registered with Facebook only (no email login).",
         st=steps("Tap Settings > 'Continue with email'.", "Type a new email, e.g. akashshoppix+cwe123@gmail.com, and the password "
                  "akashshoppix+cwe123A1* twice.", "Look for a password message, then tap the button.",
                  login="1. Log in to Shoppix with 'Continue with Facebook' (an account that has no email login).\n"),
         a="No message; the email is connected with that password.", e="The password is refused (as Android).",
         ev=[], b=IOS, rep="rg_I_cwe, cwe_ios9 (logged as OBSERVED)."),
]

NOT_VERIFIED = [
]

# New in the A-Z regression (not known defects yet): seen 2+ times, waiting for the user's decision.
CANDIDATES = []

# Not defects, but worth building (user, 02/01/2027).
IMPROVEMENTS = [
    ("Android", "Receipts: after 'Deny & don't ask again' on the camera permission, every tap on the Receipt tab only shows the "
     "toast 'Permission is required to continue.'; the user has to find the camera setting in the phone settings alone.",
     "Show a message with a button that opens Shoppix's permission settings (e.g. 'Camera permission is off - Open Settings').",
     "Seen 19/12/2026, probe dk1-dk5 and run kd_L2 (02/01/2027). Steps: phone Settings > Apps > Shoppix > Permissions > Camera: "
     "Deny; open Shoppix, tap Receipt, Deny; tap Receipt again, 'Deny & don't ask again'; tap Receipt."),
]

# Candidates of the regression that are NOT app defects (user / evidence, 01/01/2027); the tests were changed.
RESOLVED = [
    ("Backend", "Passive receipt approved with +0 tokens", "By design (user): one paid receipt per store per day; DB shows the first Amazon "
     "receipt of an India day got 30, the later ones 0. Passive 3 now expects +0 when the store was already paid that day."),
    ("iOS BS", "Sanity S08: bell 0 right after the notifications", "By design (user): the badge updates with a delay; the test pulls Home "
     "to refresh and switches tab again (up to 2 more tries)."),
    ("iOS BS", "M&S under 'In progress' right after the connection", "By design (user): the list updates with a delay; the test goes Home "
     "and back to Online and waits again."),
    ("iOS BS", "M&S disconnect confirm lacks two lines", "Test issue: iOS keeps the dialog's lines in the value of its parent "
     "text view (discovery oi/i22) and can leave the line nodes out of the tree; the step now reads that value too "
     "(fx8_J_online: Online 6 passed)."),
    ("iOS BS", "Sanity S08: the new notifications already read, bell 0", "Test issue: the notifications arrived while the app was "
     "open and the iOS push banner covered the Back button; the next step's Back tap opened it, and opening the list marks "
     "everything read. iOS now sends them in S08 and waits 8 s without taps."),
    ("All", "Registration with a special-character and spaces password (known defect of 15/12/2026)",
     "Fixed: passed on every target (rr4, fx7b); @ignore removed (user, 02/01/2027)."),
    ("iOS BS", "Passive: 'Connect inbox' with an empty app password showed no message", "Not a defect (user's manual check "
     "02/01/2027): the message shows; Passive 4 passed in kd_I1."),
    ("Android", "Weekly challenge '1 Days left' on the last day (WC-01)", "Fixed (user, 02/01/2027): now a normal test."),
    ("Android", "Receipts: 'No, go back' on 'Don't forget!' drops the photo and opens the camera", "By design (user, 02/01/2027): "
     "not a defect; its known-defect scenario was deleted."),
    ("Android", "Weekly challenge: camera tips again after 'Done' (ex AN-18)", "Not a defect (user, 02/01/2027: not reproduced by "
     "hand). The test logs it and goes back to the challenge."),
    ("Tools", "First-receipt Weekly challenge on a new account", "Works now: Home refreshed, no card, Statsig tool gave the "
     "experiment to the new id (first real add on a new id), app relaunched, both paper cards locked, receipt approved, "
     "cards unlocked (fx8_I_home_wc passed). approve_receipt.py now finds a new account by TemporaryEmail."),
]


thin = Side(style="thin", color="999999")
BORDER = Border(left=thin, right=thin, top=thin, bottom=thin)
HEAD = PatternFill("solid", fgColor="1F4E78")
WRAP = Alignment(wrap_text=True, vertical="top")


def table(ws, headers, rows, widths):
    ws.append(headers)
    for c in ws[1]:
        c.font = Font(bold=True, color="FFFFFF")
        c.fill = HEAD
        c.alignment = WRAP
        c.border = BORDER
    for r in rows:
        ws.append(list(r))
    for row in ws.iter_rows(min_row=2):
        for c in row:
            c.alignment = WRAP
            c.border = BORDER
    for i, w in enumerate(widths, 1):
        ws.column_dimensions[chr(64 + i)].width = w
    ws.freeze_panes = "B2"


def copy_evidence(d):
    out = []
    for name in d["ev"]:
        for src in glob.glob(os.path.join(SHOTS, name + ".*")):
            dst = os.path.join(EV_DIR, f"{d['id']}_{os.path.basename(src)}")
            shutil.copyfile(src, dst)
            out.append(os.path.basename(dst))
    return ", ".join(sorted(out)) or "-"


def defect_rows(items, platform):
    for d in items:
        yield (d["id"], d["t"], d["s"], platform, d["sev"], d["d"], d["pre"], d["st"], d["a"], d["e"], d["b"], d["rep"],
               copy_evidence(d), OPEN)


def main():
    os.makedirs(EV_DIR, exist_ok=True)
    wb = Workbook()
    ws = wb.active
    ws.title = "Summary"
    table(ws, ["Sheet", "Count", "What it is"], [
        ("Android defects", len(ANDROID), "Known defects that failed again on Android local and/or Android BrowserStack, with steps to reproduce."),
        ("iOS defects", len(IOS_D), "Known defects that failed again on iOS BrowserStack, with steps to reproduce."),
                ("Improvements", len(IMPROVEMENTS), "Not defects, but worth building (user's decision)."),
        ("Resolved candidates", len(RESOLVED), "Regression candidates found to be by design or a test issue (tests changed)."),
    ], [22, 8, 100])
    headers = ["ID", "Title", "Area", "Platform", "Severity", "Description", "Preconditions", "Steps to reproduce",
               "Actual result", "Expected result", "Build", "Reproduced", "Evidence", "Status"]
    widths = [8, 40, 22, 10, 9, 60, 40, 70, 40, 40, 40, 35, 30, 20]
    table(wb.create_sheet("Android defects"), headers, defect_rows(ANDROID, "Android"), widths)
    table(wb.create_sheet("iOS defects"), headers, defect_rows(IOS_D, "iOS"), widths)
    table(wb.create_sheet("Improvements"), ["Platform", "Today", "Suggested improvement", "Seen / steps"], IMPROVEMENTS, [12, 70, 60, 80])
    table(wb.create_sheet("Resolved candidates"), ["Platform", "Behaviour", "Decision"], RESOLVED, [16, 50, 110])
    path = os.path.join(OUT_DIR, f"Shoppix_Regression_KnownDefects_{DATE}.xlsx")
    wb.save(path)
    print(path)
    print(f"Android {len(ANDROID)}, iOS {len(IOS_D)}, improvements {len(IMPROVEMENTS)}")


if __name__ == "__main__":
    main()
