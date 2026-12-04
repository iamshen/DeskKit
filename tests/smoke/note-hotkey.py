"""Verify real Windows registration and delivery to the normal native note command."""
import ctypes as c
import json
import shutil
import sqlite3
import subprocess
import tempfile
from contextlib import closing
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path

from calendar_window import api, child, find, is_window, owned, publish, root, send
from portable_fixture import prepare_empty_layout
from settings_window import SEARCH, select_page

policy = import_module("rules-policy")
register = api("RegisterHotKey", w.BOOL, w.HWND, c.c_int, w.UINT, w.UINT)
unregister = api("UnregisterHotKey", w.BOOL, w.HWND, c.c_int)
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
MODIFIERS = 7  # Ctrl+Alt+Shift
FIELD = 152


def chord(key):
    return f"Ctrl+Alt+Shift+{key}"


def is_free(key):
    if register(None, 70, MODIFIERS, ord(key)):
        assert unregister(None, 70)
        return True
    assert c.get_last_error() == 1409
    return False


def settings(process, tray, expected):
    assert policy.post(tray, 0x111, 12, 0)
    dialog = owned(process, "#32770", "设置中心")
    select_page(dialog, SEARCH)
    field = child(dialog, FIELD)
    buffer = c.create_unicode_buffer(256)
    send(field, 0x0d, len(buffer), c.addressof(buffer))
    assert field and buffer.value == expected, (expected, buffer.value)
    return dialog, field


def propose(field, value):
    buffer = c.create_unicode_buffer(value)
    assert send(field, 0x0c, 0, c.addressof(buffer))


def dispatch(tray, identifier, key):
    assert policy.post(tray, 0x0312, identifier, MODIFIERS | ord(key) << 16)


def notes(profile):
    database = profile / "deskkit.db"
    if not database.exists():
        return 0
    with closing(sqlite3.connect(database)) as connection:
        return connection.execute("select count(*) from notes where coalesce(is_deleted,0)=0").fetchone()[0]


def dismiss_save_error(process, dialog):
    assert policy.post(child(dialog, 1), 0xf5, 0, 0)
    error = owned(process, "#32770", "无法保存设置")
    ok = policy.wait_for(lambda: find(error, None, "Button", None))
    assert policy.post(ok, 0xf5, 0, 0)
    policy.wait_for(lambda: not is_window(error))


def verify(process, tray, profile, first, second):
    path = profile / "settings.json"
    original = json.loads(path.read_text(encoding="utf-8"))
    dialog, field = settings(process, tray, "")
    propose(field, chord(first))
    policy.close(process, dialog, 2)
    assert is_free(first) and json.loads(path.read_text(encoding="utf-8")) == original

    dialog, field = settings(process, tray, "")
    propose(field, chord(first))
    policy.close(process, dialog, 1)
    assert not is_free(first)
    initial = {**original, "shortcuts": {**original["shortcuts"], "new_note": chord(first)}}
    assert json.loads(path.read_text(encoding="utf-8")) == initial

    dialog, field = settings(process, tray, chord(first))
    assert register(None, 71, MODIFIERS, ord(second))
    try:
        propose(field, chord(second))
        dismiss_save_error(process, dialog)
        assert not is_free(first) and json.loads(path.read_text(encoding="utf-8")) == initial
    finally:
        assert unregister(None, 71)
    with (profile / "settings.json.lock").open("rb"):
        dismiss_save_error(process, dialog)
        assert not is_free(first) and is_free(second)
        assert json.loads(path.read_text(encoding="utf-8")) == initial
    policy.close(process, dialog, 2)

    dispatch(tray, 4, first)
    owned(process, "DeskKit.Note", descendants=True)
    policy.wait_for(lambda: notes(profile) == 1)

    dialog, field = settings(process, tray, chord(first))
    propose(field, chord(second))
    policy.close(process, dialog, 1)
    assert is_free(first) and not is_free(second)
    dispatch(tray, 3, second)
    policy.wait_for(lambda: notes(profile) == 2)


def restart(process, tray, profile, second, visibility):
    assert not is_free(second)
    dispatch(tray, 3, second)
    policy.wait_for(lambda: notes(profile) == 3)
    dialog, field = settings(process, tray, chord(second))
    propose(field, "")
    policy.close(process, dialog, 1)
    assert is_free(second)
    dispatch(tray, 3, second)
    path = profile / "settings.json"
    assert json.loads(path.read_text(encoding="utf-8"))["shortcuts"] == {"future": 17, "toggle_fences": chord(visibility)}


with tempfile.TemporaryDirectory(prefix="DeskKit-note-hotkey-") as temp:
    folder = Path(temp)
    prepare_empty_layout(folder)
    profile = folder / "data"
    (folder / "portable.flag").touch()
    shutil.copyfile(exe, folder / "DeskKit.exe")
    for dll in exe.parent.glob("*.dll"):
        shutil.copyfile(dll, folder / dll.name)
    available = [key for key in "NJKUE" if is_free(key)]
    assert len(available) >= 3
    first, second, visibility = available[:3]
    original = {"search": {"index_roots": []}, "shortcuts": {"future": 17, "toggle_fences": chord(visibility)}}
    (profile / "settings.json").write_text(json.dumps(original), encoding="utf-8")
    for trial in (0, 1):
        process = subprocess.Popen([folder / "DeskKit.exe"])
        try:
            tray = owned(process, "DeskKit.Tray")
            assert not is_free(visibility)
            dialog, _ = settings(process, tray, "" if trial == 0 else chord(second))
            visibility_field = child(dialog, 154)
            value = c.create_unicode_buffer(256)
            assert visibility_field and send(visibility_field, 0x0d, len(value), c.addressof(value))
            assert value.value == chord(visibility)
            policy.close(process, dialog, 2)
            if trial == 0:
                verify(process, tray, profile, first, second)
            else:
                restart(process, tray, profile, second, visibility)
            assert policy.post(tray, 0x111, 2, 0)
            assert process.wait(5) == 0
        finally:
            if process.poll() is None:
                process.terminate()
                process.wait()
        assert is_free(first) and is_free(second) and is_free(visibility)
    assert notes(profile) == 3
print("note_hotkey=True normal_host=True windows_registration=True collision_preserves_old=True write_failure_preserves_old=True "
      "note_created=True restart=True disabled_and_released=True mounted_visibility_binding=True")
