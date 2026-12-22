"""Exercise per-note opacity and reopening a completely transparent note through native search."""
import ctypes as c
from ctypes import wintypes as w
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, child, find, is_window, owned, owner, publish, root, send

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
get_layer = api("GetLayeredWindowAttributes", w.BOOL, w.HWND, c.POINTER(w.DWORD),
                c.POINTER(c.c_ubyte), c.POINTER(w.DWORD))
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
needle = "透明度恢复目标"


def set_text(hwnd, value, message=0xC):
    text = c.create_unicode_buffer(value)
    assert send(hwnd, message, 0 if message == 0xC else 1, c.addressof(text)) or message != 0xC


def wait(check):
    end = time.monotonic() + 5
    while time.monotonic() < end:
        if result := check():
            return result
        time.sleep(.03)
    raise AssertionError("Expected native state did not appear")


def windows(process):
    result = []
    hwnd = None
    while hwnd := find(None, hwnd, "DeskKit.Note", None):
        pid = w.DWORD()
        owner(hwnd, c.byref(pid))
        if pid.value == process.pid and visible(hwnd):
            result.append(hwnd)
    return result


def alpha(note):
    value = c.c_ubyte()
    flags = w.DWORD()
    wait(lambda: get_layer(note, None, c.byref(value), c.byref(flags)) and flags.value & 2)
    return value.value


def edit(process, note):
    assert post(note, 0x112, 0x1110, 0)
    return owned(process, "#32770", "便签不透明度")


def answer(dialog, value, submit=1):
    set_text(child(dialog, 321), str(value))
    send(child(dialog, submit), 0xF5, 0, 0)
    wait(lambda: not is_window(dialog))


def stop(process, tray):
    send(tray, 0x111, 2, 0)
    assert process.wait(timeout=5) == 0


with tempfile.TemporaryDirectory(prefix="DeskKit-note-opacity-") as temporary:
    data = Path(temporary)
    (data / "settings.json").write_text(
        json.dumps({"search": {"prefer_everything": False, "index_roots": []}}), encoding="utf-8")
    for phase in range(3):
        entry = "--preview-quick-search" if phase == 2 else "--preview-notes"
        process = subprocess.Popen([exe, entry, data])
        try:
            tray = owned(process, "DeskKit.Tray")
            if phase == 0:
                send(tray, 0x111, 9, 0)
                first = owned(process, "DeskKit.Note")
                set_text(child(first, 302), needle, 0xC2)
                send(tray, 0x111, 9, 0)
                second = wait(lambda: next((note for note in windows(process) if note != first), None))
                assert alpha(first) == alpha(second) == round(.95 * 255)
                answer(edit(process, first), 37)
                assert alpha(first) == round(.37 * 255) and alpha(second) == round(.95 * 255)
                answer(edit(process, first), 88, submit=2)
                assert alpha(first) == round(.37 * 255)
            elif phase == 1:
                restored = wait(lambda: windows(process) if len(windows(process)) == 2 else None)
                assert sorted(alpha(note) for note in restored) == [round(.37 * 255), round(.95 * 255)]
                first = next(note for note in restored if alpha(note) == round(.37 * 255))
                answer(edit(process, first), 0)
                assert alpha(first) == 0
            else:
                assert not windows(process), "Search preview should create the note only when opened"
                assert post(tray, 0x111, 11, 0)
                search = owned(process, "#32770", "DeskKit 快捷搜索")
                control = child(search, 202)
                set_text(control, needle)
                wait(lambda: send(child(search, 205), 0x18B, 0, 0) == 1)
                assert post(control, 0x100, 13, 0)
                dialog = owned(process, "#32770", "便签不透明度")
                first = owned(process, "DeskKit.Note")
                assert alpha(first) == 0
                answer(dialog, 100)
                assert alpha(first) == 255
            stop(process, tray)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
        with closing(sqlite3.connect(data / "deskkit.db")) as conn:
            assert conn.execute("select opacity from notes where content_markdown=?", (needle,)).fetchone() == (
                (.37, 0, 1.)[phase],)
            assert conn.execute("select opacity from notes where content_markdown=''").fetchone() == (.95,)

print("Native per-note alpha, cancel, restart, zero and search recovery to 100% passed.")
