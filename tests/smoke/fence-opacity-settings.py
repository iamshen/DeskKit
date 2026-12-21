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

def body(hwnd, item=False, corner=False, title=False):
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
        if title:
            data = buf.raw
            return b"".join(data[(y * width + 8)*4:(y * width + 90)*4] for y in range(3, 28))
        if corner:
            return b"".join(buf.raw[y*width*4:(y*width+24)*4] for y in range(24))
        if item:
            data = buf.raw
            return b"".join(data[(width * y + 8) * 4:(width * y + 105) * 4] for y in range(42, 121))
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
    (desktop / "临时文件夹").mkdir()
    fences = [{"id": str(i), "title": str(i), "rect": {"x": 30 + i * 310, "y": 75, "width": 280, "height": 230},
               "tabs": [{"tab_id": "files", "target_path": str(desktop), "is_mapped_folder": True}]} for i in (0, 1)]
    fences[1]["icon_size_override"] = 24
    fences[1]["opacity"] = .6
    fences[1]["theme_override"] = {"mode": "dark", "preset": "indigo", "corner_radius": 8, "text_size": 12, "font_family": "default"}
    layout = profile / "layout.json"
    layout.write_text(json.dumps({"version": 2, "theme": {"global_opacity": 1, "future": 7, "mode": "light"}, "displays": [
        {"device_id": "fixture", "resolution": {"width": 1920, "height": 1080}, "fences": fences}]}), encoding="utf8")
    def change(proc, tray, value, button, mode=None, size=None, palette=None, radius=None, text_size=None, family=None):
        assert rules.post(tray, 0x111, 12, 0)
        dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(rules.SETTINGS))
        select_page(dialog, APPEARANCE)
        text = c.create_unicode_buffer(value)
        send(child(dialog, 241), 0xc, 0, c.addressof(text))
        if mode is not None:
            send(child(dialog, 242), 0x14e, mode, 0)
        if size is not None:
            send(child(dialog, 243), 0x14e, size, 0)
        if palette is not None:
            send(child(dialog, 245), 0x14e, palette, 0)
        if family is not None:
            send(child(dialog, 256), 0x14e, family, 0)
        if text_size is not None:
            send(child(dialog, 254), 0x14e, text_size, 0)
        if radius is not None:
            radius_text = c.create_unicode_buffer(str(radius))
            send(child(dialog, 248), 0xc, 0, c.addressof(radius_text))
        rules.close(proc, dialog, button)
    def slider(proc, tray):
        assert rules.post(tray, 0x111, 12, 0)
        dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(rules.SETTINGS))
        select_page(dialog, APPEARANCE)
        bar, field = child(dialog, 246), child(dialog, 241)
        assert bar and send(bar, 0x401, 0, 0) == 0 and send(bar, 0x402, 0, 0) == 100
        assert send(bar, 0x400, 0, 0) == 100
        precise = c.create_unicode_buffer("37.4")
        send(field, 0xc, 0, c.addressof(precise))
        assert send(bar, 0x400, 0, 0) == 37
        send(bar, 0x100, 0x27, 0)  # right arrow
        send(bar, 0x101, 0x27, 0)
        result = c.create_unicode_buffer(10)
        send(field, 0xd, 10, c.addressof(result))
        assert result.value == "38", result.value
        rules.close(proc, dialog, 1)
        assert json.loads(layout.read_text(encoding="utf8"))["theme"]["global_opacity"] == .38
        change(proc, tray, "100", 1)
    rules.run(profile, desktop, slider)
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
    def sizes(proc, tray):
        global final_icons
        hwnds = handles(proc)
        import time
        time.sleep(.5)  # Allow asynchronous Shell icons to arrive before comparing regions.
        def icons():
            return [body(h, item=True) for h in hwnds]
        baseline = icons()
        change(proc, tray, "", 2, size=3)
        assert baseline == icons()
        seen = []
        for i, size in enumerate((24, 32, 48, 64)):
            change(proc, tray, "", 1, size=i)
            current = icons()
            assert current[1] == baseline[1] and handles(proc) == hwnds
            seen.append(current[0])
            assert json.loads(layout.read_text(encoding="utf8"))["theme"]["icon_size"] == size
        assert len(set(seen)) == 4
        final_icons = icons()
    def recovered_sizes(proc, tray):
        hwnds = handles(proc)
        rules.wait_for(lambda: [body(h, item=True) for h in hwnds] == final_icons)
    rules.run(profile, desktop, sizes)
    rules.run(profile, desktop, recovered_sizes)
    def palettes(proc, tray):
        global final_color
        hwnds = handles(proc)
        original = body(hwnds[1])
        seen = []
        for index, name in enumerate(("obsidian", "mist", "sky", "sage", "sand", "indigo", "desktop-gray",
                                      "desktop-red", "desktop-orange", "desktop-green", "desktop-cyan", "desktop-blue", "desktop-purple"), 1):
            change(proc, tray, "", 1, palette=index)
            seen.append(body(hwnds[0]))
            assert body(hwnds[1]) == original and handles(proc) == hwnds
            assert json.loads(layout.read_text(encoding="utf8"))["theme"]["preset"] == name
        assert len(set(seen[-7:])) == 7 and len(set(seen[:6])) == 6, seen
        final_color = seen[-1]
    def default_palette(proc, tray):
        hwnds = handles(proc)
        assert body(hwnds[0]) == final_color
        change(proc, tray, "", 2, palette=0)
        assert body(hwnds[0]) == final_color
        change(proc, tray, "", 1, palette=0)
        assert "preset" not in json.loads(layout.read_text(encoding="utf8"))["theme"]
    rules.run(profile, desktop, palettes)
    rules.run(profile, desktop, default_palette)
    def reset_appearance(proc, tray):
        hwnds = handles(proc)
        neighbor = body(hwnds[1])
        change(proc, tray, "100", 1, mode=3, palette=13, radius=20)
        assert rules.post(tray, 0x111, 12, 0)
        dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(rules.SETTINGS))
        select_page(dialog, APPEARANCE)
        send(dialog, 0x111, 259, 0)
        assert send(child(dialog, 246), 0x400, 0, 0) == 19
        rules.close(proc, dialog, 1)
        theme = json.loads(layout.read_text(encoding="utf8"))["theme"]
        assert theme["mode"] == "desktop" and "preset" not in theme and "global_opacity" not in theme
        assert "corner_radius" not in theme and body(hwnds[1]) == neighbor
        change(proc, tray, "", 1, mode=0)
    rules.run(profile, desktop, reset_appearance)
    def corners(proc, tray):
        global final_corners
        hwnds = handles(proc)
        previous = [body(h, corner=True) for h in hwnds]
        change(proc, tray, "", 2, radius=0)
        assert previous == [body(h, corner=True) for h in hwnds]
        seen = []
        for radius in (0, 8, 20):
            change(proc, tray, "", 1, radius=radius)
            final_corners = [body(h, corner=True) for h in hwnds]
            assert handles(proc) == hwnds and final_corners[1] == previous[1]
            seen.append(final_corners[0])
        assert len(set(seen)) == 3 and json.loads(layout.read_text(encoding="utf8"))["theme"]["corner_radius"] == 20
    rules.run(profile, desktop, corners)
    def restored_corners(proc, tray):
        assert [body(h, corner=True) for h in handles(proc)] == final_corners
    rules.run(profile, desktop, restored_corners)
    def font_sizes(proc, tray):
        global final_titles
        hwnds = handles(proc)
        original = [body(h, title=True) for h in hwnds]
        change(proc, tray, "", 2, text_size=2)
        assert original == [body(h, title=True) for h in hwnds]
        seen = []
        for index, size in enumerate((12, 14, 16)):
            change(proc, tray, "", 1, text_size=index)
            final_titles = [body(h, title=True) for h in hwnds]
            assert final_titles[1] == original[1] and handles(proc) == hwnds
            seen.append(final_titles[0])
        assert len(set(seen)) == 3 and json.loads(layout.read_text(encoding="utf8"))["theme"]["text_size"] == 16
    rules.run(profile, desktop, font_sizes)
    def recovered_font(proc, tray):
        assert [body(h, title=True) for h in handles(proc)] == final_titles
    rules.run(profile, desktop, recovered_font)
    def families(proc, tray):
        global final_family
        hwnds = handles(proc)
        def titles():
            return [body(h, title=True) for h in hwnds]
        original = titles()
        change(proc, tray, "", 2, family=2)
        assert titles() == original
        seen = [original[0]]
        for index, name in [(1, "Microsoft YaHei UI"), (2, "Consolas")]:
            change(proc, tray, "", 1, family=index)
            final_family = titles()
            assert final_family[1] == original[1] and handles(proc) == hwnds
            assert json.loads(layout.read_text(encoding="utf8"))["theme"]["font_family"] == name
            seen.append(final_family[0])
        assert len(set(seen)) == 3
    rules.run(profile, desktop, families)
    def recovered_family(proc, tray):
        assert [body(h, title=True) for h in handles(proc)] == final_family
    rules.run(profile, desktop, recovered_family)
    def local_palette(proc, tray):
        hwnds = handles(proc)
        base = [body(h) for h in hwnds]
        def select(command):
            previous = handles(proc)
            assert rules.post(previous[1], 0x111, command, 0)
            rules.wait_for(lambda: handles(proc)[1] != previous[1])
            return [body(h) for h in handles(proc)]
        selected = select(203)  # 晴空浅蓝
        assert base[0] == selected[0] and base[1] != selected[1]
        saved = json.loads(layout.read_text(encoding="utf8"))["displays"][0]["fences"][1]["theme_override"]
        assert saved["preset"] == "sky" and saved["mode"] == "dark" and saved["corner_radius"] == 8
        cleared = select(200)
        assert cleared[0] == base[0] and cleared[1] != selected[1]
        saved = json.loads(layout.read_text(encoding="utf8"))["displays"][0]["fences"][1]["theme_override"]
        assert "preset" not in saved and saved["mode"] == "dark"
        global local_colors
        local_colors = cleared
    rules.run(profile, desktop, local_palette)
    def recovered_palette(proc, tray):
        assert [body(h) for h in handles(proc)] == local_colors
    rules.run(profile, desktop, recovered_palette)
    legacy = json.loads(layout.read_text(encoding="utf8"))
    legacy["displays"][0]["fences"][1]["theme_override"] = "indigo"
    layout.write_text(json.dumps(legacy), encoding="utf8")
    def clear_legacy(proc, tray):
        previous = handles(proc)
        assert rules.post(previous[1], 0x111, 200, 0)
        rules.wait_for(lambda: handles(proc)[1] != previous[1])
        current = json.loads(layout.read_text(encoding="utf8"))
        assert "theme_override" not in current["displays"][0]["fences"][1]
    rules.run(profile, desktop, clear_legacy)
    def local_opacity(proc, tray):
        global inherited_pixels
        def colors():
            return [body(h) for h in handles(proc)]
        def edit(value, button):
            target = handles(proc)[1]
            assert rules.post(target, 0x111, 10, 0)
            key = ("#32770", "格子不透明度")
            dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(key))
            slider = child(dialog, 300)
            send(slider, 0x405, 1, value)
            send(dialog, 0x114, 0, slider)
            assert rules.post(dialog, 0x111, button, 0)
            rules.wait_for(lambda: key not in rules.windows(proc.pid))
            if button != 2:
                rules.wait_for(lambda: handles(proc)[1] != target)
        base = colors()
        edit(37, 2)
        assert base == colors()
        seen = []
        for value in (0, 37, 100):
            edit(value, 1)
            pair = colors()
            assert pair[0] == base[0]
            assert json.loads(layout.read_text(encoding="utf8"))["displays"][0]["fences"][1]["opacity"] == value / 100
            seen.append(pair[1])
        assert len(set(seen)) == 3
        edit(100, 302)
        assert "opacity" not in json.loads(layout.read_text(encoding="utf8"))["displays"][0]["fences"][1]
        inherited_pixels = colors()
    rules.run(profile, desktop, local_opacity)
    def recovered_opacity(proc, tray):
        assert [body(h) for h in handles(proc)] == inherited_pixels
    rules.run(profile, desktop, recovered_opacity)
    print("Native fence slider: 0/37/100%, neighbor, Cancel, inherit and restart passed")
    print("Fence palette commands changed only the selected fence, inherited reset and restart passed")
    print("Three distinct DirectWrite fonts, override, cancel and restart passed")
    print("Three distinct title renders, local override, cancel and restart passed")
    print("Square, 8 and 20 DIP corners, per-fence override and native restart passed")
    print("Six legacy and seven desktop preset colors, overridden fence, restart, cancel and reset passed")
    print("Four distinct native icon presentations; local override, cancel and restart passed")
print("Global opacity changed inherited pixels on same HWND, override preserved; cancel, restart and theme default passed")
