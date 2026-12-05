"""Observe real Windows Sandbox clipboard access during a blocked note attachment."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
import hashlib
import json
import os
from pathlib import Path
import sqlite3
import struct
import subprocess
import sys
import tempfile
import time
import zlib

from calendar_window import api, child, is_window, owned, send, text


post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
open_clipboard = api("OpenClipboard", w.BOOL, w.HWND)
close_clipboard = api("CloseClipboard", w.BOOL)
clipboard_window = api("GetOpenClipboardWindow", w.HWND)
empty_clipboard = api("EmptyClipboard", w.BOOL)
register_format = api("RegisterClipboardFormatW", w.UINT, w.LPCWSTR)
set_clipboard = api("SetClipboardData", w.HANDLE, w.UINT, w.HANDLE)
get_clipboard = api("GetClipboardData", w.HANDLE, w.UINT)
create_window = api("CreateWindowExW", w.HWND, w.DWORD, w.LPCWSTR, w.LPCWSTR, w.DWORD,
                    c.c_int, c.c_int, c.c_int, c.c_int, w.HWND, w.HMENU, w.HINSTANCE, w.LPVOID)
destroy_window = api("DestroyWindow", w.BOOL, w.HWND)
kernel = c.WinDLL("kernel32", use_last_error=True)


def bind(name, result, *arguments):
    func = getattr(kernel, name)
    func.restype, func.argtypes = result, arguments
    return func


global_alloc = bind("GlobalAlloc", w.HANDLE, w.UINT, c.c_size_t)
global_free = bind("GlobalFree", w.HANDLE, w.HANDLE)
global_lock = bind("GlobalLock", c.c_void_p, w.HANDLE)
global_unlock = bind("GlobalUnlock", w.BOOL, w.HANDLE)
global_size = bind("GlobalSize", c.c_size_t, w.HANDLE)


def wait(probe, description, seconds=6):
    deadline = time.perf_counter() + seconds
    while time.perf_counter() < deadline:
        if result := probe():
            return result
        time.sleep(.01)
    raise AssertionError(description)


def image_payload(encoding):
    size = 80
    if encoding == "dib":
        pixels = bytes((201, 99, 38, 0)) * (size * size)
        return struct.pack("<IiiHHIIiiII", 40, size, size, 1, 32, 0, len(pixels), 0, 0, 0, 0) + pixels

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    rows = (b"\x00" + bytes((38, 99, 201)) * size) * size
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", size, size, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))


def set_image(window, fmt, payload):
    wait(lambda: open_clipboard(window), "Cannot prepare guest clipboard")
    handle = None
    try:
        assert empty_clipboard(), c.get_last_error()
        handle = global_alloc(0x42, len(payload))  # GMEM_MOVEABLE | GMEM_ZEROINIT
        assert handle
        pointer = global_lock(handle)
        assert pointer
        try:
            c.memmove(pointer, payload, len(payload))
        finally:
            global_unlock(handle)
        assert set_clipboard(fmt, handle), c.get_last_error()
        handle = None  # Windows owns this handle after SetClipboardData succeeds.
    finally:
        if handle:
            global_free(handle)
        assert close_clipboard()


def clipboard_sample(window, fmt):
    holder = clipboard_window()
    if not open_clipboard(window):
        return {"opened": False, "held_by": holder, "last_error": c.get_last_error()}, None
    try:
        memory = get_clipboard(fmt)
        assert memory
        ptr = global_lock(memory)
        assert ptr
        try:
            payload = c.string_at(ptr, global_size(memory))
        finally:
            global_unlock(memory)
        return {"opened": True, "held_by": holder, "bytes": len(payload)}, payload
    finally:
        assert close_clipboard()


def note_row(database):
    row = database.execute("SELECT image_paths,is_deleted FROM notes").fetchone()
    return json.loads(row[0] or "[]"), row[1]


def case(app, directory, clipboard_owner, encoding, fail, expect_blocked):
    payload = image_payload(encoding)
    fmt = register_format("PNG") if encoding == "png" else 8
    assert fmt
    with subprocess.Popen([app, "--preview-notes", directory]) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            assert post(tray, 0x111, 9, 0)
            note = owned(process, "DeskKit.Note", "便签")
            send(tray, 0, 0, 0)  # Finish the New Note command and its initial bounds write before locking SQLite.
            editor, image = child(note, 302), child(note, 303)
            assert editor and image
            set_image(clipboard_owner, fmt, payload)
            initial_probe, original = clipboard_sample(clipboard_owner, fmt)
            assert initial_probe["opened"] and original.startswith(payload)
            file_directory = directory / "images"
            with closing(sqlite3.connect(directory / "deskkit.db", timeout=2, isolation_level=None)) as db:
                assert note_row(db) == ([], 0)
                db.execute("BEGIN IMMEDIATE")
                start = time.perf_counter()
                assert post(editor, 0x302, 0, 0)  # WM_PASTE, handled by the native editor subclass.

                def copied():
                    for file in file_directory.glob("*"):
                        if file.stat().st_size >= len(payload):
                            return file
                    return None

                staged = wait(copied, "The native paste did not create its attachment file")
                samples = []
                for _ in range(3):
                    time.sleep(.25)
                    result, read_payload = clipboard_sample(clipboard_owner, fmt)
                    result["ms_since_paste"] = (time.perf_counter() - start) * 1000
                    if read_payload is not None:
                        assert read_payload == original
                    samples.append(result | {"note_holds_clipboard": result["held_by"] == note})
                assert db.in_transaction and note_row(db) == ([], 0), "Attachment committed before writer unlocked"
                if fail:
                    db.execute("UPDATE notes SET is_deleted=1")
                before_release_ms = (time.perf_counter() - start) * 1000
                db.execute("COMMIT")
                if fail:
                    error = owned(process, "#32770", "便签操作失败")
                    assert post(error, 0x10, 0, 0)
                    wait(lambda: not is_window(error), "Save error dialog did not close")
                    assert not list(file_directory.iterdir()) and note_row(db) == ([], 1)
                    stored_sha = None
                else:
                    wait(lambda: text(image) == "查看图片 1/1", "Image did not appear once SQLite unlocked")
                    paths, deleted = note_row(db)
                    assert deleted == 0 and paths == [f"images/{staged.name}"]
                    data = staged.read_bytes()
                    if encoding == "png":
                        assert staged.suffix == ".png" and data == original
                    else:
                        assert staged.suffix == ".bmp" and data.startswith(b"BM")
                        offset = struct.unpack_from("<I", data, 10)[0]
                        assert offset >= 54 and data[offset:offset + 4] == bytes((201, 99, 38, 0))
                    stored_sha = hashlib.sha256(data).hexdigest()
            after, final_payload = clipboard_sample(clipboard_owner, fmt)
            assert after["opened"] and final_payload == original
            assert post(tray, 0x111, 2, 0) and process.wait(timeout=8) == 0
            for result in samples:
                assert result["opened"] != expect_blocked, samples
                assert result["note_holds_clipboard"] == expect_blocked, samples
            return dict(format=encoding, db_rollback=fail, blocked_expected=expect_blocked, samples=samples,
                        before_release_ms=before_release_ms, after=after, stored_sha256=stored_sha)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait(timeout=5)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("--candidate", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run in an isolated Windows Sandbox with clipboard redirection disabled")
    owner = create_window(0, "STATIC", "Isolated clipboard fixture", 0x80000000, 0, 0, 1, 1,
                          None, None, None, None)
    assert owner
    try:
        with tempfile.TemporaryDirectory(prefix="DeskKit-clipboard-") as temp, args.output.open("x", encoding="utf8") as report:
            for variant, app in (("baseline", args.baseline), ("candidate", args.candidate)):
                if app is None:
                    continue
                for encoding, fail in (("png", False), ("png", True), ("dib", False)):
                    row = case(app, Path(temp) / f"{variant}-{encoding}-{fail}", owner, encoding, fail,
                               expect_blocked=variant=="baseline")
                    item = dict(variant=variant, build=sys.getwindowsversion().build, **row)
                    print(json.dumps(item), file=report, flush=True)
                    print(json.dumps(item), flush=True)
    finally:
        destroy_window(owner)


if __name__ == "__main__":
    main()
