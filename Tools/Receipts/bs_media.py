"""BrowserStack media for a Receipts run: new unique receipt images, uploaded to BrowserStack.

Usage: python Tools/Receipts/bs_media.py
Makes 2 new JPG receipts with make_receipt.py (each a unique invoice, today's date): one for the gallery (uploaded to the
device's gallery / camera roll at session start, capability browserstack.uploadMedia) and one for the camera (camera image
injection: the scanner photographs it). Both are marked used (artifacts/state/receipts_used.json) and printed as one JSON
line: {"gallery": {"path", "media"}, "camera": {"path", "media"}}. Tools/BrowserStack/run_bs.ps1 calls it for Receipts runs.
"""
import json
import os
import random
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
USED = os.path.join(ROOT, "artifacts", "state", "receipts_used.json")
# Stores whose receipts were approved on stage (discovery 17/12/2026), as in Src/Support/ReceiptFiles.cs.
STORES = ["tesco", "asda", "sainsburys", "lidl", "aldi", "morrisons", "iceland", "kfc", "ikea"]


def env():
    values = {}
    with open(os.path.join(ROOT, ".env"), encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if line and not line.startswith("#") and "=" in line:
                k, v = line.split("=", 1)
                values[k.strip()] = v.strip().strip('"').strip("'")
    return values


def make(store):
    out = subprocess.run([sys.executable, os.path.join(ROOT, "Tools", "Receipts", "make_receipt.py"), "--store", store,
                          "--format", "jpg", "--days-ago", "0"], capture_output=True, text=True, encoding="utf-8",
                         timeout=240, cwd=ROOT)
    line = next((l for l in reversed(out.stdout.splitlines()) if l.strip().startswith("{")), None)
    if out.returncode != 0 or not line:
        raise SystemExit(f"make_receipt.py --store {store} failed: {out.stderr.strip()[-400:]}")
    return json.loads(line)["path"]


def upload(path, user, key):
    out = subprocess.run(["curl", "-s", "-u", f"{user}:{key}", "-X", "POST",
                          "https://api-cloud.browserstack.com/app-automate/upload-media",
                          "-F", f"file=@{path}", "-F", f"custom_id=ShoppixReceipt"],
                         capture_output=True, text=True, timeout=180)
    try:
        return json.loads(out.stdout)["media_url"]
    except (ValueError, KeyError):
        raise SystemExit(f"BrowserStack media upload of {path} failed: {out.stdout[:300]} {out.stderr[:300]}")


def mark_used(paths):
    used = set()
    if os.path.exists(USED):
        with open(USED, encoding="utf-8") as f:
            used = set(json.load(f))
    used.update(os.path.basename(p) for p in paths)
    os.makedirs(os.path.dirname(USED), exist_ok=True)
    with open(USED, "w", encoding="utf-8") as f:
        json.dump(sorted(used), f)


def main():
    e = env()
    user, key = e["BROWSERSTACK_USERNAME"], e["BROWSERSTACK_ACCESS_KEY"]
    stores = random.sample(STORES, 2)
    result = {}
    for kind, store in zip(("gallery", "camera"), stores):
        path = make(store)
        result[kind] = {"path": path, "media": upload(path, user, key)}
    mark_used([r["path"] for r in result.values()])
    print(json.dumps(result), flush=True)


if __name__ == "__main__":
    main()
