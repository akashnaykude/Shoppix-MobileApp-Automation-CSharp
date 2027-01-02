"""StatSig Automation: put our test accounts into the Shoppix Statsig feature gates and check the result.

Targets (Statsig console project "Shoppix", company 6MpCWg2DJFpocK8156XDBd):
  inbox   gate Inbox_Connection: rule "inbox" = App Version >= 13.0.0 AND User ID any of [...] -> ids go into that list
  weekly  experiment Scratchcards_Weekly_Challenge (parameter isWeeklyChallengeEnabled): ID overrides, group Test,
          environment staging (the app's Weekly challenge card; the gate Weely_Challenge is not read by the app)

Commands:
  add   --email a@x.com,b@y.com | --appid <id>,<id>  [--gate inbox,weekly] [--headed]
        logs in to the console (STATSIG_EMAIL / STATSIG_PASSWORD in .env, session kept in
        artifacts\\state\\statsig_auth.json), adds only the ids that are missing and saves. It never removes or
        changes anything else: before Save it checks that every old id is still there, otherwise it discards.
  check --email ... | --appid ...  [--app-version 14.0.0]
        what the app gets from Statsig for these users (client SDK /v1/initialize, STATSIG_CLIENT_KEY in .env).

Emails are looked up in stage-shoppix-p-db (Email or TemporaryEmail, so unconfirmed accounts work too) and must be
our test accounts.
"""
import argparse
import base64
import hashlib
import json
import os
import re
import sys
import time
import urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "Tools", "Receipts"))
import approve_receipt as ar  # noqa: E402  (.env reader, stage DB connection, test account pattern)

COMPANY = "6MpCWg2DJFpocK8156XDBd"
CONSOLE = f"https://console.statsig.com/{COMPANY}/gates/"
EXPERIMENTS = f"https://console.statsig.com/{COMPANY}/experiments/"
AUTH_FILE = os.path.join(ROOT, "artifacts", "state", "statsig_auth.json")
GATES = {
    "inbox": {"name": "Inbox_Connection", "kind": "rule", "rule": "inbox"},
    "weekly": {"name": "Scratchcards_Weekly_Challenge", "kind": "experiment", "group": "Test", "env": "staging",
               "param": "isWeeklyChallengeEnabled"},
}
UUID = re.compile(r"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")


def log(msg):
    print(f"[{time.strftime('%H:%M:%S')}] {msg}", flush=True)


def resolve_users(env, a):
    users = []
    for appid in filter(None, (x.strip() for x in (a.appid or "").split(","))):
        if not UUID.fullmatch(appid):
            sys.exit(f"Not an AppUserId: {appid}")
        users.append((appid, appid))
    emails = [x.strip() for x in (a.email or "").split(",") if x.strip()]
    if emails:
        cur = ar.connect(env, "stage-shoppix-p-db", aad=False).cursor()
        for email in emails:
            if not ar.TEST_ACCOUNT.search(email):
                sys.exit(f"{email} is not one of our test accounts: refused.")
            row = cur.execute("SELECT CAST(Id AS varchar(40)) FROM dbo.AppUser WHERE Email=? OR TemporaryEmail=?",
                              email, email).fetchone()
            if not row:
                sys.exit(f"No AppUser {email}")
            users.append((email, row[0]))
    if not users:
        sys.exit("Give --email or --appid.")
    return users


def evaluate(env, appid, app_version):
    """Values the stage app gets for this user (environment staging; names are SHA-256 hashed in the response)."""
    user = {"userID": appid, "appVersion": app_version, "statsigEnvironment": {"tier": "staging"}}
    req = urllib.request.Request("https://featuregates.org/v1/initialize", json.dumps({"user": user}).encode(),
                                 {"STATSIG-API-KEY": env["STATSIG_CLIENT_KEY"], "Content-Type": "application/json"})
    data = json.load(urllib.request.urlopen(req, timeout=30))
    out = {}
    for g in GATES.values():
        key = base64.b64encode(hashlib.sha256(g["name"].encode()).digest()).decode()
        if g["kind"] == "experiment":
            v = data.get("dynamic_configs", {}).get(key) or {}
            out[g["name"]] = {"value": (v.get("value") or {}).get(g["param"]), "rule": v.get("group_name")}
        else:
            v = data.get("feature_gates", {}).get(key) or {}
            out[g["name"]] = {"value": v.get("value"), "rule": v.get("rule_id")}
    return out


def cmd_check(env, a):
    result = {}
    for label, appid in resolve_users(env, a):
        result[label] = {"appUserId": appid, **evaluate(env, appid, a.app_version)}
    print(json.dumps(result, indent=1))


# ---- console (UI) ----

def ids_in(text):
    return {m.lower(): m for m in UUID.findall(text or "")}


def login(page, env):
    page.goto(CONSOLE, wait_until="domcontentloaded")
    page.wait_for_timeout(3000)
    if "/login" not in page.url:
        return
    log("Logging in to the Statsig console...")
    page.get_by_placeholder("Enter your email address").fill(env["STATSIG_EMAIL"])
    page.get_by_placeholder("Optional for SSO").fill(env["STATSIG_PASSWORD"])
    page.get_by_placeholder("Optional for SSO").press("Enter")
    page.wait_for_url(re.compile(r".*/gates.*"), timeout=60000)


def close_cookie_banner(page):
    for frame in page.frames:
        try:
            btn = frame.get_by_role("button", name="I Do Not Accept Cookies")
            if btn.count() and btn.first.is_visible():
                btn.first.click(timeout=3000)
        except Exception:
            pass


def wait_alert(page, text, timeout=20000):
    page.get_by_role("alert").filter(has_text=text).first.wait_for(timeout=timeout)


def add_to_rule(page, gate, ids):
    page.goto(CONSOLE + gate["name"], wait_until="domcontentloaded")
    table = page.get_by_role("table", name=f"Rule: {gate['rule']}")
    table.wait_for(timeout=60000)
    close_cookie_banner(page)
    page.mouse.move(5, 5)
    trigger = table.locator("button[aria-haspopup=listbox]").filter(has_text=UUID).first
    trigger.focus()
    page.keyboard.press("Enter")
    box = page.get_by_placeholder("Add or search user IDs")
    box.wait_for(timeout=15000)

    def listed():
        pops = page.locator(".MuiPopper-root, .MuiPopover-root").filter(has_text="Added User IDs")
        return ids_in(pops.first.inner_text()) if pops.count() else {}

    before = listed()
    if not before:
        raise RuntimeError("Could not read the rule's User ID list")
    new = [i for i in ids if i.lower() not in before]
    log(f"{gate['name']}: {len(before)} ids in rule '{gate['rule']}', {len(new)} to add")
    if not new:
        page.keyboard.press("Escape")
        return []
    for i in new:
        box.fill(i)
        page.wait_for_timeout(300)
        page.keyboard.press("Enter")
        page.wait_for_timeout(500)
    after = listed()
    page.keyboard.press("Escape")
    page.mouse.click(5, 300)
    expected = set(before) | {i.lower() for i in new}
    if set(after) != expected:
        page.get_by_role("button", name="Discard Changes").click()
        raise RuntimeError(f"List check failed (expected {len(expected)}, got {len(after)}): discarded, nothing saved")
    page.get_by_role("button", name="Save", exact=True).click()
    wait_alert(page, "Rules saved successfully")
    log(f"{gate['name']}: saved, rule now has {len(after)} ids")
    return new


def has_override(page, dialog, appid, group, env_name):
    """The override table is virtualised, so each id is looked up with the (case-sensitive) Search box."""
    search = dialog.get_by_role("textbox", name="Search")
    found = False
    for text in {appid.upper(), appid.lower()}:
        search.fill(text)
        page.wait_for_timeout(800)
        for row in dialog.locator("tr").all_inner_texts():
            cells = [c.strip() for c in re.split(r"[\t\n]+", row) if c.strip()]
            if appid.lower() in ids_in(row) and group in cells and env_name in cells:
                found = True
    search.fill("")
    page.wait_for_timeout(300)
    return found


def add_overrides(page, gate, ids):
    """Experiment ID overrides: the ids go in with group gate['group'] and environment gate['env']."""
    page.goto(EXPERIMENTS + gate["name"] + "/setup", wait_until="domcontentloaded")
    btn = page.get_by_role("button", name=re.compile("Manage Overrides"))
    btn.wait_for(timeout=60000)
    close_cookie_banner(page)
    count_before = btn.inner_text()
    btn.click()
    dialog = page.get_by_role("dialog").filter(has_text="Manage Overrides")
    dialog.get_by_role("button", name="Add IDs").wait_for(timeout=15000)
    page.wait_for_timeout(2000)
    before = [i for i in ids if has_override(page, dialog, i, gate["group"], gate["env"])]
    new = [i for i in ids if i not in before]
    log(f"{gate['name']} ({count_before}): {len(new)} to add (group {gate['group']}, {gate['env']})")
    if not new:
        dialog.get_by_role("button", name="Cancel").click()
        return []
    # Form defaults: Control / User ID / All Environments -> choose the group and the environment.
    dialog.get_by_role("button", name="Control", exact=True).first.click()
    page.get_by_role("option", name=gate["group"], exact=True).click()
    dialog.get_by_role("button", name="All Environments", exact=True).first.click()
    page.get_by_role("option", name=gate["env"], exact=True).click()
    page.wait_for_timeout(400)
    for label in (gate["group"], "User ID", gate["env"]):
        if not dialog.get_by_role("button", name=label, exact=True).count():
            raise RuntimeError(f"Override form is not '{label}': nothing saved")
    dialog.get_by_role("button", name="Add IDs").click()
    box = page.get_by_role("combobox", name="Add or search IDs")
    for i in new:
        box.fill(i)
        page.keyboard.press("Enter")
        page.wait_for_timeout(400)
    page.keyboard.press("Escape")
    page.wait_for_timeout(400)
    dialog.get_by_role("button", name="Add", exact=True).click()
    page.wait_for_timeout(1000)
    if not all(has_override(page, dialog, i, gate["group"], gate["env"]) for i in new):
        dialog.get_by_role("button", name="Cancel").click()
        raise RuntimeError("Override check failed: cancelled, nothing saved")
    # The table is virtualised, so the old overrides are checked in the save request itself: it must hold exactly the
    # old count + our new ids (the group / environment were checked in the table above). Otherwise it is aborted.
    n_before = int((re.search(r"\((\d+)\)", count_before) or [0, 0])[1])
    verdict = {}

    def guard(route):
        body = route.request.post_data or ""
        if "id_overrides" not in body or "Mutation" not in body:
            return route.continue_()
        groups = json.loads(body).get("variables", {}).get("id_overrides", [])
        total = sum(len(g.get("ids", [])) for g in groups)
        placed = {i.lower() for g in groups for i in g.get("ids", [])}
        ok = total == n_before + len(new) and all(i.lower() in placed for i in new)
        verdict.update(ok=ok, total=total)
        return route.continue_() if ok else route.abort()

    page.route("**/api/graphql**", guard)
    try:
        dialog.get_by_role("button", name="Save").click()
        page.wait_for_timeout(3000)
    finally:
        page.unroute("**/api/graphql**", guard)
    if not verdict.get("ok"):
        raise RuntimeError(f"Save request not sent ({verdict or 'no request seen'}; expected {n_before + len(new)} "
                           f"overrides): nothing saved, check the console")
    wait_alert(page, "Experiment overrides updated")
    page.wait_for_timeout(1000)
    count_after = page.get_by_role("button", name=re.compile("Manage Overrides")).inner_text()
    log(f"{gate['name']}: saved ({count_before} -> {count_after})")
    return new


def cmd_add(env, a):
    from playwright.sync_api import sync_playwright
    users = resolve_users(env, a)
    ids = [u[1] for u in users]
    gates = [GATES[g.strip()] for g in a.gate.split(",")]
    t0 = time.time()
    done = {}
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome", headless=not a.headed)
        ctx = browser.new_context(storage_state=AUTH_FILE if os.path.exists(AUTH_FILE) else None,
                                  viewport={"width": 1600, "height": 1000})
        page = ctx.new_page()
        try:
            login(page, env)
            ctx.storage_state(path=AUTH_FILE)
            for g in gates:
                added = add_to_rule(page, g, ids) if g["kind"] == "rule" else add_overrides(page, g, ids)
                done[g["name"]] = added
        except Exception:
            os.makedirs(os.path.join(ROOT, "artifacts", "screenshots"), exist_ok=True)
            shot = os.path.join(ROOT, "artifacts", "screenshots", f"statsig_fail_{time.strftime('%H%M%S')}.png")
            page.screenshot(path=shot)
            log(f"Failed; screenshot {shot}")
            raise
        finally:
            browser.close()
    time.sleep(2)
    for label, appid in users:
        ev = evaluate(env, appid, a.app_version)
        log(f"{label} ({appid}): " + ", ".join(f"{k}={v['value']} ({v['rule']})" for k, v in ev.items()))
    log("Added: " + json.dumps(done) + f"  ({time.time() - t0:.0f} s)")


def main():
    p = argparse.ArgumentParser()
    sub = p.add_subparsers(dest="cmd", required=True)
    for name in ("add", "check"):
        s = sub.add_parser(name)
        s.add_argument("--email", default="")
        s.add_argument("--appid", default="")
        s.add_argument("--app-version", default="14.0.0")
        if name == "add":
            s.add_argument("--gate", default="inbox,weekly", help="inbox, weekly or both (comma-separated)")
            s.add_argument("--headed", action="store_true")
    a = p.parse_args()
    env = ar.read_env()
    {"add": cmd_add, "check": cmd_check}[a.cmd](env, a)


if __name__ == "__main__":
    main()
