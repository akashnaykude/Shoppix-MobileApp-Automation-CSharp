"""Gives scratchcards to a stage test account in about a second (no phone, no survey).

Inserts unrevealed cards into stage-shoppix-i-db dbo.ScratchCard (Source 0 = a normal card, like a survey's), approved
by the user on 30/12/2026 for our test accounts only. The app shows them at the next Home / Scratchcards load and
reveals them with its normal PUT, which pays the card's prize.

  python Tools/Rewards/give_scratchcards.py --email akash.naykude@wp.numerator.com --count 5
  python Tools/Rewards/give_scratchcards.py --appid F5728A97-... --count 3 --prize 100
  python Tools/Rewards/give_scratchcards.py --email wc@test.com --list

--prize random (default) picks like the backend: the active prizes' PersentageAvailable (10 tokens 34 %, 20 tokens
13 %, 50 tokens 6 %, 100 tokens 2 %), the rest "Boooooooooo!" (no tokens). Or a fixed one: 10, 20, 50, 100, 2000,
10000, boo. Needs the office network / VPN (SQL firewall); keys from .env (INCENTIVE_DB_*, PROFILE_DB_*).
"""
import argparse
import os
import random
import re
import sys
import time

import pyodbc

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
# Only our own test accounts (user, 30/12/2026): never anyone else's.
TEST_ACCOUNT = re.compile(r"(@test\.com$|^akashshoppix(\+[^@]+)?@gmail\.com$|^akash\.naykude@wp\.numerator\.com$)", re.I)


def load_env():
    env = {}
    with open(os.path.join(ROOT, ".env"), encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if line and not line.startswith("#") and "=" in line:
                k, v = line.split("=", 1)
                env[k.strip()] = v.strip().strip('"').strip("'")
    return env


def connect(env, db, user, password):
    driver = [d for d in pyodbc.drivers() if "ODBC Driver" in d][-1]
    for attempt in (1, 2, 3):
        try:
            return pyodbc.connect(f"DRIVER={{{driver}}};SERVER={env['STAGE_DB_SERVER']};DATABASE={db};Encrypt=yes;"
                                  f"UID={env[user]};PWD={env[password]}", timeout=20)
        except pyodbc.Error as ex:
            if "not allowed to access the server" in str(ex) or attempt == 3:
                hint = " (not on office network/VPN?)" if "not allowed to access the server" in str(ex) else ""
                sys.exit(f"Cannot open {db}{hint}: {str(ex)[:300]}")
            time.sleep(2)  # a login timeout now and then (seen 30/12/2026) passes on the next try


def resolve_user(env, email, appid):
    p = connect(env, "stage-shoppix-p-db", "PROFILE_DB_USER", "PROFILE_DB_PASSWORD")
    if email:
        rows = p.execute("SELECT CAST(Id AS varchar(36)), Email FROM dbo.AppUser WHERE Email = ?", email).fetchall()
    else:
        rows = p.execute("SELECT CAST(Id AS varchar(36)), Email FROM dbo.AppUser WHERE Id = ?", appid).fetchall()
    if len(rows) != 1:
        sys.exit(f"Account not found (or not unique) in the Profile DB: {email or appid}")
    uid, mail = rows[0]
    if not TEST_ACCOUNT.search(mail or ""):
        sys.exit(f"{mail} is not one of our test accounts: refused.")
    return uid, mail


def prizes(i):
    rows = i.execute("SELECT CAST(Id AS varchar(36)), Description, PersentageAvailable, TokenValue, Winner "
                     "FROM dbo.Prize WHERE Active = 1").fetchall()
    boo = next(r for r in rows if not r[4])
    weighted = [(r, r[2]) for r in rows if r[4] and r[2]]
    weighted.append((boo, max(0, 100 - sum(w for _, w in weighted))))
    fixed = {str(r[3]): r for r in rows if r[4] and r[3]}
    fixed["boo"] = boo
    return weighted, fixed


def pick(prize, weighted, fixed):
    if prize == "random":
        return random.choices([r for r, _ in weighted], weights=[w for _, w in weighted])[0]
    if prize not in fixed:
        sys.exit(f"Unknown prize {prize}: use random, {', '.join(sorted(fixed, key=lambda k: (k == 'boo', len(k), k)))}")
    return fixed[prize]


def unrevealed(i, uid):
    return i.execute("SELECT CAST(s.Id AS varchar(36)), p.Description, CONVERT(varchar(19), s.IssueDate, 120), s.Source "
                     "FROM dbo.ScratchCard s LEFT JOIN dbo.Prize p ON p.Id = s.PrizeId "
                     "WHERE s.UserId = ? AND s.RevealedDate IS NULL ORDER BY s.IssueDate DESC", uid).fetchall()


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    who = ap.add_mutually_exclusive_group(required=True)
    who.add_argument("--email")
    who.add_argument("--appid")
    ap.add_argument("--count", type=int, default=1, help="1-50 (default 1)")
    ap.add_argument("--prize", default="random", help="random (default), 10, 20, 50, 100, 2000, 10000 or boo")
    ap.add_argument("--list", action="store_true", help="only list the account's unrevealed cards")
    ap.add_argument("--dry-run", action="store_true", help="show the cards it would add, add nothing")
    a = ap.parse_args()
    if not 1 <= a.count <= 50:
        sys.exit("--count must be 1-50")

    t0 = time.time()
    env = load_env()
    uid, mail = resolve_user(env, a.email, a.appid)
    i = connect(env, "stage-shoppix-i-db", "INCENTIVE_DB_USER", "INCENTIVE_DB_PASSWORD")
    before = unrevealed(i, uid)
    if a.list:
        print(f"{mail} ({uid}): {len(before)} unrevealed scratchcards")
        for r in before:
            print(f"  {r[2]}  source {r[3]}  {r[1]}  {r[0]}")
        return

    weighted, fixed = prizes(i)
    chosen = [pick(a.prize.lower(), weighted, fixed) for _ in range(a.count)]
    for p in chosen:
        print(f"  card: {p[1]}")
    if a.dry_run:
        print(f"Dry run: nothing added ({mail}, {uid}).")
        return

    cur = i.cursor()
    cur.executemany("INSERT INTO dbo.ScratchCard (Id, UserId, PrizeId, IssueDate, Source, UpdatedDateTime) "
                    "VALUES (NEWID(), ?, ?, SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET())",
                    [(uid, p[0]) for p in chosen])
    i.commit()
    after = unrevealed(i, uid)
    print(f"Added {len(after) - len(before)} scratchcards to {mail} ({uid}): unrevealed {len(before)} -> {len(after)} "
          f"in {time.time() - t0:.1f} s. The app shows them after a Home refresh.")


if __name__ == "__main__":
    main()
