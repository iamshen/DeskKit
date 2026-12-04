"""Save and cancel using the real Windows save dialog on an isolated note attachment."""
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import struct
import subprocess
import tempfile
import time
import zlib

from calendar_window import api, child, find, is_window, owned, publish, root, send

def chunk(name, payload):
    return struct.pack(">I", len(payload)) + name + payload + struct.pack(">I", zlib.crc32(name + payload))

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
with tempfile.TemporaryDirectory() as tmp:
    folder = Path(tmp)
    source = folder / "fixture.png"
    source.write_bytes(b"\x89PNG\r\n\x1a\n" +
        chunk(b"IHDR", struct.pack(">IIBBBBB", 1024, 480, 8, 2, 0, 0, 0)) +
        chunk(b"IDAT", zlib.compress((b"\0" + b"\x08\x35\xa8" * 1024) * 480)) + chunk(b"IEND", b""))
    proc = subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-notes", folder / "data", source])
    try:
        tray = owned(proc, "DeskKit.Tray")
        send(tray, 0x111, 9, 0)
        note = owned(proc, "DeskKit.Note")
        assert api("GetPropW", w.HANDLE, w.HWND, w.LPCWSTR)(note, "OleDropTargetInterface")
        send(child(note, 302), 0x302, 0, 0)
        send(child(note, 303), 0xf5, 0, 0)
        for cancel in (True, False):
            destination = folder / ("取消.png" if cancel else "保存的原图.png")
            assert post(child(note, 306), 0xf5, 0, 0)
            dialog = owned(proc, "#32770", "另存原图")
            name = c.create_unicode_buffer(str(destination))
            enum = c.WINFUNCTYPE(w.BOOL, w.HWND, c.c_ssize_t)
            edits = []
            get_class = api("GetClassNameW", c.c_int, w.HWND, w.LPWSTR, c.c_int)
            @enum
            def inspect(hwnd, unused):
                kind = c.create_unicode_buffer(128)
                get_class(hwnd, kind, len(kind))
                if kind.value == "Edit":
                    edits.append(hwnd)
                return True
            until = time.monotonic() + 3
            while not edits and time.monotonic() < until:
                api("EnumChildWindows", w.BOOL, w.HWND, enum, c.c_ssize_t)(dialog, inspect, 0)
                time.sleep(.03)
            assert edits
            edit = edits[0]
            send(edit, 0xc, 0, c.addressof(name))
            assert post(child(dialog, 2 if cancel else 1), 0xf5, 0, 0)
            limit = time.monotonic() + 4
            while is_window(dialog) and time.monotonic() < limit:
                time.sleep(.02)
            assert not is_window(dialog)
            if cancel:
                assert not destination.exists()
            else:
                while not destination.exists() and time.monotonic() < limit:
                    time.sleep(.03)
                assert destination.read_bytes() == source.read_bytes()
        send(tray, 0x111, 2, 0)
        assert proc.wait(timeout=5) == 0
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()
print("Native save dialog: cancel and byte-identical export of 1024x480 original passed")
