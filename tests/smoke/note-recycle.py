"""Exercise recycle and restore through actual native controls in an isolated note session."""
import ctypes as c
from ctypes import wintypes as w
from contextlib import closing
from pathlib import Path
import sqlite3
import subprocess
import tempfile

from calendar_window import api, child, is_window, owned, publish, root, send

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
body = c.create_unicode_buffer("刚刚编辑的便签")
with tempfile.TemporaryDirectory() as folder:
    db = Path(folder) / "deskkit.db"
    for restoring in (False, True):
        proc = subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-notes", folder])
        try:
            tray = owned(proc, "DeskKit.Tray")
            if not restoring:
                send(tray, 0x111, 9, 0)
                note = owned(proc, "DeskKit.Note")
                assert state(menu(note, False), 0x1100, 0) == 0
                send(child(note, 302), 0xC2, 1, c.addressof(body))
                send(note, 0x112, 0x1100, 0)
                assert not is_window(note)
            else:
                assert post(tray, 0x111, 13, 0)
                dialog = owned(proc, "#32770", "便签回收站")
                assert send(child(dialog, 101), 0x18B, 0, 0) == 1
                send(child(dialog, 1), 0xF5, 0, 0)
                note = owned(proc, "DeskKit.Note")
                restored = c.create_unicode_buffer(128)
                send(child(note, 302), 0xD, len(restored), c.addressof(restored))
                assert restored.value == body.value
            send(tray, 0x111, 2, 0)
            assert proc.wait(timeout=5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
        with closing(sqlite3.connect(db)) as conn:
            row = conn.execute("select id, content_markdown, is_deleted from notes").fetchone()
            if not restoring:
                original = row[0]
            assert row == (original, body.value, int(not restoring))

print("Native note system menu, pending edit, restart, recycle list and restore of same row passed")
