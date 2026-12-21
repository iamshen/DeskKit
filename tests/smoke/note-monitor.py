"""Exercise manual monitor choice and missing-device fallback with native note windows."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from contextlib import closing
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, child, owned, process_windows, publish, root, send
from portable_fixture import prepare_empty_layout

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--mounted", action="store_true", help="Use the real host with a portable empty fence layout")
parser.add_argument("--package", type=Path, help="Extracted portable package directory")
args = parser.parse_args()

source = args.package.resolve() if args.package else root / "DeskKit.App" / publish
message = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
check = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
get_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
position = api("SetWindowPos", w.BOOL, w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
monitor = api("MonitorFromWindow", w.HANDLE, w.HWND, w.DWORD)
assert api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)(-4)

class MonitorInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("monitor", w.RECT), ("work", w.RECT), ("flags", w.DWORD)]

monitor_info = api("GetMonitorInfoW", w.BOOL, w.HANDLE, c.POINTER(MonitorInfo))

def frame(hwnd):
    rect = w.RECT()
    assert get_rect(hwnd, c.byref(rect))
    return rect.left, rect.top, rect.right, rect.bottom

def notes(proc):
    return [note for note in process_windows(proc.pid, "DeskKit.Note") if visible(note)]

def wait(check):
    until = time.monotonic() + 4
    while time.monotonic() < until:
        if value := check():
            return value
        time.sleep(.025)
    raise AssertionError("Expected native state did not appear")

def open_picker(proc, note):
    assert message(note, 0x112, 0x1150, 0)
    dialog = owned(proc, "#32770", "固定便签显示器")
    return dialog, child(dialog, 341)

def modeless_reply(picker, action=1):
    assert message(child(picker, action), 0xF5, 0, 0)

def label(listing, index):
    value = c.create_unicode_buffer(256)
    send(listing, 0x189, index, c.addressof(value))
    return value.value

def checked(note):
    return check(menu(note, False), 0x1150, 0) == 8

def edit_note(hwnd, contents):
    value = c.create_unicode_buffer(contents)
    send(child(hwnd, 302), 0xC2, 1, c.addressof(value))

missing = "monitor:DeskKit.disconnected.test"
with tempfile.TemporaryDirectory(prefix="DeskKit-note-monitor-") as temporary:
    target = Path(temporary)
    if args.mounted:
        prepare_empty_layout(target)
        (target / "portable.flag").touch()
        for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
            shutil.copy2(source / name, target / name)
        data = target / "data"
        command = [target / "DeskKit.exe"]
    else:
        data = target
        command = [source / "DeskKit.exe", "--preview-notes", data]

    for phase in range(3):
        proc = subprocess.Popen(command, cwd=target)
        try:
            tray = owned(proc, "DeskKit.Tray")
            if phase == 0:
                send(tray, 0x111, 9, 0)
                first = wait(lambda: next(iter(notes(proc)), None))
                edit_note(first, "固定显示器")
                send(tray, 0x111, 9, 0)
                second = wait(lambda: next((n for n in notes(proc) if n != first), None))
                before = frame(first)
                dialog, listing = open_picker(proc, first)
                assert send(listing, 0x18B, 0, 0) >= 2
                index = next(i for i in range(send(listing, 0x18B, 0, 0)) if label(listing, i).startswith("主显示器"))
                send(listing, 0x186, index, 0)
                modeless_reply(dialog, 2)
                wait(lambda: not visible(dialog))
                assert not checked(first)
                dialog, listing = open_picker(proc, first)
                send(listing, 0x186, index, 0)
                modeless_reply(dialog)
                wait(lambda: checked(first))
                assert not checked(second)
            else:
                first = wait(lambda: next((n for n in notes(proc) if checked(n)), None))
                dialog, listing = open_picker(proc, first)
                selected = send(listing, 0x188, 0, 0)
                if phase == 1:
                    assert label(listing, selected).startswith("主显示器")
                    assert frame(first) == before
                    modeless_reply(dialog, 2)
                else:
                    assert label(listing, selected) == "保留原显示器（未连接）"
                    info = MonitorInfo(size=c.sizeof(MonitorInfo))
                    assert monitor_info(monitor(first, 0), c.byref(info)) and info.flags & 1
                    assert frame(first)[2:] == (info.work.right, info.work.bottom)
                    modeless_reply(dialog, 2)
                    wait(lambda: not visible(dialog))
                    x, y, right, bottom = frame(first)
                    assert position(first, None, x - 100, y - 100, right - x, bottom - y, 0x14)
                    send(first, 0x232, 0, 0)
                    with closing(sqlite3.connect(data / "deskkit.db")) as conn:
                        assert conn.execute("select pinned_display,pos_x,pos_y from notes where content_markdown='固定显示器'").fetchone() == (missing, 65535, 65535)
                    send(tray if args.mounted else first, 0x007E, 0, 0)
                    assert frame(first)[2:] == (info.work.right, info.work.bottom)
                    dialog, listing = open_picker(proc, first)
                    send(listing, 0x186, 0, 0)
                    modeless_reply(dialog)
                    wait(lambda: not checked(first))
                wait(lambda: not visible(dialog))
            send(tray, 0x111, 2, 0)
            assert proc.wait(timeout=5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()

        with closing(sqlite3.connect(data / "deskkit.db")) as conn:
            pin, = conn.execute("select pinned_display from notes where content_markdown='固定显示器'").fetchone()
            assert pin.startswith("monitor:") == (phase < 2)
            assert not conn.execute("select pinned_display from notes where content_markdown=''").fetchone()[0].startswith("monitor:")
            if phase == 1:
                conn.execute("update notes set pinned_display=?,pos_x=65535,pos_y=65535 where content_markdown='固定显示器'", (missing,))
                conn.commit()

print(f"PASS: real monitor picker, cancel, persisted target, bounded primary fallback, topology notification and unpin. mounted={args.mounted}")
