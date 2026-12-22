"""Exercise search scope edits with native settings, search windows and isolated files."""
import ctypes as c
from ctypes import wintypes as w
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, child, is_window, owned, publish, root, send, text
from settings_window import SEARCH, select_page

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
exe = root / "DeskKit.App" / publish / "DeskKit.exe"

def wait(check):
    until = time.monotonic() + 8
    while time.monotonic() < until:
        if check():
            return
        time.sleep(.03)
    raise AssertionError("Timed out waiting for a search scope change")

with tempfile.TemporaryDirectory(prefix="DeskKit-index-settings-") as directory:
    data = Path(directory)
    target = data / "临时 文档"
    target.mkdir()
    nested = target / "Nested"
    nested.mkdir()
    sample = nested / "scope-sample.txt"
    root_lines = "\r\n".join((str(target), str(nested)))
    sample.write_text("example", encoding="utf8")
    settings = data / "settings.json"
    settings.write_text('{"search":{"index_roots":[],"future":17}}', encoding="utf8")
    proc = subprocess.Popen([exe, "--preview-quick-search", data])
    try:
        tray = owned(proc, "DeskKit.Tray")
        for active in (True, False):
            assert post(tray, 0x111, 12, 0)
            dialog = owned(proc, "#32770", "设置中心")
            select_page(dialog, SEARCH)
            paths = child(dialog, 108)
            wait(lambda: bool(child(dialog, 108)))
            paths = child(dialog, 108)
            assert text(paths) == ("" if active else root_lines)
            entry = c.create_unicode_buffer((root_lines + "\r\n" + str(target)) if active else "")
            send(paths, 0xc, 0, c.addressof(entry))
            assert post(child(dialog, 1), 0xf5, 0, 0)
            wait(lambda: not is_window(dialog))
            assert json.loads(settings.read_text(encoding="utf8"))["search"] == {
                "index_roots":[str(target), str(nested)] if active else [], "future":17}
            assert post(tray, 0x111, 11, 0)
            panel = owned(proc, "#32770", "DeskKit 快捷搜索")
            query = c.create_unicode_buffer("scope-sample")
            wait(lambda: bool(child(panel, 202)))
            send(child(panel, 202), 0xc, 0, c.addressof(query))
            database = data / "cache/search-files.db"
            def indexed():
                if not database.exists():
                    return False
                try:
                    with closing(sqlite3.connect(database)) as db:
                        rows = db.execute("SELECT file_path FROM indexed_files").fetchall()
                        return set(rows) == ({(str(nested),), (str(sample),)} if active else set())
                except sqlite3.OperationalError:
                    return False
            wait(indexed)
            send(panel, 0x10, 0, 0)
        send(tray, 0x111, 2, 0)
        assert proc.wait(timeout=5) == 0
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()
print("PASS: native settings scope, duplicate removal, indexed file and empty scope removes stale row")
