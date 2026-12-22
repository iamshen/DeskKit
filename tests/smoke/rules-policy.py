"""Verify rules saved in the native settings dialog reach active categorized fences."""
import ctypes as c
import json
from pathlib import Path
import subprocess
import tempfile
import time

from calendar_window import api, child, send
from ctypes import wintypes as w

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
from importlib import import_module
activate, exe, wait_for, windows = (getattr(import_module("fence-organization"), symbol)
                                   for symbol in ("activate", "exe", "wait_for", "windows"))
from settings_window import RULES, select_page

SETTINGS = ("#32770", "设置中心")
AUTOMATIC = 119
EXCLUSIONS = 121
EXIT = 2


def open_settings(process, tray):
    assert post(tray, 0x111, 12, 0)
    dialog = wait_for(lambda: windows(process.pid).get(SETTINGS))
    select_page(dialog, RULES)
    return dialog


def set_exclusions(dialog, value):
    text = c.create_unicode_buffer(value)
    assert send(child(dialog, EXCLUSIONS), 0x0c, 0, c.addressof(text))


def read_exclusions(dialog):
    text = c.create_unicode_buffer(2048)
    send(child(dialog, EXCLUSIONS), 0x0d, len(text), c.addressof(text))
    return text.value


def close(process, dialog, button):
    assert post(dialog, 0x111, button, 0)
    wait_for(lambda: SETTINGS not in windows(process.pid))


def run(profile, desktop, exercise):
    process = subprocess.Popen([exe, "--preview-fences", profile, desktop])
    try:
        tray = wait_for(lambda: windows(process.pid).get(("DeskKit.Tray", "DeskKit")))
        exercise(process, tray)
        assert post(tray, 0x111, EXIT, 0)
        assert process.wait(5) == 0
    finally:
        if process.poll() is None:
            process.terminate()
            process.wait()


def main():
    with tempfile.TemporaryDirectory(prefix="DeskKit-rule-policy-") as temp:
        root = Path(temp)
        profile, desktop = root / "profile", root / "desktop"
        profile.mkdir()
        desktop.mkdir()
        rules = profile / "rules.json"
        layout = profile / "layout.json"
        marker = root / "opened.marker"
        source = desktop / "sample.cmd"
        contents = b'@echo opened>"%~dp0..\\opened.marker"\r\n'
        rule = {"id": "commands", "target_fence_id": "fixture", "priority": 3,
                "conditions": {"match_type": "extension", "extensions": [".cmd"]}, "unrecognized": 25}
        initial = {"version": 2, "auto_organize_new_files": False, "rules": [rule], "future": {"value": 17}}
        rules.write_text(json.dumps(initial), encoding="utf-8")

        def edit(process, tray):
            send(tray, 0x111, 6, 0)
            baseline = layout.read_bytes()
            fence = wait_for(lambda: windows(process.pid).get(("DeskKit.DesktopFence", "fixture")))
            source.write_bytes(contents)
            time.sleep(.45)
            activate(fence)
            assert not marker.exists()

            dialog = open_settings(process, tray)
            assert send(child(dialog, AUTOMATIC), 0xf0, 0, 0) == 0
            send(child(dialog, AUTOMATIC), 0xf1, 1, 0)
            set_exclusions(dialog, "discard*")
            close(process, dialog, 1)
            time.sleep(.35)
            activate(fence)
            wait_for(marker.exists)
            marker.unlink()
            assert json.loads(rules.read_text(encoding="utf-8")) == {
                **initial, "auto_organize_new_files": True, "excluded_patterns": ["discard*"],
            }

            dialog = open_settings(process, tray)
            set_exclusions(dialog, "sample*\r\ndiscard*")
            close(process, dialog, 1)
            time.sleep(.35)
            activate(fence)
            time.sleep(.25)
            assert not marker.exists()
            assert windows(process.pid)["DeskKit.DesktopFence", "fixture"] == fence
            assert source.read_bytes() == contents and layout.read_bytes() == baseline
            activate(windows(process.pid)["DeskKit.DesktopFence", "格外桌面图标"])
            wait_for(marker.exists)
            marker.unlink()

            dialog = open_settings(process, tray)
            set_exclusions(dialog, "")
            close(process, dialog, 2)
            assert json.loads(rules.read_text(encoding="utf-8"))["excluded_patterns"] == ["sample*", "discard*"]

        run(profile, desktop, edit)

        def reopen(process, tray):
            dialog = open_settings(process, tray)
            assert send(child(dialog, AUTOMATIC), 0xf0, 0, 0) == 1
            assert read_exclusions(dialog) == "sample*\r\ndiscard*"
            set_exclusions(dialog, "")
            close(process, dialog, 1)
            time.sleep(.35)
            activate(windows(process.pid)["DeskKit.DesktopFence", "格外桌面图标"])
            time.sleep(.25)
            assert not marker.exists()
            activate(windows(process.pid)["DeskKit.DesktopFence", "fixture"])
            wait_for(marker.exists)
            marker.unlink()

        run(profile, desktop, reopen)
        layout.unlink()
        malformed = b'{"version":2,"rules":['
        rules.write_bytes(malformed)

        def corrupt(process, tray):
            dialog = open_settings(process, tray)
            assert not c.windll.user32.IsWindowEnabled(child(dialog, AUTOMATIC))
            assert not c.windll.user32.IsWindowEnabled(child(dialog, EXCLUSIONS))
            close(process, dialog, 1)
            assert rules.read_bytes() == malformed

        run(profile, desktop, corrupt)
        print("native_rules=True automatic_refresh=True excluded_from_existing_fence=True cancel=True restart=True preserved=True malformed_untouched=True")


if __name__ == "__main__":
    main()
