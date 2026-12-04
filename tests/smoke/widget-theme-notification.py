"""Switch Windows colors in an isolated Sandbox and inspect live embedded controls."""

import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time
import winreg

from calendar_window import api, child, is_window, owned, owner, send, text
from working_set_pages import bind

installed = import_module("installed-desktop-performance")
accessibility = import_module("calendar-redraw-accessibility")
host = installed.probe
get_dc = api("GetDC", w.HDC, w.HWND)
release_dc = api("ReleaseDC", c.c_int, w.HWND, w.HDC)
get_pixel = bind(c.WinDLL("gdi32"), "GetPixel", w.DWORD, w.HDC, c.c_int, c.c_int)
redraw = api("RedrawWindow", w.BOOL, w.HWND, c.c_void_p, w.HANDLE, w.UINT)
COLOR = {1: 0xF7F9FC, 0: 0x181A1F}
PERSONALIZE = r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"
VALUE = "AppsUseLightTheme"


def rgb(hwnd, x, y):
    dc = get_dc(hwnd)
    assert dc
    try:
        bgr = get_pixel(dc, x, y)
        assert bgr != 0xFFFFFFFF, (hwnd, x, y)
        return (bgr & 255) << 16 | bgr & 0xFF00 | bgr >> 16
    finally:
        release_dc(hwnd, dc)


def focus(window):
    info = accessibility.GuiThread(size=c.sizeof(accessibility.GuiThread))
    assert accessibility.gui(owner(window, None), c.byref(info))
    return info.focus


def wait_for_rgb(locations, value):
    expected = [COLOR[value]] * len(locations)
    last = None
    until = time.monotonic() + 4
    while time.monotonic() < until:
        last = [rgb(*location) for location in locations]
        if last == expected:
            return [f"{pixel:06X}" for pixel in last]
        time.sleep(.03)
    raise AssertionError(f"Expected live RGB {expected}, read {last}")


def open_widgets(process, tray, fence):
    todo = host.show_panel(process, tray, 7, "待办")
    calendar = host.show_panel(process, tray, 10, "桌面月历")
    parent = host.parent_window(fence)
    assert parent and host.parent_window(todo) == parent and host.parent_window(calendar) == parent
    host.place_visible(fence, [todo, calendar])
    assert redraw(todo, None, None, 0x185) and redraw(calendar, None, None, 0x185)
    return todo, calendar


def verify(app, cli, home, theme, diagnostics):
    data = home / "data"
    desktop = home / "ShellDesktop"
    installed.redirect_desktop(desktop)
    (desktop / "layout.txt").write_text("Isolated Windows theme fixture", encoding="utf8")
    installed.seed(cli, data, desktop, include_note=False)
    for i in range(7):
        subprocess.run([cli, "--todo", data, "add", "default", f"系统主题条目 {i}"],
                       check=True, timeout=5, stdout=subprocess.DEVNULL)
    assert host.probe["set_dpi"](w.HANDLE(-4))
    winreg.SetValueEx(theme, VALUE, 0, winreg.REG_DWORD, 1)
    with subprocess.Popen([app], cwd=app.parent) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            fence = owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
            assert json.loads(subprocess.check_output([cli, "--ping-host"], timeout=5))["bottomLayer"]
            installed.icon_list_ready(dict(preference_hidden=True, list_visible=False))
            todo, calendar = open_widgets(process, tray, fence)

            def read_handles():
                dates = [child(calendar, i) for i in range(100, 142)]
                todo_list = child(todo, 104)
                assert len(set(dates)) == 42 and all(text(date) for date in dates)
                assert send(todo_list, 0x18B, 0, 0) == 8
                assert send(todo_list, 0x188, 0, 0) != 1
                selected, = [date for date in dates if "已选择" in text(date)]
                return dates, todo_list, selected

            def locations(dates, todo_list, selected):
                row = w.RECT()
                assert send(todo_list, 0x198, 1, c.addressof(row)) != -1
                assert row.bottom > row.top > 0
                return [(next(date for date in dates if date != selected), 4, 4),
                        (todo_list, row.right - 12, row.top + 4)]

            def notify(value, message):
                winreg.SetValueEx(theme, VALUE, 0, winreg.REG_DWORD, value)
                if message == 0x001A:
                    tag = c.create_unicode_buffer("ImmersiveColorSet")
                    result = c.c_size_t()
                    assert host.respond(w.HWND(0xFFFF), message, 0, c.addressof(tag), 2, 1500, c.byref(result))
                else:
                    send(tray, message, 0, 0)

            dates, todo_list, selected = read_handles()
            samples = locations(dates, todo_list, selected)
            before = wait_for_rgb(samples, 1)
            focus_before = focus(calendar)
            assert focus_before == selected
            def counters():
                return [send(tray, 0x80AF, index, 0) for index in (0, 1, 2, 3)] if diagnostics else None

            initial = counters()
            started = time.perf_counter_ns()
            notify(0, 0x001A)
            dark = wait_for_rgb(samples, 0)
            dark_ms = (time.perf_counter_ns() - started) / 1e6
            dark_count = counters()
            assert read_handles() == (dates, todo_list, selected) and focus(calendar) == selected
            started = time.perf_counter_ns()
            notify(1, 0x031A)
            light = wait_for_rgb(samples, 1)
            light_ms = (time.perf_counter_ns() - started) / 1e6
            light_count = counters()
            if diagnostics:
                for before, after in ((initial, dark_count), (dark_count, light_count)):
                    assert [right - left for left, right in zip(before, after)] == [1, 42, 1, 8]
            assert read_handles() == (dates, todo_list, selected) and focus(calendar) == selected
            peer = next(date for date in dates if date != selected)
            assert accessibility.msaa_names([selected, peer]) == [text(selected), text(peer)]
            assert text(child(todo, 103))
            host.close_panel(calendar)
            host.close_panel(todo)
            assert not is_window(calendar) and not is_window(todo)

            winreg.SetValueEx(theme, VALUE, 0, winreg.REG_DWORD, 0)
            todo, calendar = open_widgets(process, tray, fence)
            reopened = wait_for_rgb(locations(*read_handles()), 0)
            send(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
            installed.icon_list_ready(dict(preference_hidden=False, list_visible=True))
            return dict(embedded=True, light_first=before, dark=dark, light_again=light, reopened=reopened,
                        registry_reads_and_paints=[initial, dark_count, light_count], repaint_ms=[dark_ms, light_ms],
                        retained_date_buttons=42, focus=True, date_msaa=True, restored_explorer=True)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("app", "cli", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--diagnostics", action="store_true")
    args = parser.parse_args()
    assert os.environ.get("USERNAME", "").casefold() == "wdagutilityaccount"
    with tempfile.TemporaryDirectory(prefix="DeskKit-embedded-theme-", ignore_cleanup_errors=True) as sandbox:
        home = Path(sandbox)
        for artifact in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
            shutil.copy2(args.app.parent / artifact, home)
        local_cli = home / "deskkit-cli.exe"
        shutil.copy2(args.cli, local_cli)
        (home / "portable.flag").touch()
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, PERSONALIZE, 0, winreg.KEY_QUERY_VALUE | winreg.KEY_SET_VALUE) as key:
            try:
                original = winreg.QueryValueEx(key, VALUE)
            except FileNotFoundError:
                original = None
            try:
                evidence = verify(home / "DeskKit.exe", local_cli, home, key, args.diagnostics)
            finally:
                if original:
                    winreg.SetValueEx(key, VALUE, 0, original[1], original[0])
                else:
                    winreg.DeleteValue(key, VALUE)
            args.output.write_text(json.dumps(evidence, ensure_ascii=False) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
