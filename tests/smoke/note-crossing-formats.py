"""Check native crossing note formatting, retained selection, undo, preview and restart."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import subprocess
import tempfile

from calendar_window import api, child, owned, publish, root, send

HIGHLIGHT = 0x3470
BLUE = 0x3430
GREEN = 0x3420
DEFAULT = 0x3400
PREVIEW = 0x3300
SOURCE = "**中文** 重点"
MARKED = "**中<mark>文</mark>**<mark> 重点</mark>"


def body(hwnd):
    size = send(hwnd, 0xE, 0, 0) + 1
    text = c.create_unicode_buffer(size)
    send(hwnd, 0xD, size, c.addressof(text))
    return text.value


def replace(editor, value):
    buffer = c.create_unicode_buffer(value)
    send(editor, 0xB1, 0, -1)
    send(editor, 0xC2, 1, c.addressof(buffer))


def selection(editor):
    start, end = c.c_int(), c.c_int()
    send(editor, 0xB0, c.addressof(start), c.addressof(end))
    return start.value, end.value


def command(note, code):
    send(note, 0x112, code, 0)


def preview_text(note, expected):
    view = child(note, 308)
    if not view or not api("IsWindowVisible", w.BOOL, w.HWND)(view):
        command(note, PREVIEW)
        view = child(note, 308)
    assert api("IsWindowVisible", w.BOOL, w.HWND)(view)
    result = body(view)
    assert result == expected, repr(result)


def check(note, editor, baseline):
    replace(editor, SOURCE)
    send(editor, 0xB1, 3, 9)
    command(note, HIGHLIGHT)
    if baseline:
        assert body(editor) == "**中<mark>文** 重点</mark>"
        preview_text(note, "**中文** 重点")
        print("Baseline shows literal stars after applying highlight")
        return

    assert body(editor) == MARKED and selection(editor) == (9, 28)
    command(note, HIGHLIGHT)
    assert body(editor) == SOURCE and selection(editor) == (3, 9)
    assert send(editor, 0xC7, 0, 0) and body(editor) == MARKED
    replace(editor, SOURCE)
    send(editor, 0xB1, 3, 9)
    command(note, HIGHLIGHT)
    assert send(editor, 0xC7, 0, 0) and body(editor) == SOURCE

    replace(editor, "前缀 **中文**")
    send(editor, 0xB1, 0, 6)
    command(note, BLUE)
    blue = '<span style="color:#1E3454">前缀 </span>**<span style="color:#1E3454">中</span>文**'
    assert body(editor) == blue
    command(note, GREEN)
    green = blue.replace("#1E3454", "#1C3D31")
    assert body(editor) == green
    assert send(editor, 0xC7, 0, 0) and body(editor) == blue

    replace(editor, "前缀 **中文**")
    send(editor, 0xB1, 0, 6)
    command(note, BLUE)
    command(note, DEFAULT)
    assert body(editor) == "前缀 **中文**" and selection(editor) == (0, 6)

    replace(editor, SOURCE)
    send(editor, 0xB1, 3, 9)
    command(note, HIGHLIGHT)
    preview_text(note, "中文 重点")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, default=root / "DeskKit.App" / publish / "DeskKit.exe")
    parser.add_argument("--baseline", action="store_true")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-crossing-note-") as folder:
        for fresh in ([True] if args.baseline else [True, False]):
            with subprocess.Popen([args.app.resolve(), "--preview-notes", folder]) as process:
                try:
                    tray = owned(process, "DeskKit.Tray")
                    if fresh:
                        send(tray, 0x111, 9, 0)
                    note = owned(process, "DeskKit.Note")
                    editor = child(note, 302)
                    if fresh:
                        check(note, editor, args.baseline)
                    else:
                        assert body(editor) == MARKED
                        preview_text(note, "中文 重点")
                    send(tray, 0x111, 2, 0)
                    assert process.wait(timeout=5) == 0
                finally:
                    if process.poll() is None:
                        process.kill()
                        process.wait()
    if not args.baseline:
        print("Crossing highlight, color replacement/clear, native undo, preview text and restart passed")


if __name__ == "__main__":
    main()
