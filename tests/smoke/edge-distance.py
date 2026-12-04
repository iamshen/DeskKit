"""Check edge distance on an isolated mapped fence six DIP from the work area."""
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import tempfile
import time

from calendar_window import api, child, send
from settings_window import APPEARANCE, select_page

rules = import_module("rules-policy")
region = api("GetWindowRgnBox", c.c_int, w.HWND, c.POINTER(w.RECT))
get_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
get_dpi = api("GetDpiForWindow", w.UINT, w.HWND)
work = w.RECT()
assert c.windll.user32.SystemParametersInfoW(0x30, 0, c.byref(work), 0)

with tempfile.TemporaryDirectory() as tmp:
    profile = Path(tmp)
    files = profile / "files"
    files.mkdir()
    path = profile / "layout.json"
    fence = {"id": "edge", "title": "edge", "rect": {"x": 6, "y": 140, "width": 260, "height": 200},
             "edge_auto_hide": True, "tabs": [{"tab_id": "files", "target_path": str(files), "is_mapped_folder": True}]}
    path.write_text(json.dumps({"version": 2, "displays": [{"device_id": "fixture", "resolution": {"width": 1920, "height": 1080}, "fences": [fence]}]}), encoding="utf8")

    def window(proc):
        return rules.wait_for(lambda: rules.windows(proc.pid).get(("DeskKit.DesktopFence", "↗ edge")))

    def strip_width(hwnd):
        box = w.RECT()
        return box.right - box.left if region(hwnd, c.byref(box)) > 1 else 0

    def configure(proc, tray):
        hwnd = window(proc)
        frame = w.RECT()
        assert get_rect(hwnd, c.byref(frame))
        scale = get_dpi(hwnd) / 96
        assert abs(frame.left - work.left - 6 * scale) <= 1, (frame.left, work.left, scale)
        time.sleep(1.2)
        assert strip_width(hwnd) != round(4 * scale)
        assert rules.post(tray, 0x111, 12, 0)
        dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(rules.SETTINGS))
        select_page(dialog, APPEARANCE)
        control = child(dialog, 252)
        assert send(control, 0x147, 0, 0) == 0
        send(control, 0x14e, 2, 0)
        rules.close(proc, dialog, 1)
        assert json.loads(path.read_text(encoding="utf8"))["theme"]["edge_distance_dip"] == 8
        rules.wait_for(lambda: strip_width(hwnd) == round(4 * scale))

    def restarted(proc, tray):
        hwnd = window(proc)
        rules.wait_for(lambda: strip_width(hwnd) == round(4 * get_dpi(hwnd) / 96))
        print(f"PASS: gap 6 DIP, default expanded, 8 DIP live and restarted strip {strip_width(hwnd)} px")

    rules.run(profile, files, configure)
    rules.run(profile, files, restarted)
