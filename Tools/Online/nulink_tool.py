"""Online tab / Nulink (retailer linking) test helper: read-only stage DB checks.

DB: stage-shoppix-rl-db (StoreInformation, UserInvitations, UserConnections, AppUserDetails) with the user's
wp.numerator.com az login (tenant 957d766b-...), AppUserId from stage-shoppix-p-db. Office network / VPN (SQL firewall).

Commands (one JSON document on stdout):
  stores                               all stores (id, name, bonuses, connection type, flags)
  state  --email <shoppix email>       invitations (stores offered in the app) + connections of the account
  bonus  --email <shoppix email>       "Account Linking Bonus" token transactions (stage-shoppix-i-db, ReasonCode 65)
  receipts --email <e> [--since <UTC>] purchases Nulink sent (RetailerLinkingReceiptLog) + the receipt each made
  transactions --email <e> [--since <UTC>] all token transactions of the account (stage-shoppix-i-db)
  invite --email <e>[,<e>] --stores "Marks & Spencer,Walmart,Uber Eats"
                                       offer stores to test accounts: INSERT INTO UserInvitations (only missing rows;
                                       store names as in `stores`; email may be unconfirmed (TemporaryEmail))
Only `invite` writes (user's request, 01/01/2027). Deleting a connection is done only by the user's own queries
(see Docs/Online/discovery.md).
"""
import argparse
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "Tools", "Passive"))
import passive_tool as pt  # noqa: E402  (cached az SQL token, AppUserId cache, DB connection)


def out(obj):
    print(json.dumps(obj, default=str))


def stores(cur):
    rows = cur.execute(
        "SELECT CAST(Id AS varchar(40)), VendorStoreId, StoreName, SignupBonus, ReceiptBonus, ConnectionType, "
        "IsConnectingAllowed, IsProcessingAllowed, IsInviteOnly, BackscrapeDataInDays FROM StoreInformation").fetchall()
    return {r[0]: {"id": r[0], "vendorId": r[1], "name": r[2], "signupBonus": r[3], "receiptBonus": r[4],
                   "connectionType": r[5], "connecting": bool(r[6]), "processing": bool(r[7]), "inviteOnly": bool(r[8]),
                   "backscrapeDays": r[9]} for r in rows}


def cmd_stores(env, a):
    out(list(stores(pt.rl(env)).values()))


def cmd_state(env, a):
    uid = pt.app_user_id(env, a.email)
    cur = pt.rl(env)
    st = stores(cur)
    inv = [st.get(r[0], {"id": r[0]}).get("name", r[0]) for r in cur.execute(
        "SELECT CAST(StoreInformationId AS varchar(40)) FROM UserInvitations WHERE AppUserId=?", uid).fetchall()]
    cons = [{"store": st.get(r[0], {}).get("name", r[0]), "vendorConnectionId": r[1], "status": r[2], "statusAt": r[3],
             "lastPurchase": r[4], "signupBonusReceived": bool(r[5]) if r[5] is not None else None, "created": r[6],
             "updated": r[7]}
            for r in cur.execute(
                "SELECT CAST(StoreInformationId AS varchar(40)), VendorStoreConnectionId, ConnectionStatus, "
                "CONVERT(varchar(33), ConnectionStatusDateTime, 127), CONVERT(varchar(33), LastPurchaseReceivedDateTime, 127), "
                "IsSignupBonusReceived, CONVERT(varchar(33), CreatedDateTime, 127), CONVERT(varchar(33), UpdatedDateTime, 127) "
                "FROM UserConnections WHERE AppUserId=? ORDER BY CreatedDateTime", uid).fetchall()]
    det = cur.execute("SELECT IsRegisteredForRetailerLinking, CONVERT(varchar(33), CreatedDateTime, 127) FROM AppUserDetails "
                      "WHERE AppUserId=?", uid).fetchone()
    out({"appUserId": uid, "invitations": inv, "connections": cons,
         "registeredForRetailerLinking": bool(det[0]) if det else None})


def cmd_bonus(env, a):
    # Token transactions "Account Linking Bonus" (ReasonCode 65) of the account (stage-shoppix-i-db).
    import pyodbc
    uid = pt.app_user_id(env, a.email)
    base = f"DRIVER={{{pt.ar.driver()}}};SERVER={env['STAGE_DB_SERVER']};DATABASE=stage-shoppix-i-db;Encrypt=yes"
    c = pyodbc.connect(f"{base};UID={env['INCENTIVE_DB_USER']};PWD={env['INCENTIVE_DB_PASSWORD']}", timeout=20)
    rows = c.cursor().execute(
        "SELECT Reason, Description, Value, NewBalance, CONVERT(varchar(33), [Date], 127) FROM [Transaction] "
        "WHERE UserId=? AND ReasonCode=65 ORDER BY [Date]", uid).fetchall()
    out([{"reason": r[0], "store": r[1], "value": r[2], "newBalance": r[3], "date": r[4]} for r in rows])


def cmd_receipts(env, a):
    # Purchases Nulink sent for the account (RetailerLinkingReceiptLog) with the receipt each made (stage-shoppix-r-db).
    uid = pt.app_user_id(env, a.email)
    since = (a.since or "2000-01-01T00:00:00").replace("Z", "")
    cur = pt.ar.connect(env, "stage-shoppix-r-db").cursor()
    rows = cur.execute(
        "SELECT l.InvoiceId, l.ShopName, l.ReasonId, CAST(l.ReceiptId AS varchar(40)), CONVERT(varchar(33), l.CreatedDateTime, 127), "
        "JSON_VALUE(l.RawPayload, '$.PurchaseDateTime'), JSON_VALUE(l.RawPayload, '$.TotalPaid'), r.ProcessingState, r.Points "
        "FROM RetailerLinkingReceiptLog l LEFT JOIN Receipt r ON r.Id=l.ReceiptId "
        "WHERE l.AppUserId=? AND l.CreatedDateTime>=? ORDER BY l.CreatedDateTime DESC", uid, since).fetchall()
    out([{"invoice": r[0], "shop": r[1], "reason": r[2], "receiptId": r[3], "created": r[4], "purchase": r[5], "total": r[6],
          "receiptState": r[7], "points": r[8]} for r in rows])


def cmd_transactions(env, a):
    # All token transactions of the account since --since (stage-shoppix-i-db), oldest first.
    import pyodbc
    uid = pt.app_user_id(env, a.email)
    since = (a.since or "2000-01-01T00:00:00").replace("Z", "")
    base = f"DRIVER={{{pt.ar.driver()}}};SERVER={env['STAGE_DB_SERVER']};DATABASE=stage-shoppix-i-db;Encrypt=yes"
    c = pyodbc.connect(f"{base};UID={env['INCENTIVE_DB_USER']};PWD={env['INCENTIVE_DB_PASSWORD']}", timeout=20)
    rows = c.cursor().execute(
        "SELECT ReasonCode, Reason, Description, Value, NewBalance, CONVERT(varchar(33), [Date], 127) FROM [Transaction] "
        "WHERE UserId=? AND [Date]>=? ORDER BY [Date]", uid, since).fetchall()
    out([{"code": r[0], "reason": r[1], "description": r[2], "value": r[3], "newBalance": r[4], "date": r[5]} for r in rows])


def cmd_invite(env, a):
    # Offer stores (Online > Link your account) to our test accounts; existing rows are left as they are.
    cur = pt.rl(env)
    by_name = {s["name"].lower(): s for s in stores(cur).values()}
    wanted = [n.strip() for n in a.stores.split(",") if n.strip()]
    missing = [n for n in wanted if n.lower() not in by_name]
    if missing:
        raise SystemExit(f"Unknown store(s) {missing}; names: {sorted(s['name'] for s in by_name.values())}")
    profile = pt.ar.connect(env, "stage-shoppix-p-db", aad=False).cursor()
    # Check every email first, so a wrong one stops the run before anything is written.
    users = []
    for email in [e.strip() for e in a.email.split(",") if e.strip()]:
        pt.ar.check_test_account(email)
        row = profile.execute("SELECT CAST(Id AS varchar(40)) FROM dbo.AppUser WHERE Email=? OR TemporaryEmail=?",
                              email, email).fetchone()
        if not row:
            raise SystemExit(f"No AppUser {email}: nothing inserted")
        users.append((email, row[0]))
    added = {email: [] for email, _ in users}
    try:
        for email, uid in users:
            for n in wanted:
                sid = by_name[n.lower()]["id"]
                if cur.execute("SELECT 1 FROM UserInvitations WHERE AppUserId=? AND StoreInformationId=?",
                               uid, sid).fetchone():
                    continue
                cur.execute("INSERT INTO UserInvitations (AppUserId, StoreInformationId) VALUES (?, ?)", uid, sid)
                added[email].append(by_name[n.lower()]["name"])
        cur.connection.commit()
    except Exception:
        cur.connection.rollback()
        raise
    names = stores(cur)
    result = {}
    for email, uid in users:
        now = [names.get(r[0], {}).get("name", r[0]) for r in cur.execute(
            "SELECT CAST(StoreInformationId AS varchar(40)) FROM UserInvitations WHERE AppUserId=?", uid).fetchall()]
        result[email] = {"appUserId": uid, "added": added[email], "invitations": now}
    out(result)


def main():
    p = argparse.ArgumentParser()
    sub = p.add_subparsers(dest="cmd", required=True)
    sub.add_parser("stores")
    inv = sub.add_parser("invite")
    inv.add_argument("--email", required=True)
    inv.add_argument("--stores", required=True)
    for name in ("state", "bonus", "receipts", "transactions"):
        s = sub.add_parser(name)
        s.add_argument("--email", required=True)
        s.add_argument("--since", default="")
    a = p.parse_args()
    env = pt.ar.read_env()
    {"stores": cmd_stores, "state": cmd_state, "bonus": cmd_bonus, "receipts": cmd_receipts,
     "transactions": cmd_transactions, "invite": cmd_invite}[a.cmd](env, a)


if __name__ == "__main__":
    main()
