"""Run from the repository root with the published App as the only argument."""
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import time
import uuid

sys.path.insert(0, str(Path("tests/smoke").resolve()))
fence = import_module("fence-refresh")
startup = import_module("fence-startup-pairs")
assert fence.set_dpi(w.HANDLE(-4))
with tempfile.TemporaryDirectory(prefix="DeskKit-icon-utf8-") as temp:
    root = Path(temp)
    folder = root / "图标 📁"
    folder.mkdir()
    title = uuid.uuid4().hex
    placement = dict(id="probe", title=title, rect=dict(x=120, y=120, width=320, height=240),
                     tabs=[dict(tab_id="mapped", target_path=str(folder), is_mapped_folder=True)])
    layout = dict(version=2, theme=dict(mode="light", global_opacity=1),
                  displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080), fences=[placement])])
    (root / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
    proc = subprocess.Popen([sys.argv[1], "--preview-fences", root, "--trace-frames"],
                            creationflags=subprocess.DETACHED_PROCESS, stdout=subprocess.PIPE, text=True, encoding="utf-8")
    view = None
    try:
        hwnd = startup.host.wait_for(lambda: fence.find_window("DeskKit.DesktopFence", "↗ " + title), "No fence")
        startup.host.wait_for(lambda: startup.host.visible(hwnd), "Not visible")
        view = fence.Preview(proc, hwnd)
        view.submitted(0, 0)
        for trial in range(5):
            item = folder / f"文件📁-{trial}.txt"
            start = fence.ticks()
            item.write_bytes(b"sample")
            view.submitted(start, trial + 1, trial + 1)
            time.sleep(.08)
        print("PASS: five complete icons")
        assert fence.post(hwnd, 0x0010, 0, 0) and proc.wait(5) == 0

    finally:
        if view:
            view.close()
        if proc.poll() is None:
            proc.terminate()
            proc.wait()
