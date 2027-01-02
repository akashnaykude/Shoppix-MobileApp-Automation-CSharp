"""Speed audit of every chunk of a regression run: runs Tools/BrowserStack/audit.py per run name and collects test time,
Appium commands, server time, page-source reads and screenshots. Usage: python Tools/Regression/speed_audit.py <run_id> <out.csv>
"""
import csv
import json
import os
import re
import subprocess
import sys


def audit(name):
    p = subprocess.run([sys.executable, "Tools/BrowserStack/audit.py", name, "40"], capture_output=True, text=True,
                       encoding="utf-8", errors="replace")
    out = p.stdout
    r = {"run": name}
    m = re.search(r"total test time ([\d.]+) min, (\d+) tests", out)
    r["test_min"], r["tests"] = (float(m.group(1)), int(m.group(2))) if m else ("", "")
    m = re.search(r"commands total (\d+), server time ([\d.]+) min", out)
    r["commands"], r["server_min"] = (int(m.group(1)), float(m.group(2))) if m else ("", "")
    for key, pat in (("source", r"GET /source"), ("screenshot", r"GET /screenshot"), ("elements", r"POST /elements?"),
                     ("actions", r"POST /actions")):
        m = re.search(r"([\d.]+)s\s+n=\s*(\d+)\s+avg=\s*(\d+)ms\s+" + pat + r"\s*$", out, re.M)
        r[key + "_n"], r[key + "_avg_ms"] = (int(m.group(2)), int(m.group(3))) if m else (0, "")
    m = re.search(r"CLIENT idle gaps >=0.25s: total ([\d.]+) min", out)
    r["client_idle_min"] = float(m.group(1)) if m else ""
    return r


def main(run_id, out_csv):
    with open(os.path.join("artifacts", "regression", run_id, "chunks.jsonl"), encoding="utf-8-sig") as f:
        chunks = [json.loads(l) for l in f if l.strip()]
    rows = []
    for c in chunks:
        r = audit(c["name"])
        r.update({"lane": c["lane"], "chunk": c["chunk"], "wall_min": c["minutes"]})
        rows.append(r)
        print(json.dumps(r))
    keys = ["lane", "chunk", "run", "tests", "wall_min", "test_min", "commands", "server_min", "source_n", "source_avg_ms",
            "screenshot_n", "screenshot_avg_ms", "elements_n", "elements_avg_ms", "actions_n", "actions_avg_ms", "client_idle_min"]
    with open(out_csv, "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=keys, extrasaction="ignore")
        w.writeheader()
        w.writerows(rows)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
