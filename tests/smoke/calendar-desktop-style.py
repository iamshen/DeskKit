"""Verify the desktop-style calendar in its non-mounting native preview."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import re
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


def capture(panel, path):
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
            width, week_height = capture(panel, args.png)
            assert view(panel, 1) == 42
            _, month_height = capture(panel, None)
            assert month_height > week_height
            assert view(panel, 2) == 0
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
    print(f"PASS frameless layered calendar, clock, initial week, dimensions={width}x{week_height}, month={month_height}, agenda and native close")


if __name__ == "__main__":
    main()
