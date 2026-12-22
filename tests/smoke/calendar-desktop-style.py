"""Verify the desktop-style calendar in its non-mounting native preview."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from datetime import date, datetime, timedelta
import math
from pathlib import Path
import re
import sqlite3
import struct
import subprocess
import tempfile
import time
import zlib

from calendar_window import api, child, is_window, owned, send, text

visible = api("IsWindowVisible", w.BOOL, w.HWND)
rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
style = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)
print_window = api("PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)
dpi_for_window = api("GetDpiForWindow", w.UINT, w.HWND)
gdi = c.WinDLL("gdi32")


def native(name, result, *arguments):
    method = getattr(gdi, name)
    method.restype, method.argtypes = result, arguments
    return method


create_dc = native("CreateCompatibleDC", w.HDC, w.HDC)
create_dib = native("CreateDIBSection", w.HBITMAP, w.HDC, c.c_void_p, w.UINT, c.POINTER(c.c_void_p), w.HANDLE, w.DWORD)
select = native("SelectObject", w.HANDLE, w.HDC, w.HANDLE)
delete = native("DeleteObject", w.BOOL, w.HANDLE)
delete_dc = native("DeleteDC", w.BOOL, w.HDC)


def capture(panel, path, today=None):
    bounds = w.RECT()
    assert rect(panel, c.byref(bounds))
    width, height = bounds.right - bounds.left, bounds.bottom - bounds.top
    dc = create_dc(None)
    header = c.create_string_buffer(struct.pack("<IiiHHIIiiII", 40, width, -height, 1, 32, 0, 0, 0, 0, 0, 0))
    pointer = c.c_void_p()
    bitmap = create_dib(dc, header, 0, c.byref(pointer), None, 0)
    previous = select(dc, bitmap)
    try:
        assert print_window(panel, dc, 2)
        pixels = c.string_at(pointer, width * height * 4)
    finally:
        select(dc, previous)
        delete(bitmap)
        delete_dc(dc)
    shades = set(pixels)
    assert len(shades) > 16, f"Layered calendar bitmap is blank ({len(shades)} byte values)"
    if today:
        cell = w.RECT()
        assert rect(today, c.byref(cell))
        scale = dpi_for_window(panel) / 96
        x = (cell.left + cell.right) / 2 - bounds.left
        y = (cell.top + cell.bottom) / 2 - bounds.top - 11 * scale
        blue, contrast = 0, 0
        for py in range(max(0, math.floor(y - 12 * scale)), math.ceil(y - 3 * scale)):
            for px in range(math.floor(x - 12 * scale), math.ceil(x + 12 * scale)):
                radius = math.hypot(px + .5 - x, py + .5 - y) / scale
                offset = (py * width + px) * 4
                b, g, r = pixels[offset:offset + 3]
                if 8 <= radius <= 10 and b > 195 and r < 115 and g < 180:
                    blue += 1
                if 9.7 <= radius <= 11.3 and min(r, g, b) > 175 and max(r, g, b) - min(r, g, b) < 55:
                    contrast += 1
        assert blue >= 4 and contrast >= 4, (text(today), blue, contrast)
        print(f"today ring {text(today)}: blue pixels={blue}, contrast pixels={contrast}")
    if path:
        def chunk(tag, payload):
            return struct.pack(">I", len(payload)) + tag + payload + struct.pack(">I", zlib.crc32(tag + payload) & 0xffffffff)
        rows = b"".join(b"\0" + bytes(channel for x in range(width) for channel in (
            pixels[(y * width + x) * 4 + 2], pixels[(y * width + x) * 4 + 1], pixels[(y * width + x) * 4], 255))
                        for y in range(height))
        path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
                         + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))
    return width, height


def view(panel, mode):
    combo = child(panel, 12)
    assert send(combo, 0x14E, mode, 0) == mode
    send(panel, 0x111, 0x1000C, combo)
    time.sleep(.15)
    return sum(bool(visible(child(panel, i))) for i in range(100, 142))


def bounds(control):
    result = w.RECT()
    assert rect(control, c.byref(result))
    return result


def verify_agenda(panel, count, expanded=False):
    dpi = dpi_for_window(panel)
    dip = lambda value: round(value * dpi / 96)
    listbox = child(panel, 6)
    title = bounds(child(panel, 5))
    new = bounds(child(panel, 7))
    footer = bounds(child(panel, 8))
    bottom = bounds(child(panel, 15)).bottom
    outer = bounds(panel)
    assert (title.top, title.bottom) == (new.top, new.bottom)
    assert send(listbox, 0x18B, 0, 0) == count
    assert bool(visible(listbox)) == bool(count)
    if count:
        daily = bounds(listbox)
        row_height = send(listbox, 0x1A1, 0, 0)
        height = daily.bottom - daily.top
        assert height > 0 and height % row_height == 0
        assert height <= dip(120) and height <= count * row_height
        if count == 1:
            assert height == row_height
        assert abs(daily.top - title.bottom) <= 1
        assert abs(footer.top - daily.bottom - dip(6)) <= 1
    else:
        assert abs(footer.top - title.bottom - dip(6)) <= 1
    assert bounds(child(panel, 11)).top == footer.top
    assert abs(bounds(child(panel, 13)).top - footer.bottom - dip(4)) <= 1
    if expanded:
        assert visible(child(panel, 10))
        assert bounds(child(panel, 9)).top > bottom
        assert bounds(child(panel, 10)).bottom <= outer.bottom
    else:
        assert abs(outer.bottom - bottom - dip(6)) <= 1
    return outer.bottom - outer.top


def exercise_dynamic_agenda(panel, data):
    assert view(panel, 2) == 0
    empty = verify_agenda(panel, 0)
    with closing(sqlite3.connect(Path(data) / "deskkit.db")) as db, db:
        for offset, count in [(1, 1), (2, 24)]:
            start = int(datetime.combine(date.today() + timedelta(days=offset), datetime.min.time()).timestamp()) + 43200
            db.executemany("INSERT INTO calendar_events (id,title,start_at,end_at,created_at) VALUES (?,?,?,?,?)",
                           [(f"probe-{offset}-{i:02d}", f"Agenda {i:02d}", start + i * 60, start + i * 60 + 30, start)
                            for i in range(count)])
    next_day = child(panel, 2)
    send(next_day, 0xF5, 0, 0)
    assert verify_agenda(panel, 1) > empty
    send(next_day, 0xF5, 0, 0)
    assert verify_agenda(panel, 24) > empty
    daily = child(panel, 6)
    assert send(daily, 0x186, 23, 0) == 23  # LB_SETCURSEL scrolls to the last row
    last = w.RECT()
    assert send(daily, 0x198, 23, c.addressof(last)) >= 0
    assert 0 <= last.top < last.bottom <= bounds(daily).bottom - bounds(daily).top
    send(child(panel, 8), 0xF5, 0, 0)
    verify_agenda(panel, 24, expanded=True)
    with closing(sqlite3.connect(Path(data) / "deskkit.db")) as db, db:
        db.execute("DELETE FROM calendar_events WHERE id LIKE 'probe-%'")
    send(child(panel, 3), 0xF5, 0, 0)
    send(next_day, 0xF5, 0, 0)
    send(next_day, 0xF5, 0, 0)
    verify_agenda(panel, 0, expanded=True)
    send(child(panel, 8), 0xF5, 0, 0)
    assert verify_agenda(panel, 0) == empty
    send(child(panel, 3), 0xF5, 0, 0)
    time.sleep(.15)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--png", type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-desktop-") as data:
        proc = subprocess.Popen([args.app, "--preview-calendar-desktop", data])
        try:
            tray = owned(proc, "DeskKit.Tray")
            send(tray, 0x111, 10, 0)
            panel = owned(proc, "#32770", "桌面月历")
            time.sleep(.3)
            assert not style(panel, -16) & 0xC00000 and style(panel, -20) & 0x80000
            assert re.fullmatch(r"\d\d:\d\d", text(child(panel, 19)))
            assert sum(bool(visible(child(panel, i))) for i in range(100, 142)) == 7
            dpi = dpi_for_window(panel)
            first_cell = bounds(child(panel, 100))
            assert abs(first_cell.bottom - first_cell.top - round(48 * dpi / 96)) <= 1
            assert abs(bounds(child(panel, 100)).top - bounds(child(panel, 20)).bottom - round(4 * dpi / 96)) <= 1
            assert abs(bounds(child(panel, 5)).top - bounds(child(panel, 106)).bottom - round(6 * dpi / 96)) <= 1
            verify_agenda(panel, 0)
            today, = (child(panel, i) for i in range(100, 107) if "今天" in text(child(panel, i)))
            assert "已选择" in text(today)
            width, week_height = capture(panel, args.png, today)
            other = child(panel, 101) if today == child(panel, 100) else child(panel, 100)
            send(other, 0xF5, 0, 0)
            assert "已选择" not in text(today) and "已选择" in text(other)
            time.sleep(.15)
            capture(panel, None, today)
            send(child(panel, 3), 0xF5, 0, 0)
            assert view(panel, 1) == 42
            assert abs(bounds(child(panel, 5)).top - bounds(child(panel, 141)).bottom - round(6 * dpi / 96)) <= 1
            verify_agenda(panel, 0)
            _, month_height = capture(panel, None)
            assert month_height > week_height
            exercise_dynamic_agenda(panel, data)
            capture(panel, None)
            assert view(panel, 0) == 7
            assert capture(panel, None) == (width, week_height)
            send(child(panel, 17), 0xF5, 0, 0)
            until = time.monotonic() + 3
            while is_window(panel) and time.monotonic() < until:
                time.sleep(.02)
            assert not is_window(panel)
            send(tray, 0x111, 2, 0)
            assert proc.wait(5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait(5)
    print(f"PASS clock, weekday/date separation, agenda alignment and empty/one/overflow/deleted rows, expanded footer, dimensions={width}x{week_height}, month={month_height}, native close")


if __name__ == "__main__":
    main()
