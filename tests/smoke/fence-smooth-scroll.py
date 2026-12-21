"""Observe animated scrolling, hover thumb and hit testing on a live mapped window."""
import time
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
    for name in (f"item-{n:02}" for n in range(21)):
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

    def region(hwnd, bounds):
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
            left, top, right, bottom = [round(x * scale) for x in bounds]
            data = buf.raw
            return b"".join(data[(width*y+left)*4:(width*y+right)*4] for y in range(top,bottom))
        finally:
            pixels.select_object(dc, old)
            pixels.delete_object(bitmap)
            pixels.delete_dc(dc)
            pixels.release_dc(None, screen)

    def exercise(proc, tray):
        hwnd = handle(proc)
        bar = (245, 40, 248, 310)
        content = (8, 42, 84, 175)
        send(hwnd, 0x2a3, 0, 0)  # WM_MOUSELEAVE
        resting = region(hwnd, bar)
        send(hwnd, 0x200, 0, 100 << 16 | 45)
        shown = rules.wait_for(lambda: (value if (value := region(hwnd, bar)) != resting else None))
        workers = import_module("fence-startup-pairs").icon_workers
        time.sleep(1.3)
        assert not workers(proc.pid)
        start = region(hwnd, content)
        send(hwnd, 0x20a, (-240 & 0xffff) << 16, 0)
        time.sleep(.32)
        assert workers(proc.pid), "Forward scroll did not exercise a cold icon request"
        assert region(hwnd, content) != start
        rules.wait_for(lambda: not workers(proc.pid))
        send(hwnd, 0x20a, 240 << 16, 0)
        time.sleep(.32)
        assert not workers(proc.pid), "Returning to cached rows restarted the icon worker"
        send(hwnd, 0x200, 0, 100 << 16 | 45)  # Wheel input clears hover. Restore it for pixel equality.
        assert region(hwnd, content) == start, "Returned rows did not restore the original pixels"
        print("PASS: cold scroll launched worker; reverse scroll restored pixels without a worker")
        send(hwnd, 0x20a, (-60 & 0xffff) << 16, 0)
        frames = {start}
        deadline = time.monotonic() + .32
        while time.monotonic() < deadline:
            frames.add(region(hwnd, content))
            time.sleep(.008)
        assert len(frames) >= 3, len(frames)
        assert region(hwnd, bar) != shown
        double_click(hwnd, 40, 90)  # After half a row (42 DIP), y=90 hits row 2.
        assert handle(proc, " · item-03") == hwnd
        send(hwnd, 0x100, 8, 0)
        assert handle(proc) == hwnd
        send(hwnd, 0x20a, (-2400 & 0xffff) << 16, 0)
        time.sleep(.25)
        double_click(hwnd, 190, 290)
        assert handle(proc, " · item-20") == hwnd
        send(hwnd, 0x100, 8, 0)
        send(hwnd, 0x2a3, 0, 0)
        assert region(hwnd, bar) == resting
        print(f"PASS: {len(frames)} distinct frames, hover thumb, half-row hit, bottom limit and mouse leave")
    rules.run(profile, files, exercise)
