"""Exercise real grid commands and double-click hit testing in a temporary mapped folder."""
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import tempfile
from calendar_window import send

rules = import_module("rules-policy")
pixels = import_module("fence-refresh")

with tempfile.TemporaryDirectory() as tmp:
    profile = Path(tmp)
    files = profile / "files"
    files.mkdir()
    for name in ("a", "b", "c", "d"):
        (files / name).mkdir()
    path = profile / "layout.json"
    fence = {"id": "test", "title": "grid", "rect": {"x": 140, "y": 120, "width": 256, "height": 320},
             "tabs": [{"tab_id": "root", "target_path": str(files), "is_mapped_folder": True}]}
    path.write_text(json.dumps({"version": 2, "displays": [{"device_id": "fixture", "resolution": {"width":1920,"height":1080}, "fences":[fence]}]}), encoding="utf8")

    def handle(proc, suffix=""):
        return rules.wait_for(lambda: rules.windows(proc.pid).get(("DeskKit.DesktopFence", "↗ grid" + suffix)))

    def double_click(hwnd, x, y):
        scale = pixels.window_dpi(hwnd) / 96
        send(hwnd, 0x203, 1, round(y * scale) << 16 | round(x * scale))

    def check(proc, gap):
        hwnd = handle(proc)
        if gap:
            double_click(hwnd, 85, 60)
            assert handle(proc) == hwnd
            double_click(hwnd, 40, 125)
            assert handle(proc) == hwnd
        double_click(hwnd, 85 + gap, 60)
        assert handle(proc, " · b") == hwnd
        send(hwnd, 0x100, 8, 0)
        assert handle(proc) == hwnd

    def second_icon(hwnd, gap):
        rect = w.RECT()
        assert pixels.window_rect(hwnd, c.byref(rect))
        width, height = rect.right - rect.left, rect.bottom - rect.top
        scale = pixels.window_dpi(hwnd) / 96
        screen = pixels.screen_dc(None)
        dc = pixels.create_dc(screen)
        bitmap = pixels.create_bitmap(screen, width, height)
        old = pixels.select_object(dc, bitmap)
        try:
            assert pixels.print_window(hwnd, dc, 2)
            buf = c.create_string_buffer(width * height * 4)
            assert pixels.bitmap_bytes(bitmap, len(buf), buf) == len(buf)
            left, top, right, bottom = [round(x * scale) for x in (106 + gap, 48, 138 + gap, 80)]
            data = buf.raw
            return b"".join(data[(width*y+left)*4:(width*y+right)*4] for y in range(top,bottom))
        finally:
            pixels.select_object(dc, old)
            pixels.delete_object(bitmap)
            pixels.delete_dc(dc)
            pixels.release_dc(None, screen)

    def configure(proc, tray):
        def populated_icon():
            data = second_icon(handle(proc), 0)
            return data if len(set(data[::4])) > 8 else None
        reference = rules.wait_for(populated_icon)
        check(proc, 0)
        for command, gap in [(113,4), (114,8)]:
            old = handle(proc)
            assert rules.post(old, 0x111, command, 0)
            rules.wait_for(lambda: handle(proc) != old)
            assert json.loads(path.read_text(encoding="utf8"))["displays"][0]["fences"][0]["grid_spacing"] == gap
            rules.wait_for(lambda: second_icon(handle(proc), gap) == reference)
            check(proc, gap)
    rules.run(profile, files, configure)
    rules.run(profile, files, lambda proc, tray: check(proc, 8))
    print("PASS: default/4/8 DIP, horizontal and vertical gaps, adjacent folder activation and restart")
