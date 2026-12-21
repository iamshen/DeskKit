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

window_callback = c.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
enum_child_windows = api("EnumChildWindows", w.BOOL, w.HWND, window_callback, w.LPARAM)
get_class_name = api("GetClassNameW", c.c_int, w.HWND, w.LPWSTR, c.c_int)

def process_windows(pid, kind, title=None, parent=None):
    matches = []
    class_name = c.create_unicode_buffer(256)

    @window_callback
    def visit(hwnd, _):
        actual = w.DWORD()
        owner(hwnd, c.byref(actual))
        if actual.value == pid and get_class_name(hwnd, class_name, len(class_name)):
            if class_name.value == kind and (title is None or text(hwnd) == title):
                matches.append(hwnd)
        elif parent is None:
            # EnumChildWindows(NULL) enumerates top-level windows only.
            enum_child_windows(hwnd, visit, 0)
        return True

    enum_child_windows(parent, visit, 0)
    return matches

def owned(process, kind, title=None, descendants=False):
    until = time.monotonic() + 5
    while time.monotonic() < until:
        if descendants:
            matches = process_windows(process.pid, kind, title)
            if matches:
                return matches[0]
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

def count_cell_color(button, matches, print_flags=2):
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
        assert api("PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)(button, memory, print_flags)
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


def assert_widget_icon_order(widget, desktop):
    view = find(desktop, None, "SHELLDLL_DefView", None)
    assert view, "Missing Explorer icon view"
    icon_list = find(view, None, "SysListView32", None)
    assert icon_list, "Missing native icon list"
    style = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)(icon_list, -16)
    assert style, "Could not read icon list style"
    direction = 2  # Interactive components stay immediately above DefView, independent of icon visibility.
    get_window = api("GetWindow", w.HWND, w.HWND, w.UINT)
    sibling = get_window(widget, direction)
    while sibling and sibling != view:
        sibling = get_window(sibling, direction)
    assert sibling == view, f"Unexpected widget Z-order for icon list style {style:#x}"
