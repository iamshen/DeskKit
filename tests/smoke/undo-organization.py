"""Undo organization in an actual AOT tray across restart, preserving independent edits."""
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import tempfile
from calendar_window import api, process_windows, send

rules = import_module("rules-policy")
visible = api("IsWindowVisible", w.BOOL, w.HWND)
get_menu_text = api("GetMenuStringW", c.c_int, w.HMENU, w.UINT, w.LPWSTR, c.c_int, w.UINT)
get_menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
get_menu_count = api("GetMenuItemCount", c.c_int, w.HMENU)
get_menu_id = api("GetMenuItemID", w.UINT, w.HMENU, c.c_int)


class MenuInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("rect", w.RECT), ("menu", w.HMENU),
                ("menu_window", w.HWND), ("flags", w.DWORD)]


get_menu_info = api("GetMenuBarInfo", w.BOOL, w.HWND, c.c_long, c.c_long, c.POINTER(MenuInfo))


def assert_menu(process, tray, can_undo):
    assert rules.post(tray, 0x8001, 1, 0x205)  # NIN callback: right button up.
    popup = rules.wait_for(lambda: next((window for window in process_windows(process.pid, "#32768")
                                        if visible(window)), None))

    def handle():
        info = MenuInfo(size=c.sizeof(MenuInfo))
        if get_menu_info(popup, -4, 0, c.byref(info)):
            return info.menu

    try:
        menu = rules.wait_for(handle)
        for command, expected in [(4, "映射文件夹到桌面"), (5, "隐藏或显示桌面格子"),
                                  (2, "退出并恢复原生桌面"), (60, "撤销上次整理")]:
            label = c.create_unicode_buffer(128)
            assert get_menu_text(menu, command, label, len(label), 0)
            assert label.value.split("\t", 1)[0] == expected, label.value
        # The fence preview has no widget commands: retain the adjacent nonempty groups only.
        order = [None if get_menu_state(menu, i, 0x400) & 0x800 else get_menu_id(menu, i)
                 for i in range(get_menu_count(menu))]
        assert order == [6, 60, 3, 4, 5, None, 12, None, 2], order
        state = get_menu_state(menu, 60, 0)
        assert state != 0xffffffff and bool(state & 3) != can_undo, state
    finally:
        assert rules.post(tray, 0x1f, 0, 0)  # WM_CANCELMODE dismisses the owning popup.
        rules.wait_for(lambda: not visible(popup))


with tempfile.TemporaryDirectory() as tmp:
    profile = Path(tmp)
    desktop = profile / "desktop"
    desktop.mkdir()
    source = desktop / "文件.txt"
    source.write_text("原文件", encoding="utf8")
    path = profile / "layout.json"
    fence = dict(id="original", title="原格子", rect=dict(x=50,y=100,width=230,height=200), tabs=[])
    original = dict(version=2,displays=[dict(device_id="fixture",resolution=dict(width=1920,height=1080),fences=[fence])])
    path.write_text(json.dumps(original), encoding="utf8")
    def organize(proc, tray):
        assert_menu(proc, tray, False)
        send(tray, 0x111, 6, 0)
        rules.wait_for(lambda: ("DeskKit.DesktopFence", "文档") in rules.windows(proc.pid))
        first = path.read_bytes()
        send(tray, 0x111, 6, 0)
        assert path.read_bytes() == first
        assert_menu(proc, tray, True)
    rules.run(profile, desktop, organize)
    saved = json.loads(path.read_text(encoding="utf8"))
    saved["theme"] = {"mode":"dark"}
    path.write_text(json.dumps(saved), encoding="utf8")
    def undo(proc, tray):
        assert_menu(proc, tray, True)
        send(tray, 0x111, 60, 0)
        wins = rules.windows(proc.pid)
        assert ("DeskKit.DesktopFence", "文档") not in wins and ("DeskKit.DesktopFence", "原格子") in wins
        assert json.loads(path.read_text(encoding="utf8")) == dict(original, theme={"mode":"dark"})
        assert_menu(proc, tray, False)
    rules.run(profile, desktop, undo)
    def later_edit(proc, tray):
        organize(proc, tray)
        send(tray, 0x111, 3, 0)
        before = path.read_bytes()
        assert ("DeskKit.DesktopFence", "新建格子") in rules.windows(proc.pid)
        assert_menu(proc, tray, False)
        send(tray, 0x111, 60, 0)
        assert before == path.read_bytes()
    rules.run(profile, desktop, later_edit)
    assert source.read_text(encoding="utf8") == "原文件"
    print("PASS: tray labels and undo enablement; undo across restart; repeat, prior layout, theme, later fence and source file preserved")
