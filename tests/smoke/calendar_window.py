"""Probe a real calendar window with only a temporary DeskKit data directory."""
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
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

def count_cell_color(button, matches):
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
                if matches(color & 255, (color >> 8) & 255, (color >> 16) & 255):
                    count += 1
        return count
    finally:
        select(memory, previous)
        g("DeleteObject", w.BOOL, w.HANDLE)(bitmap)
        g("DeleteDC", w.BOOL, w.HDC)(memory)
        api("ReleaseDC", c.c_int, w.HWND, w.HDC)(button, dc)
