"""Step-wise Appium discovery helper over raw W3C HTTP (one persistent session).

Usage: python Tools/Discovery/disco.py <state-name> <command> [args...]
Commands: start <profile> | src <name> | tap <x> <y> | click <using> <value> |
          type <using> <value> <text|ENV:VAR> | back | alert <accept|dismiss> [label] |
          swipe <up|down|left|right> | size | quit | ls |
          burst <name> [n] [x1,y1,x2,y2] (animation check) | net <off|on> (BrowserStack)
Env: BS_APP, BS_DEVICE, BS_OS, BS_REDUCE_MOTION=false (lets iOS Lottie animations play), BS_UPLOAD_MEDIA,
     BS_NETWORK_LOGS=true (HAR of the app's API calls; on iOS 13.1.0 it brings up the "Time for an update!"
     sheet that cannot be closed, so do not use it for iOS app tests) ...
"""
import base64
import json
import os
import re
import sys
import time
import urllib.request
import urllib.error
import xml.etree.ElementTree as ET

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
# Session state of each probe (gitignored, like its output).
HERE = os.path.join(ROOT, "artifacts", "tools")
os.makedirs(HERE, exist_ok=True)
OUT_BASE = os.path.join(ROOT, "artifacts", "discovery")

USING = {"id": "id", "acc": "accessibility id", "xpath": "xpath",
         "pred": "-ios predicate string", "uia": "-android uiautomator", "class": "class name"}


def load_env():
    env = {}
    with open(os.path.join(ROOT, ".env"), encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if line and not line.startswith("#") and "=" in line:
                k, v = line.split("=", 1)
                env[k.strip()] = v.strip().strip('"').strip("'")
    return env


def http(method, url, body=None, timeout=300):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(url, data=data, method=method,
                                 headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return json.loads(r.read().decode() or "{}")
    except urllib.error.HTTPError as e:
        txt = e.read().decode(errors="replace")
        raise SystemExit(f"HTTP {e.code}: {txt[:600]}")


def state_path(name):
    return os.path.join(HERE, f"state_{name}.json")


def load_state(name):
    with open(state_path(name)) as f:
        return json.load(f)


def start(name, profile_name):
    env = load_env()
    with open(os.path.join(ROOT, "Configs", "Profiles", profile_name + ".json")) as f:
        prof = json.load(f)
    caps = dict(prof["capabilities"])
    platform = prof["platform"]
    if prof["execution"] == "browserstack":
        caps.pop("appium:appPackage", None)
        caps.pop("appium:appActivity", None)
        caps["appium:app"] = os.environ.get("BS_APP") or prof["app"]
        bs = {"userName": env["BROWSERSTACK_USERNAME"], "accessKey": env["BROWSERSTACK_ACCESS_KEY"],
              "buildName": os.environ.get("BS_BUILD", "Shoppix - My Profile Discovery"), "projectName": "Shoppix Mobile Automation",
              "sessionName": f"{platform} - My Profile discovery", "idleTimeout": 300,
              "deviceName": caps.pop("appium:deviceName"), "osVersion": caps.pop("appium:platformVersion")}
        if prof.get("browserstack", {}).get("appiumVersion"):
            bs["appiumVersion"] = prof["browserstack"]["appiumVersion"]
        if os.environ.get("BS_APPIUM_VERSION"):
            bs["appiumVersion"] = os.environ["BS_APPIUM_VERSION"]
        if os.environ.get("BS_DEVICE"):
            bs["deviceName"] = os.environ["BS_DEVICE"]
        if os.environ.get("BS_OS"):
            bs["osVersion"] = os.environ["BS_OS"]
        if os.environ.get("BS_RESIGN"):
            bs["resignApp"] = os.environ["BS_RESIGN"].lower() == "true"
        if os.environ.get("BS_SESSION"):
            bs["sessionName"] = os.environ["BS_SESSION"]
        # Receipts: uploaded media (comma list of media://) and camera image injection (Tools/Receipts/bs_media.py).
        if os.environ.get("BS_UPLOAD_MEDIA"):
            bs["uploadMedia"] = [m.strip() for m in os.environ["BS_UPLOAD_MEDIA"].split(",") if m.strip()]
        if os.environ.get("BS_CAMERA_MEDIA"):
            bs["enableCameraImageInjection"] = True
        # Animation checks: the profile sets reduceMotion, which can stop Lottie animations on iOS.
        if os.environ.get("BS_REDUCE_MOTION"):
            caps["appium:reduceMotion"] = os.environ["BS_REDUCE_MOTION"].lower() == "true"
        # API call counts (e.g. PUT scratchcards): the session's HAR is fetched from the BrowserStack session API afterwards.
        if os.environ.get("BS_NETWORK_LOGS", "").lower() == "true":
            bs["networkLogs"] = True
            bs["networkLogsOptions"] = {"captureContent": True}
        caps["bstack:options"] = bs
        url = "https://hub-cloud.browserstack.com/wd/hub"
    else:
        url = os.environ.get("APPIUM_SERVER") or prof["appium_server"]
        caps.setdefault("appium:newCommandTimeout", 600)
        if os.environ.get("ANDROID_SYSTEM_PORT"):
            caps["appium:systemPort"] = int(os.environ["ANDROID_SYSTEM_PORT"])
        import subprocess
        if prof.get("devices"):
            adb = subprocess.run(["adb", "devices"], capture_output=True, text=True).stdout.splitlines()[1:]
            on = {p[0] for p in (l.split() for l in adb) if len(p) >= 2 and p[1] == "device"}
            want = os.environ.get("ANDROID_UDID")
            dev = next((d for d in prof["devices"] if d["udid"] in on and (not want or d["udid"] == want)), None)
            if not dev:
                raise SystemExit(f"No profile device connected (adb: {sorted(on)})")
            caps["appium:udid"], caps["appium:platformVersion"] = dev["udid"], dev["platformVersion"]
        out = subprocess.run(["adb", "-s", caps["appium:udid"], "shell", "cmd", "package", "resolve-activity",
                              "--brief", caps["appium:appPackage"]], capture_output=True, text=True).stdout
        comp = [l for l in out.splitlines() if "/" in l]
        if comp:
            caps["appium:appActivity"] = comp[-1].split("/", 1)[1].strip()
        caps["appium:appWaitActivity"] = "*"
    resp = http("POST", url + "/session", {"capabilities": {"alwaysMatch": caps, "firstMatch": [{}]}})
    sid = resp.get("value", {}).get("sessionId") or resp.get("sessionId")
    if not sid:
        raise SystemExit(f"No session: {json.dumps(resp)[:1500]}")
    st = {"url": url, "sid": sid, "platform": platform,
          "udid": caps.get("appium:udid") if prof["execution"] != "browserstack" else None}
    with open(state_path(name), "w") as f:
        json.dump(st, f)
    print("session", sid, platform)


def S(st, path):
    return f"{st['url']}/session/{st['sid']}{path}"


def summarize(xml_text, platform):
    try:
        root = ET.fromstring(xml_text.encode("utf-8"))
    except ET.ParseError:
        print("(xml parse failed)")
        return
    seen = set()
    for el in root.iter():
        a = el.attrib
        if platform == "ios":
            if a.get("visible") != "true":
                continue
            label = a.get("label") or a.get("name") or a.get("value")
            if not label:
                continue
            t = el.tag.replace("XCUIElementType", "")
            rect = f"{a.get('x')},{a.get('y')} {a.get('width')}x{a.get('height')}"
            extra = f" value={a.get('value')!r}" if a.get("value") and a.get("value") != label else ""
            line = f"{t:16} {label!r}{extra} @ {rect}"
        else:
            label = a.get("text") or a.get("content-desc") or a.get("resource-id")
            if not label:
                continue
            t = (a.get("class") or el.tag).split(".")[-1]
            extra = ""
            if a.get("resource-id") and a.get("resource-id") != label:
                extra += f" id={a.get('resource-id').split('/')[-1]}"
            if a.get("content-desc") and a.get("content-desc") != label:
                extra += f" desc={a.get('content-desc')!r}"
            if a.get("clickable") == "true":
                extra += " [click]"
            if a.get("password") == "true":
                extra += " [pwd]"
            line = f"{t:16} {label!r}{extra} @ {a.get('bounds')}"
        if line not in seen:
            seen.add(line)
            print(line)


def find(st, using, value):
    r = http("POST", S(st, "/element"), {"using": USING.get(using, using), "value": value})
    v = r["value"]
    return v.get("element-6066-11e4-a23c-4b07c06c4c3e") or v.get("ELEMENT")


def execute(st, script, args):
    return http("POST", S(st, "/execute/sync"), {"script": script, "args": [args]})


def main():
    name, cmd, args = sys.argv[1], sys.argv[2], sys.argv[3:]
    if cmd == "start":
        return start(name, args[0])
    st = load_state(name)
    out_dir = os.path.join(OUT_BASE, name)
    os.makedirs(out_dir, exist_ok=True)
    if cmd == "src":
        time.sleep(float(args[1]) if len(args) > 1 else 0)
        src = http("GET", S(st, "/source"))["value"]
        with open(os.path.join(out_dir, args[0] + ".xml"), "w", encoding="utf-8") as f:
            f.write(src)
        png = http("GET", S(st, "/screenshot"))["value"]
        with open(os.path.join(out_dir, args[0] + ".png"), "wb") as f:
            f.write(base64.b64decode(png))
        summarize(src, st["platform"])
    elif cmd == "ls":
        summarize(http("GET", S(st, "/source"))["value"], st["platform"])
    elif cmd == "tap":
        x, y = int(args[0]), int(args[1])
        if st["platform"] == "ios":
            execute(st, "mobile: tap", {"x": x, "y": y})
        else:
            http("POST", S(st, "/actions"), {"actions": [{
                "type": "pointer", "id": "finger1", "parameters": {"pointerType": "touch"},
                "actions": [{"type": "pointerMove", "duration": 0, "x": x, "y": y},
                            {"type": "pointerDown", "button": 0}, {"type": "pause", "duration": 80},
                            {"type": "pointerUp", "button": 0}]}]})
        print("tapped", x, y)
    elif cmd == "click":
        eid = find(st, args[0], args[1])
        http("POST", S(st, f"/element/{eid}/click"), {})
        print("clicked")
    elif cmd == "type":
        text = args[2] if len(args) > 2 else ""
        if text.startswith("ENV:"):
            text = load_env()[text[4:]]
        elif text.startswith("POOL:") or text.startswith("STATE:"):
            # POOL:<profile>:<key> -> artifacts/state/fresh_account.<profile>.json; STATE:<file stem>:<key> -> artifacts/state/<stem>.json
            kind, name, key = text.split(":", 2)
            stem = f"fresh_account.{name}" if kind == "POOL" else name
            with open(os.path.join(ROOT, "artifacts", "state", f"{stem}.json"), encoding="utf-8-sig") as f:
                text = json.load(f)
            for part in key.split("."):  # nested keys: STATE:rewards_accounts.<profile>:Rewards.Password
                text = text[part]
        eid = find(st, args[0], args[1])
        http("POST", S(st, f"/element/{eid}/click"), {})
        http("POST", S(st, f"/element/{eid}/clear"), {})
        if text:
            http("POST", S(st, f"/element/{eid}/value"), {"text": text, "value": list(text)})
        print("typed", len(text), "chars")
    elif cmd == "opts":
        # Lists radio/checkbox option cards with their selected state (teal indicator pixel at x~124).
        import io
        from PIL import Image
        time.sleep(float(args[1]) if len(args) > 1 else 0)
        src = http("GET", S(st, "/source"))["value"]
        png = base64.b64decode(http("GET", S(st, "/screenshot"))["value"])
        with open(os.path.join(out_dir, args[0] + ".xml"), "w", encoding="utf-8") as f:
            f.write(src)
        with open(os.path.join(out_dir, args[0] + ".png"), "wb") as f:
            f.write(png)
        img = Image.open(io.BytesIO(png)).convert("RGB")
        root = ET.fromstring(src.encode("utf-8"))
        for el in root.iter():
            a = el.attrib
            if a.get("clickable") != "true":
                continue
            m = re.match(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", a.get("bounds", ""))
            texts = [c.attrib.get("text") for c in el.iter() if c is not el and c.attrib.get("text")]
            if not m or not texts:
                continue
            x1, y1, x2, y2 = map(int, m.groups())
            if x1 > 60 or x2 < 900 or y2 - y1 < 100:
                continue
            cy = (y1 + y2) // 2
            px = [img.getpixel((x, cy)) for x in range(100, 150, 4)]
            sel = any(p[0] < 120 and p[1] > 150 and p[2] > 150 for p in px)
            print(f"[{'x' if sel else ' '}] {' / '.join(texts)!r} @ y={cy}")
        for el in root.iter():
            t = el.attrib.get("text")
            if t and re.match(r"Question \d+ out of \d+", t):
                print(t)
    elif cmd == "clear":
        eid = find(st, args[0], args[1])
        http("POST", S(st, f"/element/{eid}/click"), {})
        http("POST", S(st, f"/element/{eid}/clear"), {})
        print("cleared")
    elif cmd == "typek":
        text = args[2]
        if text.startswith("ENV:"):
            text = load_env()[text[4:]]
        eid = find(st, args[0], args[1])
        http("POST", S(st, f"/element/{eid}/click"), {})
        time.sleep(0.8)
        acts = []
        for ch in text:
            acts += [{"type": "keyDown", "value": ch}, {"type": "keyUp", "value": ch}]
        http("POST", S(st, "/actions"), {"actions": [{"type": "key", "id": "kb", "actions": acts}]})
        print("typed(keys)", len(text), "chars")
    elif cmd == "back":
        http("POST", S(st, "/back"), {})
        print("back")
    elif cmd == "alert":
        body = {"action": args[0]}
        if len(args) > 1:
            body["buttonLabel"] = args[1]
        print(execute(st, "mobile: alert", body))
    elif cmd == "swipe":
        if st["platform"] == "ios":
            execute(st, "mobile: swipe", {"direction": args[0]})
        else:
            r = http("GET", S(st, "/window/rect"))["value"]
            execute(st, "mobile: scrollGesture", {"left": int(r["width"] * .1), "top": int(r["height"] * .25),
                                                  "width": int(r["width"] * .8), "height": int(r["height"] * .5),
                                                  "direction": args[0], "percent": 0.8})
        print("swiped", args[0])
    elif cmd == "drag":
        x1, y1, x2, y2 = (int(a) for a in args[:4])
        ms = int(args[4]) if len(args) > 4 else 600
        http("POST", S(st, "/actions"), {"actions": [{
            "type": "pointer", "id": "finger1", "parameters": {"pointerType": "touch"},
            "actions": [{"type": "pointerMove", "duration": 0, "x": x1, "y": y1},
                        {"type": "pointerDown", "button": 0}, {"type": "pause", "duration": 100},
                        {"type": "pointerMove", "duration": ms, "x": x2, "y": y2},
                        {"type": "pause", "duration": 200}, {"type": "pointerUp", "button": 0}]}]})
        print("dragged", x1, y1, x2, y2)
    elif cmd == "activate":
        execute(st, "mobile: activateApp", {"appId": args[0], "bundleId": args[0]})
        print("activated")
    elif cmd == "hidekb":
        try:
            http("POST", S(st, "/appium/device/hide_keyboard"), {})
        except SystemExit as e:
            print("hidekb:", str(e)[:80])
        print("kb hidden")
    elif cmd == "burst":
        # burst <name> [n=4] [x1,y1,x2,y2 crop in screenshot pixels]: n screenshots back to back, saves them and prints
        # the mean pixel difference of the crop between frames (animation check; > ~1 = moving).
        import io
        from PIL import Image, ImageChops, ImageStat
        n = int(args[1]) if len(args) > 1 else 4
        crop = tuple(int(v) for v in args[2].split(",")) if len(args) > 2 else None
        frames = []
        for i in range(n):
            png = base64.b64decode(http("GET", S(st, "/screenshot"))["value"])
            with open(os.path.join(out_dir, f"{args[0]}_{i}.png"), "wb") as f:
                f.write(png)
            img = Image.open(io.BytesIO(png)).convert("RGB")
            frames.append((time.time(), img.crop(crop) if crop else img))
        for (t0, a), (t1, b) in zip(frames, frames[1:]):
            d = sum(ImageStat.Stat(ImageChops.difference(a, b)).mean) / 3
            print(f"+{t1 - t0:.1f}s diff {d:.2f}")
    elif cmd == "net":
        # BrowserStack only: net off|on (network profile no-network / reset of this session).
        env = load_env()
        req = urllib.request.Request(
            f"https://api-cloud.browserstack.com/app-automate/sessions/{st['sid']}/update_network.json",
            data=json.dumps({"networkProfile": "no-network" if args[0] == "off" else "reset"}).encode(),
            method="PUT", headers={"Content-Type": "application/json", "Authorization": "Basic " + base64.b64encode(
                f"{env['BROWSERSTACK_USERNAME']}:{env['BROWSERSTACK_ACCESS_KEY']}".encode()).decode()})
        with urllib.request.urlopen(req, timeout=120) as r:
            print("network", args[0], r.status)
    elif cmd == "size":
        print(http("GET", S(st, "/window/rect"))["value"])
    elif cmd == "settings":
        print(http("POST", S(st, "/appium/settings"), {"settings": json.loads(args[0])}))
    elif cmd == "exec":
        print(execute(st, args[0], json.loads(args[1]) if len(args) > 1 else {}))
    elif cmd == "quit":
        http("DELETE", S(st, ""))
        if st.get("udid"):
            import subprocess
            # Leave the local device with auto-rotate OFF, in portrait.
            for key in ("accelerometer_rotation", "user_rotation"):
                subprocess.run(["adb", "-s", st["udid"], "shell", "settings", "put", "system", key, "0"],
                               capture_output=True)
        print("quit")
    else:
        raise SystemExit("unknown command " + cmd)


if __name__ == "__main__":
    main()

