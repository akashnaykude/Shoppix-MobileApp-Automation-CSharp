"""Checks that the BrowserStack app of a run still exists (BrowserStack deletes an app 30 days after its last use).
Usage: python Tools/BrowserStack/bsapp.py <ios|android> [bs://app]   (no app = the profile's app)
Exit 1 with the uploaded apps listed when the app is gone; Appium.NET hides that error behind "session was not created"."""
import base64, json, os, sys, urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def env():
    vals = {}
    for line in open(os.path.join(ROOT, ".env"), encoding="utf-8"):
        line = line.strip()
        if line and not line.startswith("#") and "=" in line:
            k, v = line.split("=", 1)
            vals[k.strip()] = v.strip().strip('"')
    return vals


platform = sys.argv[1] if len(sys.argv) > 1 else "ios"
profile = json.load(open(os.path.join(ROOT, "Configs", "Profiles", f"stage.{platform}.browserstack.json"), encoding="utf-8"))
app = sys.argv[2] if len(sys.argv) > 2 and sys.argv[2] else profile.get("app", "")
E = env()
auth = "Basic " + base64.b64encode(f"{E['BROWSERSTACK_USERNAME']}:{E['BROWSERSTACK_ACCESS_KEY']}".encode()).decode()
req = urllib.request.Request("https://api-cloud.browserstack.com/app-automate/recent_apps", headers={"Authorization": auth})
apps = json.load(urllib.request.urlopen(req, timeout=60))
apps = apps if isinstance(apps, list) else []
if any(a.get("app_url") == app for a in apps):
    print(f"App {app} OK")
    sys.exit(0)

ext = ".ipa" if platform == "ios" else ".apk"
print(f"App {app} is not on BrowserStack any more (deleted after 30 days without use). Uploaded {platform} apps:")
for a in apps:
    if str(a.get("app_name", "")).lower().endswith(ext):
        print(f"  {a.get('app_url')}  {a.get('app_name')}  {a.get('app_version')}  uploaded {a.get('uploaded_at')}")
print("Run with -App <bs://...> or set the 'app' of the profile; upload a new build if none fits.")
sys.exit(1)
