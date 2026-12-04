"""Compare real visible widget working sets with the same portable native fixture."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import shutil
import subprocess
import tempfile
import time

from calendar_window import api, child, is_window, owned, publish, root, send, text
from portable_fixture import prepare_empty_layout

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--baseline", type=Path, required=True, help="Baseline Native AOT publish directory")
parser.add_argument("--candidate", type=Path, default=root / "DeskKit.App" / publish)
parser.add_argument("--runs", type=int, default=3)
args = parser.parse_args()

class Counters(c.Structure):
    _fields_ = [("size", w.DWORD), ("faults", w.DWORD)] + [
        (name, c.c_size_t) for name in ("peak", "working", "peak_paged", "paged", "peak_nonpaged",
                                       "nonpaged", "pagefile", "peak_pagefile", "private")]

memory = c.WinDLL("psapi", use_last_error=True).GetProcessMemoryInfo
memory.restype = w.BOOL
memory.argtypes = [w.HANDLE, c.POINTER(Counters), w.DWORD]

redraw_window = api("RedrawWindow", w.BOOL, w.HWND, c.c_void_p, w.HANDLE, w.UINT)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
set_window_pos = api("SetWindowPos", w.BOOL, w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT)

def sample(process):
    totals = Counters(size=c.sizeof(Counters))
    assert memory(int(process._handle), c.byref(totals), totals.size)
    return totals.working, totals.private

def edit(control, text, message):
    data = c.create_unicode_buffer(text)
    send(control, message, 1 if message == 0xC2 else 0, c.addressof(data))

def measure(source):
    with tempfile.TemporaryDirectory(prefix="DeskKit-widget-graphics-idle-") as private:
        target = Path(private)
        prepare_empty_layout(target)
        (target / "portable.flag").touch()
        for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
            shutil.copy2(source / name, target / name)
        process = subprocess.Popen([target / "DeskKit.exe"], cwd=target)
        try:
            tray = owned(process, "DeskKit.Tray")
            send(tray, 0x111, 9, 0)
            note = owned(process, "DeskKit.Note", descendants=True)
            edit(child(note, 302), "**静置后仍能绘制**  Desktop notes", 0xC2)
            send(note, 0x112, 0x3300, 0)
            preview = child(note, 308)
            send(tray, 0x111, 7, 0)
            todo = owned(process, "#32770", "待办", descendants=True)
            edit(child(todo, 102), "可见待办内容", 0xC)
            send(child(todo, 102), 0x102, 13, 0)
            todo_list = child(todo, 104)
            assert send(todo_list, 0x18B, 0, 0) == 1
            send(tray, 0x111, 10, 0)
            calendar = owned(process, "#32770", "桌面月历", descendants=True)
            visuals = ((note, preview), (todo, todo_list), (calendar, child(calendar, 110)))
            for (hwnd, control), x in zip(visuals, (40, 440, 870)):
                send(hwnd, 0x112, 0x1140, 0)
                assert set_window_pos(hwnd, None, x, 50, 0, 0, 0x15)
                assert visible(hwnd) and visible(control)
                assert redraw_window(hwnd, None, None, 0x185)  # INVALIDATE | ERASE | ALLCHILDREN | UPDATENOW
            hot = sample(process)
            time.sleep(5)
            idle = sample(process)
            started = time.perf_counter_ns()
            for hwnd, control in visuals:
                assert redraw_window(hwnd, None, None, 0x185)
                assert visible(control)
            elapsed = (time.perf_counter_ns() - started) / 1e6
            assert text(preview) == "静置后仍能绘制  Desktop notes"
            assert send(todo_list, 0x18B, 0, 0) == 1
            assert text(child(calendar, 110))
            send(calendar, 0x10, 0, 0)
            assert not is_window(calendar)
            assert redraw_window(todo, None, None, 0x185)
            assert visible(todo_list) and send(todo_list, 0x18B, 0, 0) == 1
            send(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
            return hot, idle, elapsed
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()

for run in range(1, args.runs + 1):
    for label, binary in (("base", args.baseline), ("new", args.candidate)):
        (hot_working, hot_private), (idle_working, idle_private), redraw = measure(binary)
        print(f"run={run} {label} hot_ws={hot_working} hot_private={hot_private} idle_ws={idle_working} "
              f"idle_private={idle_private} redraw_ms={redraw:.1f}", flush=True)
