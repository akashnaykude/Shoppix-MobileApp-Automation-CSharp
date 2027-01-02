"""Status of an A-Z regression run (Tools/Regression/run_lane.ps1): one row per feature chunk and platform, totals,
failures with their first error line. Writes status.html + results.csv in artifacts/regression/<run_id>/.
Usage: python Tools/Regression/status.py <run_id>
"""
import csv
import html
import json
import os
import sys
import xml.etree.ElementTree as ET
from datetime import datetime

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
LANES = {"L": "Android local", "I": "iOS BrowserStack", "B": "Android BrowserStack"}
# Second lane of a platform (run_lane.ps1): J = the second iOS BrowserStack session, L2 = the second Android phone (emulator).
SAME = {"J": "I", "L2": "L"}
LANE_NAMES = {**LANES, "J": "iOS BrowserStack (2nd session)", "L2": "Android local (2nd phone)"}


def plat(lane):
    return SAME.get(lane, lane)
# Budgets (min) from .github/copilot-instructions.md (Android local / iOS BS / Android BS); None = no budget yet.
BUDGET = {
    "your_details": (7, 8, None), "household": (9, 20, None), "employment": (7, 14, None), "pets": (2.5, 5, None),
    "shopping": (2, 4, None), "rewards": (17, 20, 20), "notifications": (5, 5, 5), "receipts": (10, 14, 14),
    "home_wc": (9, 13, 11), "passive": (6, 9, None), "online": (9, 13, 12), "surveys": (5, None, 5),
    "update_reminder": (5, 5.3, 5), "sanity": (15, 15, 15), "cwe": (5, 5, 5),
}
KD = ("known_defect", "known_defects", "online_known_defects", "passive_known_defects", "history_known_defects",
      "upload_known_defects", "wc_known_defects", "push", "new_account")


def dur_min(d):
    h, m, s = d.split(":")
    return int(h) * 60 + int(m) + float(s) / 60


def read_trx(path):
    out = []
    if not os.path.exists(path):
        return out
    root = ET.parse(path).getroot()
    cats = {}
    for ut in root.iterfind(".//t:UnitTest", NS):
        cats[ut.get("id")] = [c.get("TestCategory") for c in ut.iterfind(".//t:TestCategoryItem", NS)]
        tm = ut.find("t:TestMethod", NS)
        cats[ut.get("id") + "cls"] = tm.get("className") if tm is not None else ""
    for r in root.iterfind(".//t:UnitTestResult", NS):
        msg = r.find(".//t:ErrorInfo/t:Message", NS)
        tid = r.get("testId")
        c = cats.get(tid, [])
        out.append({
            "test": r.get("testName"), "outcome": r.get("outcome"),
            "minutes": round(dur_min(r.get("duration", "0:0:0")), 2),
            "feature": (cats.get(tid + "cls") or "").split(".")[-1],
            "known_defect": any(k in c for k in KD) or "knowndefect" in (r.get("testName") or "").lower(),
            "error": (msg.text or "").strip().splitlines()[0][:300] if msg is not None and msg.text else "",
        })
    return out


def main(run_id):
    root = os.path.join("artifacts", "regression", run_id)
    chunks = []
    if os.path.exists(os.path.join(root, "chunks.jsonl")):
        with open(os.path.join(root, "chunks.jsonl"), encoding="utf-8-sig") as f:
            chunks = [json.loads(l) for l in f if l.strip()]
    lanes = {}
    for k in LANES:
        p = os.path.join(root, f"lane_{k}.json")
        if os.path.exists(p):
            with open(p, encoding="utf-8-sig") as f:
                lanes[k] = json.load(f)
    rows, results = {}, []
    for c in chunks:
        tests = read_trx(os.path.join("artifacts", "runs", c["name"] + ".trx"))
        for t in tests:
            results.append({"lane": plat(c["lane"]), "chunk": c["chunk"], **t})
        cnt = lambda o: sum(1 for t in tests if t["outcome"] == o)
        rows.setdefault(c["chunk"], {})[plat(c["lane"])] = {
            "passed": cnt("Passed"), "failed": cnt("Failed"), "skipped": cnt("NotExecuted") + cnt("Inconclusive"),
            "kd_failed": sum(1 for t in tests if t["outcome"] == "Failed" and t["known_defect"]),
            "total": len(tests), "test_min": round(sum(t["minutes"] for t in tests), 1), "wall_min": c["minutes"],
            "waited": c.get("waitedMin", 0), "run": c["name"], "timedOut": c.get("timedOut"), "start": c["start"][11:16],
        }
    with open(os.path.join(root, "results.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=["lane", "chunk", "feature", "test", "outcome", "minutes", "known_defect", "error"])
        w.writeheader()
        for r in results:
            w.writerow(r)

    h = [f"<html><body style='font-family:Segoe UI,Arial;font-size:13px'><h3>Shoppix A-Z regression {run_id} - status "
         f"{datetime.now():%d-%b-%Y %H:%M}</h3>"]
    h.append("<p><b>Lanes:</b><br>" + "<br>".join(
        f"{LANE_NAMES[k]}: {html.escape(str(v.get('current') or ''))} - {html.escape(str(v.get('note', ''))[:200])} "
        f"(pending {len(v.get('pending', []))})" for k, v in lanes.items()) + "</p>")
    h.append("<table border=1 cellspacing=0 cellpadding=3 style='border-collapse:collapse'><tr><th>Feature chunk</th>" +
             "".join(f"<th>{n}<br>pass/fail(kd)/skip - test min (budget) - run</th>" for n in LANES.values()) + "</tr>")
    tot = {k: [0, 0, 0, 0, 0.0, 0.0] for k in LANES}
    for chunk in sorted(rows):
        h.append(f"<tr><td>{chunk}</td>")
        for i, k in enumerate(LANES):
            r = rows[chunk].get(k)
            if not r:
                h.append("<td>-</td>")
                continue
            b = BUDGET.get(chunk, (None, None, None))[i]
            over = b is not None and r["test_min"] > b
            color = "#fdd" if r["failed"] - r["kd_failed"] > 0 or r["timedOut"] else ("#ffd" if r["failed"] else "#dfd")
            h.append(f"<td style='background:{color}'>{r['passed']}/{r['failed']}({r['kd_failed']})/{r['skipped']} - "
                     f"<span style='color:{'red' if over else 'black'}'>{r['test_min']}</span>"
                     f" ({b if b is not None else '-'}) - {r['run']}{' TIMEOUT' if r['timedOut'] else ''}"
                     f"{' waited ' + str(r['waited']) + 'm' if r['waited'] else ''}</td>")
            t = tot[k]
            t[0] += r["passed"]; t[1] += r["failed"]; t[2] += r["kd_failed"]; t[3] += r["skipped"]
            t[4] += r["test_min"]; t[5] += r["wall_min"]
        h.append("</tr>")
    h.append("<tr><td><b>Total</b></td>" + "".join(
        f"<td><b>{t[0]}/{t[1]}({t[2]})/{t[3]} - test {round(t[4], 1)} min, wall {round(t[5], 1)} min</b></td>"
        for t in tot.values()) + "</tr></table>")
    h.append("<p>kd = failures of known-defect / normally @ignore scenarios (expected while the defect is open). "
             "Red cell = a normal test failed; yellow = only known defects failed.</p>")
    fails = [r for r in results if r["outcome"] == "Failed"]
    if fails:
        h.append("<h4>Failures</h4><table border=1 cellspacing=0 cellpadding=3 style='border-collapse:collapse'>"
                 "<tr><th>Platform</th><th>Chunk</th><th>Test</th><th>KD</th><th>First error line</th></tr>")
        for r in fails:
            h.append(f"<tr><td>{LANES[r['lane']]}</td><td>{r['chunk']}</td><td>{html.escape(r['test'])}</td>"
                     f"<td>{'yes' if r['known_defect'] else ''}</td><td>{html.escape(r['error'])}</td></tr>")
        h.append("</table>")
    h.append("</body></html>")
    with open(os.path.join(root, "status.html"), "w", encoding="utf-8") as f:
        f.write("".join(h))
    done = bool(lanes) and all("DONE" in str(v.get("note", "")) for v in lanes.values())
    print(json.dumps({"chunks": len(chunks), "tests": len(results), "failed": len(fails), "all_done": done}))


if __name__ == "__main__":
    main(sys.argv[1])
