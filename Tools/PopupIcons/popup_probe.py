"""Popup probe for a local Android device over adb only (no Appium): read the screen, tap, type, and burst-capture a
popup icon to see whether it animates. Used for the "animated popup icons" ticket (Docs\\PopupIcons\\discovery.md).

    python Tools\\PopupIcons\\popup_probe.py [-s <udid>] <command> ...
      dump <name>                  texts / content-desc / ids / bounds of the screen (xml in artifacts\\discovery\\pr)
      find <text>                  centre of the first node whose text or content-desc contains <text> (1080 coords)
      tap <x> <y>                  tap in 1080-wide coordinates (the Realme override size)
      tapt <text>                  tap the node found by `find`
      type <text|ENV:NAME|STATE:file:A.B>   type text; secrets come from .env / artifacts\\state without being printed
      clear                        select all + delete in the focused field
      login <email> <password>     fill the login screen and tap Login (both accept ENV: / STATE:)
      key <code>                   keyevent (4 Back, 66 Enter, 111 Esc)
      net off|on                   wifi + mobile data off / on
      burst <name> [n] [cy]        n full screencaps (~1.2 s apart): saves <name>_<i>.png and prints the change of the
                                   icon area (around y=cy in 1080 coords, default 900); above ~1 = moving
      shot <name>                  one screencap
Default device: 7342ffa0 (Realme). Output: artifacts\\discovery\\pr\\.
"""
import json
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "artifacts" / "discovery" / "pr"
SERIAL = "7342ffa0"


def adb(*args):
    if args[:2] == ("shell", "input"):
        guard_call()
    return subprocess.run(["adb", "-s", SERIAL, *args], capture_output=True, text=True, encoding="utf-8",
                          errors="replace")


def guard_call():
    """Never touch a phone call (user rule): stop before any input while a call or the dialer is on screen."""
    run = lambda *a: subprocess.run(["adb", "-s", SERIAL, "shell", *a], capture_output=True, text=True,
                                    encoding="utf-8", errors="replace").stdout
    states = re.findall(r"mCallState=(\d)", run("dumpsys", "telephony.registry"))
    top = run("dumpsys", "activity", "activities")
    top = re.search(r"topResumedActivity=.*", top)
    if any(s != "0" for s in states) or (top and "dialer" in top.group(0)):
        raise SystemExit("STOPPED: a phone call / dialer is on the device. No input sent; tell the user.")


def width_factor() -> float:
    """Coordinates are given for 1080 wide; input uses the override size."""
    out = adb("shell", "wm", "size").stdout
    m = re.search(r"Override size: (\d+)x", out) or re.search(r"Physical size: (\d+)x", out)
    return int(m.group(1)) / 1080 if m else 1.0


def dump_xml(name: str):
    for _ in range(3):
        adb("shell", "uiautomator", "dump", "/sdcard/ui.xml")
        path = OUT / f"{name}.xml"
        adb("pull", "/sdcard/ui.xml", str(path))
        try:
            return ET.parse(path).getroot()
        except Exception:
            time.sleep(1)
    raise SystemExit("could not read the screen")


def nodes(root):
    for n in root.iter("node"):
        t, d, rid = n.get("text"), n.get("content-desc"), n.get("resource-id") or ""
        if t or d or "lottie" in rid.lower():
            x1, y1, x2, y2 = map(int, re.findall(r"\d+", n.get("bounds")))
            yield t, d, rid.split("/")[-1], n.get("class").split(".")[-1], (x1, y1, x2, y2)


def find(text: str):
    """Exact text / content-desc / id first, then a contained text."""
    k = width_factor()
    found = list(nodes(dump_xml("_find")))
    low = text.lower()
    exact = [b for t, d, rid, _, b in found if low in ((t or "").lower(), (d or "").lower(), rid.lower())]
    part = [b for t, d, rid, _, b in found if low in (t or "").lower() or low in (d or "").lower()]
    for x1, y1, x2, y2 in (exact or part)[:1]:
        return round((x1 + x2) / 2 / k), round((y1 + y2) / 2 / k)
    return None


def secret(value: str) -> str:
    if value.startswith("ENV:"):
        for line in (ROOT / ".env").read_text(encoding="utf-8").splitlines():
            if line.startswith(value[4:] + "="):
                return line.split("=", 1)[1].strip().strip('"')
        raise SystemExit(f"{value[4:]} not in .env")
    if value.startswith("STATE:"):
        _, file, key = value.split(":", 2)
        data = json.loads((ROOT / "artifacts" / "state" / file).read_text(encoding="utf-8-sig"))
        for part in key.split("."):
            data = data[part]
        return data
    return value


def type_text(value: str):
    text = secret(value)
    for i, chunk in enumerate(text.split(" ")):
        if i:
            adb("shell", "input", "keyevent", "62")
        if chunk:
            adb("shell", "input", "text", re.sub(r"([\\'\"`$&|;<>()*?!#~@%^{}\[\]])", r"\\\1", chunk))
    print("typed", "***" if value != text else text)


def screencap():
    from PIL import Image
    raw = subprocess.run(["adb", "-s", SERIAL, "exec-out", "screencap"], capture_output=True).stdout
    w, h = int.from_bytes(raw[0:4], "little"), int.from_bytes(raw[4:8], "little")
    off = 16 if len(raw) >= 16 + w * h * 4 else 12
    return Image.frombuffer("RGBA", (w, h), raw[off:off + w * h * 4], "raw", "RGBA", 0, 1).convert("RGB")


def burst(name: str, count: int = 4, cy: int = 900):
    from PIL import ImageChops, ImageStat
    t0, frames = time.time(), []
    for _ in range(count):
        frames.append((time.time() - t0, screencap()))
    prev = None
    for i, (t, im) in enumerate(frames):
        im.save(OUT / f"{name}_{i}.png")
        k = im.width / 1080
        crop = im.crop((int(370 * k), int((cy - 170) * k), int(710 * k), int((cy + 170) * k)))
        d = 0 if prev is None else sum(ImageStat.Stat(ImageChops.difference(crop, prev)).mean) / 3
        print(f"{t:5.2f}s change {d:6.2f}")
        prev = crop


def main():
    global SERIAL
    args = sys.argv[1:]
    if args[:1] == ["-s"]:
        SERIAL, args = args[1], args[2:]
    OUT.mkdir(parents=True, exist_ok=True)
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    cmd = args[0] if args else ""
    if cmd == "dump":
        for t, d, rid, cls, b in nodes(dump_xml(args[1])):
            print(f"{t or ''}|{d or ''}|{rid}|{cls}|{b}")
    elif cmd == "find":
        print(find(" ".join(args[1:])))
    elif cmd == "tap":
        k = width_factor()
        adb("shell", "input", "tap", str(round(int(args[1]) * k)), str(round(int(args[2]) * k)))
    elif cmd == "tapt":
        p = find(" ".join(args[1:]))
        if not p:
            raise SystemExit("not found: " + " ".join(args[1:]))
        k = width_factor()
        adb("shell", "input", "tap", str(round(p[0] * k)), str(round(p[1] * k)))
        print("tapped", p)
    elif cmd == "login":
        # Login screen (keyboard hidden between fields because the layout moves up with it).
        for y, value in ((1109, args[1]), (1385, args[2])):
            adb("shell", "input", "tap", "540", str(y))
            time.sleep(0.6)
            adb("shell", "input", "keycombination", "113", "29")
            adb("shell", "input", "keyevent", "67")
            type_text(value)
            adb("shell", "input", "keyevent", "4")
            time.sleep(0.8)
        adb("shell", "input", "tap", "540", "1736")
    elif cmd == "wizard":
        # My Profile section: Next / Yes / Done until the "... completed" dialog, then burst it.
        for step in range(30):
            root = dump_xml(f"{args[1]}_w")
            texts = [n.get("text") or "" for n in root.iter("node")]
            if any(t.endswith("completed") for t in texts) and "Thanks for sharing your responses." in texts:
                print(f"completed dialog after {step} taps:", [t for t in texts if t.endswith("completed")][0])
                burst(args[1], 4, 900)
                break
            target = None
            for n in root.iter("node"):
                rid = n.get("resource-id") or ""
                if n.get("text") == "Yes" or (rid.endswith("_button_next") and n.get("enabled") == "true"):
                    target = n
                    if n.get("text") == "Yes":
                        break
            if target is None:
                raise SystemExit(f"no Next / Yes at step {step}; see {args[1]}_w.xml")
            x1, y1, x2, y2 = map(int, re.findall(r"\d+", target.get("bounds")))
            adb("shell", "input", "tap", str((x1 + x2) // 2), str((y1 + y2) // 2))
            time.sleep(1.8)
    elif cmd == "type":
        type_text(" ".join(args[1:]))
    elif cmd == "clear":
        adb("shell", "input", "keycombination", "113", "29")
        adb("shell", "input", "keyevent", "67")
    elif cmd == "key":
        adb("shell", "input", "keyevent", args[1])
    elif cmd == "net":
        state = "disable" if args[1] == "off" else "enable"
        adb("shell", "svc", "wifi", state)
        adb("shell", "svc", "data", state)
    elif cmd == "burst":
        burst(args[1], int(args[2]) if len(args) > 2 else 4, int(args[3]) if len(args) > 3 else 900)
    elif cmd == "shot":
        screencap().save(OUT / f"{args[1]}.png")
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
