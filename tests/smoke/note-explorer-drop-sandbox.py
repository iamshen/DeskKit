"""Drag a real Explorer PNG into a native note, restart and exercise Win+D in Sandbox."""
import argparse
import base64
import ctypes as c
from ctypes import wintypes as w
from contextlib import closing
import hashlib
import json
import os
from pathlib import Path
import sqlite3
import struct
import subprocess
import tempfile
import time
import winreg
import zlib

from calendar_window import api, child, get_class_name, is_window, owned, owner, send, text
from portable_fixture import prepare_empty_layout

visible = api("IsWindowVisible", w.BOOL, w.HWND)
get_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
set_pos = api("SetWindowPos", w.BOOL, w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT)
get_parent = api("GetParent", w.HWND, w.HWND)
get_root = api("GetAncestor", w.HWND, w.HWND, w.UINT)
at = api("WindowFromPoint", w.HWND, w.POINT)
is_child = api("IsChild", w.BOOL, w.HWND, w.HWND)
get_active = api("GetForegroundWindow", w.HWND)
get_shell_window = api("GetShellWindow", w.HWND)
show = api("ShowWindow", w.BOOL, w.HWND, c.c_int)
dpi = api("GetDpiForWindow", w.UINT, w.HWND)
long_ptr = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)
menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
prop = api("GetPropW", w.HANDLE, w.HWND, w.LPCWSTR)
metric = api("GetSystemMetrics", c.c_int, c.c_int)
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
get_cursor = api("GetCursorPos", w.BOOL, c.POINTER(w.POINT))
get_dc = api("GetDC", w.HDC, w.HWND)
release_dc = api("ReleaseDC", c.c_int, w.HWND, w.HDC)
print_window = api("PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)
append_color = (17, 183, 92)


class Mouse(c.Structure):
    _fields_ = [("x", w.LONG), ("y", w.LONG), ("data", w.DWORD), ("flags", w.DWORD),
                ("time", w.DWORD), ("extra", w.WPARAM)]


class Key(c.Structure):
    _fields_ = [("key", w.WORD), ("scan", w.WORD), ("flags", w.DWORD), ("time", w.DWORD), ("extra", w.WPARAM)]


class InputData(c.Union):
    _fields_ = [("mouse", Mouse), ("key", Key)]


class Input(c.Structure):
    _fields_ = [("kind", w.DWORD), ("data", InputData)]


send_input = api("SendInput", w.UINT, w.UINT, c.POINTER(Input), c.c_int)


def inject(*events):
    native = (Input * len(events))(*events)
    if send_input(len(native), native, c.sizeof(Input)) != len(native):
        raise c.WinError(c.get_last_error())


def button(flags):
    return Input(0, InputData(mouse=Mouse(flags=flags)))


def key(vk, flags=0):
    return Input(1, InputData(key=Key(key=vk, flags=flags)))


def move(x, y):
    left, top, width, height = (metric(part) for part in (76, 77, 78, 79))
    dx = ((x - left) * 65536 + width - 1) // width
    dy = ((y - top) * 65536 + height - 1) // height
    inject(Input(0, InputData(mouse=Mouse(x=dx, y=dy, flags=0xC001))))
    actual = w.POINT()
    for _ in range(10):
        if get_cursor(c.byref(actual)) and (actual.x, actual.y) == (x, y):
            return
        time.sleep(.006)
    raise AssertionError((x, y, actual.x, actual.y))


def drag(origin, destination):
    move(*origin)
    inject(button(2))
    try:
        time.sleep(.15)
        for step in range(1, 26):
            move(*(start + (end - start) * step // 25 for start, end in zip(origin, destination)))
            time.sleep(.035)
        time.sleep(.45)
    finally:
        inject(button(4))


def show_desktop():
    inject(key(0x5B), key(0x44), key(0x44, 2), key(0x5B, 2))


def wait(probe, label):
    deadline = time.monotonic() + 9
    while time.monotonic() < deadline:
        if value := probe():
            return value
        time.sleep(.06)
    raise AssertionError(label)


def frame(hwnd):
    rect = w.RECT()
    assert get_rect(hwnd, c.byref(rect))
    return rect.left, rect.top, rect.right, rect.bottom


def middle(hwnd):
    left, top, right, bottom = frame(hwnd)
    return (left + right) // 2, (top + bottom) // 2


def pid(hwnd):
    value = w.DWORD()
    assert owner(hwnd, c.byref(value))
    return value.value


def embedded_in_explorer(hwnd):
    parent = get_root(hwnd, 1)
    shell = get_shell_window()
    return bool(parent and shell and pid(parent) == pid(shell))


def note_at(note, point):
    hit = at(w.POINT(*point))
    return hit == note or is_child(note, hit)


def rgb(note, control):
    gdi = c.WinDLL("gdi32")
    def bind(name, result, *params):
        fn = getattr(gdi, name)
        fn.restype, fn.argtypes = result, params
        return fn

    left, top, right, bottom = frame(note)
    x, y = middle(control)
    dc = get_dc(note)
    memory = bind("CreateCompatibleDC", w.HDC, w.HDC)(dc)
    bitmap = bind("CreateCompatibleBitmap", w.HANDLE, w.HDC, c.c_int, c.c_int)(dc, right - left, bottom - top)
    select = bind("SelectObject", w.HANDLE, w.HDC, w.HANDLE)
    prior = select(memory, bitmap)
    try:
        if not print_window(note, memory, 0):
            return None
        color = bind("GetPixel", w.DWORD, w.HDC, c.c_int, c.c_int)(memory, x - left, y - top)
        return tuple(color >> shift & 255 for shift in (0, 8, 16))
    finally:
        select(memory, prior)
        bind("DeleteObject", w.BOOL, w.HANDLE)(bitmap)
        bind("DeleteDC", w.BOOL, w.HDC)(memory)
        release_dc(note, dc)


def explorer_point():
    # Query the real Explorer list item, including when Explorer hides known extensions.
    powershell = r"""
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
    $shell = New-Object -ComObject Shell.Application
    $end = (Get-Date).AddSeconds(12)
    $isItem = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::ListItem)
    while ((Get-Date) -lt $end) {
        foreach ($window in @($shell.Windows())) {
            if (!$window.LocationURL -or ([uri]$window.LocationURL).LocalPath -ne 'C:\NoteDropSource') { continue }
            $hwnd = [IntPtr]([long]$window.HWND)
            $root = [Windows.Automation.AutomationElement]::FromHandle($hwnd)
            foreach ($item in $root.FindAll([Windows.Automation.TreeScope]::Descendants, $isItem)) {
                $state = $item.Current
                if ($state.IsOffscreen -or $state.Name -notin @('desk-note-fixture','desk-note-fixture.png')) { continue }
                $box = $state.BoundingRectangle
                if ($box.Width -gt 0 -and $box.Height -gt 0) {
                    @{hwnd=$hwnd.ToInt64(); x=[int]($box.Left + $box.Width / 2);
                        y=[int]($box.Top + $box.Height / 2)} | ConvertTo-Json -Compress
                    exit 0
                }
            }
        }
        Start-Sleep -Milliseconds 120
    }
    throw 'Explorer PNG row was not visible to UI Automation.'
    """
    command = base64.b64encode(powershell.encode("utf-16-le")).decode("ascii")
    return json.loads(subprocess.check_output(
        ["powershell.exe", "-NoProfile", "-NonInteractive", "-EncodedCommand", command], timeout=20,
        creationflags=subprocess.CREATE_NO_WINDOW, encoding="utf8"))


def png(path):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    pixels = b"\0" + bytes((104, 46, 209)) * 16 + bytes(append_color) * 128 + bytes((41, 88, 206)) * 16
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", 160, 90, 8, 2, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(pixels * 90)) + chunk(b"IEND", b""))


def pin_monitor(proc, note):
    assert post(note, 0x112, 0x1150, 0)
    dialog = owned(proc, "#32770", "固定便签显示器")
    options = child(dialog, 341)
    assert send(options, 0x18B, 0, 0) == 2, "Expected Sandbox single monitor and follow-window options"
    label = c.create_unicode_buffer(256)
    send(options, 0x189, 1, c.addressof(label))
    assert label.value.startswith("主显示器"), label.value
    assert send(options, 0x186, 1, 0) == 1
    assert post(child(dialog, 1), 0xF5, 0, 0)
    wait(lambda: not is_window(dialog) and menu_state(menu(note, False), 0x1150, 0) == 8, "Pin was not saved")
    return label.value


def row(data):
    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        return db.execute("SELECT image_paths, pinned_display, pos_x, pos_y, width, height FROM notes").fetchone()


def verify_picture(note):
    image = child(note, 303)
    wait(lambda: visible(image) and text(image) == "查看图片 1/1" and rgb(note, image) == append_color,
         "The attached PNG thumbnail was not rendered")
    return rgb(note, image)


def verify_desktop_toggle(explorer, note):
    send(note, 0x112, 0x1140, 0)
    wait(lambda: embedded_in_explorer(note), "Note was not embedded")
    point = middle(child(note, 302))
    left, top, _, _ = frame(note)
    assert set_pos(explorer, None, left - 12, top - 28, 630, 370, 0x40)
    wait(lambda: get_root(at(w.POINT(*point)), 2) == explorer, "Explorer should cover the embedded note")
    move(*point)
    inject(button(2), button(4))
    wait(lambda: get_active() == explorer, "Explorer did not become foreground")
    show_desktop()
    wait(lambda: note_at(note, point), "First Win+D did not reveal the embedded note")
    verify_picture(note)
    show_desktop()
    wait(lambda: get_root(at(w.POINT(*point)), 2) == explorer, "Second Win+D did not restore Explorer coverage")
    return point


def exercise(app, work, source, output):
    prepare_empty_layout(work)
    (work / "portable.flag").touch()
    data = work / "data"
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows NT\CurrentVersion") as version:
        build = ".".join(str(winreg.QueryValueEx(version, key)[0]) for key in ("CurrentBuildNumber", "UBR"))
    result = {"windows_build": build, "app_sha256": hashlib.sha256(app.read_bytes()).hexdigest()}
    current = None

    def record(stage, **details):
        result[stage] = details
        output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf8")

    launched = work / "DeskKit.exe"
    for name in (app.name, "DeskKit.Guard.exe", "e_sqlite3.dll"):
        (work / name).write_bytes(app.with_name(name).read_bytes())
    try:
        current = subprocess.Popen([launched], cwd=work)
        tray = owned(current, "DeskKit.Tray")
        mount = owned(current, "DeskKit.DesktopHost", "DeskKit", descendants=True)
        wait(lambda: embedded_in_explorer(mount), "Normal DeskKit host was not mounted in Explorer")
        record("desktop_host", pid=current.pid, explorer_pid=pid(get_shell_window()), mount=mount)
        send(tray, 0x111, 9, 0)
        note = owned(current, "DeskKit.Note", descendants=True)
        send(note, 0x112, 0x1140, 0)
        assert not get_parent(note) and long_ptr(note, -20) & 8 and visible(note)
        assert prop(note, "OleDropTargetInterface"), "Topmost note has no OLE target"
        x, y = metric(76) + 44, metric(77) + 96
        assert set_pos(note, None, x, y, 366, 288, 0x14)
        send(note, 0x232, 0, 0)
        destination = middle(child(note, 302))
        wait(lambda: note_at(note, destination), "Independent note editor is not hit-testable")
        record("before_drop", note=note, bounds=frame(note), dpi=dpi(note), destination=destination)

        subprocess.Popen([Path(os.environ["WINDIR"]) / "explorer.exe", source.parent])
        explorer = explorer_point()["hwnd"]
        role = c.create_unicode_buffer(80)
        assert get_class_name(explorer, role, len(role)) and role.value == "CabinetWClass", role.value
        show(explorer, 9)
        width = max(420, round(metric(78) * .51))
        assert set_pos(explorer, None, metric(76) + metric(78) - width, metric(77) + 40,
                       width, max(350, metric(79) - 125), 0x40)
        item = explorer_point()
        assert item["hwnd"] == explorer
        origin = item["x"], item["y"]
        wait(lambda: get_root(at(w.POINT(*origin)), 2) == explorer and note_at(note, destination),
             "Explorer source row or independent note is covered")
        assert not list((data / "images").glob("*"))
        original = source.read_bytes()
        drag(origin, destination)
        rgb_before = verify_picture(note)
        attachments, *_ = row(data)
        relative, = json.loads(attachments)
        attachment = data / relative
        assert attachment.parent == data / "images" and attachment.read_bytes() == source.read_bytes() == original
        digest = hashlib.sha256(original).hexdigest()
        record("drop", explorer=explorer, source=origin, destination=destination, picture=relative,
               bytes=len(original), sha256=digest, thumbnail_rgb=rgb_before, original_unchanged=True)

        pinned_label = pin_monitor(current, note)
        saved = frame(note)
        record("pin", display=pinned_label, bounds=saved, dpi=dpi(note))
        send(tray, 0x111, 2, 0)
        assert current.wait(timeout=6) == 0
        saved_row = row(data)
        assert saved_row[1].startswith("monitor:") and json.loads(saved_row[0]) == [relative]

        current = subprocess.Popen([launched], cwd=work)
        tray = owned(current, "DeskKit.Tray")
        note = owned(current, "DeskKit.Note")
        wait(lambda: not get_parent(note) and long_ptr(note, -20) & 8 and visible(note),
             "Independent topmost note was not restored")
        assert frame(note) == saved, (frame(note), saved)
        assert menu_state(menu(note, False), 0x1150, 0) == 8 and saved_row == row(data)
        assert attachment.read_bytes() == source.read_bytes() == original
        record("restart", bounds=frame(note), pin=saved_row[1], thumbnail_rgb=verify_picture(note),
               exit_before_restart=0, original_unchanged=True)
        point = verify_desktop_toggle(explorer, note)
        record("win_d", check_point=point, explorer_restored=True, embedded_note_revealed=True)
        send(tray, 0x111, 2, 0)
        assert current.wait(timeout=6) == 0
        assert source.read_bytes() == original
        record("exit", status=0, result="PASS")
    finally:
        if current and current.poll() is None:
            current.kill()
            current.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Windows Sandbox guest required")
    assert api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)(-4)
    source = Path(r"C:\NoteDropSource\desk-note-fixture.png")
    source.parent.mkdir()
    png(source)
    with tempfile.TemporaryDirectory(prefix="DeskKit-note-explorer-") as work:
        exercise(args.app, Path(work), source, args.output)


if __name__ == "__main__":
    main()
