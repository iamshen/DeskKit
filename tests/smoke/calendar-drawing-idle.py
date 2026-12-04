"""Verify that reopening the native calendar rearms its drawing idle release."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import subprocess
import tempfile
import time

from calendar_window import api, child, count_cell_color, is_window, owned, publish, root, send, text

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--app", type=Path, default=root / "DeskKit.App" / publish / "DeskKit.exe")
args = parser.parse_args()

ps = c.WinDLL("psapi", use_last_error=True)
enumerate_modules = ps.EnumProcessModulesEx
enumerate_modules.restype = w.BOOL
enumerate_modules.argtypes = [w.HANDLE, c.POINTER(w.HMODULE), w.DWORD, c.POINTER(w.DWORD), w.DWORD]
module_name = ps.GetModuleBaseNameW
module_name.restype = w.DWORD
module_name.argtypes = [w.HANDLE, w.HMODULE, w.LPWSTR, w.DWORD]
redraw = api("RedrawWindow", w.BOOL, w.HWND, c.c_void_p, w.HANDLE, w.UINT)

def has_directwrite(process):
    modules = (w.HMODULE * 512)()
    required = w.DWORD()
    handle = int(process._handle)
    assert enumerate_modules(handle, modules, c.sizeof(modules), c.byref(required), 3)
    assert required.value <= c.sizeof(modules)
    name = c.create_unicode_buffer(256)
    return any(module_name(handle, module, name, len(name)) and name.value.lower() == "dwrite.dll"
               for module in modules[:required.value // c.sizeof(w.HMODULE)])

def wait_for_idle_release(process):
    deadline = time.monotonic() + 4
    while time.monotonic() < deadline:
        if not has_directwrite(process):
            return
        time.sleep(.03)
    raise AssertionError("Reopened calendar retained DirectWrite while visible and idle")

with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-drawing-idle-") as data:
    process = subprocess.Popen([args.app, "--preview-calendar", data])
    try:
        tray = owned(process, "DeskKit.Tray")
        for attempt in range(2):
            send(tray, 0x111, 10, 0)
            panel = owned(process, "#32770", "桌面月历")
            today = next(child(panel, i) for i in range(100, 142) if "今天 已选择" in text(child(panel, i)))
            assert redraw(today, None, None, 0x101)  # RDW_INVALIDATE | RDW_UPDATENOW
            assert has_directwrite(process), "Forced native date paint did not load DirectWrite"
            if attempt:
                wait_for_idle_release(process)
                colors = count_cell_color(today, lambda r, g, b: b > 180 and b - r > 100)
                assert colors > 0, "The visible today ring did not repaint"
            send(panel, 0x10, 0, 0)
            assert not is_window(panel)
        send(tray, 0x111, 2, 0)
        assert process.wait(timeout=5) == 0
    finally:
        if process.poll() is None:
            process.kill()
            process.wait()
print("PASS: close before idle, reopen, visible DirectWrite release and real date repaint")
