"""Exercise a native widget window's desktop placement in a portable normal host."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import json
import shutil
import subprocess
import tempfile
import time

from calendar_window import assert_widget_icon_order, api, child, is_window, owned, publish, root, send, text
from portable_fixture import prepare_empty_layout

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--calendar", action="store_true")
parser.add_argument("--package", type=Path, help="Extracted portable package directory")
args = parser.parse_args()
calendar = args.calendar
component = "月历" if calendar else "待办"
panel_title = "桌面月历" if calendar else "待办"
section = "calendar_window" if calendar else "todo_window"
other_section = "todo_window" if calendar else "calendar_window"

source = args.package.resolve() if args.package else root / "DeskKit.App" / publish
get_ancestor = api("GetAncestor", w.HWND, w.HWND, w.UINT)
get_style = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)
get_menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
get_check = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
get_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
dpi_context = api("GetWindowDpiAwarenessContext", w.HANDLE, w.HWND)
equal_dpi_context = api("AreDpiAwarenessContextsEqual", w.BOOL, w.HANDLE, w.HANDLE)
assert api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)(-4)

class MonitorInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("monitor", w.RECT), ("work", w.RECT), ("flags", w.DWORD)]

monitor_from_window = api("MonitorFromWindow", w.HANDLE, w.HWND, w.DWORD)
monitor_info = api("GetMonitorInfoW", w.BOOL, w.HANDLE, c.POINTER(MonitorInfo))

def wait(check):
    until = time.monotonic() + 4
    while time.monotonic() < until:
        if value := check():
            return value
        time.sleep(.025)
    raise AssertionError("Expected native widget state was not observed")

def check(hwnd, command):
    return get_check(get_menu(hwnd, False), command, 0) == 8

def assert_layer(hwnd, desktop, topmost):
    assert (get_ancestor(hwnd, 1) == desktop) != topmost
    assert bool(get_style(hwnd, -16) & 0x40000000) != topmost
    assert bool(get_style(hwnd, -20) & 8) == topmost
    assert get_style(hwnd, -20) & 0x80 and equal_dpi_context(dpi_context(hwnd), -4)
    assert check(hwnd, 0x1140) == topmost
    if not topmost:
        assert_widget_icon_order(hwnd, desktop)

def frame(hwnd):
    result = w.RECT()
    assert get_rect(hwnd, c.byref(result))
    return result.left, result.top, result.right, result.bottom

def open_picker(proc, panel):
    assert post(panel, 0x112, 0x1150, 0)
    dialog = owned(proc, "#32770", f"固定{component}显示器")
    # WM_INITDIALOG populates the list and then resets its selection.
    wait(lambda: visible(dialog) and send(child(dialog, 341), 0x188, 0, 0) >= 0)
    return dialog, child(dialog, 341)

def select_primary(listing):
    for i in range(send(listing, 0x18B, 0, 0)):
        value = c.create_unicode_buffer(256)
        send(listing, 0x189, i, c.addressof(value))
        if value.value.startswith("主显示器"):
            assert send(listing, 0x186, i, 0) == i
            assert send(listing, 0x188, 0, 0) == i
            return
    raise AssertionError("No primary display choice")

def read_settings(path):
    return json.loads(path.read_text(encoding="utf-8"))

with tempfile.TemporaryDirectory(prefix="DeskKit-widget-placement-") as temporary:
    target = Path(temporary)
    prepare_empty_layout(target)
    (target / "portable.flag").touch()
    for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
        shutil.copy2(source / name, target / name)
    settings = target / "data" / "settings.json"
    settings.write_text(json.dumps({"widgets": {"future": "keep", other_section: {"future": 17}}}), encoding="utf-8")
    for phase in range(3):
        proc = subprocess.Popen([target / "DeskKit.exe"], cwd=target)
        try:
            tray = owned(proc, "DeskKit.Tray")
            host = owned(proc, "DeskKit.DesktopHost", "DeskKit", descendants=True)
            desktop = get_ancestor(host, 1)
            send(tray, 0x111, 10 if calendar else 7, 0)
            panel = owned(proc, "#32770", panel_title, descendants=True)
            assert visible(panel)
            control_id, listing_id = (7, 6) if calendar else (102, 104)
            control = child(panel, control_id)
            listing = child(panel, listing_id)
            assert control and listing
            assert_layer(panel, desktop, topmost=phase != 0)
            if phase == 0:
                if calendar:
                    selected = text(child(panel, 4))
                    assert post(control, 0xF5, 0, 0)
                    editor = owned(proc, "#32770", "新建日程")
                    cancel = wait(lambda: visible(editor) and child(editor, 2))
                    assert post(cancel, 0xF5, 0, 0)
                    wait(lambda: not is_window(editor))
                else:
                    topic = c.create_unicode_buffer("层级切换后仍可编辑")
                    send(control, 0xC, 0, c.addressof(topic))
                    send(control, 0x102, 13, 0)
                    assert send(listing, 0x18B, 0, 0) == 1
                picker, displays = open_picker(proc, panel)
                select_primary(displays)
                assert post(child(picker, 2), 0xF5, 0, 0)
                wait(lambda: not visible(picker))
                assert not check(panel, 0x1150)
                start = frame(panel)
                for topmost in (True, False, True):
                    send(panel, 0x112, 0x1140, 0)
                    assert_layer(panel, desktop, topmost)
                    assert child(panel, control_id) == control and child(panel, listing_id) == listing and frame(panel) == start
                    if calendar:
                        assert text(child(panel, 4)) == selected
                picker, displays = open_picker(proc, panel)
                select_primary(displays)
                assert post(child(picker, 1), 0xF5, 0, 0)
                wait(lambda: check(panel, 0x1150))
            elif phase == 1:
                assert check(panel, 0x1150)
                if not calendar:
                    assert send(listing, 0x18B, 0, 0) == 1
            else:
                assert check(panel, 0x1150)
                dimensions = MonitorInfo(size=c.sizeof(MonitorInfo))
                assert monitor_info(monitor_from_window(panel, 0), c.byref(dimensions)) and dimensions.flags & 1
                send(tray, 0x007E, 0, 0)
                assert frame(panel)[2:] == (dimensions.work.right, dimensions.work.bottom)
                picker, displays = open_picker(proc, panel)
                send(displays, 0x186, 0, 0)
                assert post(child(picker, 1), 0xF5, 0, 0)
                wait(lambda: not check(panel, 0x1150))

            send(panel, 0x10, 0, 0)
            wait(lambda: not is_window(panel))
            send(tray, 0x111, 2, 0)
            assert proc.wait(timeout=5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()

        document = read_settings(settings)
        assert document["widgets"]["future"] == "keep"
        assert document["widgets"][other_section] == {"future": 17}
        saved = document["widgets"][section]
        assert saved["topmost"] and saved["display"].startswith("monitor:") == (phase < 2)
        if phase == 1:
            saved.update(display="monitor:DeskKit.disconnected.test", x=65535, y=65535)
            settings.write_text(json.dumps(document, ensure_ascii=False), encoding="utf-8")

print(f"PASS: {component} desktop child, topmost, native actions, monitor choice, disconnect fallback and restart")
