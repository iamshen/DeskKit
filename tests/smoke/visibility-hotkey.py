"""Verify Windows key ownership and real visibility changes on isolated native fences."""
import ctypes as c
import json
import subprocess
import tempfile
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path

from calendar_window import api, child, find, is_window, owned, publish, root, send
from settings_window import SEARCH, select_page

policy = import_module("rules-policy")
register = api("RegisterHotKey", w.BOOL, w.HWND, c.c_int, w.UINT, w.UINT)
unregister = api("UnregisterHotKey", w.BOOL, w.HWND, c.c_int)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
MODIFIERS = 7  # Ctrl+Alt+Shift
FIELD = 154
TITLES = ["隔离格子一", "隔离格子二"]


def chord(key):
    return f"Ctrl+Alt+Shift+{key}"


def is_free(key):
    if register(None, 72, MODIFIERS, ord(key)):
        assert unregister(None, 72)
        return True
    assert c.get_last_error() == 1409
    return False


def settings(process, tray, expected):
    assert policy.post(tray, 0x111, 12, 0)
    dialog = owned(process, "#32770", "设置中心")
    select_page(dialog, SEARCH)
    field = child(dialog, FIELD)
    text = c.create_unicode_buffer(256)
    send(field, 0x0d, len(text), c.addressof(text))
    assert field and text.value == expected
    # The fence-only preview neither configures Alt+X nor builds an index.
    assert not child(dialog, 106)
    return dialog, field


def propose(field, value):
    text = c.create_unicode_buffer(value)
    assert send(field, 0x0c, 0, c.addressof(text))


def error_on_save(process, dialog):
    assert policy.post(child(dialog, 1), 0xf5, 0, 0)
    error = owned(process, "#32770", "无法保存设置")
    button = policy.wait_for(lambda: find(error, None, "Button", None))
    assert policy.post(button, 0xf5, 0, 0)
    policy.wait_for(lambda: not is_window(error))


def switch(tray, windows, identifier, key, expected):
    assert policy.post(tray, 0x0312, identifier, MODIFIERS | ord(key) << 16)
    policy.wait_for(lambda: all(bool(visible(hwnd)) == expected for hwnd in windows))
    assert all(is_window(hwnd) for hwnd in windows)


def start(profile, exercise):
    process = subprocess.Popen([exe, "--preview-fences", profile])
    try:
        tray = owned(process, "DeskKit.Tray")
        windows = [owned(process, "DeskKit.DesktopFence", title) for title in TITLES]
        assert all(visible(hwnd) for hwnd in windows)
        exercise(process, tray, windows)
        assert policy.post(tray, 0x111, 2, 0)
        assert process.wait(5) == 0
    finally:
        if process.poll() is None:
            process.terminate()
            process.wait()


def main():
    available = [key for key in "HGUY" if is_free(key)]
    assert len(available) >= 2
    first, conflict = available[:2]
    with tempfile.TemporaryDirectory(prefix="DeskKit-visibility-key-") as temp:
        profile = Path(temp)
        layout = profile / "layout.json"
        layout.write_text(json.dumps({
            "version": 2, "displays": [{
                "device_id": "fixtures", "resolution": {"width": 1920, "height": 1080}, "fences": [
                    {"id": f"fixture-{index}", "title": title,
                     "rect": {"x": 40 + index * 200, "y": 70, "width": 180, "height": 180}}
                    for index, title in enumerate(TITLES)]}]}), encoding="utf8")
        before_layout = layout.read_bytes()
        path = profile / "settings.json"
        original = {"shortcuts": {"new_note": "Ctrl+Alt+Shift+F21", "future": 19}}
        path.write_text(json.dumps(original), encoding="utf8")

        def configure(process, tray, windows):
            dialog, field = settings(process, tray, "")
            propose(field, chord(first))
            policy.close(process, dialog, 2)
            assert is_free(first) and json.loads(path.read_text(encoding="utf8")) == original

            dialog, field = settings(process, tray, "")
            propose(field, chord(first))
            policy.close(process, dialog, 1)
            assert not is_free(first)
            persisted = {**original, "shortcuts": {**original["shortcuts"], "toggle_fences": chord(first)}}
            assert json.loads(path.read_text(encoding="utf8")) == persisted

            dialog, field = settings(process, tray, chord(first))
            assert register(None, 73, MODIFIERS, ord(conflict))
            try:
                propose(field, chord(conflict))
                error_on_save(process, dialog)
                assert not is_free(first) and json.loads(path.read_text(encoding="utf8")) == persisted
            finally:
                assert unregister(None, 73)

            with (profile / "settings.json.lock").open("rb"):
                error_on_save(process, dialog)
                assert not is_free(first) and is_free(conflict)
                assert json.loads(path.read_text(encoding="utf8")) == persisted
            policy.close(process, dialog, 2)

            switch(tray, windows, 6, first, False)
            switch(tray, windows, 6, first, True)
            assert windows == [owned(process, "DeskKit.DesktopFence", title) for title in TITLES]

        start(profile, configure)
        assert is_free(first)

        def restart(process, tray, windows):
            assert not is_free(first)
            switch(tray, windows, 5, first, False)
            switch(tray, windows, 5, first, True)
            dialog, field = settings(process, tray, chord(first))
            propose(field, "")
            policy.close(process, dialog, 1)
            assert is_free(first)
            assert json.loads(path.read_text(encoding="utf8")) == original
            assert all(visible(hwnd) for hwnd in windows)

        start(profile, restart)
        assert is_free(first) and layout.read_bytes() == before_layout
    print("visibility_hotkey=True windows_registration=True two_original_hwnds_hidden_and_restored=True "
          "collision_retains_old=True write_failure_retains_old=True restart=True disabled_and_released=True")


if __name__ == "__main__":
    main()
