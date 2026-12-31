"""Sends receipt files to a Shoppix active submission address (Email forward / "Forward eReceipt").

The mail goes from GMAIL_ADDRESS (.env, with GMAIL_APP_PASSWORD) over Gmail SMTP. Every account has its own address,
shown on the Online tab (e.g. winter-rain@staging.shoppix.me). Shoppix accepts PDF receipts this way.

Usage:
  python Tools/Receipts/send_receipt_email.py --to winter-rain@staging.shoppix.me --file <path>.pdf [--file ...]
  python Tools/Receipts/send_receipt_email.py --to <address> --file a.pdf --subject "Your Tesco receipt" [--from-alias tag]
--from-alias tag sends from GMAIL_ADDRESS with "+tag" (e.g. akashshoppix+tag@gmail.com), the same mailbox.
Each --file is one mail (one receipt per mail) unless --one-mail is given. Prints one JSON line per mail.
"""
import argparse
import json
import mimetypes
import smtplib
import time
from email.message import EmailMessage
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def load_env():
    env = {}
    for line in (ROOT / ".env").read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if line and not line.startswith("#") and "=" in line:
            k, v = line.split("=", 1)
            env[k.strip()] = v.strip().strip('"').strip("'")
    return env


def build(sender, to, subject, files, body):
    msg = EmailMessage()
    msg["From"], msg["To"], msg["Subject"] = sender, to, subject
    msg.set_content(body)
    for f in files:
        ctype = mimetypes.guess_type(f.name)[0] or "application/octet-stream"
        main, sub = ctype.split("/", 1)
        msg.add_attachment(f.read_bytes(), maintype=main, subtype=sub, filename=f.name)
    return msg


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--to", required=True)
    p.add_argument("--file", action="append", required=True)
    p.add_argument("--subject", default="")
    p.add_argument("--body", default="Please find my receipt attached.")
    p.add_argument("--body-file", default="", help="UTF-8 text file with the mail body (instead of --body)")
    p.add_argument("--from-alias", default="")
    p.add_argument("--one-mail", action="store_true")
    a = p.parse_args()
    if a.body_file:
        a.body = Path(a.body_file).read_text(encoding="utf-8")
    env = load_env()
    user, pwd = env["GMAIL_ADDRESS"], env["GMAIL_APP_PASSWORD"].replace(" ", "")
    sender = user
    if a.from_alias:
        local, domain = user.split("@", 1)
        sender = f"{local}+{a.from_alias}@{domain}"
    files = [Path(f) for f in a.file]
    for f in files:
        if not f.is_file():
            raise SystemExit(f"File not found: {f}")
    groups = [files] if a.one_mail else [[f] for f in files]
    with smtplib.SMTP_SSL("smtp.gmail.com", 465, timeout=60) as s:
        s.login(user, pwd)
        for g in groups:
            subject = a.subject or f"Receipt {', '.join(f.stem for f in g)}"
            s.send_message(build(sender, a.to, subject, g, a.body))
            print(json.dumps({"to": a.to, "from": sender, "subject": subject, "files": [f.name for f in g],
                              "sent": time.strftime("%Y-%m-%dT%H:%M:%S")}))


if __name__ == "__main__":
    main()
