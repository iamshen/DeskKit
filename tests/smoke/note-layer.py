"""Exercise desktop embedding and topmost in a real normal host with portable data and no fences."""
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

from calendar_window import assert_widget_icon_order, api, child, owned, process_windows, publish, root, send
from portable_fixture import prepare_empty_layout

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--package", type=Path, help="Extracted portable package directory")
source = parser.parse_args().package or root / "DeskKit.App" / publish
parent = api("GetAncestor", w.HWND, w.HWND, w.UINT)
long_ptr = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)
get_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
visible = api("IsWindowVisible", w.BOOL, w.HWND)
get_layer = api("GetLayeredWindowAttributes", w.BOOL, w.HWND, c.POINTER(w.DWORD),
                c.POINTER(c.c_ubyte), c.POINTER(w.DWORD))
get_menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
dpi_context = api("GetWindowDpiAwarenessContext", w.HANDLE, w.HWND)
equal_dpi_context = api("AreDpiAwarenessContextsEqual", w.BOOL, w.HANDLE, w.HANDLE)
assert api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)(-4)

def rect(hwnd):
    box = w.RECT()
    assert get_rect(hwnd, c.byref(box))
    return box.left, box.top, box.right, box.bottom

def wait(check, reason):
    end = time.monotonic() + 5
    while time.monotonic() < end:
        if value := check():
            return value
        time.sleep(.025)
    raise AssertionError(reason)

def registered_window(process, kind, title=None):
    return wait(
        lambda: next((n for n in process_windows(process.pid, kind, title) if visible(n)), None),
        f"Missing visible {kind} {title}"
    )

def opacity(note):
    alpha = c.c_ubyte()
    assert get_layer(note, None, c.byref(alpha), None)
    return alpha.value

def assert_layer(note, shell, topmost):
    assert visible(note)
    assert equal_dpi_context(dpi_context(note), -4), "Note lost per-monitor DPI v2"
    assert bool(long_ptr(note, -16) & 0x40000000) != topmost, hex(long_ptr(note, -16))
    assert bool(long_ptr(note, -20) & 8) == topmost, hex(long_ptr(note, -20))
    assert long_ptr(note, -20) & 0x80, "Missing WS_EX_TOOLWINDOW"
    assert (parent(note, 1) == shell) != topmost
    menu = get_menu(note, False)
    assert menu and menu_state(menu, 0x1140, 0) == (8 if topmost else 0)
    if not topmost:
        assert_widget_icon_order(note, shell)

def content(editor):
    value = c.create_unicode_buffer(64)
    send(editor, 0xD, len(value), c.addressof(value))
    return value.value

with tempfile.TemporaryDirectory(prefix="DeskKit-note-layer-") as temporary:
    target = Path(temporary)
    prepare_empty_layout(target)
    (target / "portable.flag").touch()
    for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
        shutil.copy2(source / name, target / name)
    for phase in range(2):
        process = subprocess.Popen([target / "DeskKit.exe"], cwd=target)
        try:
            tray = owned(process, "DeskKit.Tray")
            host = registered_window(process, "DeskKit.DesktopHost", "DeskKit")
            shell = parent(host, 1)
            assert shell
            if phase == 0:
                send(tray, 0x111, 9, 0)
                first = registered_window(process, "DeskKit.Note")
                editor = child(first, 302)
                send(editor, 0x102, ord("层"), 0)
                send(tray, 0x111, 9, 0)
                second = wait(
                    lambda: next((n for n in process_windows(process.pid, "DeskKit.Note")
                                  if n != first and visible(n)), None),
                    "Missing the other note",
                )
                assert_layer(first, shell, False)
                assert_layer(second, shell, False)
                assert content(editor) == "层"
                original = rect(first)
                initial_alpha = opacity(first)
                for expected in (True, False, True):
                    send(first, 0x112, 0x1140, 0)
                    assert_layer(first, shell, expected)
                    assert_layer(second, shell, False)
                    assert rect(first) == original and opacity(first) == initial_alpha
                    assert child(first, 302) == editor and content(editor) == "层"
                send(editor, 0x102, ord("级"), 0)
                assert content(editor) == "层级"
            else:
                windows = wait(
                    lambda: result if len(result := [n for n in process_windows(process.pid, "DeskKit.Note")
                                                       if visible(n)]) == 2 else None,
                    "Missing two restored notes",
                )
                # ShowWindow makes the HWND discoverable before restoration finishes.
                wait(lambda: sum(bool(long_ptr(n, -20) & 8) for n in windows) == 1,
                     "Expected exactly one restored topmost note")
                first, second = sorted(windows, key=lambda n: not bool(long_ptr(n, -20) & 8))
                assert_layer(first, shell, True)
                assert_layer(second, shell, False)
                assert rect(first) == original and opacity(first) == initial_alpha
                assert content(child(first, 302)) == "层级"
            send(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
        with closing(sqlite3.connect(target / "data" / "deskkit.db")) as conn:
            assert conn.execute("SELECT content_markdown,is_topmost FROM notes ORDER BY is_topmost").fetchall() == [
                ("", 0), ("层级", 1)]

print("PASS: real Explorer desktop-layer parent/order, independent topmost, HWND/content/position/opacity and restart.")
