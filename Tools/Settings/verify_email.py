r"""Verify the Shoppix "Verify Email" mail sent to a Gmail alias without a browser.

Reads the newest "Verify Email" mail to --to from the Gmail inbox (GMAIL_ADDRESS / GMAIL_APP_PASSWORD in .env), follows
its click-tracking link to get the token and posts it to the public API like the verifyemail web page does
(POST <api>/me/valid_email, header authorization: <token>). Prints the HTTP result and the time taken.

  python Tools\Settings\verify_email.py --to akashshoppix+x@gmail.com [--wait 120]
"""
import argparse, email, imaplib, os, re, sys, time, urllib.error, urllib.parse, urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
API = "https://staging-api.shoppixapp.com/api/shoppixpublic/me/valid_email"


def load_env():
    env = {}
    with open(os.path.join(ROOT, ".env"), encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if line and not line.startswith("#") and "=" in line:
                k, v = line.split("=", 1)
                env[k.strip()] = v.strip().strip('"').strip("'")
    return env


def find_link(env, to, wait):
    deadline = time.time() + wait
    while True:
        m = imaplib.IMAP4_SSL("imap.gmail.com")
        m.login(env["GMAIL_ADDRESS"], env["GMAIL_APP_PASSWORD"])
        m.select("INBOX", readonly=True)
        _, data = m.search(None, f'(TO "{to}" SUBJECT "Verify Email")')
        ids = data[0].split()
        if ids:
            _, raw = m.fetch(ids[-1], "(RFC822)")
            msg = email.message_from_bytes(raw[0][1])
            html = next(p.get_payload(decode=True).decode("utf-8", "ignore")
                        for p in msg.walk() if p.get_content_type() == "text/html")
            for href, text in re.findall(r'<a\b[^>]*href=["\']([^"\']+)["\'][^>]*>(.*?)</a>', html, re.S | re.I):
                if "verify" in text.lower():
                    m.logout()
                    return href
        m.logout()
        if time.time() > deadline:
            return None
        time.sleep(4)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--to", required=True)
    a.add_argument("--wait", type=float, default=120)
    args = a.parse_args()
    t0 = time.time()
    link = find_link(load_env(), args.to, args.wait)
    if not link:
        print(f"No Verify Email mail to {args.to}")
        return 2
    landed = urllib.request.urlopen(urllib.request.Request(link, headers={"User-Agent": "Mozilla/5.0"}), timeout=30).geturl()
    token = urllib.parse.parse_qs(urllib.parse.urlparse(landed).query)["token"][0]
    req = urllib.request.Request(API, data=b"", method="POST", headers={
        "authorization": token, "X-API-Version": "v12.0.0", "CountryCode": "gb", "Content-Type": "application/json"})
    try:
        r = urllib.request.urlopen(req, timeout=30)
        code, body = r.status, r.read().decode("utf-8", "ignore")
    except urllib.error.HTTPError as e:
        code, body = e.code, e.read().decode("utf-8", "ignore")
    print(f"{code} {body[:300]} ({time.time() - t0:.1f}s)")
    return 0 if 200 <= code < 300 else 1


if __name__ == "__main__":
    sys.exit(main())
