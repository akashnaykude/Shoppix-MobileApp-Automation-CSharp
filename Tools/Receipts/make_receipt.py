"""Receipt (invoice) generator for Shoppix receipt-upload tests, built on invoice-generator.com.

Fills the web editor through its prefilled ?data= link, uploads the store logo, downloads the PDF and
checks it. Balance Due is always 0 (Amount Paid = Total); no tax, discount or shipping.

Every file is its own invoice: a PDF and a JPG are never the same invoice. --format both (default) makes two
different invoices per store, one kept as PDF and one as JPG. An index (<out>/receipts_index.json) keeps every
receipt still on disk, so a new receipt never repeats a number, or a store's items+quantities, or a store's
date+amount.

Usage:
  python Tools/Receipts/make_receipt.py --store tesco                 (1 PDF + 1 JPG, different invoices)
  python Tools/Receipts/make_receipt.py --store all --days-ago 0      (every store, dated today)
  python Tools/Receipts/make_receipt.py --store amazon --format pdf --number Amazon-2026-627 \
      --date "Dec 16, 2026" --item "Colgate oral care:1:15"
  python Tools/Receipts/make_receipt.py --list

Options: --format both|pdf|jpg, --days-ago N (0-6), --date, --number, --item "name:qty:price" (repeatable),
--out <dir>, --seed N, --headed. --number/--item need --format pdf or jpg (one invoice).
Output: <out>/<today yyyy-MM-dd>/<number>.pdf or .jpg (default <repo parent>/Receipts) and one JSON line per
receipt on stdout. Day folders older than 6 days are deleted at the start of each run.
Needs: pip install playwright pymupdf; python -m playwright install chromium
"""
import argparse
import datetime as dt
import json
import random
import shutil
import sys
import urllib.parse
from decimal import Decimal
from pathlib import Path

import pymupdf
from playwright.sync_api import TimeoutError as PlaywrightTimeout
from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / "Data" / "Receipts"
# Next to the repo (e.g. C:\Users\<you>\source\Receipts), one sub-folder per day.
RECEIPTS_ROOT = ROOT.parent / "Receipts"
INDEX_NAME = "receipts_index.json"
EDITOR = "https://invoice-generator.com/invoice-generator?data={}#/new"
MAX_DAYS_AGO = 6
MAX_TRIES = 500


def fmt_date(d):
    return d.strftime("%b ") + str(d.day) + d.strftime(", %Y")


def parse_date(text):
    return dt.datetime.strptime(text.strip(), "%b %d, %Y").date()


def parse_item(text):
    name, qty, price = text.rsplit(":", 2)
    return {"name": name.strip(), "quantity": int(qty), "unit_cost": Decimal(price)}


class Index:
    """Receipts still on disk; used to keep every new receipt unique."""

    def __init__(self, root):
        self.path = root / INDEX_NAME
        entries = json.loads(self.path.read_text(encoding="utf-8")) if self.path.exists() else []
        self.entries = [e for e in entries if (root / e["day"] / e["file"]).exists()]

    @staticmethod
    def items_key(items):
        return sorted([i["name"], i["quantity"], f"{Decimal(str(i['unit_cost'])):.2f}"] for i in items)

    def clash(self, store, number, date, total, items):
        key = self.items_key(items)
        for e in self.entries:
            if e["number"] == number:
                return f"number {number} already used"
            if e["store"] == store and e["date"] == date and e["total"] == total:
                return f"{store} already has a {date} receipt of £{total}"
            if e["store"] == store and self.items_key(e["items"]) == key:
                return f"{store} already has a receipt with the same items and quantities"
        return None

    def add(self, entry):
        self.entries.append(entry)
        self.path.write_text(json.dumps(self.entries, indent=1, ensure_ascii=False), encoding="utf-8")


def build(cfg, key, args, rng, index):
    store = cfg["stores"][key]
    today = dt.date.today()
    for _ in range(MAX_TRIES):
        date = parse_date(args.date) if args.date else today - dt.timedelta(
            days=args.days_ago if args.days_ago is not None else rng.randint(0, MAX_DAYS_AGO))
        if not 0 <= (today - date).days <= MAX_DAYS_AGO:
            sys.exit(f"Date {fmt_date(date)} must be today or up to {MAX_DAYS_AGO} days before.")
        if args.item:
            items = [parse_item(i) for i in args.item]
        else:
            count = rng.randint(1, min(3, len(store["items"])))
            items = [{"name": n, "quantity": rng.randint(1, 3), "unit_cost": Decimal(str(p))}
                     for n, p in rng.sample(store["items"], count)]
        total = f"{sum(i['quantity'] * i['unit_cost'] for i in items):,.2f}"
        number = args.number or f"{store['prefix']}-{date.year}-{rng.randint(100, 999)}"
        problem = index.clash(key, number, fmt_date(date), total, items)
        if not problem:
            break
        if args.number or args.item:
            sys.exit(f"Not unique: {problem}.")
    else:
        sys.exit(f"No unique receipt left for {key} after {MAX_TRIES} tries; add items to stores.json.")

    sender = "\n".join([store["name"], store["address"], f"Email: {store['email']}", f"Website: {store['website']}"])
    return {
        "store": key,
        "logo": str(DATA / "Logos" / store["logo"]),
        "number": number,
        "date": fmt_date(date),
        "total": total,
        "doc": {
            "from": sender,
            "to": cfg["bill_to"],
            "number": number,
            "purchase_order": number,
            "payment_terms": cfg["payment_terms"],
            "date": fmt_date(date),
            "due_date": fmt_date(date),
            "currency": cfg["currency"],
            "fields": {"tax": False, "discounts": False, "shipping": False},
            "items": [{"name": i["name"], "quantity": i["quantity"], "unit_cost": float(i["unit_cost"])}
                      for i in items],
            "amount_paid": float(total.replace(",", "")),
        },
    }


def value_right_of(sheet, label):
    hits = sheet.search_for(label)
    if not hits:
        return None
    h = hits[-1]
    return sheet.get_text(clip=pymupdf.Rect(h.x1, h.y0 - 2, sheet.rect.width, h.y1 + 2)).strip()


def generate(page, r, out, fmt):
    url = EDITOR.format(urllib.parse.quote(json.dumps(r["doc"])))
    try:
        page.goto(url, wait_until="networkidle")
    except PlaywrightTimeout:
        # The site sometimes keeps a request open (ASDA, 19/12/2026): the editor is usable once the page has loaded.
        page.goto(url, wait_until="load", timeout=60000)
    # The ?data= prefill ignores "number"; type it into the "#" field.
    number = page.locator("xpath=//span[normalize-space()='#']/following-sibling::input").first
    number.fill(r["number"])
    number.press("Tab")
    page.set_input_files("input[type=file]", r["logo"])
    page.wait_for_selector("img[src^='data:image']", state="visible", timeout=15000)
    with page.expect_download(timeout=60000) as dl:
        page.get_by_role("button", name="Download").click()
    pdf = out / f"{r['number']}.pdf"
    dl.value.save_as(pdf)

    with pymupdf.open(pdf) as doc:
        sheet = doc[0]
        values = {label: value_right_of(sheet, label) for label in ("Total:", "Amount Paid:", "Balance Due:", "Tax")}
        text = sheet.get_text()
        if fmt == "jpg":
            sheet.get_pixmap(dpi=150).save(str(pdf.with_suffix(".jpg")), jpg_quality=90)
    expected = {"Total:": f"£{r['total']}", "Amount Paid:": f"£{r['total']}", "Balance Due:": "£0.00", "Tax": None}
    if values != expected or r["number"] not in text:
        pdf.unlink()
        pdf.with_suffix(".jpg").unlink(missing_ok=True)
        raise RuntimeError(f"PDF check failed for {pdf.name}: got {values}, expected {expected}")
    if fmt == "jpg":
        pdf.unlink()
    return pdf.with_suffix("." + fmt)


def remove_old_folders(root):
    """Deletes <root>/<yyyy-MM-dd> folders older than MAX_DAYS_AGO days; other content is left alone."""
    if not root.is_dir():
        return []
    oldest = dt.date.today() - dt.timedelta(days=MAX_DAYS_AGO)
    removed = []
    for d in root.iterdir():
        try:
            day = dt.date.fromisoformat(d.name)
        except ValueError:
            continue
        if d.is_dir() and day < oldest:
            shutil.rmtree(d)
            removed.append(d.name)
    return removed


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--store", help="store key (see --list) or 'all'")
    ap.add_argument("--list", action="store_true", help="list store keys")
    ap.add_argument("--format", choices=["both", "pdf", "jpg"], default="both",
                    help="both = two different invoices per store, one PDF and one JPG")
    ap.add_argument("--number", help="invoice and PO number (default <Prefix>-<year>-<3 digits>)")
    ap.add_argument("--date", help='e.g. "Dec 16, 2026" (today or up to 6 days before)')
    ap.add_argument("--days-ago", type=int, help="0-6; default random")
    ap.add_argument("--item", action="append", help='"name:qty:price", repeatable; default 1-3 store items')
    ap.add_argument("--out", default=str(RECEIPTS_ROOT),
                    help="root folder; receipts go to <out>/<yyyy-MM-dd of today>/ (default %(default)s)")
    ap.add_argument("--seed", type=int)
    ap.add_argument("--headed", action="store_true")
    args = ap.parse_args()

    cfg = json.loads((DATA / "stores.json").read_text(encoding="utf-8"))
    if args.list or not args.store:
        print("\n".join(f"{k:15} {v['name']}" for k, v in cfg["stores"].items()))
        return
    keys = list(cfg["stores"]) if args.store == "all" else [args.store.lower()]
    unknown = [k for k in keys if k not in cfg["stores"]]
    if unknown:
        sys.exit(f"Unknown store {unknown}; use --list.")
    formats = ["pdf", "jpg"] if args.format == "both" else [args.format]
    if (args.number or args.item) and (len(keys) > 1 or len(formats) > 1):
        sys.exit("--number / --item make one invoice: use one store and --format pdf or jpg.")

    rng = random.Random(args.seed)
    root = Path(args.out)
    removed = remove_old_folders(root)
    if removed:
        print(f"Removed old receipt folders: {', '.join(removed)}", file=sys.stderr)
    out = root / dt.date.today().isoformat()
    out.mkdir(parents=True, exist_ok=True)
    index = Index(root)
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=not args.headed)
        page = browser.new_context(accept_downloads=True, viewport={"width": 1400, "height": 1000}).new_page()
        for k in keys:
            for fmt in formats:
                r = build(cfg, k, args, rng, index)
                path = generate(page, r, out, fmt)
                entry = {"day": out.name, "file": path.name, "store": k, "number": r["number"], "date": r["date"],
                         "total": r["total"], "items": r["doc"]["items"]}
                index.add(entry)
                print(json.dumps({**entry, "path": str(path)}, ensure_ascii=False), flush=True)
        browser.close()


if __name__ == "__main__":
    main()
