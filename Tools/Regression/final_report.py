"""Final A-Z regression report: merges the first run and its reruns (a later run's result of a test replaces the earlier
one, the first result is kept for comparison) into one status per feature and platform.
Usage: python Tools/Regression/final_report.py <out_dir> <first_run_id> [<rerun_id> ...]
Writes <out_dir>/Regression_A-Z_<dd-Mon-yyyy>_Report.html and _results.csv (the user's report naming).
"""
import csv
import html
import json
import os
import sys
from datetime import datetime

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import status as st  # noqa: E402

PLATFORMS = st.LANES
CHUNK_NAMES = {
    "auth": "Welcome, waiting list, registration, login, forgot password", "settings": "Settings",
    "cwe": "Settings > Continue with email (Facebook)", "menu": "Hamburger menu", "your_details": "My Profile > Your details",
    "household": "My Profile > Household", "employment": "My Profile > Employment", "pets": "My Profile > Pets",
    "shopping": "My Profile > Shopping details", "myprofile": "My Profile screen", "update_reminder": "My Profile > Update reminder popup",
    "home_wc": "Home + Weekly challenge", "notifications": "Notifications", "online": "Online + Nulink", "passive": "Passive",
    "receipts": "Receipts (History + Upload)", "rewards": "Rewards (6 features)", "surveys": "Surveys", "sanity": "Sanity suite",
}


def load(run_id):
    root = os.path.join("artifacts", "regression", run_id)
    with open(os.path.join(root, "chunks.jsonl"), encoding="utf-8-sig") as f:
        chunks = [json.loads(l) for l in f if l.strip()]
    rows = []
    for c in chunks:
        for t in st.read_trx(os.path.join("artifacts", "runs", c["name"] + ".trx")):
            # J / L2 = the second lane of iOS / Android local; "waitlist" = auth tests rerun without an account lock (reruns of 01/01/2027).
            lane = st.plat(c["lane"])
            chunk = "auth" if c["chunk"] == "waitlist" else c["chunk"]
            rows.append({"run": run_id, "lane": lane, "chunk": chunk, "runname": c["name"], **t})
    return chunks, rows


def main(out_dir, run_ids):
    stamp = datetime.now().strftime("%d-%b-%Y")
    os.makedirs(out_dir, exist_ok=True)
    first_chunks, first_rows = load(run_ids[0])
    latest = {}
    first = {}
    for r in first_rows:
        first[(r["lane"], r["test"])] = r
        latest[(r["lane"], r["test"])] = r
    for rid in run_ids[1:]:
        _, rows = load(rid)
        for r in rows:
            # A rerun result replaces the earlier one unless the rerun did not execute it (N/A then keeps the first).
            prev = latest.get((r["lane"], r["test"]))
            if prev is None or r["outcome"] != "NotExecuted" or prev["outcome"] == "NotExecuted":
                latest[(r["lane"], r["test"])] = r
                if prev is None:
                    first.setdefault((r["lane"], r["test"]), r)

    with open(os.path.join(out_dir, f"Regression_A-Z_{stamp}_results.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["Platform", "Feature", "Test", "Known defect scenario", "First run", "Final", "Final run", "Minutes", "Error"])
        for (lane, test), r in sorted(latest.items(), key=lambda x: (x[0][0], x[1]["chunk"], x[0][1])):
            w.writerow([PLATFORMS[lane], CHUNK_NAMES.get(r["chunk"], r["chunk"]), test, "yes" if r["known_defect"] else "",
                        first[(lane, test)]["outcome"], r["outcome"], r["runname"], r["minutes"], r["error"]])

    # Per chunk / platform: final counts + first-run test minutes vs budget.
    agg = {}
    for (lane, test), r in latest.items():
        a = agg.setdefault((r["chunk"], lane), {"P": 0, "F": 0, "KD": 0, "N": 0})
        if r["outcome"] == "Passed":
            a["P"] += 1
        elif r["outcome"] == "Failed":
            a["F" if not r["known_defect"] else "KD"] += 1
        else:
            a["N"] += 1
    first_min = {}
    for c in first_chunks:
        first_min[(c["chunk"], c["lane"])] = c["minutes"]
    h = [f"<html><head><meta charset='utf-8'><title>Shoppix A-Z regression</title></head>"
         f"<body style='font-family:Segoe UI,Arial;font-size:12px'><h2>Shoppix A-Z regression - final status "
         f"({datetime.now():%d-%b-%Y %H:%M})</h2><p>Runs: {', '.join(run_ids)} (first run + reruns of failed / invalid "
         f"chunks with fixed test code; the final column is the latest result of each test).</p>"]
    h.append("<table border=1 cellspacing=0 cellpadding=3 style='border-collapse:collapse'><tr><th>Feature</th>" +
             "".join(f"<th>{p}<br>pass / fail / known-defect fail / N/A<br>first-run minutes (budget)</th>" for p in PLATFORMS.values()) + "</tr>")
    tot = {k: [0, 0, 0, 0, 0.0] for k in PLATFORMS}
    for chunk in CHUNK_NAMES:
        h.append(f"<tr><td>{CHUNK_NAMES[chunk]}</td>")
        for i, lane in enumerate(PLATFORMS):
            a = agg.get((chunk, lane))
            if not a:
                h.append("<td>-</td>")
                continue
            m = first_min.get((chunk, lane), 0)
            b = st.BUDGET.get(chunk, (None, None, None))[i]
            color = "#fdd" if a["F"] else ("#ffd" if a["KD"] else "#dfd")
            h.append(f"<td style='background:{color}'>{a['P']} / {a['F']} / {a['KD']} / {a['N']}<br>{m} min "
                     f"({b if b is not None else '-'})</td>")
            t = tot[lane]
            t[0] += a["P"]; t[1] += a["F"]; t[2] += a["KD"]; t[3] += a["N"]; t[4] += m
        h.append("</tr>")
    h.append("<tr><td><b>Total</b></td>" + "".join(
        f"<td><b>{t[0]} / {t[1]} / {t[2]} / {t[3]}<br>{round(t[4], 1)} min ({round(t[4] / 60, 1)} h)</b></td>" for t in tot.values()) + "</tr></table>")
    fails = [r for r in latest.values() if r["outcome"] == "Failed"]
    h.append(f"<h3>Final failures ({len(fails)})</h3><table border=1 cellspacing=0 cellpadding=3 style='border-collapse:collapse'>"
             "<tr><th>Platform</th><th>Feature</th><th>Test</th><th>KD</th><th>Run</th><th>First error line</th></tr>")
    for r in sorted(fails, key=lambda x: (x["lane"], x["chunk"], x["known_defect"])):
        h.append(f"<tr><td>{PLATFORMS[r['lane']]}</td><td>{CHUNK_NAMES.get(r['chunk'], r['chunk'])}</td><td>{html.escape(r['test'])}</td>"
                 f"<td>{'yes' if r['known_defect'] else ''}</td><td>{r['runname']}</td><td>{html.escape(r['error'])}</td></tr>")
    h.append("</table></body></html>")
    with open(os.path.join(out_dir, f"Regression_A-Z_{stamp}_Report.html"), "w", encoding="utf-8") as f:
        f.write("".join(h))
    print(json.dumps({k: tot[k] for k in tot}))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2:])
