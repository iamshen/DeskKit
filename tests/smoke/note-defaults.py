"""Exercise real settings and note windows in an isolated data directory."""
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time
import winreg

from calendar_window import api, child, count_cell_color, find, owner, owned, publish, root, send
from settings_window import WIDGETS, select_page

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)


def wait_for(check):
    deadline = time.monotonic() + 5
    while time.monotonic() < deadline:
        if result := check():
            return result
        time.sleep(.03)
    raise AssertionError("Native window/control did not reach the expected state")


@contextmanager
def preview(data):
    with subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-notes", data]) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            yield process, tray
            assert post(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()


def notes(process):
    found, hwnd = set(), None
    while hwnd := find(None, hwnd, "DeskKit.Note", None):
        pid = w.DWORD()
        owner(hwnd, c.byref(pid))
        if pid.value == process.pid and visible(child(hwnd, 302)):
            found.add(hwnd)
    return found


def new_note(process, tray):
    previous = notes(process)
    assert post(tray, 0x111, 9, 0)
    return next(iter(wait_for(lambda: notes(process) - previous)))


def read_text(hwnd):
    value = c.create_unicode_buffer(125)
    send(hwnd, 0xD, len(value), c.addressof(value))
    return value.value


def open_settings(process, tray):
    assert post(tray, 0x111, 12, 0)
    dialog = owned(process, "#32770", "设置中心")
    wait_for(lambda: visible(dialog))
    select_page(dialog, WIDGETS)
    colors, sizes = child(dialog, 208), child(dialog, 210)
    assert visible(colors) and visible(sizes)
    assert read_text(child(dialog, 207)) == "默认便签配色"
    assert read_text(child(dialog, 209)) == "默认便签字号"
    assert send(colors, 0x146, 0, 0) == 6 and send(sizes, 0x146, 0, 0) == 9  # CB_GETCOUNT
    return dialog, colors, sizes


def choose(colors, sizes):
    assert send(colors, 0x14e, 2, 0) == 2
    assert send(sizes, 0x14e, 7, 0) == 7
    assert read_text(colors) == "晴空蓝"
    assert read_text(sizes) == "19 DIP"


def check_note(note, name, size):
    assert read_text(child(note, 307)) == f"切换配色 {name}"
    state = menu_state(menu(note, False), 0x3200 + (size - 12) * 16, 0)
    assert state != 0xffffffff and state & 8


def line_height(note):
    editor = child(note, 302)
    payload = c.create_unicode_buffer("甲\r\n乙")
    send(editor, 0xB1, 0, -1)
    send(editor, 0xC2, 1, c.addressof(payload))
    return (send(editor, 0xD6, 3, 0) >> 16) - (send(editor, 0xD6, 0, 0) >> 16)


def check_blue_surface(note):
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize") as key:
            dark = winreg.QueryValueEx(key, "AppsUseLightTheme")[0] == 0
    except FileNotFoundError:
        dark = False
    rgb = (0x18, 0x23, 0x34) if dark else (0xef, 0xf6, 0xff)
    assert count_cell_color(note, lambda *pixel: pixel == rgb, print_flags=0) > 500


with tempfile.TemporaryDirectory(prefix="DeskKit-note-defaults-") as name:
    data = Path(name)
    path = data / "settings.json"
    invalid = {"widgets": {"note_color_preset": "invalid", "note_font_size": 99, "reminder_sound": False}}
    path.write_text(json.dumps(invalid), encoding="utf-8")
    with preview(data) as (process, tray):
        first = new_note(process, tray)
        check_note(first, "暖鹅黄", 14)
        initial_height = line_height(first)

        settings, colors, sizes = open_settings(process, tray)
        assert send(colors, 0x147, 0, 0) == 0 and send(sizes, 0x147, 0, 0) == 2
        choose(colors, sizes)
        assert post(settings, 0x111, 2, 0)
        wait_for(lambda: not visible(settings))
        assert json.loads(path.read_text(encoding="utf-8")) == invalid

        settings, colors, sizes = open_settings(process, tray)
        choose(colors, sizes)
        assert post(settings, 0x111, 1, 0)
        wait_for(lambda: not visible(settings))
        assert json.loads(path.read_text(encoding="utf-8"))["widgets"] == {
            "note_color_preset": "sky_blue", "note_font_size": 19, "reminder_sound": False,
        }
        second = new_note(process, tray)
        check_note(second, "晴空蓝", 19)
        check_note(first, "暖鹅黄", 14)
        assert line_height(second) > initial_height > 0
        check_blue_surface(second)
        send(second, 0x112, 0x3240, 0)
        check_note(second, "晴空蓝", 16)

    with preview(data) as (process, tray):
        previous = wait_for(lambda: items if len(items := notes(process)) == 2 else None)
        for item in previous:
            if "暖鹅黄" in read_text(child(item, 307)):
                check_note(item, "暖鹅黄", 14)
            else:
                check_note(item, "晴空蓝", 16)
        settings, colors, sizes = open_settings(process, tray)
        assert read_text(colors) == "晴空蓝" and read_text(sizes) == "19 DIP"
        assert post(settings, 0x111, 2, 0)
        wait_for(lambda: not visible(settings))
        check_note(new_note(process, tray), "晴空蓝", 19)

    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        assert set(db.execute("SELECT color_preset,font_size FROM notes")) == {
            ("warm_yellow", 14), ("sky_blue", 16), ("sky_blue", 19),
        }

print("PASS: native note defaults, invalid fallback, cancel, immediate creation, theme pixels, font metrics, independent overrides and restart")
