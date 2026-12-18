"""Folder and file names of the shareable reports (sanity and every other run), and the Allure details both reports show.

<repo parent>/Reports/<DD-Mon-YYYY>/<Sanity|Regression>/<Android-Local|iOS-BrowserStack|Android-BrowserStack>[/<scope>][_2]/
    <Suite>_<Platform>_<DD-Mon-YYYY>[_<scope>]_Report.pdf    summary with screenshots and steps (Teams previews it)
    <Suite>_<Platform>_<DD-Mon-YYYY>[_<scope>]_Teams.txt     message to paste in a Teams chat
    <Suite>_<Platform>_<DD-Mon-YYYY>[_<scope>]_Report.html   the same summary for a browser
    <Suite>_<Platform>_<DD-Mon-YYYY>[_<scope>]_Allure.html   every step, screenshots and videos
The date is the day the run ended (17-Dec-2026: no day/month confusion); a second run of the same day gets _2, _3 ...
"""
import json
import os
import re
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PLATFORM = {"android": "Android-Local", "ios": "iOS-BrowserStack", "android_bs": "Android-BrowserStack"}


def _read(path: Path) -> str:
    raw = path.read_bytes()
    return raw.decode("utf-16" if raw[:2] in (b"\xff\xfe", b"\xfe\xff") else "utf-8-sig", errors="replace")


def report_folder(suite: str, platform: str, when: datetime, scope: str = "") -> Path:
    """A new folder: Reports/<day>/<suite>/<platform>[/<scope>], with _2, _3 ... for later runs of the same day."""
    root = Path(os.environ.get("SANITY_REPORTS_DIR") or ROOT.parent / "Reports") / f"{when:%d-%b-%Y}" / suite
    base = PLATFORM.get(platform, platform) + (f"/{scope}" if scope else "")
    folder, n = root / base, 1
    while folder.exists():
        n += 1
        folder = root / f"{base}_{n}"
    folder.mkdir(parents=True)
    return folder


def file_name(suite: str, platform: str, when: datetime, kind: str, extension: str, scope: str = "") -> str:
    what = f"_{scope}" if scope else ""
    return f"{suite}_{PLATFORM.get(platform, platform)}_{when:%d-%b-%Y}{what}_{kind}.{extension}"


def run_finished(trx: Path) -> datetime:
    """When the run ended (TRX finish time, local clock); now when it cannot be read."""
    import xml.etree.ElementTree as ET

    try:
        times = ET.parse(trx).getroot().find("{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}Times")
        return datetime.fromisoformat(times.get("finish")).astimezone().replace(tzinfo=None)
    except Exception:
        return datetime.now()


def key(title: str) -> str:
    """Scenario title or test name on letters and digits only (test names are titles in PascalCase)."""
    return re.sub(r"[^a-z0-9]", "", title.split("(")[0].lower())


def allure_details(folder) -> dict:
    """Scenario key -> {"shot": last screen / failure PNG, "steps": [(step, status)]} from a run's Allure results."""
    folder = Path(folder) if folder else None
    if not folder or not folder.exists():
        return {}
    def step_shots(node) -> list:
        # Screenshots a step attached itself (e.g. an alert), in step order: [(name, path)].
        found = [(a.get("name", ""), folder / a["source"]) for a in node.get("attachments", [])
                 if a.get("type") == "image/png" and (folder / a["source"]).exists()]
        for s in node.get("steps", []):
            found += step_shots(s)
        return found

    by_uuid = {}
    for f in folder.glob("*-result.json"):
        data = json.loads(_read(f))
        steps = [(s.get("name", ""), s.get("status", "")) for s in data.get("steps", [])]
        by_uuid[data["uuid"]] = (key(data.get("name", "")), steps, step_shots(data))
    details = {k: {"shot": None, "steps": steps, "shots": shots} for k, steps, shots in by_uuid.values()}
    for f in folder.glob("*-container.json"):
        data = json.loads(_read(f))
        child = next((by_uuid[c][0] for c in data.get("children", []) if c in by_uuid), None)
        for fixture in data.get("afters", []) if child else []:
            for a in fixture.get("attachments", []):
                if a.get("type") == "image/png" and (folder / a["source"]).exists():
                    details[child]["shot"] = folder / a["source"]
    return details


def details_for(name: str, details: dict) -> dict:
    k = key(name)
    return details.get(k) or next((d for t, d in details.items() if t.startswith(k) or k.startswith(t)), {}) or {}
