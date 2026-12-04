"""Probe a real calendar window with only a temporary DeskKit data directory."""
import ctypes as c
from ctypes import wintypes as w
from datetime import datetime, timedelta
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

root = Path(__file__).resolve().parents[2] / "src"
publish = Path("bin/Release/net11.0-windows/win-x64/publish")
user = c.WinDLL("user32", use_last_error=True)

def api(name, result, *args):
    fn = getattr(user, name)
    fn.restype = result
    fn.argtypes = args
    return fn

find = api("FindWindowExW", w.HWND, w.HWND, w.HWND, w.LPCWSTR, w.LPCWSTR)
owner = api("GetWindowThreadProcessId", w.DWORD, w.HWND, c.POINTER(w.DWORD))
child = api("GetDlgItem", w.HWND, w.HWND, c.c_int)
send = api("SendMessageW", c.c_ssize_t, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
get_text = api("GetWindowTextW", c.c_int, w.HWND, w.LPWSTR, c.c_int)
is_window = api("IsWindow", w.BOOL, w.HWND)

def text(hwnd):
    buffer = c.create_unicode_buffer(256)
    get_text(hwnd, buffer, len(buffer))
    return buffer.value

def owned(process, kind, title=None):
    until = time.monotonic() + 5
    while time.monotonic() < until:
        hwnd = None
        while hwnd := find(None, hwnd, kind, title):
            pid = w.DWORD()
            owner(hwnd, c.byref(pid))
            if pid.value == process.pid:
                return hwnd
        if process.poll() is not None:
            break
        time.sleep(.03)
    raise RuntimeError(f"Window {kind} {title} missing, exit={process.poll()}")

def count_today_ring(button):
    rect = w.RECT()
    api("GetClientRect", w.BOOL, w.HWND, c.POINTER(w.RECT))(button, c.byref(rect))
    gdi = c.WinDLL("gdi32")
    def g(name, result, *params):
        fn = getattr(gdi, name)
        fn.restype, fn.argtypes = result, params
        return fn
    dc = api("GetDC", w.HDC, w.HWND)(button)
    memory = g("CreateCompatibleDC", w.HDC, w.HDC)(dc)
    bitmap = g("CreateCompatibleBitmap", w.HANDLE, w.HDC, c.c_int, c.c_int)(dc, rect.right, rect.bottom)
    select = g("SelectObject", w.HANDLE, w.HDC, w.HANDLE)
    previous = select(memory, bitmap)
    try:
        assert api("PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)(button, memory, 2)
        pixel = g("GetPixel", w.DWORD, w.HDC, c.c_int, c.c_int)
        count = 0
        for y in range(rect.bottom):
            for x in range(rect.right):
                color = pixel(memory, x, y)
                r, b = color & 255, (color >> 16) & 255
                if b > 180 and b - r > 100:
                    count += 1
        return count
    finally:
        select(memory, previous)
        g("DeleteObject", w.BOOL, w.HANDLE)(bitmap)
        g("DeleteDC", w.BOOL, w.HDC)(memory)
        api("ReleaseDC", c.c_int, w.HWND, w.HDC)(button, dc)

today = datetime.now().date()
next_month = (today.replace(day=28) + timedelta(days=4)).replace(day=1)
midnight = int(datetime.combine(next_month, datetime.min.time()).timestamp())
with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-ui-") as data:
    subprocess.run([root / "DeskKit.Cli" / publish / "deskkit-cli.exe", "--event", data, "add",
                    "跨月会议", str(midnight - 600), str(midnight + 1800)], check=True)
    proc = subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-calendar", data])
    try:
        tray = owned(proc, "DeskKit.Tray")
        post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
        def enter(editor, field, value):
            buffer = c.create_unicode_buffer(value)
            send(child(editor, field), 0xc, 0, c.addressof(buffer))
        for attempt in range(2):
            send(tray, 0x111, 10, 0)
            panel = owned(proc, "#32770", "桌面月历")
            names = [text(child(panel, i)) for i in range(100, 142)]
            assert len(set(names)) == 42 and any("今天 已选择" in name for name in names), names
            selected = next(i for i, name in enumerate(names) if "今天 已选择" in name)
            if attempt == 0:
                button = child(panel, 100 + selected)
                assert post(button, 0x203, 1, 0)
                editor = owned(proc, "#32770", "新建日程")
                send(child(editor, 1), 0xf5, 0, 0)
                assert text(child(editor, 207)) == "请输入标题。"
                enter(editor, 200, "应取消")
                send(child(editor, 2), 0xf5, 0, 0)
                until = time.monotonic() + 2
                while is_window(editor) and time.monotonic() < until:
                    time.sleep(.01)
                assert not is_window(editor)
                assert post(button, 0x100, 13, 0)
                editor = owned(proc, "#32770", "新建日程")
                enter(editor, 200, "窗口会议")
                enter(editor, 201, f"{today} 23:45")
                enter(editor, 202, f"{today} 22:45")
                send(child(editor, 1), 0xf5, 0, 0)
                assert "结束" in text(child(editor, 207))
                enter(editor, 202, f"{today + timedelta(days=1)} 00:30")
                enter(editor, 203, "30")
                for field, index in [(204, 1), (205, 2), (206, 2)]:
                    send(child(editor, field), 0x14e, index, 0)
                send(child(editor, 1), 0xf5, 0, 0)
                until = time.monotonic() + 2
                while is_window(editor) and time.monotonic() < until:
                    time.sleep(.01)
                assert not is_window(editor)
                with sqlite3.connect(Path(data) / "deskkit.db") as db:
                    row = db.execute("SELECT title, remind_before_minutes, remind_type, repeat_rule, color_tag "
                                     "FROM calendar_events WHERE title != '跨月会议'").fetchall()
                    assert row == [("窗口会议", 30, "dialog", "weekly", "meeting")], row
                db.close()
            items = child(panel, 6)
            visible = []
            for row_index in range(send(items, 0x18b, 0, 0)):
                row_text = c.create_unicode_buffer(256)
                send(items, 0x189, row_index, c.addressof(row_text))
                visible.append(row_text.value)
            assert any("窗口会议" in row for row in visible), visible
            ring = count_today_ring(child(panel, 100 + selected))
            assert ring > 15, ring
            print(f'today ring blue pixels: {ring}')
            send(child(panel, 100 + selected), 0x100, 0x27, 0)
            tomorrow = (today + timedelta(days=1)).isoformat()
            assert any(name.startswith(tomorrow) and "已选择" in name
                       for name in (text(child(panel, i)) for i in range(100, 142)))
            visible = []
            for row_index in range(send(items, 0x18b, 0, 0)):
                row_text = c.create_unicode_buffer(256)
                send(items, 0x189, row_index, c.addressof(row_text))
                visible.append(row_text.value)
            assert any("窗口会议" in row for row in visible), visible
            # From tomorrow move six more days to the next weekly occurrence.
            for step in range(6):
                selected_index = next(i for i in range(100, 142) if "已选择" in text(child(panel, i)))
                send(child(panel, selected_index), 0x100, 0x27, 0)
            recurring_rows = []
            for row_index in range(send(items, 0x18b, 0, 0)):
                row_text = c.create_unicode_buffer(256)
                send(items, 0x189, row_index, c.addressof(row_text))
                recurring_rows.append(row_text.value)
            assert any("窗口会议" in row for row in recurring_rows), recurring_rows
            send(child(panel, 3), 0xf5, 0, 0)
            send(child(panel, 2), 0xf5, 0, 0)
            names = [text(child(panel, i)) for i in range(100, 142)]
            index = next(i for i, name in enumerate(names) if name.startswith(next_month.isoformat()))
            assert len(names[index].split()) >= 2
            send(child(panel, 100 + index), 0xf5, 0, 0)
            items = child(panel, 6)
            buffer = c.create_unicode_buffer(256)
            titles = []
            for j in range(send(items, 0x18b, 0, 0)):
                send(items, 0x189, j, c.addressof(buffer))
                titles.append(buffer.value)
            assert any("跨月会议" in title for title in titles), titles
            send(child(panel, 3), 0xf5, 0, 0)
            assert any("今天 已选择" in text(child(panel, i)) for i in range(100, 142))
            send(panel, 0x10, 0, 0)
            assert not is_window(panel)
            if attempt == 0:
                send(tray, 0x111, 2, 0)
                assert proc.wait(timeout=5) == 0
                proc = subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-calendar", data])
                tray = owned(proc, "DeskKit.Tray")
        send(tray, 0x111, 2, 0)
        assert proc.wait(timeout=5) == 0
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()
print("PASS: tray, 42 named date buttons, lunar labels, today, navigation, cross-month event, double-click and Enter editor, cancel, validation, cross-midnight save and restart")
