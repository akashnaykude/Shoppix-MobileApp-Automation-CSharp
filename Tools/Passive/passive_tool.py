"""Passive (inbox connection) test helper: stage DB reads, cleanup of our test inboxes and an IMAP check of a test inbox.

Data (all gitignored): artifacts/state/passive_accounts.<RUN_PROFILE>.json (Shoppix account + its inboxes with app
passwords). DB: stage-shoppix-rl-db (AppUserEmailAccount / AppUserEmailConnection / AppUserEmailScanLog /
UserInboxFilters) and stage-shoppix-r-db (PassiveSubmissionEmail / PassiveSubmissionOrder / Receipt) with the user's
wp.numerator.com az login (tenant 957d766b-...), stage-shoppix-p-db (AppUser) with PROFILE_DB_USER. Office network / VPN.

Commands (one JSON document on stdout):
  accounts    --email <shoppix email>                         inbox rows of the account with their device connections
  remove      --email <shoppix email> --inbox a@x.com[,b@y.com] deletes those inbox rows of THIS account only (the
              user's cleanup query: DELETE FROM AppUserEmailAccount WHERE EmailAddress=... AND AppUserId=...)
  submissions --email <shoppix email> [--since <UTC ISO>]      passive submissions (+ shop, receipt id, receipt state)
  scanlog     --email <shoppix email> [--subject <text>]       scan log rows (subject, sender, SubmissionStatus)
  inbox       --inbox <email> --subject <text> [--wait 60]     waits until a mail with that subject is in the inbox (IMAP)
  transactions --receipt-id <id>                               token transactions of a receipt (stage-shoppix-i-db)
  reset-inboxes [--email <our test account> | --appid <id>] [--apply]
              frees our test inboxes for a new connection (user's cleanup, 01/01/2027). Without --email/--appid: deletes
              the rows of the known test inboxes (TEST_INBOXES) whatever account they are connected to; with --email /
              --appid: every inbox row of that test account (a new connection then pays the tokens again). Dry run by
              default (lists the rows); --apply deletes. The assistant may run --apply itself when a test needs it.
Other writes are limited to the AppUserId of --email.
"""
import argparse
import datetime as dt
import email
import email.utils
import glob
import imaplib
import json
import os
import sys
import time

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "Tools", "Receipts"))
import approve_receipt as ar  # noqa: E402  (shared DB connection + az token code)

# The az token call is ~4-5 s; each test step starts this tool again, so the token is kept for its lifetime
# (gitignored artifacts/state, removed 5 min before it expires).
_TOKEN_FILE = os.path.join(ROOT, "artifacts", "state", ".sql_token_cache.json")


def _cached_sql_token():
    if "t" in ar._TOKEN:
        return ar._TOKEN["t"]
    try:
        with open(_TOKEN_FILE, encoding="utf-8") as f:
            cached = json.load(f)
        if cached["expires"] - time.time() > 300:
            ar._TOKEN["t"] = cached["token"].encode("utf-16-le")
            return ar._TOKEN["t"]
    except (OSError, ValueError, KeyError):
        pass
    raw = ar.az("account", "get-access-token", "--tenant", ar.TENANT, "--resource", "https://database.windows.net/",
                "--query", "[accessToken, expires_on]").split()
    token, expires = raw[0], float(raw[1]) if len(raw) > 1 else time.time() + 1800
    with open(_TOKEN_FILE, "w", encoding="utf-8") as f:
        json.dump({"token": token, "expires": expires}, f)
    ar._TOKEN["t"] = token.encode("utf-16-le")
    return ar._TOKEN["t"]


ar.sql_token = _cached_sql_token

IMAP_HOSTS = {"gmail.com": "imap.gmail.com", "googlemail.com": "imap.gmail.com", "yahoo.com": "imap.mail.yahoo.com",
              "ymail.com": "imap.mail.yahoo.com", "rocketmail.com": "imap.mail.yahoo.com"}


def out(obj):
    print(json.dumps(obj, default=str))


_ID_FILE = os.path.join(ROOT, "artifacts", "state", "passive_app_user_ids.json")


def app_user_id(env, email):
    ar.check_test_account(email)
    # A DB connection costs ~2 s over the VPN: the ids of the test accounts are kept (they never change).
    try:
        with open(_ID_FILE, encoding="utf-8") as f:
            ids = json.load(f)
    except (OSError, ValueError):
        ids = {}
    if email.lower() in ids:
        return ids[email.lower()]
    row = ar.connect(env, "stage-shoppix-p-db", aad=False).cursor().execute(
        "SELECT Id FROM dbo.AppUser WHERE Email=?", email).fetchone()
    if not row:
        raise SystemExit(f"No AppUser {email}")
    ids[email.lower()] = str(row[0])
    with open(_ID_FILE, "w", encoding="utf-8") as f:
        json.dump(ids, f, indent=1)
    return str(row[0])


def rl(env):
    return ar.connect(env, "stage-shoppix-rl-db").cursor()


def cmd_accounts(env, a):
    uid = app_user_id(env, a.email)
    cur = rl(env)
    rows = cur.execute(
        "SELECT CAST(a.Id AS varchar(40)), a.EmailAddress, a.EmailProvider, a.IsDeleted, "
        "CONVERT(varchar(33), a.LastScannedDateTime, 127) FROM AppUserEmailAccount a WHERE a.AppUserId=? "
        "ORDER BY a.CreatedDateTime", uid).fetchall()
    result = []
    for rid, email, provider, deleted, scanned in rows:
        cons = cur.execute("SELECT CAST(DeviceId AS varchar(60)), ConnectionStatus, CONVERT(varchar(33), UpdatedDateTime, 127) "
                           "FROM AppUserEmailConnection WHERE AppUserEmailAccountId=? ORDER BY UpdatedDateTime DESC", rid).fetchall()
        result.append({"email": email, "provider": provider, "deleted": bool(deleted), "lastScanned": scanned,
                       "connections": [{"device": d, "status": s, "updated": u} for d, s, u in cons]})
    out({"appUserId": uid, "accounts": result})


def cmd_remove(env, a):
    uid = app_user_id(env, a.email)
    inboxes = [x.strip() for x in a.inbox.split(",") if x.strip()]
    if not inboxes:
        raise SystemExit("--inbox is empty")
    c = ar.connect(env, "stage-shoppix-rl-db")
    cur = c.cursor()
    marks = ",".join("?" for _ in inboxes)
    sql = f"DELETE FROM AppUserEmailAccount WHERE AppUserId=? AND EmailAddress IN ({marks})"
    cur.execute(sql, uid, *inboxes)
    deleted = cur.rowcount
    c.commit()
    shown = ", ".join(f"'{x}'" for x in inboxes)
    out({"appUserId": uid, "statement": f"DELETE FROM AppUserEmailAccount WHERE AppUserId='{uid}' AND EmailAddress IN ({shown})",
         "deleted": deleted})


# The test inboxes of the passive tests (user's list, 01/01/2027): connected to any account they block a new connection
# ("This email is already connected to another account").
TEST_INBOXES = [
    "theabnstuff@gmail.com", "akashnaykude143@gmail.com", "akashnaykude207@gmail.com", "akashshoppix@gmail.com",
    "rajiniragupathy@outlook.com", "sazia7866quadri@outlook.com",
    "mayank19goyal37@yahoo.com", "shoppix.testuser5@yahoo.com",
]


def cmd_reset_inboxes(env, a):
    if a.appid:
        row = ar.connect(env, "stage-shoppix-p-db", aad=False).cursor().execute(
            "SELECT Email FROM dbo.AppUser WHERE Id=?", a.appid).fetchone()
        ar.check_test_account(row[0] if row else None)
        uid = a.appid
    elif a.email:
        uid = app_user_id(env, a.email)
    else:
        uid = None
    c = ar.connect(env, "stage-shoppix-rl-db")
    cur = c.cursor()
    if uid:
        where, params = "AppUserId=?", [uid]
        statement = f"DELETE FROM AppUserEmailAccount WHERE AppUserId='{uid}'"
    else:
        where = f"EmailAddress IN ({','.join('?' for _ in TEST_INBOXES)})"
        params = TEST_INBOXES
        statement = "DELETE FROM AppUserEmailAccount WHERE EmailAddress IN (" + ", ".join(f"'{x}'" for x in TEST_INBOXES) + ")"
    rows = cur.execute("SELECT EmailAddress, CAST(AppUserId AS varchar(40)), EmailProvider, IsDeleted FROM AppUserEmailAccount "
                       f"WHERE {where} ORDER BY EmailAddress", *params).fetchall()
    found = [{"inbox": r[0], "appUserId": r[1], "provider": r[2], "deleted": bool(r[3])} for r in rows]
    deleted = 0
    if a.apply and rows:
        cur.execute(f"DELETE FROM AppUserEmailAccount WHERE {where}", *params)
        deleted = cur.rowcount
        c.commit()
    out({"statement": statement, "applied": bool(a.apply), "rows": found, "deleted": deleted})


def cmd_submissions(env, a):
    uid = app_user_id(env, a.email)
    since = a.since or "2000-01-01T00:00:00"
    cur = ar.connect(env, "stage-shoppix-r-db").cursor()
    rows = cur.execute(
        "SELECT CAST(e.Id AS varchar(40)), CONVERT(varchar(33), e.CreatedDateTime, 127), e.StatusId, e.TranscriptionSource, "
        "o.ShopName, CAST(o.ReceiptId AS varchar(40)), o.ReasonId, r.ProcessingState, r.Points, r.Bonus "
        "FROM PassiveSubmissionEmail e LEFT JOIN PassiveSubmissionOrder o ON o.PassiveSubmissionEmailId=e.Id "
        "LEFT JOIN Receipt r ON r.Id=o.ReceiptId WHERE e.AppUserId=? AND e.CreatedDateTime>=? ORDER BY e.CreatedDateTime DESC",
        uid, since.replace("Z", "")).fetchall()
    out([{"id": r[0], "created": r[1], "status": r[2], "source": r[3], "shop": r[4], "receiptId": r[5], "reason": r[6],
          "receiptState": r[7], "points": r[8], "bonus": r[9]} for r in rows])


def cmd_scanlog(env, a):
    uid = app_user_id(env, a.email)
    cur = rl(env)
    sql = ("SELECT l.EmailSubject, l.EmailSender, l.SubmissionStatus, CONVERT(varchar(33), l.UpdatedDateTime, 127), a.EmailAddress "
           "FROM AppUserEmailScanLog l JOIN AppUserEmailAccount a ON a.Id=l.AppUserEmailAccountId WHERE a.AppUserId=?")
    params = [uid]
    if a.subject:
        sql += " AND l.EmailSubject LIKE ?"
        params.append(f"%{a.subject}%")
    rows = cur.execute(sql + " ORDER BY l.UpdatedDateTime DESC", *params).fetchall()
    out([{"subject": s, "sender": f, "status": st, "updated": u, "inbox": i} for s, f, st, u, i in rows])


def app_password(inbox):
    for path in glob.glob(os.path.join(ROOT, "artifacts", "state", "passive_accounts*.json")):
        with open(path, encoding="utf-8-sig") as f:
            data = json.load(f)
        for entry in data.get("inboxes", []) + [v for v in data.values() if isinstance(v, dict)]:
            if isinstance(entry, dict) and entry.get("email", "").lower() == inbox.lower() and entry.get("appPassword"):
                return entry["appPassword"].replace(" ", "")
    raise SystemExit(f"No app password for {inbox} in artifacts/state/passive_accounts*.json")


def cmd_inbox(env, a):
    host = IMAP_HOSTS.get(a.inbox.split("@", 1)[1].lower())
    if not host:
        raise SystemExit(f"No IMAP host for {a.inbox}")
    deadline = time.time() + a.wait
    while True:
        m = imaplib.IMAP4_SSL(host)
        m.login(a.inbox, app_password(a.inbox))
        m.select("INBOX", readonly=True)
        typ, data = m.search(None, "SUBJECT", f'"{a.subject}"')
        found = len(data[0].split()) if data and data[0] else 0
        m.logout()
        if found or time.time() > deadline:
            out({"inbox": a.inbox, "subject": a.subject, "found": found})
            return
        time.sleep(4)


def cmd_transactions(env, a):
    import pyodbc
    base = f"DRIVER={{{ar.driver()}}};SERVER={env['STAGE_DB_SERVER']};DATABASE=stage-shoppix-i-db;Encrypt=yes"
    c = pyodbc.connect(f"{base};UID={env['INCENTIVE_DB_USER']};PWD={env['INCENTIVE_DB_PASSWORD']}", timeout=20)
    rows = c.cursor().execute("SELECT ReasonCode, Reason, Description, Value, CONVERT(varchar(33), [Date], 127) FROM [Transaction] "
                              "WHERE ReceiptId=? ORDER BY [Date]", a.receipt_id).fetchall()
    out([{"code": r[0], "reason": r[1], "description": r[2], "value": r[3], "date": r[4]} for r in rows])


def cmd_clean_mails(env, a):
    """Moves this project's old "Passive Testing" mails (from akash.naykude@wp.numerator.com) of a test scan inbox to
    Trash: a backlog (e.g. after reset-inboxes) makes every scan list old mails first and this run's mails come too late
    (run fx4_L_passive 01/01/2027: 24 + 59 old mails). Gmail keeps Trash 30 days. Dry run without --apply."""
    host = IMAP_HOSTS.get(a.inbox.split("@", 1)[1].lower())
    if not host:
        raise SystemExit(f"No IMAP host for {a.inbox}")
    cut = dt.datetime.now(dt.timezone.utc) - dt.timedelta(minutes=a.older_than)
    m = imaplib.IMAP4_SSL(host)
    m.login(a.inbox, app_password(a.inbox))
    m.select("INBOX")
    typ, data = m.search(None, "SUBJECT", '"Passive Testing"')
    old = []
    for i in (data[0].split() if data and data[0] else []):
        typ, h = m.fetch(i, "(BODY.PEEK[HEADER.FIELDS (DATE SUBJECT FROM)])")
        msg = email.message_from_bytes(h[0][1])
        if not (msg["Subject"] or "").startswith("Passive Testing") or "akash.naykude@wp.numerator.com" not in (msg["From"] or ""):
            continue
        if email.utils.parsedate_to_datetime(msg["Date"]) < cut:
            old.append(i)
    if a.apply:
        for i in old:
            if host == "imap.gmail.com":
                # Gmail: the Trash label moves the mail out of the inbox (copy + \Deleted left most of them there, 01/01/2027).
                m.store(i, "+X-GM-LABELS", "\\Trash")
            else:
                m.copy(i, "Trash")
                m.store(i, "+FLAGS", "\\Deleted")
        m.expunge()
    m.logout()
    out({"inbox": a.inbox, "olderThanMinutes": a.older_than, "oldMails": len(old), "movedToTrash": a.apply})


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("command", choices=["accounts", "remove", "submissions", "scanlog", "inbox", "transactions", "reset-inboxes",
                                       "clean-mails"])
    p.add_argument("--email", default="")
    p.add_argument("--inbox", default="")
    p.add_argument("--since", default="")
    p.add_argument("--subject", default="")
    p.add_argument("--receipt-id", default="")
    p.add_argument("--wait", type=float, default=60)
    p.add_argument("--appid", default="")
    p.add_argument("--apply", action="store_true")
    p.add_argument("--older-than", type=int, default=60, help="clean-mails: minutes")
    a = p.parse_args()
    env = ar.read_env()
    {"accounts": cmd_accounts, "remove": cmd_remove, "submissions": cmd_submissions, "scanlog": cmd_scanlog,
     "inbox": cmd_inbox, "transactions": cmd_transactions,
     "reset-inboxes": cmd_reset_inboxes, "clean-mails": cmd_clean_mails}[a.command](env, a)


if __name__ == "__main__":
    main()
