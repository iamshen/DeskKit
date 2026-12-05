"""Measure paired or integrated MSIs in an isolated Windows Sandbox."""
import argparse
import ctypes as c
import hashlib
import importlib
import json
import os
from pathlib import Path
import subprocess
import sys

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--integrated", action="store_true", help="Measure one integrated.msi run and verify real reminders")
args = parser.parse_args()
assert os.environ["USERNAME"].casefold() == "wdagutilityaccount"
fixture, output = Path(r"C:\fixture"), Path(r"C:\results")
sys.path.insert(0, str(fixture / "tests"))
installed = importlib.import_module("installed-desktop-performance")
from working_set_pages import pages

polling = importlib.import_module("installed-reminder-polling")
original_memory = installed.probe.memory

def measured_memory(process, guard):
    result = original_memory(process, guard)
    io = polling.snapshot(process)
    result.update(read_operations=io["read_operations"], read_bytes=io["read_bytes"])
    return result

installed.probe.memory = measured_memory

place_visible = installed.probe.place_visible

def place_tallest_first(fence, panels):
    def height(hwnd):
        _, top, _, bottom = installed.probe.bounds(hwnd)
        return bottom - top
    place_visible(fence, sorted(panels, key=height, reverse=True))

installed.probe.visible_widgets.__globals__.update(place_visible=place_tallest_first, memory=measured_memory)

local = Path(os.environ["LOCALAPPDATA"])
app = local / "Programs/DeskKit/DeskKit.exe"
cli = app.with_name("deskkit-cli.exe")
data, cache = Path(os.environ["APPDATA"]) / "DeskKit", local / "DeskKit"
workspace = Path.home() / "HorizonFixture"
workspace.mkdir()
desktop = workspace / "Desktop"
installed.redirect_desktop(desktop)
for i in range(12):
    (desktop / f"z{i:02d}.txt").write_text("DeskKit Windows Sandbox fixture", encoding="utf-8")
previous = installed.probe.probe["set_dpi"](c.c_void_p(-4))
assert previous
# Allow the Sandbox client to negotiate its real display before starting a timed process.
import time
from ctypes import wintypes as w
area = w.RECT()
for attempt in range(90):
    assert installed.probe.system_info(0x30, 0, c.byref(area), 0)
    if attempt % 10 == 0:
        print("Guest work area", area.right, area.bottom, flush=True)
    if area.right - area.left >= 1400 and area.bottom - area.top >= 750:
        break
    time.sleep(1)
else:
    raise RuntimeError("Guest display cannot fit the existing four-window fixture")
try:
    variants = ("integrated",) if args.integrated else ("baseline", "candidate", "candidate", "baseline")
    result_name = "integrated.jsonl" if args.integrated else "pairs.jsonl"
    with (output / result_name).open("x", encoding="utf-8") as results:
        for index, name in enumerate(variants):
            msi = fixture / (name + ".msi")
            subprocess.run(["msiexec", "/i", msi, "/qn", "/norestart"], check=True)
            try:
                assert not data.exists() and not cache.exists()
                installed.seed(cli, data, desktop)
                result = installed.measure(app, cli, cache, desktop, index >= 2, pages,
                                           capture_window_phases=False, idle_series=True)
                result.update(variant=name, sha256=hashlib.sha256(app.read_bytes()).hexdigest(),
                              windows_build=sys.getwindowsversion().build)
                print(json.dumps(result, ensure_ascii=False), file=results, flush=True)
                data.rename(workspace / f"data-{index}")
                cache.rename(workspace / f"cache-{index}")
            finally:
                subprocess.run(["msiexec", "/x", msi, "/qn", "/norestart"], check=True)
        reminder_msi = fixture / ("integrated.msi" if args.integrated else "candidate.msi")
        subprocess.run(["msiexec", "/i", reminder_msi, "/qn", "/norestart"], check=True)
        subprocess.run([sys.executable, "-X", "utf8", "-B", fixture / "tests/reminder-source-wake.py",
                        "--output", output / "reminder-wake.json"], check=True)
finally:
    installed.probe.probe["set_dpi"](previous)
