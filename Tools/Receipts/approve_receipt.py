"""Approve (transcribe) a pending Shoppix paper receipt on stage, without a human transcriber.

Sends a transcription result for the receipt to the stage Service Bus queue `transcriptionoutput` (the same as
Azure portal > Service Bus Explorer > Send messages) and waits until the Receipt DB shows the new state.

The message is Data/Receipts/transcription_template.json with only these fields changed:
  receipt.providerReceiptId = the receipt Id (Receipt DB)
  receipt.receiptDateTime   = today or one of the last 5 days, with a time never used before
  receipt.total / subtotal / totalPaid = an amount never used before
  receipt.shopName          = a UK store from Data/Receipts/stores.json (random, or --shop)
Used times and totals: artifacts/state/approve_history.json.

Usage:
  python Tools/Receipts/approve_receipt.py --snap 1                                    (snap 1 paper receipt with the
      app on the local Android device - upload account, logged in already - then approve it; --snap N for N)
  python Tools/Receipts/approve_receipt.py --email akash.naykude@wp.numerator.com      (latest pending paper receipt)
  python Tools/Receipts/approve_receipt.py --email <email> --all                       (every pending paper receipt)
  python Tools/Receipts/approve_receipt.py --receipt-id <id>[,<id>...] [--shop Tesco] [--total 12.34] [--days-ago 0]
  python Tools/Receipts/approve_receipt.py --email <email> --dry-run                   (print the message, send nothing)
  python Tools/Receipts/approve_receipt.py --email <email> --list                      (pending receipts only)

Needs: `az login --tenant 957d766b-8558-4771-b48f-a6c9e96a639f` with the wp.numerator.com account (MFA), office
network/VPN (SQL firewall), pip install azure-servicebus pyodbc. The Service Bus key is read with az and never printed.
"""
import argparse
import datetime as dt
import json
import random
import re
import shutil
import struct
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import pyodbc
from azure.servicebus import ServiceBusClient, ServiceBusMessage

ROOT = Path(__file__).resolve().parents[2]
TEMPLATE = ROOT / "Data" / "Receipts" / "transcription_template.json"
STORES = ROOT / "Data" / "Receipts" / "stores.json"
HISTORY = ROOT / "artifacts" / "state" / "approve_history.json"

SUBSCRIPTION = "501fa2b7-aca9-45f1-8e8c-01dba0f372a1"
TENANT = "957d766b-8558-4771-b48f-a6c9e96a639f"
RESOURCE_GROUP = "stage-shoppix-rg"
NAMESPACE = "stage-shoppix-sb-primary"
QUEUE = "transcriptionoutput"
RECEIPT_DB = "stage-shoppix-r-db"
PROFILE_DB = "stage-shoppix-p-db"
PAPER = 0
MAX_DAYS_AGO = 5
LOGIN_HINT = f'Run: az login --tenant "{TENANT}" (wp.numerator.com account, approve MFA)'


def read_env():
    env = {}
    for line in (ROOT / ".env").read_text(encoding="utf-8").splitlines():
        if "=" in line and not line.lstrip().startswith("#"):
            k, v = line.split("=", 1)
            env[k.strip()] = v.strip()
    return env


def az(*args):
    exe = shutil.which("az") or shutil.which("az.cmd")
    if not exe:
        sys.exit("Azure CLI (az) not found.")
    r = subprocess.run([exe, *args, "-o", "tsv"], capture_output=True, text=True)
    if r.returncode != 0 or not r.stdout.strip():
        sys.exit(f"az {args[0]} {args[1]} failed: {r.stderr.strip()[:300]}\n{LOGIN_HINT}")
    return r.stdout.strip()


def driver():
    names = [d for d in pyodbc.drivers() if "ODBC Driver" in d and "SQL Server" in d]
    if not names:
        sys.exit("No 'ODBC Driver xx for SQL Server' installed.")
    return sorted(names)[-1]


_TOKEN = {}
_CONNECTIONS = {}


def sql_token():
    if "t" not in _TOKEN:
        _TOKEN["t"] = az("account", "get-access-token", "--tenant", TENANT, "--resource",
                         "https://database.windows.net/", "--query", "accessToken").encode("utf-16-le")
    return _TOKEN["t"]


def connect(env, db, aad=True):
    """One connection per database for the whole run (az token and SQL login are the slow parts)."""
    if (db, aad) in _CONNECTIONS:
        return _CONNECTIONS[(db, aad)]
    base = f"DRIVER={{{driver()}}};SERVER={env['STAGE_DB_SERVER']};DATABASE={db};Encrypt=yes"
    try:
        if not aad:
            c = pyodbc.connect(f"{base};UID={env['PROFILE_DB_USER']};PWD={env['PROFILE_DB_PASSWORD']}", timeout=20)
        else:
            token = sql_token()
            c = pyodbc.connect(base, attrs_before={1256: struct.pack(f"<I{len(token)}s", len(token), token)}, timeout=20)
    except pyodbc.Error as ex:
        hint = " (not on office network/VPN?)" if "not allowed to access the server" in str(ex) else ""
        sys.exit(f"Cannot open {db}{hint}: {str(ex)[:300]}")
    c.autocommit = True
    _CONNECTIONS[(db, aad)] = c
    return c


def app_user_id(env, email):
    check_test_account(email)
    # A new account keeps its unconfirmed address in TemporaryEmail (Email is empty until it is confirmed).
    row = connect(env, PROFILE_DB, aad=False).execute(
        "SELECT Id FROM dbo.AppUser WHERE Email = ? OR TemporaryEmail = ?", email, email).fetchone()
    if not row:
        sys.exit(f"No app user with email {email}.")
    return str(row[0])


# Only our own stage test accounts (same rule as Tools/Rewards/give_scratchcards.py); the fresh account stays fresh.
TEST_ACCOUNT = re.compile(r"(@test\.com$|^akashshoppix(\+[^@]+)?@gmail\.com$|^akash\.naykude@wp\.numerator\.com$)", re.I)
FRESH_ACCOUNT = "akash002@test.com"


def check_test_account(email):
    if not TEST_ACCOUNT.search(email or "") or (email or "").lower() == FRESH_ACCOUNT:
        sys.exit(f"{email} is not one of our test accounts (or is the fresh account): refused.")


def check_receipt_owners(env, rows):
    """--receipt-id: every receipt must belong to one of our test accounts."""
    profile = connect(env, PROFILE_DB, aad=False)
    for user in {r["appUserId"] for r in rows}:
        row = profile.execute("SELECT COALESCE(NULLIF(Email, ''), TemporaryEmail) FROM dbo.AppUser WHERE Id = ?", user).fetchone()
        check_test_account(row[0] if row else None)


def receipt_rows(db, where, *params):
    sql = ("SELECT CAST(Id AS varchar(36)), CAST(AppUserId AS varchar(36)), Type, ProcessingState, ProcessingStatusId, "
           "ReasonId, Points, Bonus, CONVERT(varchar(19), CreatedDateTime, 120) FROM Receipt WHERE " + where +
           " ORDER BY CreatedDateTime DESC")
    keys = ["id", "appUserId", "type", "state", "statusId", "reasonId", "points", "bonus", "created"]
    return [dict(zip(keys, r)) for r in db.execute(sql, *params).fetchall()]


def pending(db, user, any_type):
    where = "AppUserId = ? AND ProcessingState = 'PROCESSING'" + ("" if any_type else f" AND Type = {PAPER}")
    return receipt_rows(db, where, user)


def default_email():
    f = ROOT / "artifacts" / "state" / "receipts_accounts.stage.android.local.json"
    if not f.exists():
        sys.exit("Give --email (no receipts account file).")
    return json.loads(f.read_text(encoding="utf-8"))["Upload"]["Email"]


def recent_ids(env, user):
    db = connect(env, RECEIPT_DB)
    return {r[0] for r in db.execute("SELECT CAST(Id AS varchar(36)) FROM Receipt WHERE AppUserId = ? AND "
                                     "CreatedDateTime >= DATEADD(minute, -30, SYSUTCDATETIME())", user).fetchall()}


def new_receipts(env, user, since, known, count, any_type, seconds=90):
    """The PROCESSING receipts the app created after `since` (UTC) that were not there before the snap (`known`);
    the upload reaches the DB a few seconds after Thanks."""
    where = "AppUserId = ? AND CreatedDateTime >= ? AND ProcessingState = 'PROCESSING'" + \
            ("" if any_type else f" AND Type = {PAPER}")
    deadline = time.time() + seconds
    while True:
        rows = [r for r in receipt_rows(connect(env, RECEIPT_DB), where, user, since) if r["id"] not in known]
        if len(rows) >= count:
            return rows[:count]
        if time.time() > deadline:
            sys.exit(f"Only {len(rows)} of {count} new receipt(s) in the Receipt DB after {seconds} s "
                     "(is the app logged in with this email?).")
        time.sleep(1)


def load_history():
    return json.loads(HISTORY.read_text(encoding="utf-8")) if HISTORY.exists() else []


def unique_values(history, rng, days_ago, total):
    used_times = {h["receiptDateTime"] for h in history}
    used_totals = {h["total"] for h in history}
    now = dt.datetime.now(dt.timezone.utc).replace(microsecond=0)
    for _ in range(1000):
        days = rng.randint(0, MAX_DAYS_AGO) if days_ago is None else days_ago
        day = (now - dt.timedelta(days=days)).date()
        latest = now if day == now.date() else dt.datetime.combine(day, dt.time(23, 59, 59), dt.timezone.utc)
        start = dt.datetime.combine(day, dt.time(0, 0, 0), dt.timezone.utc)
        when = start + dt.timedelta(seconds=rng.randint(0, int((latest - start).total_seconds())))
        stamp = when.strftime("%Y-%m-%dT%H:%M:%S+00:00")
        amount = total if total is not None else round(rng.uniform(5, 150), 2)
        if stamp not in used_times and (total is not None or amount not in used_totals):
            return stamp, amount
    sys.exit("No unused date/time or total left.")


def build(receipt_id, shop, stamp, total):
    msg = json.loads(TEMPLATE.read_text(encoding="utf-8"))
    r = msg["receipt"]
    r["providerReceiptId"] = receipt_id
    r["receiptDateTime"] = stamp
    r["total"] = r["subtotal"] = r["totalPaid"] = total
    r["shopName"] = shop
    return msg


_SB = {}


def sb_connection_string():
    if "c" not in _SB:
        _SB["c"] = az("servicebus", "namespace", "authorization-rule", "keys", "list", "--subscription", SUBSCRIPTION,
                      "-g", RESOURCE_GROUP, "--namespace-name", NAMESPACE, "-n", "RootManageSharedAccessKey",
                      "--query", "primaryConnectionString")
    return _SB["c"]


_SENDER = {}


def open_sender():
    """Opens the AMQP link early (about 3 s), so the send itself is quick."""
    client = ServiceBusClient.from_connection_string(sb_connection_string())
    sender = client.get_queue_sender(QUEUE)
    sender.__enter__()
    _SENDER["s"] = (client, sender)


def send(messages):
    if "s" not in _SENDER:
        open_sender()
    client, sender = _SENDER.pop("s")
    try:
        sender.send_messages([ServiceBusMessage(json.dumps(m, ensure_ascii=False), content_type="text/plain")
                              for m in messages])
    finally:
        sender.close()
        client.close()


def wait_for(env, ids, seconds):
    deadline = time.time() + seconds
    db = connect(env, RECEIPT_DB)
    while True:
        rows = receipt_rows(db, "Id IN (" + ",".join("?" * len(ids)) + ")", *ids)
        if all(r["state"] != "PROCESSING" for r in rows) or time.time() > deadline:
            return rows
        time.sleep(1)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--email", help="app user's email: uses its pending paper receipts")
    ap.add_argument("--receipt-id", help="receipt Id(s), comma separated")
    ap.add_argument("--all", action="store_true", help="every pending receipt of --email, not only the latest")
    ap.add_argument("--any-type", action="store_true", help="not only paper receipts (Type 0)")
    ap.add_argument("--shop", help="shop name (default: a random store of stores.json)")
    ap.add_argument("--total", type=float, help="total (default: a random amount never used before)")
    ap.add_argument("--days-ago", type=int, choices=range(0, MAX_DAYS_AGO + 1), help="receipt date (default random 0-5)")
    ap.add_argument("--wait", type=int, default=180, help="seconds to wait for the new state (0 = do not wait)")
    ap.add_argument("--list", action="store_true", help="only list the pending receipts")
    ap.add_argument("--recent", action="store_true", help="with --email: list the receipts of the last 30 min in any state")
    ap.add_argument("--snap", type=int, default=0, metavar="N",
                    help="first snap N paper receipts with the app on the local Android device (default email: the "
                         "receipts upload account), then approve them")
    ap.add_argument("--device", help="adb serial for --snap (default OZ4L75ORKZ5DH6ZL)")
    ap.add_argument("--keep-appium", action="store_true",
                    help="leave Appium running after --snap, so the next call skips its start (~5 s)")
    ap.add_argument("--force", action="store_true", help="--receipt-id: send also for a receipt not PROCESSING")
    ap.add_argument("--dry-run", action="store_true", help="print the message(s), send nothing")
    a = ap.parse_args()
    if a.snap and not a.email and not a.receipt_id:
        a.email = default_email()
    if bool(a.email) == bool(a.receipt_id):
        ap.error("give --email or --receipt-id")
    if a.snap and a.receipt_id:
        ap.error("--snap finds its own receipts: use it with --email (or alone)")

    env = read_env()
    t0 = time.time()
    phases = []

    def phase(name, since):
        phases.append(f"{name} {time.time() - since:.1f} s")
        return time.time()

    if a.snap:
        # DB, user lookup and Service Bus key load in the background while the phone snaps.
        since = dt.datetime.now(dt.timezone.utc).replace(tzinfo=None) - dt.timedelta(seconds=10)
        pool = ThreadPoolExecutor(max_workers=2)

        def prepare():
            user = app_user_id(env, a.email)
            return user, recent_ids(env, user)

        user_f = pool.submit(prepare)
        sb_f = pool.submit(open_sender)
        from snap_receipt import snap_receipts
        for name, secs in snap_receipts(a.snap, a.device, a.keep_appium):
            phases.append(f"{name} {secs:.1f} s")
        t = time.time()
        user, known = user_f.result()
        rows = new_receipts(env, user, since, known, a.snap, a.any_type)
        sb_f.result()
        pool.shutdown()
        t = phase("receipt in DB", t)
        print("Receipt Id(s): " + ", ".join(r["id"] for r in rows))
    elif a.email:
        db = connect(env, RECEIPT_DB)
        if a.recent:
            # Every receipt of the last 30 min in any state (stage can approve or reject a new receipt at once).
            rows = receipt_rows(db, "AppUserId = ? AND CreatedDateTime >= DATEADD(minute, -30, SYSUTCDATETIME())",
                                app_user_id(env, a.email))
            print(json.dumps(rows, indent=1))
            return
        rows = pending(db, app_user_id(env, a.email), a.any_type)
        if a.list or not rows:
            print(json.dumps(rows, indent=1) if rows else f"No pending {'' if a.any_type else 'paper '}receipt for {a.email}.")
            return
        rows = rows if a.all else rows[:1]
    else:
        db = connect(env, RECEIPT_DB)
        ids = [i.strip() for i in a.receipt_id.split(",") if i.strip()]
        rows = receipt_rows(db, "Id IN (" + ",".join("?" * len(ids)) + ")", *ids)
        missing = {i.upper() for i in ids} - {r["id"].upper() for r in rows}
        if missing:
            sys.exit(f"Not in the Receipt DB: {', '.join(missing)}")
        check_receipt_owners(env, rows)
        not_pending = [r for r in rows if r["state"] != "PROCESSING"]
        if not_pending and not a.force:
            print("Skipped, not PROCESSING (use --force to send anyway):",
                  ", ".join(f"{r['id']}={r['state']}" for r in not_pending))
            rows = [r for r in rows if r["state"] == "PROCESSING"]
            if not rows:
                return

    data = json.loads(STORES.read_text(encoding="utf-8"))
    stores = [s["name"] for s in data.get("stores", data).values()]
    rng = random.Random()
    history = load_history()
    messages, sent = [], []
    for r in rows:
        stamp, total = unique_values(history + sent, rng, a.days_ago, a.total)
        shop = a.shop or rng.choice(stores)
        messages.append(build(r["id"], shop, stamp, total))
        sent.append({"receiptId": r["id"], "shopName": shop, "receiptDateTime": stamp, "total": total,
                     "sentAt": dt.datetime.now().isoformat(timespec="seconds")})

    if a.dry_run:
        print(json.dumps(messages, indent=2, ensure_ascii=False))
        return
    t = time.time()
    send(messages)
    t = phase("send", t)
    HISTORY.parent.mkdir(parents=True, exist_ok=True)
    HISTORY.write_text(json.dumps(history + sent, indent=1), encoding="utf-8")
    for s in sent:
        print(f"Sent {s['receiptId']}: {s['shopName']}, {s['receiptDateTime']}, total {s['total']}")
    if a.wait <= 0:
        return
    final = wait_for(env, [s["receiptId"] for s in sent], a.wait)
    phase("approval (server)", t)
    for r in final:
        print(f"{r['id']}: {r['state']} (status {r['statusId']}, reason {r['reasonId']}, points {r['points']}, bonus {r['bonus']})")
    print(f"Time: total {time.time() - t0:.1f} s = " + " + ".join(phases))
    sys.exit(0 if all(r["state"] == "APPROVED" for r in final) else 1)


if __name__ == "__main__":
    main()
