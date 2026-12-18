"""Fetch the BrowserStack Appium log of a run (build name "Shoppix <platform> - <name>") and audit its commands.
Usage: python Tools\\BrowserStack\\bslog.py <name> [ios|android]
Writes artifacts\\runs\\<name>_appium.log and prints commands per type (count, total, avg) and idle gaps."""
import base64, json, os, re, sys, urllib.request
from collections import defaultdict
from datetime import datetime

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def env():
    vals = {}
    for line in open(os.path.join(ROOT, ".env"), encoding="utf-8"):
        line = line.strip()
        if line and not line.startswith("#") and "=" in line:
            k, v = line.split("=", 1)
            vals[k.strip()] = v.strip().strip('"')
    return vals


E = env()
AUTH = "Basic " + base64.b64encode(f"{E['BROWSERSTACK_USERNAME']}:{E['BROWSERSTACK_ACCESS_KEY']}".encode()).decode()


def get(url, raw=False):
    req = urllib.request.Request(url, headers={"Authorization": AUTH})
    data = urllib.request.urlopen(req, timeout=120).read()
    return data.decode("utf-8", "ignore") if raw else json.loads(data)


def fetch(name, platform):
    build_name = f"Shoppix {'iOS' if platform == 'ios' else 'Android'} - {name}"
    builds = get("https://api-cloud.browserstack.com/app-automate/builds.json?limit=50")
    build = next((b["automation_build"] for b in builds if b["automation_build"]["name"] == build_name), None)
    if build is None:
        sys.exit(f"No BrowserStack build named '{build_name}'")
    sessions = get(f"https://api-cloud.browserstack.com/app-automate/builds/{build['hashed_id']}/sessions.json")
    text = ""
    for s in reversed(sessions):
        s = s["automation_session"]
        print(f"session {s['hashed_id']} {s['status']} {s['duration']}s")
        try:
            text += get(s["appium_logs_url"], raw=True) + "\n"
        except Exception as ex:
            print(f"  Appium log not available yet ({ex}): run 'python Tools\\BrowserStack\\bslog.py {name} {platform}' again later")
    path = os.path.join(ROOT, "artifacts", "runs", f"{name}_appium.log")
    open(path, "w", encoding="utf-8").write(text)
    return text


def audit(text):
    rx = re.compile(r"^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d:\d+).*\[HTTP\] <-- (\w+) (\S+) (\d+) (\d+) ms")
    per = defaultdict(lambda: [0, 0])
    prev_end = None
    idle = 0.0
    for line in text.splitlines():
        m = rx.match(line)
        if not m:
            continue
        ts = datetime.strptime(m.group(1), "%Y-%m-%d %H:%M:%S:%f")
        path = re.sub(r"^/wd/hub", "", m.group(3))
        path = re.sub(r"/session/[^/]+", "", path)
        path = re.sub(r"/element/[^/]+", "/element/:id", path)
        ms = int(m.group(5))
        key = f"{m.group(2)} {path}"
        per[key][0] += 1
        per[key][1] += ms
        if prev_end is not None:
            gap = (ts - prev_end).total_seconds() - ms / 1000
            if 0.25 <= gap < 60:
                idle += gap
        prev_end = ts
    total_n = sum(v[0] for v in per.values())
    total_ms = sum(v[1] for v in per.values())
    print(f"=== APPIUM commands by total time (BrowserStack)")
    for key, (n, ms) in sorted(per.items(), key=lambda kv: -kv[1][1])[:15]:
        print(f"  {ms / 1000:7.1f}s  n={n:5d}  avg={ms / max(n, 1):6.0f}ms  {key}")
    print(f"commands total {total_n}, server time {total_ms / 60000:.1f} min, client idle gaps {idle / 60:.1f} min")


def per_step(text, name):
    """Commands of each step (the test log notes '@step <UTC time> <text>' when a step starts)."""
    test_log = os.path.join(ROOT, "artifacts", "runs", f"{name}.log")
    if not os.path.exists(test_log):
        return
    raw = open(test_log, "rb").read()
    log = raw.decode("utf-16") if raw[:2] in (b"\xff\xfe", b"\xfe\xff") else raw.decode("utf-8", "ignore")
    steps = []
    for line in log.splitlines():
        m = re.match(r"^\s*@step (\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d+) (.*)$", line)
        if m:
            steps.append((datetime.strptime(m.group(1), "%Y-%m-%d %H:%M:%S.%f"), m.group(2)[:90]))
    if not steps:
        return
    # The console logger prints a test's output twice (live and in its summary): each step start counts once.
    steps = sorted(set(steps))
    rx = re.compile(r"^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d:\d+).*\[HTTP\] <-- (\w+) (\S+) (\d+) (\d+) ms")
    agg = defaultdict(lambda: [0, 0, defaultdict(int), 0.0])
    cmds = []
    for line in text.splitlines():
        m = rx.match(line)
        if m:
            path = re.sub(r"^/wd/hub", "", m.group(3))
            path = re.sub(r"/session/[^/]+", "", path)
            path = re.sub(r"/element/[^/]+", "/element/:id", path)
            cmds.append((datetime.strptime(m.group(1), "%Y-%m-%d %H:%M:%S:%f"), f"{m.group(2)} {path}", int(m.group(5))))
    for i, (start, step) in enumerate(steps):
        end = steps[i + 1][0] if i + 1 < len(steps) else datetime.max
        a = agg[step]
        a[3] += min((end - start).total_seconds(), 600) if end != datetime.max else 0
        for ts, key, ms in cmds:
            if start <= ts < end:
                a[0] += 1
                a[1] += ms
                a[2][key] += 1
    print("=== STEPS by wall time (commands, server time, top command types)")
    for step, (n, ms, kinds, wall) in sorted(agg.items(), key=lambda kv: -kv[1][3])[:20]:
        top = ", ".join(f"{k.split(' ', 1)[1]}x{c}" for k, c in sorted(kinds.items(), key=lambda kv: -kv[1])[:4])
        print(f"  {wall:6.1f}s n={n:4d} srv={ms / 1000:6.1f}s  {step}\n          {top}")


if __name__ == "__main__":
    name = sys.argv[1]
    platform = sys.argv[2] if len(sys.argv) > 2 else "ios"
    path = os.path.join(ROOT, "artifacts", "runs", f"{name}_appium.log")
    text = open(path, encoding="utf-8").read() if os.path.exists(path) and "--cached" in sys.argv else fetch(name, platform)
    audit(text)
    per_step(text, name)
