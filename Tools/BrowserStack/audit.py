# Speed audit. Usage: python Tools\BrowserStack\audit.py <run name> [topN]
# Reads artifacts\runs\<name>.log (UTF-16 test log) and <name>_appium.log.
import re, sys, collections, datetime

name = sys.argv[1]
top = int(sys.argv[2]) if len(sys.argv) > 2 else 25
text = open(f"artifacts/runs/{name}.log", encoding="utf-16", errors="replace").read()

# --- tests and steps
tests = re.findall(r"^\s*(Passed|Failed|Skipped) (\S+) \[([^\]]+)\]", text, re.M)
def secs(s):
    t = 0.0
    for v, u in re.findall(r"([\d.]+)\s*(m|s|ms)\b", s):
        t += float(v) * {"m": 60, "s": 1, "ms": 0.001}[u]
    return t
print("=== TESTS (slowest first)")
for st, n, d in sorted(tests, key=lambda x: -secs(x[2])):
    print(f"{secs(d):7.0f}s  {st:7} {n}")
print(f"total test time {sum(secs(d) for _, _, d in tests)/60:.1f} min, {len(tests)} tests")

steps = collections.defaultdict(lambda: [0, 0.0, 0.0])
for m in re.finditer(r"-> done: (\S+?)\(.*?\) \(([\d.]+)s\)", text):
    s = steps[m.group(1)]; v = float(m.group(2)); s[0] += 1; s[1] += v; s[2] = max(s[2], v)
print(f"\n=== STEPS by total time (top {top})")
for k, (c, t, mx) in sorted(steps.items(), key=lambda x: -x[1][1])[:top]:
    print(f"{t:7.1f}s  n={c:3}  avg={t/c:5.1f}  max={mx:5.1f}  {k}")

# --- appium commands
ts = lambda s: datetime.datetime.strptime(s, "%Y-%m-%d %H:%M:%S:%f")
# Local Appium: "<date> <time> [id][HTTP] --> GET /session/..."; BrowserStack: "<date> <time> - [id][HTTP] --> GET /wd/hub/session/...".
req = re.compile(r"^(\S+ \S+)(?: -)? \[\w+\]\[HTTP\] (-->|<--) (\w+) (?:/wd/hub)?(\S+)(?: (\d+) (\d+) ms)?")
cmds = collections.defaultdict(lambda: [0, 0.0])
last_end = None; gaps = collections.Counter(); gap_total = 0.0; prev_cmd = None
for line in open(f"artifacts/runs/{name}_appium.log", encoding="utf-8", errors="replace"):
    m = req.match(line)
    if not m:
        continue
    t, d, meth, path = ts(m.group(1)), m.group(2), m.group(3), m.group(4)
    key = meth + " " + re.sub(r"/session/[^/]+", "", path)
    key = re.sub(r"/element/[^/]+", "/element/:id", key)
    if d == "-->":
        if last_end is not None:
            g = (t - last_end).total_seconds()
            if 0.25 <= g < 30:
                gap_total += g
                gaps[f"{int(g*10)/10:.1f}s after {prev_cmd}"] += 1
    else:
        cmds[key][0] += 1; cmds[key][1] += int(m.group(6)) / 1000
        last_end = t; prev_cmd = key
print(f"\n=== APPIUM commands by total time (top {top})")
for k, (c, t) in sorted(cmds.items(), key=lambda x: -x[1][1])[:top]:
    print(f"{t:7.1f}s  n={c:5}  avg={t/c*1000:6.0f}ms  {k}")
print(f"commands total {sum(c for c, _ in cmds.values())}, server time {sum(t for _, t in cmds.values())/60:.1f} min")
print(f"\n=== CLIENT idle gaps >=0.25s: total {gap_total/60:.1f} min (top {top})")
for k, c in gaps.most_common(top):
    print(f"n={c:4}  {k}")
