"""Check inherited and overridden opacity on two real mapped fence HWNDs."""
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path
import json
import tempfile
from calendar_window import child, send
from settings_window import APPEARANCE, select_page

rules = import_module("rules-policy")
pixels = import_module("fence-refresh")

def body(hwnd):
    rect = w.RECT()
    assert pixels.window_rect(hwnd, c.byref(rect))
    width, height = rect.right - rect.left, rect.bottom - rect.top
    screen = pixels.screen_dc(None)
    dc = pixels.create_dc(screen)
    bitmap = pixels.create_bitmap(screen, width, height)
    old = pixels.select_object(dc, bitmap)
    try:
        assert pixels.print_window(hwnd, dc, 2)
        buf = c.create_string_buffer(width * height * 4)
        assert pixels.bitmap_bytes(bitmap, len(buf), buf) == len(buf)
        offset = width * (height // 2) * 4 + (width // 2) * 4
        return buf.raw[offset:offset+4]
    finally:
        pixels.select_object(dc, old)
        pixels.delete_object(bitmap)
        pixels.delete_dc(dc)
        pixels.release_dc(None, screen)

with tempfile.TemporaryDirectory() as tmp:
    profile = Path(tmp)
    desktop = profile / "files"
    desktop.mkdir()
    fences = [{"id": str(i), "title": str(i), "rect": {"x": 30 + i * 310, "y": 75, "width": 280, "height": 230},
               "tabs": [{"tab_id": "files", "target_path": str(desktop), "is_mapped_folder": True}]} for i in (0, 1)]
    fences[1]["opacity"] = .6
    fences[1]["theme_override"] = {"mode": "dark"}
    layout = profile / "layout.json"
    layout.write_text(json.dumps({"version": 2, "theme": {"global_opacity": 1, "future": 7, "mode": "light"}, "displays": [
        {"device_id": "fixture", "resolution": {"width": 1920, "height": 1080}, "fences": fences}]}), encoding="utf8")
    def change(proc, tray, value, button, mode=None):
        assert rules.post(tray, 0x111, 12, 0)
        dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(rules.SETTINGS))
        select_page(dialog, APPEARANCE)
        text = c.create_unicode_buffer(value)
        send(child(dialog, 241), 0xc, 0, c.addressof(text))
        if mode is not None:
            send(child(dialog, 242), 0x14e, mode, 0)
        rules.close(proc, dialog, button)
    def handles(proc):
        return [rules.wait_for(lambda i=i: rules.windows(proc.pid).get(("DeskKit.DesktopFence", "↗ " + str(i)))) for i in (0, 1)]
    def edit(proc, tray):
        global before, after
        hwnds = handles(proc)
        before = [body(h) for h in hwnds]
        change(proc, tray, "100", 2, mode=2)
        assert [body(h) for h in hwnds] == before
        change(proc, tray, "100", 1, mode=2)
        themed = [body(h) for h in hwnds]
        assert themed[0] != before[0] and themed[1] == before[1], (before, themed)
        assert handles(proc) == hwnds
        change(proc, tray, "100", 1, mode=1)
        change(proc, tray, "0", 2)
        assert [body(h) for h in hwnds] == before
        change(proc, tray, "0", 1)
        after = [body(h) for h in hwnds]
        assert handles(proc) == hwnds and after[0] != before[0] and after[1] == before[1], (before, after)
        assert json.loads(layout.read_text(encoding="utf8"))["theme"] == {"global_opacity": 0, "future": 7, "mode": "light"}
    def restore(proc, tray):
        assert [body(h) for h in handles(proc)] == after
        change(proc, tray, "", 1, mode=0)
        assert json.loads(layout.read_text(encoding="utf8"))["theme"] == {"future": 7, "mode": "system"}
    rules.run(profile, desktop, edit)
    rules.run(profile, desktop, restore)
print("Global opacity changed inherited pixels on same HWND, override preserved; cancel, restart and theme default passed")
