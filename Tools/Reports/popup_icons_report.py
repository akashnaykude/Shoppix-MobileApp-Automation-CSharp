"""Popup icon animation report: one card per checked popup with its screenshot and the icon over a burst of frames.

    python Tools\\Reports\\popup_icons_report.py Docs\\PopupIcons\\results.ios.json

The JSON holds the platform, the test date, the pixel scale (iOS 3, Android 1) and one row per flow:
    {"no": 1, "flow": "...", "popup": "...", "icon": "...", "status": "Fine", "note": "...",
     "shot": "pa/a02", "burst": "pa/a02b", "icon_y": 350}
shot / burst are paths under artifacts\\discovery (burst = prefix of <prefix>_0.png, _1.png ...); icon_y is the icon
centre in points (pixels / scale). Output: <repo parent>\\Reports\\<date>\\Regression\\<platform>\\PopupIcons\\ (PDF,
HTML, Teams text).
"""
import base64
import io
import json
import shutil
import subprocess
import sys
from datetime import datetime
from pathlib import Path

from PIL import Image, ImageChops, ImageStat

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).parent))
from report_names import PLATFORM, file_name, report_folder  # noqa: E402

EDGE = Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")
EVIDENCE = ROOT / "artifacts" / "discovery"
COLOR = {"Fine": "#1e8e3e", "Not fine": "#d93025"}


def data_uri(image: Image.Image, width: int) -> str:
    image = image.convert("RGB")
    image = image.resize((width, round(image.height * width / image.width)))
    buffer = io.BytesIO()
    image.save(buffer, "JPEG", quality=80)
    return "data:image/jpeg;base64," + base64.b64encode(buffer.getvalue()).decode()


def burst_frames(prefix: str) -> list:
    frames, n = [], 0
    while (EVIDENCE / f"{prefix}_{n}.png").is_file():
        frames.append(Image.open(EVIDENCE / f"{prefix}_{n}.png"))
        n += 1
    return frames


def icon_crops(frames: list, centre_y: float, scale: float, screen_w: int) -> list:
    half_w, half_h = 80 * scale, 60 * scale
    x = screen_w / 2
    box = (int(x - half_w), int(centre_y * scale - half_h), int(x + half_w), int(centre_y * scale + half_h))
    return [f.convert("RGB").crop(box) for f in frames]


def movement(crops: list) -> float:
    """Mean pixel difference of consecutive icon crops (about 0 = still, above ~1 = moving)."""
    diffs = [sum(ImageStat.Stat(ImageChops.difference(a, b)).mean) / 3 for a, b in zip(crops, crops[1:])]
    return max(diffs) if diffs else 0.0


def esc(text: str) -> str:
    return (text or "").replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def build(data: dict) -> tuple:
    scale = data.get("scale", 1)
    rows = data["rows"]
    counts = {}
    for r in rows:
        counts[r["status"]] = counts.get(r["status"], 0) + 1
    cards = []
    for r in rows:
        shot = EVIDENCE / f"{r['shot']}.png" if r.get("shot") else None
        left = f'<img class="shot" src="{data_uri(Image.open(shot), 300)}">' if shot and shot.is_file() else \
            '<div class="noshot">No screenshot (not run)</div>'
        frames = burst_frames(r["burst"]) if r.get("burst") else []
        strip = ""
        if frames and r.get("icon_y"):
            crops = icon_crops(frames, r["icon_y"], scale, frames[0].width)
            move = movement(crops)
            imgs = "".join(f'<img class="crop" src="{data_uri(c, 120)}">' for c in crops)
            verdict = "moving (animated)" if move > 1 else "same in every frame (static)"
            strip = (f'<div class="label">Icon in {len(crops)} screenshots taken ~1 s apart: {verdict}, '
                     f'max frame difference {move:.1f}</div><div>{imgs}</div>')
        color = COLOR.get(r["status"], "#5f6368")
        cards.append(f"""
<div class="card">
  <div class="left">{left}</div>
  <div class="right">
    <div class="no">{r['no']}. <span class="status" style="background:{color}">{esc(r['status'])}</span></div>
    <table>
      <tr><th>Flow</th><td>{esc(r['flow'])}</td></tr>
      <tr><th>Popup</th><td>{esc(r['popup'])}</td></tr>
      <tr><th>Icon</th><td>{esc(r['icon'])}</td></tr>
      {f"<tr><th>Note</th><td>{esc(r['note'])}</td></tr>" if r.get('note') else ''}
    </table>
    {strip}
  </div>
</div>""")
    summary = " | ".join(f"{k}: {v}" for k, v in counts.items())
    title = f"Popup icon animations - {PLATFORM.get(data['platform'], data['platform'])} - {data['date']}"
    html = f"""<!doctype html><html><head><meta charset="utf-8"><title>{esc(title)}</title><style>
body{{font-family:Segoe UI,Arial,sans-serif;margin:24px;color:#202124}}
h1{{font-size:22px;margin:0 0 4px}} .meta{{color:#5f6368;margin-bottom:12px;font-size:13px}}
.card{{display:flex;gap:16px;border:1px solid #dadce0;border-radius:8px;padding:12px;margin:12px 0;
page-break-inside:avoid;break-inside:avoid}}
.shot{{width:220px;border:1px solid #dadce0;border-radius:6px}} .noshot{{width:220px;height:120px;background:#f1f3f4;
display:flex;align-items:center;justify-content:center;color:#5f6368;border-radius:6px}}
.right{{flex:1}} .no{{font-size:18px;font-weight:600;margin-bottom:6px}}
.status{{color:#fff;border-radius:4px;padding:2px 8px;font-size:14px}}
table{{border-collapse:collapse;font-size:13px;margin-bottom:8px}} th{{text-align:left;vertical-align:top;padding:3px 10px 3px 0;
color:#5f6368;width:60px}} td{{padding:3px 0}}
.label{{font-size:12px;color:#5f6368;margin:4px 0}} .crop{{width:110px;margin-right:6px;border:1px solid #dadce0;border-radius:4px}}
</style></head><body>
<h1>{esc(title)}</h1>
<div class="meta">Ticket: App should use animated popup icons (Figma "-Other screens" &gt; "Pop up icon animation").
Build {esc(data['build'])}. Device {esc(data['device'])}.<br>{esc(summary)}</div>
{''.join(cards)}
</body></html>"""
    lines = [title, f"Build {data['build']}, {data['device']}", summary, ""]
    lines += [f"{r['no']}. {r['flow']}: {r['status']}" + (f" ({r['note']})" if r.get("note") else "") for r in rows]
    lines += ["", "Report with every popup screenshot attached (PDF)."]
    return html, "\n".join(lines)


def main():
    source = Path(sys.argv[1])
    data = json.loads(source.read_text(encoding="utf-8"))
    html, message = build(data)
    when = datetime.strptime(data["date"], "%d/%m/%Y")
    out = ROOT / "artifacts" / "reports"
    out.mkdir(parents=True, exist_ok=True)
    base = out / f"popup_icons_{data['platform']}"
    page = base.with_suffix(".html")
    page.write_text(html, encoding="utf-8")
    pdf = base.with_suffix(".pdf")
    if EDGE.exists():
        subprocess.run([str(EDGE), "--headless", "--disable-gpu", "--no-pdf-header-footer", f"--print-to-pdf={pdf}",
                        page.as_uri()], capture_output=True, timeout=180)
    text = base.with_name(base.name + "_teams.txt")
    text.write_text(message, encoding="utf-8-sig")
    folder = report_folder("Regression", data["platform"], when, "PopupIcons")
    for src, kind, ext in ((pdf, "Report", "pdf"), (text, "Teams", "txt"), (page, "Report", "html")):
        if src.is_file():
            shutil.copy2(src, folder / file_name("Regression", data["platform"], when, kind, ext, "PopupIcons"))
    print(folder)


if __name__ == "__main__":
    main()
