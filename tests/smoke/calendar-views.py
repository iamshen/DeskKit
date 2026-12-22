"""Calendar view transitions, shared date selection, and local note/search commands."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from datetime import date, datetime, timedelta
from pathlib import Path
import subprocess
import tempfile
import time

from calendar_window import api, child, is_window, owned, process_windows, send, text

visible = api("IsWindowVisible", w.BOOL, w.HWND)
enabled = api("IsWindowEnabled", w.BOOL, w.HWND)
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
menu_count = api("GetMenuItemCount", c.c_int, w.HMENU)
menu_string = api("GetMenuStringW", c.c_int, w.HMENU, w.UINT, w.LPWSTR, c.c_int, w.UINT)
menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
sub_menu = api("GetSubMenu", w.HMENU, w.HMENU, c.c_int)


class MenuBarInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("rect", w.RECT), ("menu", w.HMENU), ("window", w.HWND), ("flags", w.DWORD)]


class MenuItemInfo(c.Structure):
    _fields_ = [("size", w.UINT), ("mask", w.UINT), ("type", w.UINT), ("state", w.UINT), ("id", w.UINT),
                ("submenu", w.HMENU), ("checked", w.HBITMAP), ("unchecked", w.HBITMAP), ("data", c.c_size_t),
                ("text", w.LPWSTR), ("text_length", w.UINT), ("bitmap", w.HBITMAP)]


menu_info = api("GetMenuBarInfo", w.BOOL, w.HWND, c.c_long, c.c_long, c.POINTER(MenuBarInfo))
item_info = api("GetMenuItemInfoW", w.BOOL, w.HMENU, w.UINT, w.BOOL, c.POINTER(MenuItemInfo))


def swatch(menu, position):
    item = MenuItemInfo(size=c.sizeof(MenuItemInfo), mask=0x80)
    assert item_info(menu, position, True, c.byref(item)) and item.bitmap


def palette_menu(proc, note):
    assert post(child(note, 309), 0xF5, 0, 0)
    popup = owned(proc, "#32768")
    info = MenuBarInfo(size=c.sizeof(MenuBarInfo))
    until = time.monotonic() + 3
    while not menu_info(popup, -4, 0, c.byref(info)) and time.monotonic() < until:
        time.sleep(.02)
    assert info.menu and menu_count(info.menu) == 11
    names = []
    for i in range(11):
        label = c.create_unicode_buffer(128)
        menu_string(info.menu, i, label, len(label), 0x400)
        names.append(label.value)
    assert names[:4] == ["新建便签", "全部便签…", "便签置顶", "关闭此便签"]
    assert names[5] in ("极简白", "石墨灰") and names[6:10] == ["樱花粉", "暖鹅黄", "薄荷绿", "晴空蓝"]
    assert names[10] == "更多配色"
    for i in range(5, 10):
        swatch(info.menu, i)
    assert menu_state(info.menu, 7, 0x400) & 8  # default warm yellow
    more = sub_menu(info.menu, 10)
    assert more and menu_count(more) == 1
    swatch(more, 0)
    assert post(note, 0x1F, 0, 0)
    until = time.monotonic() + 3
    while visible(popup) and time.monotonic() < until:
        time.sleep(.02)
    assert not visible(popup)
    send(note, 0x112, 0x11C0, 0)
    assert "晴空蓝" in text(child(note, 307))
    send(note, 0x112, 0x11D0, 0)
    assert "薰衣草紫" in text(child(note, 307))


def height(window):
    bounds = w.RECT()
    assert rect(window, c.byref(bounds))
    return bounds.bottom - bounds.top


def entries(listing):
    result = []
    for index in range(send(listing, 0x18B, 0, 0)):
        buffer = c.create_unicode_buffer(send(listing, 0x18A, index, 0) + 1)
        send(listing, 0x189, index, c.addressof(buffer))
        result.append(buffer.value)
    return result


def dates(panel):
    return [child(panel, i) for i in range(100, 142) if visible(child(panel, i))]


def select_day(panel, day):
    button = next(handle for handle in dates(panel) if text(handle).startswith(day.isoformat()))
    send(button, 0xF5, 0, 0)
    assert "已选择" in text(button)


def view(panel, index):
    combo = child(panel, 12)
    assert send(combo, 0x14E, index, 0) == index
    send(panel, 0x111, 0x10000 | 12, combo)
    assert send(combo, 0x147, 0, 0) == index


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    args = parser.parse_args()
    target = date(date.today().year, 12, 31)
    event = int(datetime.combine(target, datetime.min.time()).timestamp()) + 3600
    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-views-") as folder:
        data = Path(folder)
        subprocess.run([args.cli, "--event", data, "add", "跨年共享日程", str(event), str(event + 600)], check=True)
        proc = subprocess.Popen([args.app, "--preview-widget-sync-live", data])
        try:
            tray = owned(proc, "DeskKit.Tray")
            send(tray, 0x111, 10, 0)
            panel = owned(proc, "#32770", "桌面月历")
            month_height = height(panel)
            assert len(dates(panel)) == 42
            for _ in range(12 - date.today().month):
                send(child(panel, 2), 0xF5, 0, 0)
            select_day(panel, target)
            expected = entries(child(panel, 6))
            assert any("跨年共享日程" in row for row in expected)
            view(panel, 0)
            week_height = height(panel)
            assert week_height < month_height and len(dates(panel)) == 7
            assert entries(child(panel, 6)) == expected
            assert any("已选择" in text(handle) and text(handle).startswith(target.isoformat()) for handle in dates(panel))
            send(child(panel, 2), 0xF5, 0, 0)
            assert any(text(handle).startswith((target + timedelta(days=7)).isoformat()) and "已选择" in text(handle)
                       for handle in dates(panel))
            send(child(panel, 1), 0xF5, 0, 0)
            assert entries(child(panel, 6)) == expected
            view(panel, 2)
            assert height(panel) < week_height and not dates(panel)
            assert entries(child(panel, 6)) == expected
            send(child(panel, 8), 0xF5, 0, 0)
            assert visible(child(panel, 10))
            send(child(panel, 8), 0xF5, 0, 0)
            assert not visible(child(panel, 10))
            view(panel, 1)
            assert len(dates(panel)) == 42 and height(panel) == month_height
            assert entries(child(panel, 6)) == expected
            assert not enabled(child(panel, 13)) and enabled(child(panel, 14)) and enabled(child(panel, 15))
            assert post(child(panel, 14), 0xF5, 0, 0)
            note = owned(proc, "DeskKit.Note")
            assert text(child(note, 309)) == "便签菜单"
            palette_menu(proc, note)
            assert post(note, 0x112, 0x1160, 0)
            for _ in range(100):
                notes = process_windows(proc.pid, "DeskKit.Note")
                if len(notes) == 2:
                    break
                time.sleep(.03)
            assert len(notes) == 2
            assert post(note, 0x112, 0x1170, 0)
            picker = owned(proc, "#32770", "全部便签")
            assert len(entries(child(picker, 101))) == 2
            send(child(picker, 2), 0xF5, 0, 0)
            until = time.monotonic() + 3
            while is_window(picker) and time.monotonic() < until:
                time.sleep(.02)
            assert not is_window(picker)
            assert post(child(panel, 15), 0xF5, 0, 0)
            search = owned(proc, "#32770", "DeskKit 快捷搜索")
            assert search and is_window(search)
            send(search, 0x10, 0, 0)
            assert post(tray, 0x111, 2, 0) and proc.wait(5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait(5)
    print("PASS: week/month/agenda shared date and cross-year events, resize, local note/search actions, five named swatches, legacy palette and all-notes picker")


if __name__ == "__main__":
    main()
