"""Inspect native note preview pixels, accessible text, scrolling and the edit/attachment path."""
import base64
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import struct
import subprocess
import tempfile
import time
import winreg
import zlib

from calendar_window import api, child, owned, publish, root, send

gdi = c.WinDLL("gdi32")


def gdi_api(name, result, *args):
    fn = getattr(gdi, name)
    fn.restype, fn.argtypes = result, args
    return fn


get_rect = api("GetClientRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
to_screen = api("ClientToScreen", w.BOOL, w.HWND, c.POINTER(w.POINT))
get_window_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
get_parent = api("GetParent", w.HWND, w.HWND)
redraw_window = api("RedrawWindow", w.BOOL, w.HWND, c.c_void_p, w.HANDLE, w.UINT)
print_window = api("PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
get_dc = api("GetDC", w.HDC, w.HWND)
release_dc = api("ReleaseDC", c.c_int, w.HWND, w.HDC)
style = api("GetWindowLongW", w.LONG, w.HWND, c.c_int)
get_menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
create_dc = gdi_api("CreateCompatibleDC", w.HDC, w.HDC)
create_dib = gdi_api("CreateDIBSection", w.HANDLE, w.HDC, c.c_void_p, w.UINT, c.POINTER(c.c_void_p), w.HANDLE, w.DWORD)
select = gdi_api("SelectObject", w.HANDLE, w.HDC, w.HANDLE)
delete_object = gdi_api("DeleteObject", w.BOOL, w.HANDLE)
delete_dc = gdi_api("DeleteDC", w.BOOL, w.HDC)


def snapshot(hwnd):
    # Synchronize the native child paint before capturing the layered parent.
    assert redraw_window(hwnd, None, None, 0x101)  # RDW_INVALIDATE | RDW_UPDATENOW
    bounds = w.RECT()
    assert get_rect(hwnd, c.byref(bounds))
    width, height = bounds.right, bounds.bottom
    parent = get_parent(hwnd)
    window = w.RECT()
    assert get_window_rect(parent, c.byref(window))
    stride = (window.right - window.left) * 4
    rows = window.bottom - window.top
    header = c.create_string_buffer(struct.pack("<IiiHHIIiiII", 40, stride // 4, -rows, 1, 32, 0, 0, 0, 0, 0, 0))
    origin = w.POINT()
    assert to_screen(hwnd, c.byref(origin))
    screen = get_dc(parent)
    device = create_dc(screen)
    data = c.c_void_p()
    bitmap = create_dib(device, header, 0, c.byref(data), None, 0)
    previous = select(device, bitmap)
    try:
        assert data.value, (width, height, screen, device, bitmap)
        assert print_window(parent, device, 2), c.get_last_error()
        start = (origin.y - window.top) * stride + (origin.x - window.left) * 4
        raw = b"".join(c.string_at(data.value + start + y * stride, width * 4) for y in range(height))
        return tuple((raw[i], raw[i + 1], raw[i + 2]) for i in range(0, len(raw), 4))
    finally:
        select(device, previous)
        delete_object(bitmap)
        delete_dc(device)
        release_dc(parent, screen)


def window_text(hwnd):
    length = send(hwnd, 0xE, 0, 0)  # WM_GETTEXTLENGTH
    text = c.create_unicode_buffer(length + 1)
    send(hwnd, 0xD, len(text), c.addressof(text))
    return text.value


def edit_source(editor, value):
    text = c.create_unicode_buffer(value)
    send(editor, 0xB1, 0, -1)
    send(editor, 0xC2, 1, c.addressof(text))
    assert window_text(editor) == value


def visible_control(parent, identifier):
    deadline = time.monotonic() + 5
    while time.monotonic() < deadline:
        handle = child(parent, identifier)
        if handle and visible(handle):
            return handle
        time.sleep(.03)
    raise AssertionError(f"Visible control {identifier} missing")


def check_accessible_preview(hwnd, expected):
    script = f"""
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using Accessibility;
public static class DeskKitAccessiblePreview {{
    [DllImport("oleacc")]
    private static extern int AccessibleObjectFromWindow(IntPtr window, uint id, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IAccessible accessible);
    public static string Name(IntPtr window) {{
        Guid iid = typeof(IAccessible).GUID;
        IAccessible accessible;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(window, unchecked((uint)-4), ref iid, out accessible));
        return accessible.get_accName(0);
    }}
}}
'@ -ReferencedAssemblies Accessibility -ErrorAction Stop
$name = [DeskKitAccessiblePreview]::Name([IntPtr]{hwnd})
if (-not $name.Contains('{expected}')) {{ throw "preview accessible name was: $name" }}
"""
    payload = base64.b64encode(script.encode("utf-16-le")).decode("ascii")
    result = subprocess.run(["powershell", "-NoProfile", "-EncodedCommand", payload], capture_output=True)
    assert result.returncode == 0, result.stderr.decode("utf-8", errors="replace")


def png_chunk(name, value):
    return struct.pack(">I", len(value)) + name + value + struct.pack(">I", zlib.crc32(name + value))


def dark_theme():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize") as key:
            return winreg.QueryValueEx(key, "AppsUseLightTheme")[0] == 0
    except FileNotFoundError:
        return False


def dib_color(rgb):
    return rgb & 0xff, (rgb >> 8) & 0xff, rgb >> 16


def check_text_colors(note, editor):
    plain = "大号 Color MMM"
    green = '<span style="color:#1C3D31">' + plain + '</span>'
    blue = '<span style="color:#1E3454">' + plain + '</span>'
    menu = get_menu(note, False)
    assert all(menu_state(menu, command, 0) != 0xffffffff for command in range(0x3400, 0x3470, 16))
    edit_source(editor, plain)
    send(editor, 0xB1, 0, -1)
    send(note, 0x112, 0x3420, 0)
    assert window_text(editor) == green
    send(note, 0x112, 0x3430, 0)
    assert window_text(editor) == blue
    assert send(editor, 0xC7, 0, 0) and window_text(editor) == green
    send(editor, 0xB1, 0, -1)
    send(note, 0x112, 0x3400, 0)
    assert window_text(editor) == plain
    send(editor, 0xB1, 0, -1)
    send(note, 0x112, 0x3430, 0)

    rgb = 0xDBEAFE if dark_theme() else 0x1E3454
    target = dib_color(rgb)
    send(note, 0x112, 0x3280, 0)  # 20 DIP
    send(note, 0x112, 0x3300, 0)
    preview = child(note, 308)
    assert window_text(preview) == plain
    assert target in snapshot(preview), (rgb, len(set(snapshot(preview))))
    send(preview, 0x100, 0x73, 0)
    send(note, 0x112, 0x3220, 0)  # Restore 14 DIP for the subsequent font size check.


def check_highlight(note, editor):
    plain = "Marked 中文 " * 230
    colored = '<span style="color:#1E3454">' + plain + '</span>'
    marked = "<mark>" + colored + "</mark>"
    assert menu_state(get_menu(note, False), 0x3470, 0) == 0
    edit_source(editor, colored)
    send(editor, 0xB1, 0, -1)
    send(note, 0x112, 0x3470, 0)
    assert window_text(editor) == marked
    send(note, 0x112, 0x3470, 0)
    assert window_text(editor) == colored
    assert send(editor, 0xC7, 0, 0) and window_text(editor) == marked

    send(note, 0x112, 0x3280, 0)
    send(note, 0x112, 0x3300, 0)
    preview = child(note, 308)
    assert window_text(preview) == plain
    dark = dark_theme()
    highlight = dib_color(0x5C4D1F if dark else 0xFDE68A)
    blue = dib_color(0xDBEAFE if dark else 0x1E3454)
    bounds = w.RECT()
    assert get_rect(preview, c.byref(bounds))
    pixels = snapshot(preview)
    rows = [y for y in range(bounds.bottom) if highlight in pixels[y * bounds.right:(y + 1) * bounds.right]]
    assert len(rows) > 40 and blue in pixels
    send(preview, 0x100, 0x23, 0)  # End scrolls into the wrapped highlighted range.
    end = snapshot(preview)
    assert highlight in end and end != pixels
    send(preview, 0x100, 0x24, 0)
    assert snapshot(preview) == pixels
    send(preview, 0x100, 0x73, 0)
    send(note, 0x112, 0x3220, 0)


with tempfile.TemporaryDirectory(prefix="DeskKit-note-preview-") as tmp:
    folder = Path(tmp)
    fixture = folder / "fixture.png"
    fixture.write_bytes(b"\x89PNG\r\n\x1a\n" +
        png_chunk(b"IHDR", struct.pack(">IIBBBBB", 4, 4, 8, 2, 0, 0, 0)) +
        png_chunk(b"IDAT", zlib.compress((b"\0" + b"\x12\x35\x80" * 4) * 4)) + png_chunk(b"IEND", b""))
    saved = '<span style="color:#1E3454"><mark>**重点**</mark></span>\r\n- 列表\r\n- [x] 完成\r\n- [ ] 检查\r\n1. 编号' + "\r\n长正文继续滚动" * 50
    projected = "重点\r\n• 列表\r\n☑ 完成\r\n☐ 检查\r\n1. 编号" + "\r\n长正文继续滚动" * 50
    for restart in (False, True):
        proc = subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-notes", folder, fixture])
        try:
            tray = owned(proc, "DeskKit.Tray")
            if not restart:
                send(tray, 0x111, 9, 0)
            note = owned(proc, "DeskKit.Note")
            editor = visible_control(note, 302)
            if not restart:
                menu = get_menu(note, False)
                assert menu_state(menu, 0x3300, 0) == 0
                plain = "MMM WWW Vivid 中文"
                pixels = {}
                for marker in ("", "**", "_", "~~"):
                    edit_source(editor, marker + plain + marker)
                    send(note, 0x112, 0x3300, 0)
                    preview = child(note, 308)
                    assert visible(preview) and not visible(editor)
                    assert menu_state(menu, 0x3300, 0) & 8
                    assert window_text(preview) == plain
                    pixels[marker] = snapshot(preview)
                    assert visible(note) and visible(preview), ("after snapshot", proc.poll(), visible(note), visible(preview))
                    send(preview, 0x100, 0x73, 0)  # F4
                    assert visible(editor) and not visible(preview), (marker, proc.poll(), visible(note), visible(editor), visible(preview), hex(menu_state(menu, 0x3300, 0)))
                assert len(set(pixels[""])) > 10
                assert all(pixels[marker] != pixels[""] for marker in ("**", "_", "~~"))
                assert pixels["**"] != pixels["~~"]
                check_text_colors(note, editor)
                check_highlight(note, editor)
                edit_source(editor, saved)
                send(editor, 0x302, 0, 0)
            assert window_text(editor) == saved
            send(editor, 0x100, 0x73, 0)
            preview = child(note, 308)
            assert visible(preview) and window_text(preview) == projected
            if not restart:
                check_accessible_preview(preview, "重点")
                time.sleep(1.1)  # Let native drawing resources retire before the next capture.
                before = snapshot(preview)
                send(preview, 0x100, 0x22, 0)  # Page Down
                assert snapshot(preview) != before
                assert not style(preview, -16) & 0x200000  # no WS_VSCROLL
                send(preview, 0x100, 0x24, 0)  # Home
                assert snapshot(preview) == before
                send(note, 0x112, 0x3280, 0)  # 20 DIP
                assert snapshot(preview) != before
                send(child(note, 303), 0xF5, 0, 0)
                assert not visible(preview) and visible(child(note, 306))
                send(child(note, 303), 0xF5, 0, 0)
                assert visible(preview)
            send(tray, 0x111, 2, 0)
            assert proc.wait(timeout=5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()

print("PASS: DirectWrite emphasis/color/highlight pixels, list projection, MSAA, scroll, font, attachment, markup undo/reset and restart")
