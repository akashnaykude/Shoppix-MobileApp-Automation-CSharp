"""Sanity report: one Markdown table for the manager from the sanity run(s).

Usage:
    python Tools/Sanity/sanity_report.py <report name> <platform>=<run name> [<platform>=<run name> ...]
    e.g. python Tools/Sanity/sanity_report.py sanity_1712 android=sanity_1712_and ios=sanity_1712_ios

<platform> is android, ios or android_bs (budget key in Features/Sanity/coverage.json). Each run name points to
artifacts/runs/<run>.trx and <run>.log; "run1+run2" merges a rerun of some steps into an earlier run (the later wins).
Writes artifacts/sanity/<report name>.md and prints it.
"""
import json
import os
import re
import sys
import xml.etree.ElementTree as ET
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
LABELS = {"android": "Android local", "ios": "iOS BrowserStack", "android_bs": "Android BrowserStack"}


def read_text(path: Path) -> str:
    if not path.exists():
        return ""
    raw = path.read_bytes()
    if raw[:2] in (b"\xff\xfe", b"\xfe\xff"):
        return raw.decode("utf-16", errors="replace")
    return raw.decode("utf-8-sig", errors="replace")


def scenario_titles() -> dict:
    """S01 -> 'Registration - Welcome, ...' from the feature file."""
    titles = {}
    for line in read_text(ROOT / "Features" / "Sanity" / "Sanity.feature").splitlines():
        m = re.match(r"\s*Scenario: (S\d\d) (.+)", line)
        if m:
            titles[m.group(1)] = m.group(2).strip()
    return titles


def seconds(duration: str) -> float:
    h, m, s = duration.split(":")
    return int(h) * 3600 + int(m) * 60 + float(s)


def read_run(run: str) -> dict:
    """Step id -> (status, seconds, message), the app version and the total test time of one run."""
    trx = ROOT / "artifacts" / "runs" / f"{run}.trx"
    log = read_text(ROOT / "artifacts" / "runs" / f"{run}.log")
    steps = {}
    if trx.exists():
        for r in ET.parse(trx).getroot().iterfind(".//t:UnitTestResult", NS):
            m = re.match(r"(S\d\d)", r.get("testName", ""))
            if not m:
                continue
            message = " ".join((r.findtext("t:Output/t:ErrorInfo/t:Message", "", NS) or "").split())
            outcome = r.get("outcome", "")
            if outcome == "Passed":
                status = "PASS"
            elif "NOT APPLICABLE" in message:
                status = "N/A"
            elif "BLOCKED" in message:
                status = "BLOCKED"
            elif outcome == "Failed":
                status = "FAIL"
            else:
                status = "NOT RUN"
            steps[m.group(1)] = (status, seconds(r.get("duration", "0:0:0")), message)
    version = re.search(r"SANITY_APP_VERSION: (.+)", log)
    video = re.search(r"SANITY_VIDEO_URL: (\S+)", log)
    return {
        "steps": steps,
        "version": version.group(1).strip() if version else "unknown (S14 did not read it)",
        "total": sum(s[1] for s in steps.values()),
        "video": video.group(1) if video else "",
    }


def read_runs(runs: str) -> dict:
    """One or more runs joined with '+' (e.g. a full run and a rerun of some steps): a later run's result of a step wins."""
    sys.path.insert(0, str(ROOT / "Tools" / "Reports"))
    from report_names import run_finished

    last = runs.split("+")[-1]
    merged = {"steps": {}, "version": "unknown (S14 did not read it)", "total": 0.0, "video": "", "run": runs.replace("+", " + "),
              "finished": run_finished(ROOT / "artifacts" / "runs" / f"{last}.trx")}
    for run in runs.split("+"):
        res = read_run(run)
        merged["steps"].update(res["steps"])
        merged["video"] = res["video"] or merged["video"]
        if not res["version"].startswith("unknown"):
            merged["version"] = res["version"]
    merged["total"] = sum(s[1] for s in merged["steps"].values())
    return merged


def tally(steps: dict, titles: dict) -> tuple:
    """(passed, applicable): steps that cannot run on the platform (N/A) are not counted."""
    applicable = [s for s in titles if steps.get(s, ("NOT RUN",))[0] != "N/A"]
    return sum(1 for s in applicable if steps.get(s, ("NOT RUN",))[0] == "PASS"), len(applicable)


def area_status(statuses: list) -> str:
    statuses = [s for s in statuses if s != "N/A"] or statuses
    if not statuses:
        return "NOT RUN"
    for status in ("FAIL", "BLOCKED", "NOT RUN", "N/A"):
        if status in statuses:
            return status
    return "PASS"


def main() -> None:
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    # The titles have "£" and emojis: a redirected Windows console (cp1252) cannot print them.
    sys.stdout.reconfigure(encoding="utf-8")
    name = sys.argv[1]
    runs = dict(arg.split("=", 1) for arg in sys.argv[2:])
    coverage = json.loads(read_text(ROOT / "Features" / "Sanity" / "coverage.json"))
    titles = scenario_titles()
    results = {platform: read_runs(run) for platform, run in runs.items()}

    out = [f"# Shoppix sanity - {datetime.now():%d/%m/%Y %H:%M}", ""]
    out.append("| Platform | App version | Result | Test time | Budget | Run | Video |")
    out.append("|---|---|---|---|---|---|---|")
    for platform, res in results.items():
        steps = res["steps"]
        passed, applicable = tally(steps, titles)
        budget = coverage["budgetMinutes"].get(platform)
        minutes = res["total"] / 60
        over = f" (over budget by {minutes - budget:.1f})" if budget and minutes > budget else ""
        out.append(f"| {LABELS.get(platform, platform)} | {res['version']} | {passed}/{applicable} steps passed | "
                   f"{minutes:.1f} min{over} | {budget or '-'} min | {runs[platform]} | "
                   f"{f'[BrowserStack video]({res['video']})' if res['video'] else 'per scenario in the Allure report'} |")

    out += ["", "## Areas", ""]
    out.append("| Area | " + " | ".join(LABELS.get(p, p) for p in results) + " | Steps |")
    out.append("|---|" + "---|" * len(results) + "---|")
    for area in coverage["areas"]:
        cells = [area_status([res["steps"][s][0] for s in area["steps"] if s in res["steps"]]) for res in results.values()]
        out.append(f"| {area['area']} | " + " | ".join(cells) + f" | {', '.join(area['steps'])} |")

    out += ["", "## Steps", ""]
    out.append("| Step | " + " | ".join(f"{LABELS.get(p, p)} (time)" for p in results) + " |")
    out.append("|---|" + "---|" * len(results))
    for step, title in titles.items():
        cells = []
        for res in results.values():
            status, secs, _ = res["steps"].get(step, ("NOT RUN", 0, ""))
            cells.append(f"{status} ({secs / 60:.1f} min)" if status != "NOT RUN" else "NOT RUN")
        out.append(f"| {step} {title} | " + " | ".join(cells) + " |")

    problems = [(LABELS.get(p, p), step, s) for p, res in results.items() for step, s in sorted(res["steps"].items())
                if s[0] in ("FAIL", "BLOCKED")]
    if problems:
        out += ["", "## Failures and blocked steps", ""]
        for platform, step, (status, _, message) in problems:
            out.append(f"- **{platform} {step} {status}**: {message[:600] or 'no message'}")

    out += ["", "## Not checked by this sanity", ""]
    out.append("- **Full regression only:** " + "; ".join(coverage["regressionOnly"]))
    out.append("- **Not automated yet:** " + "; ".join(coverage["notAutomatedYet"]))
    out.append("- **Not testable:** " + "; ".join(coverage["notTestable"]))
    out.append("")
    out.append("Evidence of failures (screenshots and page sources): artifacts/screenshots.")

    report = "\n".join(out) + "\n"
    target = ROOT / "artifacts" / "sanity" / f"{name}.md"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(report, encoding="utf-8")
    print(report)
    print(f"Report: {target}")
    publish(name, runs, results, titles, coverage, target)


# ---------- Shareable report: HTML with screenshots, PDF (Teams previews it), Teams message, Reports folder ----------

COLORS = {"PASS": "#1e8e3e", "FAIL": "#d93025", "BLOCKED": "#e37400", "NOT RUN": "#80868b", "N/A": "#5f6368"}
EMOJI = {"PASS": "\u2705", "FAIL": "\u274c", "BLOCKED": "\u26a0\ufe0f", "NOT RUN": "\u23ed\ufe0f", "N/A": "\u2796"}
EDGE = Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")


def scenario_steps() -> dict:
    """S01 -> its Gherkin steps, from the feature file."""
    steps, current = {}, None
    for line in read_text(ROOT / "Features" / "Sanity" / "Sanity.feature").splitlines():
        m = re.match(r"\s*Scenario: (S\d\d) ", line)
        if m:
            current = m.group(1)
            steps[current] = []
        elif current and re.match(r"\s*(Given|When|Then|And|But) ", line):
            steps[current].append(line.strip())
    return steps


def evidence(platform: str) -> dict:
    """S01 -> {"shot": last screen / failure PNG, "steps": [(step, status)]} from the platform's Allure results."""
    sys.path.insert(0, str(ROOT / "Tools" / "Reports"))
    from report_names import allure_details

    found = allure_details(ROOT / "artifacts" / f"build_sanity_{platform}" / "allure-results")
    return {k[:3].upper(): v for k, v in found.items() if re.match(r"s\d\d", k)}


def steps_list(gherkin: list) -> str:
    """The test case: its Gherkin steps."""
    return "<ol class='steps'>" + "".join(f"<li>{esc(line)}</li>" for line in gherkin) + "</ol>"

def thumbnail(path: Path) -> str:
    """Small JPEG as a data URI (keeps the HTML / PDF light enough for a chat)."""
    import base64
    import io
    from PIL import Image

    image = Image.open(path).convert("RGB")
    image.thumbnail((260, 560))
    buffer = io.BytesIO()
    image.save(buffer, "JPEG", quality=70)
    return "data:image/jpeg;base64," + base64.b64encode(buffer.getvalue()).decode()


def badge(status: str) -> str:
    return f'<span class="b" style="background:{COLORS[status]}">{status}</span>'


def esc(text: str) -> str:
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def build_html(results: dict, titles: dict, coverage: dict) -> str:
    shots = {p: evidence(p) for p in results}
    gherkin = scenario_steps()
    h = ["<html><head><meta charset='utf-8'><title>Shoppix sanity report</title><style>",
         "body{font-family:Segoe UI,Arial;margin:24px;color:#202124}h1{margin:0}h2{margin-top:28px;border-bottom:2px solid #eee}",
         "table{border-collapse:collapse;width:100%;margin-top:8px}td,th{border:1px solid #ddd;padding:6px 8px;font-size:13px;vertical-align:top}",
         "th{background:#f1f3f4;text-align:left}.b{color:#fff;border-radius:4px;padding:2px 8px;font-weight:600;font-size:12px}",
         ".big{font-size:28px;font-weight:700}.shot{width:150px;border:1px solid #ccc;border-radius:6px}.muted{color:#5f6368}",
         ".card{display:inline-block;margin:0 16px 8px 0;padding:12px 16px;border:1px solid #ddd;border-radius:8px}",
         "tr{page-break-inside:avoid}</style></head><body>",
         f"<h1>Shoppix app sanity report</h1><div class='muted'>Run finished {max(r['finished'] for r in results.values()):%d-%b-%Y %H:%M} - stage environment - report made {datetime.now():%d-%b-%Y %H:%M}</div><br>"]
    for platform, res in results.items():
        steps = res["steps"]
        passed, applicable = tally(steps, titles)
        overall = "PASS" if passed == applicable else "FAIL"
        budget = coverage["budgetMinutes"].get(platform)
        video = f"<br><a href='{res['video']}'>BrowserStack video of the run</a>" if res["video"] else ""
        h.append(f"<div class='card'><b>{LABELS.get(platform, platform)}</b><br><span class='muted'>{esc(res['version'])}</span><br>"
                 f"<span class='big' style='color:{COLORS[overall]}'>{passed}/{applicable}</span> steps passed<br>"
                 f"Test time {res['total'] / 60:.1f} min (budget {budget} min){video}"
                 f"<br><span class='muted'>Run {esc(res['run'])}, finished {res['finished']:%d-%b-%Y %H:%M}</span></div>")

    h.append("<h2>Areas</h2><table><tr><th>Area</th>" + "".join(f"<th>{LABELS.get(p, p)}</th>" for p in results) + "</tr>")
    for area in coverage["areas"]:
        cells = "".join(f"<td>{badge(area_status([r['steps'][s][0] for s in area['steps'] if s in r['steps']]))}</td>"
                        for r in results.values())
        h.append(f"<tr><td>{esc(area['area'])}</td>{cells}</tr>")
    h.append("</table>")

    h.append("<h2>Test cases (steps) with their last screen</h2><table><tr><th>Step</th>"
             + "".join(f"<th>{LABELS.get(p, p)}</th>" for p in results) + "</tr>")
    for step, title in titles.items():
        cells = ""
        for platform, res in results.items():
            status, secs, message = res["steps"].get(step, ("NOT RUN", 0, ""))
            found = shots[platform].get(step, {})
            shot = found.get("shot")
            img = "".join(f"<br><span class='muted'>{esc(label)}</span><br><img class='shot' src='{thumbnail(path)}'>"
                          for label, path in found.get("shots", []))
            img += f"<br><img class='shot' src='{thumbnail(shot)}'>" if shot else ""
            why = f"<br><span class='muted'>{esc(message[:300])}</span>" if status in ("FAIL", "BLOCKED") else ""
            cells += f"<td>{badge(status)} {secs / 60:.1f} min{why}{img}</td>"
        h.append(f"<tr><td><b>{step}</b> {esc(title)}{steps_list(gherkin.get(step, []))}</td>{cells}</tr>")
    h.append("</table>")

    problems = [(p, s, st) for p, r in results.items() for s, st in sorted(r["steps"].items()) if st[0] in ("FAIL", "BLOCKED")]
    h.append("<h2>Failures and blocked steps</h2>")
    if problems:
        h.append("<table><tr><th>Platform</th><th>Step</th><th>Result</th><th>Reason</th></tr>")
        for p, s, (status, _, message) in problems:
            h.append(f"<tr><td>{LABELS.get(p, p)}</td><td>{s} {esc(titles.get(s, ''))}</td><td>{badge(status)}</td>"
                     f"<td>{esc(message[:800])}</td></tr>")
        h.append("</table>")
    else:
        h.append("<p>None: every step passed.</p>")
    h.append("<h2>Not checked by this sanity</h2><ul>")
    h.append("<li><b>Full regression only:</b> " + esc("; ".join(coverage["regressionOnly"])) + "</li>")
    h.append("<li><b>Not automated yet:</b> " + esc("; ".join(coverage["notAutomatedYet"])) + "</li>")
    h.append("<li><b>Not testable:</b> " + esc("; ".join(coverage["notTestable"])) + "</li></ul>")
    h.append("<p class='muted'>Every step's video and full step list: the Allure report (HTML) next to this file.</p></body></html>")
    return "\n".join(h)


def teams_message(results: dict, titles: dict, coverage: dict) -> str:
    lines = [f"Shoppix sanity - {datetime.now():%d %b %Y %H:%M} (stage)"]
    for platform, res in results.items():
        steps = res["steps"]
        passed, applicable = tally(steps, titles)
        lines.append(f"{EMOJI['PASS' if passed == applicable else 'FAIL']} {LABELS.get(platform, platform)} - {res['version']}: "
                     f"{passed}/{applicable} passed in {res['total'] / 60:.1f} min")
        for step, (status, _, message) in sorted(steps.items()):
            if status != "PASS":
                lines.append(f"    {EMOJI[status]} {step} {titles.get(step, '').split(' - ')[0]}: {status} - {message[:150]}")
    failing = [a["area"] for a in coverage["areas"]
               if any(area_status([r["steps"][s][0] for s in a["steps"] if s in r["steps"]]) not in ("PASS", "N/A") for r in results.values())]
    lines.append(f"Areas checked: {len(coverage['areas'])}, not OK: {', '.join(failing) if failing else 'none'}")
    lines.append("Not in sanity: " + ", ".join(coverage["notAutomatedYet"]) + " (not automated yet)")
    lines.append("Details: attached PDF (screenshots) and Allure HTML (steps and videos).")
    return "\n".join(lines) + "\n"


def publish(name: str, runs: dict, results: dict, titles: dict, coverage: dict, markdown: Path) -> None:
    """One shareable report per platform (PDF, Teams message, HTML, Allure) in Reports/Sanity/<Android|iOS>/ (report_names.py)."""
    import shutil
    import subprocess

    sys.path.insert(0, str(ROOT / "Tools" / "Reports"))
    from report_names import file_name, report_folder, run_finished

    sanity = ROOT / "artifacts" / "sanity"
    for platform, res in results.items():
        when = run_finished(ROOT / "artifacts" / "runs" / f"{runs[platform].split('+')[-1]}.trx")
        one = {platform: res}
        base = sanity / f"{name}_{platform}"
        html = base.with_suffix(".html")
        html.write_text(build_html(one, titles, coverage), encoding="utf-8")
        pdf = base.with_suffix(".pdf")
        if EDGE.exists():
            subprocess.run([str(EDGE), "--headless", "--disable-gpu", "--no-pdf-header-footer", f"--print-to-pdf={pdf}",
                            html.as_uri()], capture_output=True, timeout=120)
        message = sanity / f"{name}_{platform}_teams.txt"
        message.write_text(teams_message(one, titles, coverage), encoding="utf-8-sig")
        folder = report_folder("Sanity", platform, when)
        # run_sanity.ps1 names the Allure report after the platform's run (the last one when runs are merged).
        allure = sanity / f"{runs[platform].split('+')[-1]}_allure.html"
        for source, kind, extension in ((pdf, "Report", "pdf"), (message, "Teams", "txt"), (html, "Report", "html"),
                                        (allure, "Allure", "html")):
            if source.exists():
                shutil.copy2(source, folder / file_name("Sanity", platform, when, kind, extension))
        print(f"\n{LABELS.get(platform, platform)} report: {folder}")
        print(message.read_text(encoding="utf-8-sig"))

if __name__ == "__main__":
    main()
