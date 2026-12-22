"""Exercise the narrow classification selector, native menu and width recovery in Sandbox."""
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import tempfile
import time

from calendar_window import api, child, process_windows, send, text

rules = import_module("rules-policy")
header = import_module("fence-header-actions")
native = import_module("note-explorer-drop-sandbox")
menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
key_event = api("keybd_event", None, w.BYTE, w.BYTE, w.DWORD, c.c_size_t)
names = ["全部", "文档", "文件夹", "图片", "其他"]


def key(code, extended=False):
    flags = 1 if extended else 0  # KEYEVENTF_EXTENDEDKEY for cursor-cluster keys.
    key_event(code, 0, flags, 0)
    key_event(code, 0, flags | 2, 0)
    time.sleep(.1)


def select_menu_item(popup, target):
    info = header.MenuBarInfo(size=c.sizeof(header.MenuBarInfo))
    assert header.menu_info(popup, -4, 0, c.byref(info))

    def highlighted():
        states = [menu_state(info.menu, i, 0x400) for i in range(len(names))]
        assert all(state != 0xffffffff for state in states), states
        return next((i for i, state in enumerate(states) if state & 0x80), None)

    for _ in range(len(names) + 1):
        current = highlighted()
        print(f"keyboard_menu_highlight={current}", flush=True)
        if current == target:
            key(0x0D)
            return
        key(0x28, extended=True)
    raise AssertionError(f"Down did not reach {names[target]} in the original native menu")

def inspect(process, tray):
    hwnd = rules.wait_for(lambda: rules.windows(process.pid).get(("DeskKit.DesktopFence", "分类夹具")))
    scale = header.get_dpi(hwnd) / 96
    selector = child(hwnd, 325)
    buttons = [child(hwnd, index) for index in range(320, 325)]
    rules.wait_for(lambda: header.visible(selector))
    assert all(buttons) and not any(map(header.visible, buttons))
    assert header.accessible_buttons(selector) == ["分类：全部（展开选择）"]

    # The new button occupies the same bar as the five wide-mode buttons.
    origin, target = header.bounds(hwnd), header.bounds(selector)
    assert target.left == origin.left and target.right == origin.right
    assert target.top - origin.top == round(32 * scale)
    assert target.bottom - origin.top == round(60 * scale)
    # Keep the pointer outside the popup. A prior guest process can own the foreground.
    header.foreground(hwnd)
    if native.get_active() != hwnd:
        x, y = origin.left + round(15 * scale), origin.top + round(16 * scale)
        native.move(x, y)
        assert native.at(w.POINT(x, y)) == hwnd
        native.inject(native.button(2), native.button(4))
    native.move(origin.left - 10, origin.top)
    rules.wait_for(lambda: native.get_active() == hwnd)
    time.sleep(.25)
    send(hwnd, 0x100, 9, 0)
    for control in [child(hwnd, index) for index in (310, 312, 313, 311)]:
        current = header.focus_of(hwnd)
        assert current == control, (text(current), text(control), native.get_active(), hwnd)
        send(control, 0x100, 9, 0)
    rules.wait_for(lambda: header.focus_of(hwnd) == selector)

    def show_menu(expected):
        assert header.post(selector, 0x100, 13, 0)
        popup = rules.wait_for(lambda: next((menu for menu in process_windows(process.pid, "#32768")
                                              if header.visible(menu)), None))
        assert header.wait(lambda: header.menu_labels(popup), "classification menu missing") == names
        info = header.MenuBarInfo(size=c.sizeof(header.MenuBarInfo))
        assert header.menu_info(popup, -4, 0, c.byref(info))
        assert [bool(menu_state(info.menu, i, 0x400) & 8) for i in range(5)] == [i == expected for i in range(5)]
        rules.wait_for(lambda: native.get_active() == hwnd)
        return popup

    popup = show_menu(0)
    key(0x1B)  # Esc preserves the active category.
    rules.wait_for(lambda: not header.visible(popup))
    assert header.accessible_buttons(selector) == ["分类：全部（展开选择）"]

    popup = show_menu(0)
    select_menu_item(popup, 2)
    rules.wait_for(lambda: not header.visible(popup))
    selected_name = header.accessible_buttons(selector)
    assert selected_name == ["分类：文件夹（展开选择）"], selected_name

    popup = show_menu(2)
    key(0x1B)
    rules.wait_for(lambda: not header.visible(popup))

    assert text(selector) == "分类：文件夹（展开选择）", text(selector)
    # Restore the wide mode via the real resize edge, without changing categories.
    if width == 140:
        origin = header.bounds(hwnd)
        x = origin.right - round(6 * scale)
        y = origin.top + round(100 * scale)
        native.move(x, y)
        native.inject(native.button(2))
        try:
            native.move(x + round(140 * scale), y)
            time.sleep(.3)
        finally:
            native.inject(native.button(4))
        # SaveBounds rebuilds the views. Read the replacement HWND, not the
        # transient wide controls displayed while dragging the previous one.
        def replacement():
            current = rules.windows(process.pid).get(("DeskKit.DesktopFence", "分类夹具"))
            return current if current != hwnd else None

        wide = rules.wait_for(replacement)
        buttons = [child(wide, index) for index in range(320, 325)]
        rules.wait_for(lambda: all(map(header.visible, buttons)))
        assert not header.visible(child(wide, 325))
        restored = header.accessible_buttons(*buttons)
        assert restored == ["全部", "文档", "文件夹（已选中）", "图片", "其他"], restored
    print(f"DPI={round(96 * scale)} width={width} native_category_menu=True keyboard_selection=True "
          f"escape_preserved=True wide_recovered={width == 140}")


if os.environ.get("USERNAME") != "WDAGUtilityAccount":
    raise RuntimeError("This physical input fixture requires Windows Sandbox.")

for width in (92, 140):
    with tempfile.TemporaryDirectory(prefix="DeskKit-narrow-categories-") as temp:
        profile = Path(temp)
        desktop = profile / "desktop"
        desktop.mkdir()
        (desktop / "a.txt").touch()
        (desktop / "b-folder").mkdir()
        (desktop / "c.png").touch()
        (desktop / "d.cmd").touch()
        layout = dict(version=2, theme=dict(mode="dark", global_opacity=1),
                      displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080),
                                     fences=[dict(id="desk", title="分类夹具", tabs=[],
                                                  rect=dict(x=100, y=50, width=width, height=260))])])
        (profile / "layout.json").write_text(json.dumps(layout, ensure_ascii=False), encoding="utf-8")
        rules.run(profile, desktop, inspect)
