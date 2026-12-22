"""Change real native search settings using only disposable profile data and filenames."""
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import subprocess
import tempfile
import time
from uuid import uuid4

from calendar_window import api, child, is_window, owned, publish, root, send
from settings_window import SEARCH, select_page


post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
exe = root / "DeskKit.App" / publish / "DeskKit.exe"


def wait(check, description):
    until = time.monotonic() + 7
    while time.monotonic() < until:
        if value := check():
            return value
        time.sleep(.025)
    raise AssertionError(description)


def control_text(control, message=0x0D, index=0):
    buffer = c.create_unicode_buffer(1024)
    send(control, message, len(buffer) if message == 0x0D else index, c.addressof(buffer))
    return buffer.value


def settings_window(process, tray, expected):
    assert post(tray, 0x111, 12, 0)
    dialog = owned(process, "#32770", "设置中心")
    select_page(dialog, SEARCH)
    checkbox = wait(lambda: child(dialog, 109), "Everything checkbox missing")
    assert send(checkbox, 0xf0, 0, 0) == expected
    assert control_text(checkbox) == "优先使用 Everything"
    return dialog, checkbox


def click_and_wait(dialog, button):
    assert post(child(dialog, button), 0xf5, 0, 0)
    wait(lambda: not is_window(dialog), "Settings did not close")


def search(process, tray, filename, expected):
    assert post(tray, 0x111, 11, 0)
    panel = owned(process, "#32770", "DeskKit 快捷搜索")
    entry = wait(lambda: child(panel, 202), "Search input missing")
    listing = child(panel, 205)
    for attempt in range(20):
        # Everything may still be ingesting the new fixture; every query is specific to the same temporary file.
        query = c.create_unicode_buffer(filename.stem if attempt % 2 == 0 else filename.name)
        assert send(entry, 0x0c, 0, c.addressof(query))
        until = time.monotonic() + .3
        while time.monotonic() < until:
            rows = [control_text(listing, 0x189, index) for index in range(send(listing, 0x18b, 0, 0))]
            if expected and any(item.startswith(filename.name + " · ") for item in rows):
                return panel
            if not expected and not rows and control_text(child(panel, 204)) == "没有匹配结果":
                return panel
            time.sleep(.025)
    raise AssertionError(f"Search did not switch providers as expected for {filename.name}")


def stop(process, tray):
    assert post(tray, 0x111, 2, 0)
    assert process.wait(timeout=5) == 0


with tempfile.TemporaryDirectory(prefix="DeskKit-everything-settings-", dir=root.parent) as directory:
    data = Path(directory) / "profile"
    local = Path(directory) / "local documents"
    data.mkdir()
    local.mkdir()
    nonce = uuid4().hex
    inside = local / f"DKPreference{nonce}-local.txt"
    outside = Path(directory) / f"DKPreference{nonce}-outside.txt"
    inside.touch()
    outside.touch()
    settings = data / "settings.json"
    original = {"search": {"index_roots": [str(local)], "future": {"version": 7}}, "other": [1, 2]}
    settings.write_text(json.dumps(original), encoding="utf-8")

    for enabled in (False, True, False):
        process = subprocess.Popen([exe, "--preview-quick-search", data])
        try:
            tray = owned(process, "DeskKit.Tray")
            dialog, checkbox = settings_window(process, tray, enabled)
            if "prefer_everything" not in json.loads(settings.read_text(encoding="utf-8"))["search"]:
                assert post(checkbox, 0xf5, 0, 0)
                wait(lambda: send(checkbox, 0xf0, 0, 0) == 1, "Checkbox did not change")
                click_and_wait(dialog, 2)
                assert json.loads(settings.read_text(encoding="utf-8")) == original
            else:
                click_and_wait(dialog, 2)

            prior_panel = search(process, tray, outside, expected=enabled)
            if not enabled and json.loads(settings.read_text(encoding="utf-8"))["search"].get("prefer_everything") is False:
                send(prior_panel, 0x10, 0, 0)
                panel = search(process, tray, inside, expected=True)
                send(panel, 0x10, 0, 0)
                stop(process, tray)
                continue

            dialog, checkbox = settings_window(process, tray, enabled)
            assert post(checkbox, 0xf5, 0, 0)
            wait(lambda: send(checkbox, 0xf0, 0, 0) == int(not enabled), "Checkbox did not toggle")
            # An independent settings writer can update unknown keys while the dialog is open.
            merged = json.loads(settings.read_text(encoding="utf-8"))
            merged["search"]["future"]["concurrent"] = 12
            updated = data / "settings.fixture.json"
            updated.write_text(json.dumps(merged), encoding="utf-8")
            updated.replace(settings)
            click_and_wait(dialog, 1)
            assert not is_window(prior_panel)
            merged["search"]["prefer_everything"] = not enabled
            assert json.loads(settings.read_text(encoding="utf-8")) == merged
            replacement = search(process, tray, outside, expected=not enabled)
            send(replacement, 0x10, 0, 0)
            stop(process, tray)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()

print("PASS: native Everything checkbox, Cancel, only changed fields, live provider switching and persistence after restart")
