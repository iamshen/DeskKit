"""Save and cancel using the real Windows save dialog on an isolated note attachment."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import struct
import subprocess
import tempfile
import time
import zlib
from urllib.parse import unquote

from calendar_window import api, child, find, is_window, owned, publish, root, send

def chunk(name, payload):
    return struct.pack(">I", len(payload)) + name + payload + struct.pack(">I", zlib.crc32(name + payload))

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
parser = argparse.ArgumentParser()
parser.add_argument("--markdown", action="store_true")
parser.add_argument("--crossing-highlight", action="store_true")
args = parser.parse_args()
markdown = args.markdown or args.crossing_highlight
with tempfile.TemporaryDirectory() as tmp:
    folder = Path(tmp)
    source = folder / "fixture.png"
    source.write_bytes(b"\x89PNG\r\n\x1a\n" +
        chunk(b"IHDR", struct.pack(">IIBBBBB", 1024, 480, 8, 2, 0, 0, 0)) +
        chunk(b"IDAT", zlib.compress((b"\0" + b"\x08\x35\xa8" * 1024) * 480)) + chunk(b"IEND", b""))
    proc = subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-notes", folder / "数据 #1%", source])
    try:
        tray = owned(proc, "DeskKit.Tray")
        send(tray, 0x111, 9, 0)
        note = owned(proc, "DeskKit.Note")
        assert api("GetPropW", w.HANDLE, w.HWND, w.LPCWSTR)(note, "OleDropTargetInterface")
        send(child(note, 302), 0x302, 0, 0)
        body = '<span style="color:#1E3454"><mark>**刚输入的中文**</mark></span>\r\n- [x] 检查'
        if markdown:
            editor = child(note, 302)
            inserted = c.create_unicode_buffer("**中文** 重点" if args.crossing_highlight else body)
            send(editor, 0xc2, 1, c.addressof(inserted))
            if args.crossing_highlight:
                send(editor, 0xB1, 3, 9)
                send(note, 0x112, 0x3470, 0)
                body = "**中<mark>文</mark>**<mark> 重点</mark>"
            send(note, 0x112, 0x3300, 0)
        else:
            send(child(note, 303), 0xf5, 0, 0)
        for cancel in (True, False):
            destination = folder / ("取消.png" if cancel else "保存的原图.png")
            if markdown:
                destination = destination.with_suffix(".md")
                assert post(note, 0x112, 0x3100, 0)
            else:
                assert post(child(note, 306), 0xf5, 0, 0)
            dialog = owned(proc, "#32770", "导出 Markdown" if markdown else "另存原图")
            name = c.create_unicode_buffer(str(destination))
            enum = c.WINFUNCTYPE(w.BOOL, w.HWND, c.c_ssize_t)
            edits = []
            get_class = api("GetClassNameW", c.c_int, w.HWND, w.LPWSTR, c.c_int)
            @enum
            def inspect(hwnd, unused):
                kind = c.create_unicode_buffer(128)
                get_class(hwnd, kind, len(kind))
                if kind.value != "Edit" or not c.windll.user32.IsWindowVisible(w.HWND(hwnd)):
                    return True
                # File dialogs also contain an address or search edit. Wait for the suggested filename.
                current = c.create_unicode_buffer(512)
                send(hwnd, 0xD, len(current), c.addressof(current))
                if current.value.startswith("便签" if markdown else "便签图片"):
                    edits.append(hwnd)
                return True
            until = time.monotonic() + 3
            while not edits and time.monotonic() < until:
                api("EnumChildWindows", w.BOOL, w.HWND, enum, c.c_ssize_t)(dialog, inspect, 0)
                time.sleep(.03)
            assert edits
            edit = edits[0]
            send(dialog, 0x28, edit, 1)  # WM_NEXTDLGCTL
            send(edit, 0xB1, 0, -1)
            send(edit, 0xC2, 1, c.addressof(name))  # notify the shell of an actual edit
            time.sleep(.3)
            actual = c.create_unicode_buffer(len(name))
            send(edit, 0xD, len(actual), c.addressof(actual))
            assert actual.value == str(destination)
            assert post(child(dialog, 2 if cancel else 1), 0xf5, 0, 0)
            limit = time.monotonic() + 4
            while is_window(dialog) and time.monotonic() < limit:
                time.sleep(.02)
            assert not is_window(dialog)
            if cancel:
                assert not destination.exists()
            else:
                limit = time.monotonic() + 5
                while not destination.exists() and time.monotonic() < limit:
                    time.sleep(.03)
                if markdown:
                    assert destination.exists(), list(folder.rglob("*." + destination.suffix[1:]))
                    result = destination.read_bytes().decode("utf8")
                    prefix = body + "\n\n![便签图片 1](<"
                    assert result.startswith(prefix) and result.endswith(">)"), repr(result)
                    linked = destination.parent / unquote(result[len(prefix):-2])
                    assert linked.read_bytes() == source.read_bytes()
                else:
                    assert destination.exists(), list(folder.rglob("*.png"))
                    assert destination.read_bytes() == source.read_bytes()
        send(tray, 0x111, 2, 0)
        assert proc.wait(timeout=5) == 0
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()
print("Native save dialog: cancel and export passed", "Markdown with original link" if markdown else "byte-identical original")
