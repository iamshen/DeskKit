"""Run from the repository root with the published App as the only argument."""
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time
import uuid

sys.path.insert(0, str(Path("tests/smoke").resolve()))
fence = import_module("fence-refresh")
startup = import_module("fence-startup-pairs")
sys.path.insert(0, str(Path("openspec/changes/archive/2026-12-05-release-idle-icon-reader").resolve()))
inspect = import_module("icon-worker-handles").handles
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
                            stdout=subprocess.PIPE, text=True, encoding="utf-8")
    view = None
    try:
        hwnd = startup.host.wait_for(lambda: fence.find_window("DeskKit.DesktopFence", "↗ " + title), "No fence")
        startup.host.wait_for(lambda: startup.host.visible(hwnd), "Not visible")
        view = fence.Preview(proc, hwnd)
        view.submitted(0, 0)
        initial = None
        icons = set()
        for trial in range(10):
            item = folder / f"文件📁-{trial}.txt"
            start = fence.ticks()
            item.write_bytes(b"sample")
            view.submitted(start, 1, 1)
            time.sleep(.1)
            label, icon = view.capture()
            assert len(set(label)) > 4 and len(set(icon)) > 4
            icons.add(sha256(icon).hexdigest())
            pid, = startup.icon_workers(proc.pid)
            hot = inspect(int(proc._handle), pid)
            assert hot["child"] and len(hot["pipes"]) >= 2
            if trial % 2 == 0:
                os.kill(pid, 17)
            startup.host.wait_for(lambda: not startup.icon_workers(proc.pid), "Worker did not exit")
            start = fence.ticks()
            item.unlink()
            view.submitted(start, 0)
            time.sleep(.25)
            idle = inspect(int(proc._handle), pid)
            print(json.dumps(dict(trial=trial, pid=pid, forced=trial % 2 == 0, hot=hot, idle=idle)), flush=True)
            if initial is None:
                initial = idle
            assert not idle["child"] and len(idle["pipes"]) == len(initial["pipes"]), (idle, initial)
            assert len(hot["pipes"]) == len(idle["pipes"]) + 2
        assert len(icons) == 1
        assert fence.post(hwnd, 0x0010, 0, 0) and proc.wait(5) == 0
        print("PASS", icons.pop())
    finally:
        if view:
            view.close()
        if proc.poll() is None:
            proc.terminate()
            proc.wait()
