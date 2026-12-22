"""Probe Windows global hotkey ownership without sending input to the user's desktop."""
import ctypes as c
from ctypes import wintypes as w
import json
import sys
from pathlib import Path
import subprocess
import tempfile
import time
from calendar_window import api, child, find, is_window, owned, publish, root, send, text
from settings_window import SEARCH, select_page

register = api("RegisterHotKey", w.BOOL, w.HWND, c.c_int, w.UINT, w.UINT)
unregister = api("UnregisterHotKey", w.BOOL, w.HWND, c.c_int)
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
exe = Path(sys.argv[1]) if len(sys.argv) == 2 else root / "DeskKit.App" / publish / "DeskKit.exe"

def free(mods, key):
    if register(None, 70, mods, ord(key)):
        assert unregister(None, 70)
        return True
    assert c.get_last_error() == 1409
    return False

def set_value(field, value):
    value = c.create_unicode_buffer(value)
    send(field, 0xc, 0, c.addressof(value))

def wait_closed(hwnd):
    until = time.monotonic() + 3
    while is_window(hwnd) and time.monotonic() < until:
        time.sleep(.01)
    assert not is_window(hwnd)

with tempfile.TemporaryDirectory(prefix="DeskKit-hotkey-") as temp:
    data = Path(temp)
    layout = data / "layout.json"
    doc = {"version":2,"displays":[],"theme":{"extra":"keep"}}
    layout.write_text(json.dumps(doc), encoding="utf8")
    assert free(1, "X") and free(3, "K")
    for attempt in range(2):
        proc = subprocess.Popen([exe, "--preview-quick-search", data])
        try:
            tray = owned(proc, "DeskKit.Tray")
            def settings():
                assert post(tray, 0x111, 12, 0)
                dialog = owned(proc, "#32770", "设置中心")
                select_page(dialog, SEARCH)
                return dialog
            dlg = settings()
            field = child(dlg, 106)
            if attempt == 0:
                assert text(field) == "Alt+X" and not free(1, "X")
                assert register(None, 71, 3, ord("K"))
                try:
                    set_value(field, "Ctrl+Alt+K")
                    assert post(child(dlg, 1), 0xf5, 0, 0)
                    error = owned(proc, "#32770", "无法保存设置")
                    assert not free(1, "X")
                    assert json.loads(layout.read_text(encoding="utf8")) == doc
                    ok = find(error, None, "Button", None)
                    until = time.monotonic() + 2
                    while not ok and time.monotonic() < until:
                        time.sleep(.01)
                        ok = find(error, None, "Button", None)
                    assert ok and post(ok, 0xf5, 0, 0)
                    wait_closed(error)
                finally:
                    unregister(None, 71)
                assert post(child(dlg, 1), 0xf5, 0, 0)
            else:
                assert text(field) == "Ctrl+Alt+K"
                assert post(child(dlg, 2), 0xf5, 0, 0)
            wait_closed(dlg)
            assert free(1, "X") and not free(3, "K")
            assert post(tray, 0x312, 2 if attempt == 0 else 1, (ord("K") << 16) | 3)
            panel = owned(proc, "#32770", "DeskKit 快捷搜索")
            send(panel, 0x10, 0, 0)
            send(tray, 0x111, 2, 0)
            assert proc.wait(timeout=5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
        assert free(3, "K")
    assert json.loads(layout.read_text(encoding="utf8"))["theme"] == {"extra":"keep","search_hotkey":"Ctrl+Alt+K"}
print("PASS: Windows registration conflict, old binding retained, switch, open, restart and release")
