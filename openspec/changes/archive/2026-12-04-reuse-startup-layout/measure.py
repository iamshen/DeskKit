"""Compare normal host read counts with and without a large preserved layout extension."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time

sys.path.insert(0, str(Path.cwd() / "tests/smoke"))
from calendar_window import api, owned, send
from portable_fixture import prepare_empty_layout

register = api("RegisterHotKey", w.BOOL, w.HWND, c.c_int, w.UINT, w.UINT)
unregister = api("UnregisterHotKey", w.BOOL, w.HWND, c.c_int)
class Counters(c.Structure):
    _fields_ = [(name, c.c_ulonglong) for name in ("reads", "writes", "other", "read_bytes", "written", "other_bytes")]
io = c.WinDLL("kernel32", use_last_error=True).GetProcessIoCounters
io.argtypes = [w.HANDLE, c.POINTER(Counters)]
io.restype = w.BOOL

def available(mods, key):
    if register(None, 37, mods, ord(key)):
        assert unregister(None, 37)
        return True
    assert c.get_last_error() == 1409
    return False

def measure(exe, extra, value, mods, key):
    assert available(mods, key)
    with tempfile.TemporaryDirectory(prefix="DeskKit-layout-startup-") as directory:
        home = Path(directory)
        prepare_empty_layout(home)
        for src in (exe, exe.with_name("DeskKit.Guard.exe"), *exe.parent.glob("*.dll")):
            shutil.copy2(src, home / src.name)
        (home / "portable.flag").touch()
        layout = home / "data/layout.json"
        doc = json.loads(layout.read_bytes())
        doc.update(theme={"search_hotkey":value}, extension="x" * extra)
        layout.write_text(json.dumps(doc), encoding="utf-8")
        with subprocess.Popen([home / "DeskKit.exe"], cwd=home) as proc:
            try:
                tray = owned(proc, "DeskKit.Tray")
                deadline = time.monotonic() + 5
                while available(mods, key):
                    assert time.monotonic() < deadline, "The requested global chord was not registered"
                    time.sleep(.01)
                send(tray, 0, 0, 0)
                counts = Counters()
                assert io(int(proc._handle), c.byref(counts))
                send(tray, 0x111, 2, 0)
                assert proc.wait(timeout=5) == 0 and available(mods, key)
                return counts.read_bytes
            finally:
                if proc.poll() is None:
                    proc.kill()

parser = argparse.ArgumentParser()
parser.add_argument("--baseline", type=Path, required=True)
parser.add_argument("--candidate", type=Path, required=True)
args = parser.parse_args()
for label, exe in (("baseline", args.baseline), ("candidate", args.candidate)):
    for n in (0, 2**21):
        print(label, n, measure(exe.resolve(), n, "Ctrl+Alt+K", 3, "K"), flush=True)
print("invalid chord falls back to Alt+X", measure(args.candidate.resolve(), 0, "not-a-chord", 1, "X"))
