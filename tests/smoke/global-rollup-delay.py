"""Observe the real clipping timers of an inherited and an explicitly configured fence."""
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
def clipped(hwnd):
    rect = w.RECT()
    return region(hwnd, c.byref(rect)) > 1 and 0 < rect.bottom - rect.top < 100

with tempfile.TemporaryDirectory() as tmp:
    profile = Path(tmp)
    files = profile / "files"
    files.mkdir()
    fences = [{"id": str(i), "title": str(i), "rect": {"x": 100 + 290*i, "y": 120, "width": 260, "height": 220},
               "auto_collapse": True, "tabs": [{"tab_id": "files", "target_path": str(files), "is_mapped_folder": True}]}
              for i in (0, 1)]
    fences[1]["auto_collapse_delay_ms"] = 500
    path = profile / "layout.json"
    path.write_text(json.dumps({"version": 2, "displays": [{"device_id": "fixture",
        "resolution": {"width":1920, "height":1080}, "fences":fences}]}), encoding="utf8")
    def set_delay(proc, tray):
        assert rules.post(tray, 0x111, 12, 0)
        dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(rules.SETTINGS))
        select_page(dialog, APPEARANCE)
        control = child(dialog, 250)
        assert send(control, 0x147, 0, 0) == 1
        send(control, 0x14e, 2, 0)
        rules.close(proc, dialog, 1)
        assert json.loads(path.read_text(encoding="utf8"))["theme"]["auto_collapse_delay_ms"] == 1000
    def observe(proc, tray):
        hwnds = [rules.wait_for(lambda i=i: rules.windows(proc.pid).get(("DeskKit.DesktopFence","↗ "+str(i)))) for i in (0,1)]
        send(tray, 0x111, 5, 0)  # Hide both, clearing any startup timers.
        first = time.monotonic()
        send(tray, 0x111, 5, 0)  # Show both and arm their individual timers.
        measured = {}
        while len(measured) != 2 and time.monotonic()-first < 3:
            for i, hwnd in enumerate(hwnds):
                if i not in measured and clipped(hwnd): measured[i] = time.monotonic()-first
            time.sleep(.008)
        assert len(measured) == 2 and measured[0] - measured[1] > .30, measured
        print("clip onset (ms): inherited=%.1f override=%.1f" % (measured[0]*1000, measured[1]*1000))
    rules.run(profile, files, set_delay)
    rules.run(profile, files, observe)
