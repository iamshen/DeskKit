"""Verify rollup and edge exposure through the released native note windows."""
import ctypes as c
from ctypes import wintypes as w
from contextlib import closing
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, child, find, owned, owner, publish, root, send

exe = root / "DeskKit.App" / publish / "DeskKit.exe"
visible = api("IsWindowVisible", w.BOOL, w.HWND)
bounds = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
get_region = api("GetWindowRgn", c.c_int, w.HWND, w.HANDLE)
get_dpi = api("GetDpiForWindow", w.UINT, w.HWND)
position = api("SetWindowPos", w.BOOL, w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT)
monitor = api("MonitorFromWindow", w.HANDLE, w.HWND, w.DWORD)
pointer = api("WindowFromPoint", w.HWND, w.POINT)
screen = api("ClientToScreen", w.BOOL, w.HWND, c.POINTER(w.POINT))
menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
check = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
cursor = api("GetCursorPos", w.BOOL, c.POINTER(w.POINT))
assert api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)(-4)

gdi = c.WinDLL("gdi32")
def gdi_api(name, restype, *argtypes):
    fn = getattr(gdi, name)
    fn.restype, fn.argtypes = restype, argtypes
    return fn

region = gdi_api("CreateRectRgn", w.HANDLE, c.c_int, c.c_int, c.c_int, c.c_int)
region_box = gdi_api("GetRgnBox", c.c_int, w.HANDLE, c.POINTER(w.RECT))
release = gdi_api("DeleteObject", w.BOOL, w.HANDLE)

class MonitorInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("monitor", w.RECT), ("work", w.RECT), ("flags", w.DWORD)]

info = api("GetMonitorInfoW", w.BOOL, w.HANDLE, c.POINTER(MonitorInfo))

def as_tuple(r):
    return r.left, r.top, r.right, r.bottom

def frame(note):
    rect = w.RECT()
    assert bounds(note, c.byref(rect))
    return as_tuple(rect)

def clipped(note):
    shape = region(0, 0, 0, 0)
    try:
        if not get_region(note, shape):
            return None
        rect = w.RECT()
        assert region_box(shape, c.byref(rect))
        return as_tuple(rect)
    finally:
        release(shape)

def await_state(check, reason):
    end = time.monotonic() + 4
    while time.monotonic() < end:
        if value := check():
            return value
        time.sleep(.015)
    raise AssertionError(reason)

def assert_title_only(note, full):
    origin = w.POINT()
    assert screen(note, c.byref(origin))
    assert clipped(note) == (0, 0, full[2] - full[0], origin.y - full[1] + round(32 * get_dpi(note) / 96)), clipped(note)
    assert not visible(child(note, 302)) and not visible(child(note, 303))
    assert visible(child(note, 307))
    assert frame(note) == full

def notes(process):
    result = []
    window = None
    while window := find(None, window, "DeskKit.Note", None):
        pid = w.DWORD()
        owner(window, c.byref(pid))
        if pid.value == process.pid and visible(window):
            result.append(window)
    return result

with tempfile.TemporaryDirectory(prefix="DeskKit-note-rollup-") as data:
    data = Path(data)
    for phase in range(2):
        process = subprocess.Popen([exe, "--preview-notes", data])
        try:
            tray = owned(process, "DeskKit.Tray")
            if phase == 0:
                send(tray, 0x111, 9, 0)
                note = owned(process, "DeskKit.Note")
                send(tray, 0x111, 9, 0)
                second = await_state(lambda: next((n for n in notes(process) if n != note), None), "second note")
                full = frame(note)
                send(note, 0x112, 0x1120, 0)
                assert_title_only(note, full)
                assert visible(child(second, 302)) and clipped(second) is None
                send(note, 0x112, 0x1120, 0)
                assert visible(child(note, 302)) and clipped(note) is None and frame(note) == full
                dimensions = MonitorInfo(size=c.sizeof(MonitorInfo))
                assert info(monitor(note, 2), c.byref(dimensions))
                work = dimensions.work
                send(note, 0x112, 0x1130, 0)
                assert check(menu(note, False), 0x1130, 0) == 8
                assert check(menu(second, False), 0x1130, 0) == 0
                strip = round(4 * get_dpi(note) / 96)
                width, height = full[2] - full[0], full[3] - full[1]
                placements = [
                    ((work.left + 30, work.top), (0, 0, width, strip), (width // 2, strip // 2)),
                    ((work.left, work.top + 300), (0, 0, strip, height), (strip // 2, height // 2)),
                    ((work.right - width, work.top + 300), (width - strip, 0, width, height), (width - strip // 2, height // 2)),
                ]
                physical_cursor_available = bool(cursor(c.byref(w.POINT())))
                for (x, y), shape, (px, py) in placements:
                    assert position(note, None, x, y, width, height, 0x14)
                    send(note, 0x232, 0, 0)
                    send(note, 0x2A3, 0, 0)  # WM_MOUSELEAVE
                    await_state(lambda: clipped(note) == shape, f"edge strip {shape}; last={clipped(note)}")
                    if True:
                        assert pointer(w.POINT(x + px, y + py)) == note, (x + px, y + py)
                    start = time.monotonic()
                    send(note, 0xA0, 1, ((y + py) << 16) | ((x + px) & 65535))  # WM_NCMOUSEMOVE
                    time.sleep(.06)
                    assert clipped(note) == shape, "strip opened before the reveal delay"
                    await_state(lambda: clipped(note) is None, f"edge reveal {shape}")
                    assert time.monotonic() - start >= .10
                    assert frame(note) == (x, y, x + width, y + height)
                send(note, 0x112, 0x1120, 0)
                saved = frame(note)
                assert_title_only(note, saved)
            else:
                restored = await_state(lambda: notes(process) if len(notes(process)) == 2 else None, "restored notes")
                note = next(n for n in restored if not visible(child(n, 302)))
                assert_title_only(note, saved)
                assert check(menu(note, False), 0x1130, 0) == 8
                send(note, 0x112, 0x1120, 0)
                assert visible(child(note, 302)) and frame(note) == saved
                send(note, 0x112, 0x1130, 0)
                assert clipped(note) in (None, (0, 0, saved[2] - saved[0], saved[3] - saved[1]))
                assert check(menu(note, False), 0x1130, 0) == 0
            send(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
        with closing(sqlite3.connect(data / "deskkit.db")) as connection:
            assert connection.execute(
                "select is_collapsed,edge_auto_hide from notes order by is_collapsed,edge_auto_hide"
            ).fetchall() == [(0, 0), (1 - phase, 1 - phase)]

print(f"PASS: title strip, three native 4-DIP edge strips, delayed reveal, independent notes and restart. physical_cursor={physical_cursor_available}")
