"""Test run report for any run (regression, one feature, a few tests): PDF / HTML with each test's last screen, a message
to paste in a Teams chat, and the Allure report, published to <repo parent>/Reports/Regression/<Android|iOS>/ (names: Tools/Reports/report_names.py).
run_local.ps1 and run_bs.ps1 call it after every run; the sanity suite has its own report (Tools/Sanity/sanity_report.py).

Usage:
    python Tools/Reports/test_report.py <report name> <platform>=<run name> [<platform>=<run name> ...]
    e.g. python Tools/Reports/test_report.py settings_1712 android=set_and1 ios=set_ios1

<platform>: android (local), ios (BrowserStack) or android_bs. Each run is artifacts/runs/<run>.trx (+ .log and
<run>.meta.json written by the run scripts: Allure results folder and Allure HTML).
"""
import json
import re
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools" / "Sanity"))
sys.path.insert(0, str(ROOT / "Tools" / "Reports"))
from sanity_report import COLORS, EDGE, EMOJI, LABELS, esc, read_text, seconds, thumbnail  # noqa: E402
from report_names import allure_details, details_for, file_name, report_folder, run_finished  # noqa: E402

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
STATUS = {"Passed": "PASS", "Failed": "FAIL"}


def feature_name(class_name: str) -> str:
    """Shoppix...Features.SettingsScreenFeature -> Settings screen."""
    short = re.sub(r"Feature$", "", class_name.rsplit(".", 1)[-1])
    words = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", short).split()
    return " ".join([words[0]] + [w.lower() for w in words[1:]]) if words else class_name


def read_run(run: str) -> dict:
    """One run, or several joined with '+' (a rerun after a fix): each test keeps its result from the last run it is in."""
    if "+" in run:
        parts = [read_run(r) for r in run.split("+")]
        merged, features = {}, {}
        for part in parts:
            for t in part["tests"]:
                t["feature"] = t["feature"] or features.get(t["name"], "")
                features[t["name"]] = t["feature"]
                merged.pop(t["name"], None)
                merged[t["name"]] = t
        last = parts[-1]
        return {"run": run, "tests": list(merged.values()), "meta": last["meta"],
                "version": next((p["version"] for p in reversed(parts) if p["version"]), ""),
                "finished": max(p["finished"] for p in parts), "video": last["video"]}

    trx = ROOT / "artifacts" / "runs" / f"{run}.trx"
    meta_file = ROOT / "artifacts" / "runs" / f"{run}.meta.json"
    meta = json.loads(read_text(meta_file)) if meta_file.exists() else {}
    tests = []
    if trx.exists():
        root = ET.parse(trx).getroot()
        classes = {u.get("id"): u.find("t:TestMethod", NS).get("className", "") for u in root.iterfind(".//t:UnitTest", NS)}
        for r in root.iterfind(".//t:UnitTestResult", NS):
            message = " ".join((r.findtext("t:Output/t:ErrorInfo/t:Message", "", NS) or "").split())
            status = STATUS.get(r.get("outcome", ""), "SKIPPED")
            if status == "SKIPPED" and "BLOCKED" in message:
                status = "BLOCKED"
            tests.append({
                "name": r.get("testName", ""),
                "feature": feature_name(classes.get(r.get("testId"), "")),
                "status": status,
                "seconds": seconds(r.get("duration", "0:0:0")),
                "message": message,
                "allure": meta.get("allure_results"),
            })
    log = read_text(ROOT / "artifacts" / "runs" / f"{run}.log")
    if not tests:
        # A run stopped early (or still going) has no TRX: its finished tests are in the console log.
        for m in re.finditer(r"^\s*(Passed|Failed|Skipped) (\w+) \[(?:(\d+) m )?(\d+) s\]", log, re.M):
            tests = [t for t in tests if t["name"] != m.group(2)]
            tests.append({"name": m.group(2), "feature": "Settings screen" if m.group(2).startswith("ChangeEmail_") else
                          "Registration flow with waiting list enabled" if re.match(r"(TemporaryEmailDomains|UserCanSubmit|WaitingList)_?", m.group(2)) else "",
                          "status": STATUS.get(m.group(1), "SKIPPED"),
                          "seconds": int(m.group(3) or 0) * 60 + int(m.group(4)), "message": "",
                          "allure": meta.get("allure_results")})
    version = re.search(r"SANITY_APP_VERSION: (.+)", log)
    video = re.search(r"SANITY_VIDEO_URL: (\S+)", log)
    return {"run": run, "tests": tests, "meta": meta, "version": version.group(1).strip() if version else "", "finished": run_finished(trx),
            "video": video.group(1) if video else ""}


STEP_ICON = {"passed": "\u2714", "failed": "\u2718", "broken": "\u2718", "skipped": "\u2013"}


def steps_list(steps: list) -> str:
    """The scenario's Gherkin steps with their result (Allure)."""
    items = "".join(f"<li>{STEP_ICON.get(status, '')} {esc(name)}</li>" for name, status in steps)
    return f"<ol class='steps'>{items}</ol>" if items else ""

def badge(status: str) -> str:
    return f'<span class="b" style="background:{COLORS.get(status, "#80868b")}">{status}</span>'


def counts(tests: list) -> tuple:
    passed = sum(t["status"] == "PASS" for t in tests)
    failed = sum(t["status"] == "FAIL" for t in tests)
    return passed, failed, len(tests) - passed - failed


def build_html(name: str, results: dict) -> str:
    h = ["<html><head><meta charset='utf-8'><title>Shoppix test report</title><style>",
         "body{font-family:Segoe UI,Arial;margin:24px;color:#202124}h1{margin:0}h2{margin-top:28px;border-bottom:2px solid #eee}",
         "table{border-collapse:collapse;width:100%;margin-top:8px}td,th{border:1px solid #ddd;padding:6px 8px;font-size:13px;vertical-align:top}",
         "th{background:#f1f3f4;text-align:left}.b{color:#fff;border-radius:4px;padding:2px 8px;font-weight:600;font-size:12px}",
         ".big{font-size:28px;font-weight:700}.shot{width:130px;border:1px solid #ccc;border-radius:6px}.shot.evidence{width:220px}.muted{color:#5f6368}",
         ".card{display:inline-block;margin:0 16px 8px 0;padding:12px 16px;border:1px solid #ddd;border-radius:8px}",
         ".steps{margin:4px 0 0 0;padding-left:18px;font-size:11px;color:#3c4043}",
         "tr{page-break-inside:avoid}</style></head><body>",
         f"<h1>Shoppix test report - {esc(name)}</h1><div class='muted'>Run finished {max(r['finished'] for r in results.values()):%d-%b-%Y %H:%M} - stage environment - report made {datetime.now():%d-%b-%Y %H:%M}</div><br>"]
    for platform, res in results.items():
        passed, failed, skipped = counts(res["tests"])
        color = COLORS["FAIL"] if failed or not passed else COLORS["PASS"]
        version = f"<br><span class='muted'>{esc(res['version'])}</span>" if res["version"] else ""
        video = f"<br><a href='{res['video']}'>BrowserStack video</a>" if res["video"] else ""
        h.append(f"<div class='card'><b>{LABELS.get(platform, platform)}</b>{version}<br><span class='big' style='color:{color}'>"
                 f"{passed}/{len(res['tests'])}</span> passed, {failed} failed, {skipped} skipped<br>"
                 f"Test time {sum(t['seconds'] for t in res['tests']) / 60:.1f} min - run {esc(res['run'])}, finished {res['finished']:%d-%b-%Y %H:%M}{video}</div>")

    h.append("<h2>Features</h2><table><tr><th>Feature</th>" + "".join(f"<th>{LABELS.get(p, p)}</th>" for p in results) + "</tr>")
    for feature in sorted({t["feature"] for r in results.values() for t in r["tests"]}):
        cells = ""
        for res in results.values():
            tests = [t for t in res["tests"] if t["feature"] == feature]
            if not tests:
                cells += "<td class='muted'>not run</td>"
                continue
            passed, failed, _ = counts(tests)
            status = "FAIL" if failed else ("PASS" if passed == len(tests) else "SKIPPED")
            cells += f"<td>{badge(status)} {passed}/{len(tests)} - {sum(t['seconds'] for t in tests) / 60:.1f} min</td>"
        h.append(f"<tr><td>{esc(feature)}</td>{cells}</tr>")
    h.append("</table>")

    failed = [(p, t) for p, r in results.items() for t in r["tests"] if t["status"] in ("FAIL", "BLOCKED")]
    h.append("<h2>Failures</h2>")
    if failed:
        h.append("<table><tr><th>Platform</th><th>Feature</th><th>Test</th><th>Reason</th></tr>")
        for p, t in failed:
            h.append(f"<tr><td>{LABELS.get(p, p)}</td><td>{esc(t['feature'])}</td><td>{esc(t['name'])}</td><td>{esc(t['message'][:800])}</td></tr>")
        h.append("</table>")
    else:
        h.append("<p>None: every test that ran passed.</p>")

    order = {"FAIL": 0, "BLOCKED": 1, "SKIPPED": 2, "PASS": 3}
    for platform, res in results.items():
        found = {}
        h.append(f"<h2>Test cases - {LABELS.get(platform, platform)}</h2>"
                 "<table><tr><th>Feature</th><th>Test</th><th>Result</th><th>Screenshots</th></tr>")
        for t in sorted(res["tests"], key=lambda t: (order.get(t["status"], 4), t["feature"], t["name"])):
            folder = t.get("allure") or res["meta"].get("allure_results")
            if folder not in found:
                found[folder] = allure_details(folder)
            detail = details_for(t["name"], found[folder])
            shot = detail.get("shot")
            img = "".join(f"<div class='muted'>{esc(label)}</div><img class='shot evidence' src='{thumbnail(path)}'><br>"
                          for label, path in detail.get("shots", []))
            img += (f"<div class='muted'>Last screen</div>" if img else "") + (f"<img class='shot' src='{thumbnail(shot)}'>" if shot else "")
            why = f"<br><span class='muted'>{esc(t['message'][:300])}</span>" if t["status"] != "PASS" and t["message"] else ""
            h.append(f"<tr><td>{esc(t['feature'])}</td><td>{esc(t['name'])}{steps_list(detail.get('steps', []))}</td>"
                     f"<td>{badge(t['status'])} {t['seconds'] / 60:.1f} min{why}</td><td>{img}</td></tr>")
        h.append("</table>")
    h.append("<p class='muted'>Every step (and the videos of Android local runs with -Video): the Allure report (HTML) next to this file.</p>")
    return "\n".join(h) + "</body></html>"


def teams_message(name: str, results: dict) -> str:
    lines = [f"Shoppix test run '{name}' - {datetime.now():%d %b %Y %H:%M} (stage)"]
    for platform, res in results.items():
        passed, failed, skipped = counts(res["tests"])
        version = f" - {res['version']}" if res["version"] else ""
        lines.append(f"{EMOJI['FAIL'] if failed else EMOJI['PASS']} {LABELS.get(platform, platform)}{version}: {passed}/{len(res['tests'])} passed, "
                     f"{failed} failed, {skipped} skipped, in {sum(t['seconds'] for t in res['tests']) / 60:.1f} min")
        for t in [t for t in res["tests"] if t["status"] == "FAIL"][:15]:
            lines.append(f"    {EMOJI['FAIL']} {t['feature']}: {t['name']} - {t['message'][:120]}")
    lines.append("Details: attached PDF (screenshots) and Allure HTML (steps).")
    return "\n".join(lines) + "\n"


def main() -> None:
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    sys.stdout.reconfigure(encoding="utf-8")
    passed_only = "--passed-only" in sys.argv
    args = [a for a in sys.argv[1:] if a != "--passed-only"]
    name = args[0]
    runs = dict(arg.split("=", 1) for arg in args[1:])
    results = {platform: read_run(run) for platform, run in runs.items()}
    if passed_only:
        # Ticket sign-off: only the passed tests, each test once (first platform listed wins), in one combined report.
        seen = set()
        for res in results.values():
            res["tests"] = [t for t in res["tests"] if t["status"] == "PASS" and t["name"] not in seen]
            seen.update(t["name"] for t in res["tests"])
        results = {p: r for p, r in results.items() if r["tests"]}
    if not any(r["tests"] for r in results.values()):
        sys.exit("No test results (trx) found for " + ", ".join(runs.values()))


    out = ROOT / "artifacts" / "reports"
    out.mkdir(parents=True, exist_ok=True)
    for platform, res in ({} if passed_only else results).items():
        when = run_finished(ROOT / "artifacts" / "runs" / f"{res['run']}.trx")
        one = {platform: res}
        features = sorted({t["feature"] for t in res["tests"]})
        scope = features[0] if len(features) == 1 else ("Full regression" if len(features) > 5 else "+".join(features))
        scope = re.sub(r"[^A-Za-z0-9+]", "", scope.title().replace(" ", ""))[:40] or "Tests"
        base = out / f"{name}_{platform}"
        html = base.with_suffix(".html")
        html.write_text(build_html(name, one), encoding="utf-8")
        pdf = base.with_suffix(".pdf")
        if EDGE.exists():
            subprocess.run([str(EDGE), "--headless", "--disable-gpu", "--no-pdf-header-footer", f"--print-to-pdf={pdf}",
                            html.as_uri()], capture_output=True, timeout=180)
        message = out / f"{name}_{platform}_teams.txt"
        message.write_text(teams_message(name, one), encoding="utf-8-sig")
        folder = report_folder("Regression", platform, when, scope)
        allure = Path(res["meta"].get("allure_html", "-"))
        allure = allure if allure.is_absolute() else ROOT / allure
        for source, kind, extension in ((pdf, "Report", "pdf"), (message, "Teams", "txt"), (html, "Report", "html"),
                                        (allure, "Allure", "html")):
            if source.is_file():
                shutil.copy2(source, folder / file_name("Regression", platform, when, kind, extension, scope))
        print(f"\n{LABELS.get(platform, platform)} report: {folder}")
        print(message.read_text(encoding="utf-8-sig"))

    if len(results) > 1 or passed_only:
        # Every platform in one report too (e.g. one ticket checked on Android local, iOS and Android BrowserStack).
        when = max(r["finished"] for r in results.values())
        scope = re.sub(r"[^A-Za-z0-9+]", "", name.title().replace(" ", ""))[:40] or "Tests"
        base = out / f"{name}_all"
        html = base.with_suffix(".html")
        html.write_text(build_html(name, results), encoding="utf-8")
        pdf = base.with_suffix(".pdf")
        if EDGE.exists():
            subprocess.run([str(EDGE), "--headless", "--disable-gpu", "--no-pdf-header-footer", f"--print-to-pdf={pdf}",
                            html.as_uri()], capture_output=True, timeout=180)
        message = out / f"{name}_all_teams.txt"
        message.write_text(teams_message(name, results), encoding="utf-8-sig")
        folder = report_folder("Regression", "All-Platforms", when, scope)
        for source, kind, extension in ((pdf, "Report", "pdf"), (message, "Teams", "txt"), (html, "Report", "html")):
            if source.is_file():
                shutil.copy2(source, folder / file_name("Regression", "All-Platforms", when, kind, extension, scope))
        print(f"\nAll platforms report: {folder}")

if __name__ == "__main__":
    main()
