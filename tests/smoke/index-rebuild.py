"""Exercise the native rebuild button with a disposable index and source tree."""
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, child, find, is_window, owned, publish, root, send
from settings_window import SEARCH, select_page


post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
kernel = c.WinDLL("kernel32", use_last_error=True)
open_file = kernel.CreateFileW
open_file.argtypes = [w.LPCWSTR, w.DWORD, w.DWORD, w.LPVOID, w.DWORD, w.DWORD, w.HANDLE]
open_file.restype = w.HANDLE
close_handle = kernel.CloseHandle
close_handle.argtypes, close_handle.restype = [w.HANDLE], w.BOOL
exe = root / "DeskKit.App" / publish / "DeskKit.exe"


def wait(check, description):
    until = time.monotonic() + 7
    while time.monotonic() < until:
        if value := check():
            return value
        time.sleep(.01)
    raise AssertionError(description)


def control_text(control, message=0x0D):
    buffer = c.create_unicode_buffer(1024)
    send(control, message, len(buffer) if message == 0x0D else 0, c.addressof(buffer))
    return buffer.value


@contextmanager
def hold_without_delete_sharing(path):
    handle = open_file(str(path), 0x80000000, 1, None, 3, 0x80, None)
    if handle == c.c_void_p(-1).value:
        raise c.WinError(c.get_last_error())
    try:
        yield
    finally:
        assert close_handle(handle)


with tempfile.TemporaryDirectory(prefix="DeskKit-index-rebuild-") as directory:
    sandbox = Path(directory)
    data, source = sandbox / "profile", sandbox / "源目录"
    cache = data / "cache"
    cache.mkdir(parents=True)
    source.mkdir()
    initial = source / "重建旧文件.docx"
    new_file = source / "重建新文件.docx"
    outside = sandbox / "重建越界.docx"
    initial.touch()
    outside.touch()
    settings = data / "settings.json"
    settings.write_text(json.dumps({"search": {"index_roots": [str(source)], "prefer_everything": False, "unknown": 17}}),
                        encoding="utf-8")
    settings_bytes = settings.read_bytes()
    database = cache / "search-files.db"
    database.write_bytes(b"a damaged disposable cache")

    def indexed():
        with closing(sqlite3.connect(database.as_uri() + "?mode=ro", uri=True)) as connection:
            assert connection.execute("PRAGMA integrity_check").fetchone() == ("ok",)
            stored = connection.execute("SELECT file_path FROM indexed_files ORDER BY file_path").fetchall()
            indexed_paths = connection.execute("SELECT file_path FROM search_index WHERE search_index MATCH ? ORDER BY file_path", ('"重建旧" OR "重建新"',)).fetchall()
            assert stored == indexed_paths
            return {path for path, in stored}

    def settings_dialog(process, tray):
        assert post(tray, 0x111, 12, 0)
        dialog = owned(process, "#32770", "设置中心")
        select_page(dialog, SEARCH)
        assert wait(lambda: child(dialog, 110), "Rebuild button not found")
        return dialog

    def click(dialog):
        assert post(child(dialog, 110), 0xf5, 0, 0)

    def success(dialog):
        wait(lambda: control_text(child(dialog, 111)) == "本地索引已重建。", "Rebuild did not finish")
        assert not list(cache.glob("search-files.db.*.tmp*"))

    process = subprocess.Popen([exe, "--preview-quick-search", data])
    try:
        tray = owned(process, "DeskKit.Tray")
        dialog = settings_dialog(process, tray)
        click(dialog)
        success(dialog)
        assert indexed() == {str(initial)}
        baseline = database.read_bytes()
        new_file.touch()

        with hold_without_delete_sharing(database):
            click(dialog)
            wait(lambda: list(cache.glob("search-files.db.*.tmp")), "Rebuild did not start staging")
            assert post(child(dialog, 2), 0xf5, 0, 0)
            wait(lambda: not is_window(dialog), "Cancel did not close settings")
            wait(lambda: not list(cache.glob("search-files.db.*.tmp*")), "Cancelled rebuild left a staging file")
            assert database.read_bytes() == baseline

        dialog = settings_dialog(process, tray)
        with hold_without_delete_sharing(database):
            click(dialog)
            fault = owned(process, "#32770", "重建本地索引")
            button = wait(lambda: find(fault, None, "Button", None), "Rebuild failure dialog has no confirmation button")
            assert post(button, 0xf5, 0, 0)
            wait(lambda: not is_window(fault), "Could not dismiss the rebuild failure dialog")
            assert control_text(child(dialog, 111)) == "本地索引重建未完成。"
            assert database.read_bytes() == baseline and not list(cache.glob("search-files.db.*.tmp*"))

        click(dialog)
        success(dialog)
        assert indexed() == {str(initial), str(new_file)}
        assert settings.read_bytes() == settings_bytes
        assert post(child(dialog, 2), 0xf5, 0, 0)
        wait(lambda: not is_window(dialog), "Could not close settings after a successful rebuild")
        assert post(tray, 0x111, 11, 0)
        panel = owned(process, "#32770", "DeskKit 快捷搜索")
        entry = wait(lambda: child(panel, 202), "Missing search field")
        query = c.create_unicode_buffer("重建新文件")
        send(entry, 0x0c, 0, c.addressof(query))
        results = child(panel, 205)
        wait(lambda: send(results, 0x18b, 0, 0) == 1, "The rebuilt index did not produce the new file")
        assert control_text(results, 0x189).startswith(new_file.name)
        send(panel, 0x10, 0, 0)
        assert post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
    finally:
        if process.poll() is None:
            process.kill()
            process.wait(timeout=5)

print("PASS: native rebuild, corrupted index recovery, cancellation, failure retained old cache, retry and real search")
