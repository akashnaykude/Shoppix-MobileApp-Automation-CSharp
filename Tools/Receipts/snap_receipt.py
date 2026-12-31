"""Snap and submit paper receipts with the Shoppix app on the local Android device (no test checks).

Used by approve_receipt.py --snap N. Opens the app (logged in already, noReset), Receipt tab -> shutter -> Finish ->
"Don't forget!" Yes -> "Nearly done" -> trip survey (Me + 8) -> Next -> Thanks -> Done.
Speed: one page-source read per step and one click gesture per tap (taps use the bounds of the source already read),
no idle waits. Appium: reused when it runs already; else started and stopped again (--keep-appium leaves it running
for the next call). Leaves auto-rotate OFF.
"""
import json
import re
import subprocess
import time
import urllib.request
from pathlib import Path

from appium import webdriver
from appium.options.android import UiAutomator2Options

ROOT = Path(__file__).resolve().parents[2]
PROFILE = ROOT / "Configs" / "Profiles" / "stage.android.local.json"
DEFAULT_DEVICE = "OZ4L75ORKZ5DH6ZL"
P = "com.kantarworldpanel.shoppix:id/"
PERMISSION_IDS = ["com.android.permissioncontroller:id/permission_allow_foreground_only_button",
                  "com.android.permissioncontroller:id/permission_allow_button"]
THANKS, SURVEY_NEXT, NEARLY_DONE = "tvThankyou", "scanner_receipt_survey_action_next", "scanner_almost_done_close_button"
DONT_FORGET_YES, PREVIEW_FINISH = "camera_preview_action_continue", "scanner_preview_action_continue"
SHUTTER, RECEIPT_TAB = "scanner_camera_button_take_picture", "mainButtonCameraScanner"
# Checked in this order: a later screen can still hold an earlier screen's nodes underneath.
SCREENS = [THANKS, SURVEY_NEXT, NEARLY_DONE, DONT_FORGET_YES, PREVIEW_FINISH, SHUTTER, RECEIPT_TAB]


def _adb(device, *args):
    return subprocess.run(["adb", "-s", device, *args], capture_output=True, text=True).stdout


def pick_device(wanted=None):
    out = subprocess.run(["adb", "devices"], capture_output=True, text=True).stdout
    ready = [l.split()[0] for l in out.splitlines()[1:] if l.strip().endswith("device")]
    device = wanted or (DEFAULT_DEVICE if DEFAULT_DEVICE in ready else (ready[0] if ready else None))
    if not device or device not in ready:
        raise SystemExit(f"Android device {wanted or DEFAULT_DEVICE} not connected (adb devices: {ready}).")
    return device


def _appium_ready(url):
    try:
        with urllib.request.urlopen(url + "/status", timeout=2) as r:
            return json.load(r)["value"]["ready"]
    except Exception:
        return False


def start_appium(url, keep):
    """Returns the process to stop at the end, or None (Appium already running, or kept for the next call)."""
    if _appium_ready(url):
        return None
    log = ROOT / "artifacts" / "runs" / "approve_receipt_appium.log"
    log.parent.mkdir(parents=True, exist_ok=True)
    flags = subprocess.CREATE_NEW_PROCESS_GROUP | (subprocess.DETACHED_PROCESS if keep else 0)
    proc = subprocess.Popen(f'appium --log "{log}" --log-timestamp --local-timezone', shell=True,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, creationflags=flags)
    for _ in range(120):
        if _appium_ready(url):
            return None if keep else proc
        time.sleep(0.25)
    stop_appium(proc)
    raise SystemExit("Appium did not start on " + url)


def stop_appium(proc):
    if proc:
        subprocess.run(["taskkill", "/PID", str(proc.pid), "/T", "/F"], capture_output=True)


def _bounds(src, rid=None, text=None, cls=None):
    """Centre and enabled state of the first node with this resource id / text / class in the source already read."""
    for node in re.finditer(r"<[^>]+>", src):
        n = node.group(0)
        if (rid and f'resource-id="{rid}"' not in n) or (text is not None and f'text="{text}"' not in n) \
                or (cls and f'class="{cls}"' not in n):
            continue
        m = re.search(r'bounds="\[(\d+),(\d+)\]\[(\d+),(\d+)\]"', n)
        if m:
            x1, y1, x2, y2 = map(int, m.groups())
            return (x1 + x2) // 2, (y1 + y2) // 2, 'enabled="true"' in n
    return None


def _tap(driver, src, **what):
    b = _bounds(src, **what)
    if b:
        driver.execute_script("mobile: clickGesture", {"x": b[0], "y": b[1]})
    return b


def snap_one(driver, timeout=120):
    """Runs the upload flow once, from wherever the app is, until Thanks > Done."""
    start = time.time()
    shutter_at = answered_at = 0.0
    last_known, trace, last = start, [], None
    while time.time() - start < timeout:
        src = driver.page_source
        screen = next((s for s in SCREENS if f'{P}{s}"' in src), "unknown")
        if screen != last:
            trace.append(f"{screen}@{time.time() - start:.1f}")
            last = screen
        if screen != "unknown":
            last_known = time.time()
        permission = next((p for p in PERMISSION_IDS if f'{p}"' in src), None)
        if permission:
            _tap(driver, src, rid=permission)
        elif screen == THANKS:
            _tap(driver, src, rid=P + "scanner_receipt_completed_button_done")
            # The next receipt must not see this Thanks again.
            for _ in range(50):
                if f'{P}{THANKS}"' not in driver.page_source:
                    break
                time.sleep(0.1)
            print("  screens: " + ", ".join(trace))
            return
        elif screen == SURVEY_NEXT:
            nxt = _bounds(src, rid=P + SURVEY_NEXT)
            if nxt and nxt[2]:
                _tap(driver, src, rid=P + SURVEY_NEXT)
            elif time.time() - answered_at > 1.5:
                # Who paid (only shown with a household) and a score; Next enables when both are picked.
                _tap(driver, src, text="Me", cls="android.widget.RadioButton")
                _tap(driver, src, text="8", cls="android.widget.TextView")
                answered_at = time.time()
        elif screen in (NEARLY_DONE, DONT_FORGET_YES, PREVIEW_FINISH):
            _tap(driver, src, rid=P + screen)
        elif screen == SHUTTER:
            if "Please try again" in src:
                raise SystemExit("The scanner says the device is not flat (\"Please try again\"): lay the phone flat.")
            if time.time() - shutter_at > 8:
                _tap(driver, src, rid=P + SHUTTER)
                shutter_at = time.time()
        elif screen == RECEIPT_TAB:
            _tap(driver, src, rid=P + RECEIPT_TAB)
        elif 'text="Log in"' in src or 'text="Sign up"' in src:
            raise SystemExit("The app is not logged in: log in with the account first.")
        elif time.time() - last_known > 15:
            # Unknown for long (the photo processing after the shutter is short): go back once.
            driver.back()
            last_known = time.time()
        time.sleep(0.05)
    raise SystemExit("The upload did not reach 'Thanks' in time (screen: see artifacts/runs/approve_receipt_last.xml).")


def snap_receipts(count, device=None, keep_appium=False):
    """Snaps `count` receipts; returns [(phase, seconds)]."""
    prof = json.loads(PROFILE.read_text(encoding="utf-8"))
    caps = dict(prof["capabilities"])
    device = pick_device(device)
    caps.update({"appium:udid": device, "appium:noReset": True, "appium:autoLaunch": False,
                 # UiAutomator2 server and settings app are on the device already; the flow polls the screen itself.
                 "appium:skipServerInstallation": True, "appium:skipDeviceInitialization": True,
                 "appium:skipUnlock": True, "appium:settings[waitForIdleTimeout]": 0})
    url = prof.get("appium_server", "http://127.0.0.1:4723")
    # The app starts while Appium and its session start.
    subprocess.Popen(["adb", "-s", device, "shell", "monkey", "-p", caps["appium:appPackage"], "-c",
                      "android.intent.category.LAUNCHER", "1"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    phases, t = [], time.time()
    proc = start_appium(url, keep_appium)
    phases.append(("appium", time.time() - t))
    driver = None
    try:
        t = time.time()
        try:
            driver = webdriver.Remote(url, options=UiAutomator2Options().load_capabilities(caps))
        except Exception:
            # First use on a device: the UiAutomator2 server is not installed yet.
            caps["appium:skipServerInstallation"] = False
            driver = webdriver.Remote(url, options=UiAutomator2Options().load_capabilities(caps))
        phases.append(("session", time.time() - t))
        for i in range(count):
            t = time.time()
            try:
                snap_one(driver)
            except SystemExit:
                (ROOT / "artifacts" / "runs").mkdir(parents=True, exist_ok=True)
                (ROOT / "artifacts" / "runs" / "approve_receipt_last.xml").write_text(driver.page_source, encoding="utf-8")
                raise
            phases.append((f"snap {i + 1}", time.time() - t))
            print(f"Snapped and submitted receipt {i + 1}/{count} ({time.time() - t:.1f} s)")
    finally:
        t = time.time()
        if driver:
            driver.quit()
        stop_appium(proc)
        _adb(device, "shell", "settings", "put", "system", "accelerometer_rotation", "0")
        phases.append(("cleanup", time.time() - t))
    return phases
