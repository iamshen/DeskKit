"""Measure fresh native processes in private portable directories without changing Explorer preferences."""
from contextlib import contextmanager
import argparse
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import subprocess
import tempfile
import time
from zipfile import ZipFile

from portable_fixture import prepare_empty_layout
from calendar_window import api, owned, send

respond = api("SendMessageTimeoutW", c.c_ssize_t, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t,
              w.UINT, w.UINT, c.POINTER(c.c_size_t))

def measure(target, restore):
    cli = target / "deskkit-cli.exe"
    started = time.perf_counter_ns()
    proc = subprocess.Popen([target / "DeskKit.exe"], cwd=target.parent)
    try:
        process_ms = (time.perf_counter_ns() - started) / 1e6
        tray = owned(proc, "DeskKit.Tray")
        window_ms = (time.perf_counter_ns() - started) / 1e6
        result = c.c_size_t()
        assert respond(tray, 0, 0, 0, 2, 5000, c.byref(result)), "Tray did not respond"
        tray_ms = (time.perf_counter_ns() - started) / 1e6
        note_ms = None
        if restore:
            note = owned(proc, "DeskKit.Note", "启动验证", descendants=True)
            assert respond(note, 0, 0, 0, 2, 5000, c.byref(result)), "Restored note did not respond"
            note_ms = (time.perf_counter_ns() - started) / 1e6
        reply = json.loads(subprocess.check_output([cli, "--ping-host"], encoding="utf-8", timeout=5))
        assert reply["isWindow"] and reply["bottomLayer"], reply
        send(tray, 0x111, 2, 0)
        assert proc.wait(timeout=5) == 0
        return {"process_ms": round(process_ms, 1), "tray_found_ms": round(window_ms, 1), "tray_ms": round(tray_ms, 1), "restored_note_ms": None if note_ms is None else round(note_ms, 1),
                "parent": reply["parentClass"]}
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()

@contextmanager
def portable_directory():
    temporary = tempfile.TemporaryDirectory(prefix="DeskKit 初次启动 ")
    try:
        yield temporary.name
    finally:
        # Windows may still have the exited process image mapped briefly.
        for attempt in range(30):
            try:
                temporary.cleanup()
                break
            except PermissionError:
                if attempt == 29:
                    raise
                time.sleep(.1)

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("archive", type=Path)
args = parser.parse_args()
samples = []
with ZipFile(args.archive) as bundle:
    for run in range(3):
        with portable_directory() as temporary:
            target = Path(temporary)
            assert all(Path(name).name == name for name in bundle.namelist())
            bundle.extractall(target)
            assert not (target / "data").exists()
            prepare_empty_layout(target)
            fresh = measure(target, False)
            subprocess.run([target / "deskkit-cli.exe", "--note", target / "data", "add", "启动验证", "恢复测试"],
                           capture_output=True, check=True)
            restored = measure(target, True)
            samples.append({"trial": run + 1, "first": fresh, "restored": restored})
print(json.dumps(samples, indent=2))
assert all(max(s["first"]["tray_ms"], s["restored"]["tray_ms"], s["restored"]["restored_note_ms"]) < 500
           for s in samples), "One or more process startup samples exceeded 500 ms"
