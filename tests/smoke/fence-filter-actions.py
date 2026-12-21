"""Check actual filter buttons, mapped search dialogs and file identities in a disposable profile."""
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path
import json
import os
import sys
import tempfile
import time

from calendar_window import child, send
rules = import_module("rules-policy")
header = import_module("fence-header-actions")
native = import_module("fence-refresh")
read_window = c.windll.user32.GetWindowTextW

with tempfile.TemporaryDirectory(prefix="DeskKit-filters-") as tmp:
    profile = Path(tmp)
    desktop, mapped = profile / "desktop", profile / "mapped"
    desktop.mkdir()
    mapped.mkdir()
    (desktop / "a-document.txt").write_text("document")
    (desktop / "b-folder").mkdir()
    (desktop / "c-image.png").write_bytes(b"fixture")
    (desktop / "d-other.cmd").write_text('@echo hit>"%~dp0..\\marker"\n')
    (mapped / "apple").mkdir()
    (mapped / "banana").mkdir()
    (mapped / "apricot").mkdir()
    layout = profile / "layout.json"
    layout.write_text(json.dumps({"version":2,"theme":{"mode":"dark","global_opacity":1},"displays":[{
        "device_id":"fixture","resolution":{"width":1920,"height":1080},"fences":[
            {"id":"desk","title":"desktop fixture","rect":{"x":20,"y":50,"width":300,"height":260},"tabs":[]},
            {"id":"mapped","title":"mapped fixture","rect":{"x":350,"y":50,"width":300,"height":260},"tabs":[
                {"tab_id":"root","target_path":str(mapped),"is_mapped_folder":True}]}]}]}))
    def exercise(proc, tray):
        def hwnd(title):
            return rules.wait_for(lambda: rules.windows(proc.pid).get(("DeskKit.DesktopFence", title)))
        def click(control):
            assert rules.post(control, 0xF5, 0, 0)
        def label(control):
            buf = c.create_unicode_buffer(128)
            read_window(control, buf, len(buf))
            return buf.value
        def at(window, msg, x, y):
            dpi = native.window_dpi(window)
            return rules.post(window, msg, 1, round(y*dpi/96)<<16 | round(x*dpi/96))
        def crop(window, top, bottom):
            width, height, data = header.pixels(window)
            dpi = native.window_dpi(window) / 96
            return b"".join(data[(y*width+round(8*dpi))*4:(y*width+round(84*dpi))*4]
                            for y in range(round(top*dpi),round(bottom*dpi)))
        title = "desktop fixture"
        desk = hwnd(title)
        buttons = [child(desk, i) for i in range(320,325)]
        assert all(buttons)
        assert header.accessible_buttons(*buttons) == ["全部（已选中）","文档","文件夹","图片","其他"]
        seen = []
        for i in range(1,5):
            click(buttons[i])
            rules.wait_for(lambda: "已选中" in label(buttons[i]))
            seen.append(crop(desk, 110, 142))
        assert len(set(seen)) == 4
        assert at(desk, 0x201, 35, 90) and at(desk, 0x202, 35, 90)
        assert at(desk, 0x203, 35, 90)
        rules.wait_for((profile / "marker").exists)
        (profile / "marker").unlink()
        click(child(desk, 313))
        desk = rules.wait_for(lambda: h if (h := hwnd(title)) != desk else None)
        rules.wait_for(lambda: "已选中" in label(child(desk, 324)))
        assert json.loads(layout.read_text())["displays"][0]["fences"][0]["view_mode"] == "list"
        # Keyboard context menu after rebuilding the list still belongs to the same selected file.
        assert rules.post(desk, 0x7b, desk, -1)
        popup = header.owned(proc, "#32768")
        labels = header.wait(lambda: header.menu_labels(popup), "selected file menu missing after view change")
        assert "重命名格子…" not in labels and labels
        assert rules.post(desk, 0x1f, 0, 0)
        rules.wait_for(lambda: not header.visible(popup))
        click(child(desk, 320))  # All files; list metadata must refresh with actual timestamps.
        rules.wait_for(lambda: "已选中" in label(child(desk, 320)))
        def metadata():
            width, height, data = header.pixels(desk)
            dpi = native.window_dpi(desk) / 96
            return b"".join(data[(y*width+round(222*dpi))*4:(y*width+round(288*dpi))*4]
                            for y in range(round(72*dpi),round(109*dpi)))
        original = rules.wait_for(lambda: data if max((data := metadata())[2::4]) > 150 else None)
        os.utime(desktop / "a-document.txt", (1_700_000_000, 1_700_000_000))
        rules.wait_for(lambda: metadata() != original)
        click(child(desk, 324))
        rules.wait_for(lambda: "已选中" in label(child(desk, 324)))
        click(child(desk, 310))
        desk = rules.wait_for(lambda: h if (h := hwnd(title)) != desk else None)
        click(child(desk, 310))
        desk = rules.wait_for(lambda: h if (h := hwnd(title)) != desk else None)
        rules.wait_for(lambda: "已选中" in label(child(desk, 324)))
        click(child(desk, 312))
        desk = rules.wait_for(lambda: h if (h := hwnd(title)) != desk else None)
        assert json.loads(layout.read_text())["displays"][0]["fences"][0]["is_locked"]
        rules.wait_for(lambda: "已锁定" in label(child(desk, 312)))
        # Empty-space context menu must be the same native fence menu as the title.
        rect = header.bounds(desk)
        assert rules.post(desk, 0x7b, desk, (rect.top+200)<<16 | (rect.left+240))
        popup = header.owned(proc, "#32768")
        labels = header.wait(lambda: header.menu_labels(popup), "blank fence menu missing")
        assert "重命名格子…" in labels
        assert rules.post(desk, 0x1f, 0, 0)
        rules.wait_for(lambda: not header.visible(popup))

        title = "↗ mapped fixture"
        m = hwnd(title)
        def search(query, button=1):
            click(child(m, 314))
            dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(("#32770","格内搜索")))
            buffer = c.create_unicode_buffer(query)
            assert send(child(dialog, 310), 0xc, 0, c.addressof(buffer))
            assert rules.post(dialog, 0x111, button, 0)
            rules.wait_for(lambda: ("#32770","格内搜索") not in rules.windows(proc.pid))
        search("banana", button=2)
        assert label(child(m, 314)) == "格内搜索"
        search("banana")
        rules.wait_for(lambda: "banana" in label(child(m, 314)))
        search("")
        rules.wait_for(lambda: label(child(m, 314)) == "格内搜索")
        search("banana")
        rules.wait_for(lambda: "banana" in label(child(m, 314)))
        assert at(m, 0x203, 35, 64)
        assert hwnd(title + " · banana") == m
        assert "banana" not in label(child(m, 314))
        assert rules.post(m, 0x100, 8, 0)
        assert hwnd(title) == m
        search("banana")
        (mapped / "banana").rename(mapped / "bananas")
        time.sleep(.35)
        assert at(m, 0x203, 35, 64)
        assert hwnd(title + " · bananas") == m
        assert sorted(item.name for item in desktop.iterdir()) == ["a-document.txt","b-folder","c-image.png","d-other.cmd"]
        print("PASS: four category filters, actual other file activation, view/collapse/lock persistence and timestamp pixels, blank menu, mapped search Cancel/accept/navigation/listener")
    rules.run(profile, desktop, exercise)
