"""Verify native calendar list focus pixels and error-field keyboard focus in isolation."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from datetime import date, timedelta
from importlib import import_module
from pathlib import Path
import sqlite3
import struct
import subprocess
import tempfile
import time

from calendar_window import api, child, is_window, owned, owner, send

graphics = import_module("calendar-desktop-style")
accessibility = import_module("calendar-redraw-accessibility")
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)


def text(control):
    # GetWindowText cannot read an EDIT belonging to another process.
    value = c.create_unicode_buffer(send(control, 0xE, 0, 0) + 1)
    send(control, 0xD, len(value), c.addressof(value))
    return value.value


def focused(window):
    info = accessibility.GuiThread(size=c.sizeof(accessibility.GuiThread))
    assert accessibility.gui(owner(window, None), c.byref(info))
    return info.focus


def focus(dialog, control):
    assert control, "Target control has not been created"
    send(dialog, 0x28, control, 1)  # WM_NEXTDLGCTL with an explicit target HWND.
    assert focused(dialog) == control


def focus_pixels(panel, listing, item=None):
    outer, bounds = graphics.bounds(panel), graphics.bounds(listing)
    dpi = graphics.dpi_for_window(panel)
    scale = dpi / 96
    if item is not None:
        row = w.RECT()
        assert send(listing, 0x198, item, c.addressof(row)) >= 0
        assert row.left < row.right and row.top < row.bottom, (item, row)
        bounds.right = min(bounds.right, bounds.left + row.right)
        bounds.bottom = min(bounds.bottom, bounds.top + row.bottom)
        bounds.top += row.top
    width, height = outer.right - outer.left, outer.bottom - outer.top
    bitmap_header = c.create_string_buffer(struct.pack("<IiiHHIIiiII", 40, width, -height,
                                                        1, 32, 0, 0, 0, 0, 0, 0))
    dc = graphics.create_dc(None)
    pointer = c.c_void_p()
    bitmap = graphics.create_dib(dc, bitmap_header, 0, c.byref(pointer), None, 0)
    previous = graphics.select(dc, bitmap)
    try:
        time.sleep(.15)  # Wait for the queued composed frame.
        assert graphics.print_window(panel, dc, 2)
        pixels = c.string_at(pointer, width * height * 4)
    finally:
        graphics.select(dc, previous)
        graphics.delete(bitmap)
        graphics.delete_dc(dc)
    right, top, bottom = bounds.right - outer.left, bounds.top - outer.top, bounds.bottom - outer.top
    count = 0
    # Measure the outline against the background at the text-free right edge.
    for y in range(top + round(3 * scale), bottom - round(3 * scale)):
        for x in range(right - round(3 * scale), right):
            offset = (y * width + x) * 4
            b, g, r = pixels[offset:offset + 3]
            if min(r, g, b) >= 100 and max(r, g, b) - min(r, g, b) < 55:
                count += 1
    return count


def verify_list(panel, prior_id, list_id, next_id, empty=False):
    prior, listing, next_control = (child(panel, i) for i in (prior_id, list_id, next_id))
    count = send(listing, 0x18B, 0, 0)
    assert (count == 0) == empty
    focus(panel, prior)
    row = None if empty else 0
    if not empty:
        send(listing, 0x186, c.c_size_t(-1).value, 0)  # Clear selection while retaining a caret.
        assert send(listing, 0x188, 0, 0) == -1
    before = focus_pixels(panel, listing, row)
    send(prior, 0x100, 9, 0)
    assert focused(panel) == listing
    if not empty:
        assert send(listing, 0x19F, 0, 0) == row
    after = focus_pixels(panel, listing, row)
    assert after >= before + 4, (list_id, before, after)
    if not empty:
        send(listing, 0x186, row, 0)
        send(listing, 0x100, 0x24, 0)  # Home refreshes selection without moving the caret.
        assert send(listing, 0x188, 0, 0) == row
        selected_focus = focus_pixels(panel, listing, row)
        assert selected_focus >= before + 4, (list_id, selected_focus)
    send(listing, 0x100, 9, 0)
    assert focused(panel) == next_control
    blurred = focus_pixels(panel, listing, row)
    assert blurred + 4 <= after, (list_id, after, blurred)
    if not empty:
        assert send(listing, 0x188, 0, 0) == row
    print(f"list {list_id} empty={empty} focus pixels={before}/{after}/{blurred}")


def verify_editor(proc, panel, data):
    assert post(child(panel, 7), 0xF5, 0, 0)
    dialog = owned(proc, "#32770", "新建日程")
    # A dialog HWND is discoverable before native template children and
    # WM_INITDIALOG have finished. Wait until its input and commands exist.
    until = time.monotonic() + 5
    while time.monotonic() < until:
        if (graphics.visible(dialog) and all(child(dialog, id) for id in (1, 2, *range(200, 208)))
                and text(child(dialog, 203)) == "15"):
            break
        time.sleep(.02)
    else:
        raise AssertionError("Calendar editor controls did not initialize")

    def field(id, value):
        buffer = c.create_unicode_buffer(value)
        send(child(dialog, id), 0xC, 0, c.addressof(buffer))

    def rejected(id, message):
        save = child(dialog, 1)
        focus(dialog, save)
        send(save, 0xF5, 0, 0)
        assert is_window(dialog) and focused(dialog) == child(dialog, id)
        assert message in text(child(dialog, 207)), text(child(dialog, 207))
        with closing(sqlite3.connect(Path(data) / "deskkit.db")) as db:
            assert db.execute("SELECT COUNT(*) FROM calendar_events").fetchone()[0] == 0
        print(f"invalid field {id} retained dialog and received native focus")

    rejected(200, "标题")
    field(200, "键盘修正后跨午夜日程")
    field(201, "错误的开始时间")
    rejected(201, "开始时间")
    field(201, f"{date.today()} 23:30")
    field(202, "错误的结束时间")
    rejected(202, "结束时间")
    field(202, f"{date.today()} 22:00")
    rejected(202, "晚于开始时间")
    field(202, f"{date.today() + timedelta(days=1)} 00:30")
    field(203, "-1")
    rejected(203, "提前量")
    field(203, "15")
    assert text(child(dialog, 200)) == "键盘修正后跨午夜日程"
    send(child(dialog, 1), 0xF5, 0, 0)
    until = time.monotonic() + 2
    while is_window(dialog) and time.monotonic() < until:
        time.sleep(.01)
    assert not is_window(dialog)
    with closing(sqlite3.connect(Path(data) / "deskkit.db")) as db:
        assert db.execute("SELECT title, remind_before_minutes FROM calendar_events").fetchall() == [("键盘修正后跨午夜日程", 15)]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    args = parser.parse_args()
    assert api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)(-4)
    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-keyboard-") as data:
        proc = subprocess.Popen([args.app, "--preview-calendar-desktop", data])
        try:
            tray = owned(proc, "DeskKit.Tray")
            send(tray, 0x111, 10, 0)
            panel = owned(proc, "#32770", "桌面月历")
            send(child(panel, 8), 0xF5, 0, 0)
            verify_list(panel, 11, 10, 18, empty=True)
            verify_editor(proc, panel, data)
            verify_list(panel, 7, 6, 8)
            verify_list(panel, 11, 10, 18)
            send(panel, 0x10, 0, 0)
            send(tray, 0x111, 2, 0)
            assert proc.wait(5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait(5)
    print("PASS native Tab focus, calendar lists, editor invalid-field focus, retained draft and successful save")


if __name__ == "__main__":
    main()
