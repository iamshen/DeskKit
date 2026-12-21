"""Rename a real mapped HWND without changing layout identity or source files."""
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import tempfile
from calendar_window import api, child, send

rules = import_module("rules-policy")
enabled = api("IsWindowEnabled", w.BOOL, w.HWND)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
with tempfile.TemporaryDirectory() as tmp:
    profile = Path(tmp)
    files = profile / "原目录"
    files.mkdir()
    marker = files / "保留.txt"
    marker.write_text("fixture", encoding="utf8")
    path = profile / "layout.json"
    fence = {"id": "map", "title": "原名", "rect": {"x": 140, "y": 120, "width": 250, "height": 200},
             "tabs": [{"tab_id": "root", "name": "标签", "target_path": str(files), "is_mapped_folder": True}]}
    layout = {"version": 2, "displays": [{"device_id": "fixture", "resolution": {"width":1920,"height":1080}, "fences":[fence]}]}
    path.write_text(json.dumps(layout), encoding="utf8")

    def handle(proc, title):
        return rules.wait_for(lambda: rules.windows(proc.pid).get(("DeskKit.DesktopFence", "↗ " + title)))

    def rename(proc, tray):
        hwnd = handle(proc, "原名")
        for button in (2, 1):
            assert rules.post(hwnd, 0x111, 13, 0)
            key = ("#32770", "重命名格子")
            dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(key))
            field = rules.wait_for(lambda: child(dialog, 310) if visible(dialog) else None)
            for value, available in [("   ", False), ("  项目收件箱  ", True)]:
                text = c.create_unicode_buffer(value)
                assert send(field, 0xC, 0, c.addressof(text))
                buf = c.create_unicode_buffer(128)
                send(field, 0xD, 128, c.addressof(buf))
                assert buf.value == value, (buf.value, value)
                rules.wait_for(lambda: bool(enabled(child(dialog, 1))) == available)
            assert rules.post(dialog, 0x111, button, 0)
            rules.wait_for(lambda: key not in rules.windows(proc.pid))
            if button == 2:
                assert handle(proc, "原名") == hwnd and json.loads(path.read_text(encoding="utf8")) == layout
        handle(proc, "项目收件箱")
        fence["title"] = "项目收件箱"
        assert json.loads(path.read_text(encoding="utf8")) == layout
    rules.run(profile, files, rename)
    rules.run(profile, files, lambda proc, tray: handle(proc, "项目收件箱"))
    assert marker.read_text(encoding="utf8") == "fixture"
    print("PASS: native mapped title rename, empty validation, cancel, stable IDs and restart")
