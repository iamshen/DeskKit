"""Check interactive Markdown checklist rows in the normal native DeskKit host."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

from calendar_window import api, child, owned, send
from portable_fixture import prepare_empty_layout

CLIENT_RECT = api("GetClientRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
TO_SCREEN = api("ClientToScreen", w.BOOL, w.HWND, c.POINTER(w.POINT))
REDRAW = api("RedrawWindow", w.BOOL, w.HWND, c.c_void_p, w.HANDLE, w.UINT)
GET_SCROLL = api("GetScrollPos", c.c_int, w.HWND, c.c_int)
DPI = api("GetDpiForWindow", w.UINT, w.HWND)
NATIVE = import_module("note-explorer-drop-sandbox")
LONG_ROW = "- [ ] <mark>" + "中文字及 English 串接折行 " * 9 + "</mark>"
INITIAL = "\r\n".join(("- [ ] **首项**", LONG_ROW, *(["中段正文"] * 24), "- [x] _尾项_"))
TOGGLED_FIRST = INITIAL.replace("- [ ] **首项**", "- [x] **首项**", 1)
TOGGLED_LONG = INITIAL.replace("- [ ] <mark>", "- [x] <mark>", 1)
TOGGLED_LAST = TOGGLED_LONG.replace("- [x] _尾项_", "- [ ] _尾项_", 1)


def text(hwnd):
    value = c.create_unicode_buffer(send(hwnd, 14, 0, 0) + 1)
    send(hwnd, 13, len(value), c.addressof(value))
    return value.value


def press(preview, key, physical):
    if physical:
        extended = int(key in (0x26, 0x28, 0x23))
        NATIVE.inject(NATIVE.key(key, extended), NATIVE.key(key, extended | 2))
    else:
        send(preview, 0x100, key, 0)
        send(preview, 0x101, key, 0)


def click(preview, x, y, physical):
    if physical:
        pt = w.POINT(x, y)
        assert TO_SCREEN(preview, c.byref(pt))
        assert NATIVE.at(pt) == preview
        NATIVE.move(pt.x, pt.y)
        NATIVE.inject(NATIVE.button(2), NATIVE.button(4))
    else:
        pos = x | y << 16
        send(preview, 0x201, 1, pos)
        send(preview, 0x202, 0, pos)


def exercise(note, editor, physical, expect_missing):
    value = c.create_unicode_buffer(INITIAL)
    send(editor, 0xC2, 1, c.addressof(value))
    assert text(editor) == INITIAL
    send(note, 0x112, 0x3300, 0)
    preview = child(note, 308)
    assert preview and REDRAW(preview, None, None, 0x101)
    assert text(preview).startswith("☐ 首项\r\n☐ ")
    scale = DPI(preview) / 96
    first_x, first_y = round(6 * scale), round(8 * scale)
    click(preview, first_x, first_y, physical)
    if expect_missing:
        press(preview, 0x20, physical)
        assert text(editor) == INITIAL
        print(f"Baseline reproduced dpi={DPI(preview)} click_and_space_have_no_effect")
        return INITIAL
    NATIVE.wait(lambda: text(editor) == TOGGLED_FIRST and text(preview).startswith("☑ 首项"), "First checkbox click")
    press(preview, 0x20, physical)
    NATIVE.wait(lambda: text(editor) == INITIAL, "Space toggle on selected checklist item")
    press(preview, 0x28, physical)
    press(preview, 0x20, physical)
    NATIVE.wait(lambda: text(editor) == TOGGLED_LONG, "Second checkbox on wrapped row")
    assert text(preview).startswith("☐ 首项\r\n☑ ")
    press(preview, 0x28, physical)
    NATIVE.wait(lambda: GET_SCROLL(preview, 1) > 0, "Keyboard selection revealed last item")
    assert REDRAW(preview, None, None, 0x101)
    bounds = w.RECT()
    assert CLIENT_RECT(preview, c.byref(bounds))
    y = bounds.bottom - round(9 * scale)
    click(preview, 5 * first_x, y, physical)  # The label is not the checkbox.
    assert text(editor) == TOGGLED_LONG
    click(preview, first_x, y, physical)
    NATIVE.wait(lambda: text(editor) == TOGGLED_LAST and text(preview).endswith("☐ 尾项"), "Scrolled checkbox click")
    assert GET_SCROLL(preview, 1) > 0
    press(preview, 0x73, physical)  # Return to source.
    NATIVE.wait(lambda: NATIVE.visible(editor), "Return to source")
    assert send(editor, 0xc7, 0, 0) and text(editor) == TOGGLED_LONG  # Standard native Undo.
    print(f"Checklist interaction passed dpi={DPI(preview)} physical={physical} scroll={GET_SCROLL(preview, 1)}")
    return TOGGLED_LONG


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", required=True, type=Path)
    parser.add_argument("--physical", action="store_true")
    parser.add_argument("--expect-missing", action="store_true")
    args = parser.parse_args()
    if args.physical and os.environ.get("USERNAME") != "WDAGUtilityAccount":
        parser.error("Physical input is only for the isolated Windows Sandbox")
    with tempfile.TemporaryDirectory(prefix="DeskKit-note-checklist-") as tmp:
        home = Path(tmp)
        prepare_empty_layout(home)
        (home / "portable.flag").touch()
        app = home / "DeskKit.exe"
        shutil.copyfile(args.app, app)
        for dll in args.app.parent.glob("*.dll"):
            shutil.copy(dll, home)
        for restart in (False, True):
            process = subprocess.Popen([app])
            try:
                tray = owned(process, "DeskKit.Tray")
                if not restart:
                    send(tray, 0x111, 9, 0)
                note = owned(process, "DeskKit.Note", descendants=True)
                editor = child(note, 302)
                if restart:
                    assert text(editor) == persisted, text(editor)
                    print("Restart retained exactly the Markdown produced after native Undo")
                else:
                    if args.physical:
                        send(note, 0x112, 0x1140, 0)  # A normal independent topmost note, unoccluded in Sandbox.
                    persisted = exercise(note, editor, args.physical, args.expect_missing)
                send(tray, 0x111, 2, 0)
                assert process.wait(5) == 0
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait()


if __name__ == "__main__":
    main()
