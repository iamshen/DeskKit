"""Click the actual Explorer desktop menu in a clean Windows Sandbox guest."""
import argparse
import ctypes as c
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import time
import winreg
from ctypes import wintypes as w
from importlib import import_module
from types import SimpleNamespace

from calendar_window import api, child, find, get_class_name, is_window, owned, owner, process_windows, send
from settings_window import GENERAL, select_page

installed = import_module("installed-desktop-performance")
probe = installed.probe
set_cursor = api("SetCursorPos", w.BOOL, c.c_int, c.c_int)
get_cursor = api("GetCursorPos", w.BOOL, c.POINTER(w.POINT))
window_at = api("WindowFromPoint", w.HWND, w.POINT)
window_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
mouse = api("mouse_event", None, w.DWORD, w.DWORD, w.DWORD, w.DWORD, c.c_size_t)
key = api("keybd_event", None, w.BYTE, w.BYTE, w.DWORD, c.c_size_t)
get_menu_count = api("GetMenuItemCount", c.c_int, w.HMENU)
get_submenu = api("GetSubMenu", w.HMENU, w.HMENU, c.c_int)
get_menu_text = api("GetMenuStringW", c.c_int, w.HMENU, w.UINT, w.LPWSTR, c.c_int, w.UINT)
get_menu_rect = api("GetMenuItemRect", w.BOOL, w.HWND, w.HMENU, w.UINT, c.POINTER(w.RECT))

REGISTRATION = r"Software\Classes\DesktopBackground\Shell\DeskKit.DesktopMenu"
GROUP = "DeskKit"
NOTE = "新建桌面便签"
EXIT = "退出并恢复原生桌面"
EXPECTED_ACTIONS = ["新建格子", NOTE, "映射文件夹到桌面", "最近文档", "一键整理桌面", "隐藏或显示桌面图标", "快捷搜索", "月历", "设置中心", EXIT]
VISIBLE_ICONS = {"preference_hidden": False, "list_visible": True}
HIDDEN_ICONS = {"preference_hidden": True, "list_visible": False}


class MenuInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("rect", w.RECT), ("menu", w.HMENU), ("window", w.HWND), ("flags", w.DWORD)]


get_menu_info = api("GetMenuBarInfo", w.BOOL, w.HWND, c.c_long, c.c_long, c.POINTER(MenuInfo))


def pid(window):
    value = w.DWORD()
    assert owner(window, c.byref(value)), "Cannot identify the input target owner"
    return value.value


def bounds(window):
    rect = w.RECT()
    assert window_rect(window, c.byref(rect))
    return rect


def center(rect):
    return w.POINT((rect.left + rect.right) // 2, (rect.top + rect.bottom) // 2)


def move(point):
    assert set_cursor(point.x, point.y), f"Cannot move the guest pointer: {c.get_last_error()}"
    actual = w.POINT()
    assert get_cursor(c.byref(actual)) and (actual.x, actual.y) == (point.x, point.y)
    time.sleep(.035)


def click(window):
    point = center(bounds(window))
    move(point)
    assert window_at(point) == window, "Mouse position would hit a different control"
    left_click()


def left_click():
    mouse(0x2, 0, 0, 0, 0)  # MOUSEEVENTF_LEFTDOWN
    mouse(0x4, 0, 0, 0, 0)  # MOUSEEVENTF_LEFTUP


def escape():
    key(0x1B, 0, 0, 0)
    key(0x1B, 0, 2, 0)


def menu_labels(handle):
    titles = []
    title = c.create_unicode_buffer(256)
    for index in range(get_menu_count(handle)):
        title.value = ""
        get_menu_text(handle, index, title, len(title), 0x400)  # MF_BYPOSITION
        titles.append(title.value.split("\t", 1)[0].replace("&", ""))
    return titles


def menus(explorer):
    for window in process_windows(explorer, "#32768"):
        info = MenuInfo(size=c.sizeof(MenuInfo))
        if not probe.visible(window) or not get_menu_info(window, -4, 0, c.byref(info)):
            continue
        if get_menu_count(info.menu) <= 0:
            continue
        yield window, info.menu, menu_labels(info.menu)


def desktop_menu(explorer):
    work = w.RECT()
    assert probe.system_info(0x30, 0, c.byref(work), 0)  # SPI_GETWORKAREA
    for fx, fy in ((.35, .60), (.25, .52), (.40, .78), (.55, .68), (.75, .55)):
        point = w.POINT(round(work.left + (work.right - work.left) * fx), round(work.top + (work.bottom - work.top) * fy))
        target = window_at(point)
        role = c.create_unicode_buffer(64)
        if target and pid(target) == explorer and get_class_name(target, role, len(role)) and role.value in (
                "Progman", "WorkerW", "SHELLDLL_DefView", "SysListView32"):
            break
    else:
        raise AssertionError("No Explorer desktop background point is available")
    move(point)
    assert window_at(point) == target
    # Shift + physical right-click selects Explorer's classic desktop context menu on Windows 11.
    key(0x10, 0, 0, 0)
    try:
        mouse(0x8, 0, 0, 0, 0)  # MOUSEEVENTF_RIGHTDOWN
        mouse(0x10, 0, 0, 0, 0)  # MOUSEEVENTF_RIGHTUP
        time.sleep(.15)
    finally:
        key(0x10, 0, 2, 0)
    return probe.wait_for(lambda: next(menus(explorer), None), "Explorer did not display its classic desktop menu", 8)


def menu_pointer(popup, label):
    window, handle, titles = popup
    assert label in titles, titles
    rect = w.RECT()
    assert get_menu_rect(None, handle, titles.index(label), c.byref(rect)), (label, c.get_last_error())
    point = center(rect)
    move(point)
    assert window_at(point) == window, f"Menu item does not own its screen point: {label}"


def choose(explorer, label, screenshot=None):
    parent = desktop_menu(explorer)
    menu_pointer(parent, GROUP)
    group_position = parent[2].index(GROUP)

    def submenu_popup():
        handle = get_submenu(parent[1], group_position)
        if handle:
            titles = menu_labels(handle)
            rectangle = w.RECT()
            if label in titles and get_menu_rect(None, handle, titles.index(label), c.byref(rectangle)):
                window = window_at(center(rectangle))
                role = c.create_unicode_buffer(32)
                if (window and window != parent[0] and pid(window) == explorer and
                        get_class_name(window, role, len(role)) and role.value == "#32768"):
                    return window, handle, titles
        return next((menu for menu in menus(explorer) if label in menu[2]), None)

    submenu = get_submenu(parent[1], group_position)
    try:
        nested = probe.wait_for(submenu_popup, "Cascade did not expand on pointer hover", 1)
    except AssertionError:
        left_click()
        try:
            nested = probe.wait_for(submenu_popup, f"Explorer did not expand the DeskKit cascade for {label}", 4)
        except AssertionError:
            if screenshot and probe.visible(parent[0]):
                capture(parent[0], parent[0], screenshot.with_stem("explorer-menu-failed"))
            print(f"Explorer submenu before={submenu}, root rows={parent[2]}, open popup labels={list(menus(explorer))}", flush=True)
            raise
    assert [title for title in nested[2] if title] == EXPECTED_ACTIONS, nested[2]
    if screenshot:
        capture(parent[0], nested[0], screenshot)
    menu_pointer(nested, label)
    left_click()
    probe.wait_for(lambda: not list(menus(explorer)), "Explorer menu did not close after the real click")
    return nested[2]


def capture(parent, submenu, target):
    first, second = bounds(parent), bounds(submenu)
    rectangle = (min(first.left, second.left), min(first.top, second.top),
                 max(first.right, second.right), max(first.bottom, second.bottom))
    script = """
Add-Type -AssemblyName System.Drawing
$l,$t,$r,$b = $env:DeskKitMenuCaptureRect.Split(',') | ForEach-Object { [int]$_ }
$bitmap = [Drawing.Bitmap]::new($r - $l, $b - $t)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
try {
    $graphics.CopyFromScreen($l, $t, 0, 0, $bitmap.Size)
    $bitmap.Save($env:DeskKitMenuCapturePath, [Drawing.Imaging.ImageFormat]::Png)
} finally { $graphics.Dispose(); $bitmap.Dispose() }
"""
    environment = dict(os.environ, DeskKitMenuCaptureRect=",".join(map(str, rectangle)), DeskKitMenuCapturePath=str(target))
    subprocess.run(["powershell.exe", "-NoProfile", "-Command", script], env=environment,
                   creationflags=subprocess.CREATE_NO_WINDOW, capture_output=True, check=True, timeout=10)
    assert target.is_file() and target.stat().st_size > 1000


def registration_exists():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, REGISTRATION):
            return True
    except FileNotFoundError:
        return False


def registered_for(app):
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, REGISTRATION) as group:
            assert winreg.QueryValueEx(group, "DeskKitRegistration")[0] == 1
            assert winreg.QueryValueEx(group, "ExtendedSubCommandsKey")[0] == (
                r"DesktopBackground\Shell\DeskKit.DesktopMenu\ExtendedSubCommandsKey")
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, REGISTRATION + r"\ExtendedSubCommandsKey\Shell") as submenu:
            for index in range(winreg.QueryInfoKey(submenu)[0]):
                name = winreg.EnumKey(submenu, index)
                if not name.endswith(".new-note"):
                    continue
                with winreg.OpenKey(submenu, name + r"\command") as cmd:
                    return winreg.QueryValueEx(cmd, "")[0] == f'"{app}" --desktop-menu-action new-note'
            return False
    except FileNotFoundError:
        return False


def toggle_settings(tray, enabled):
    proc = SimpleNamespace(pid=pid(tray), poll=lambda: None)
    assert probe.post(tray, 0x111, 12, 0)  # Open the product settings through its tray dispatcher.
    settings = owned(proc, "#32770", "设置中心")
    select_page(settings, GENERAL)
    checkbox, save = child(settings, 148), child(settings, 1)
    assert checkbox and save
    probe.wait_for(lambda: probe.visible(settings) and probe.visible(checkbox), "Settings General page did not become visible")
    assert bool(send(checkbox, 0xF0, 0, 0)) != enabled, "Settings did not expose the current menu registration state"
    click(checkbox)
    probe.wait_for(lambda: bool(send(checkbox, 0xF0, 0, 0)) == enabled, "The physical Settings click did not change the checkbox")
    click(save)
    probe.wait_for(lambda: not is_window(settings), "Settings did not close after the Save click")


def visible_notes(process_id):
    return [item for item in process_windows(process_id, "DeskKit.Note") if probe.visible(item)]


def save_fixture(data, desktop):
    data.mkdir()
    fence = dict(id="desktop", title="Explorer fixture", rect=dict(x=550, y=100, width=320, height=380),
                 tabs=[dict(tab_id="mapped", target_path=str(desktop), is_mapped_folder=True)])
    layout = dict(version=2, displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080), fences=[fence])])
    (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")


def run(args):
    explorer = pid(installed.get_shell_window())
    root = Path.home() / "DeskKitExplorerMenuFixture"
    root.mkdir()
    desktop = root / "Desktop"
    installed.redirect_desktop(desktop)
    original = desktop / "原文件.txt"
    original.write_text("DeskKit native Explorer context menu acceptance", encoding="utf-8")
    original_hash = hashlib.sha256(original.read_bytes()).hexdigest()
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
    assert not data.exists() and not cache.exists() and not registration_exists()
    save_fixture(data, desktop)
    installed.icon_list_ready(VISIBLE_ICONS)
    print(f"Explorer desktop ready, PID {explorer}", flush=True)
    before = desktop_menu(explorer)
    assert GROUP not in before[2]
    escape()
    probe.wait_for(lambda: not list(menus(explorer)), "Initial desktop menu did not close")
    with subprocess.Popen([args.app], cwd=args.app.parent) as first:
        tray = owned(first, "DeskKit.Tray")
        try:
            installed.icon_list_ready(HIDDEN_ICONS)
            assert not visible_notes(first.pid)
            before = desktop_menu(explorer)
            assert GROUP not in before[2]
            escape()
            probe.wait_for(lambda: not list(menus(explorer)), "Mounted baseline menu did not close")
            print("Normal host attached and Explorer icons hidden", flush=True)
            toggle_settings(tray, True)
            probe.wait_for(lambda: registered_for(args.app), "Normal Settings did not register the Explorer command")
            print("Menu enabled through the product settings", flush=True)
            labels = choose(explorer, NOTE, args.screenshot)
            warm = probe.wait_for(lambda: visible_notes(first.pid), "The Explorer click did not create a note in the running host")
            assert len(warm) == 1
            print("Clicked Explorer note action in running host", flush=True)
            choose(explorer, EXIT)
            assert first.wait(timeout=10) == 0
            recovered = installed.icon_list_ready(VISIBLE_ICONS)
            assert not list(cache.glob("icon-recovery-*.bin"))
        finally:
            if first.poll() is None:
                probe.post(tray, 0x111, 2, 0)
                try:
                    first.wait(timeout=8)
                except subprocess.TimeoutExpired:
                    first.kill()
                    first.wait()

    print("Clicked Explorer exit, native icons restored", flush=True)
    choose(explorer, NOTE)
    cold_tray = probe.wait_for(lambda: find(None, None, "DeskKit.Tray", "DeskKit"), "Explorer did not start a fresh DeskKit host")
    cold_pid = pid(cold_tray)
    assert cold_pid != first.pid
    cold_host = probe.open_process(0x00100400, False, cold_pid)
    assert cold_host
    try:
        cold = probe.wait_for(lambda: result if len(result := visible_notes(cold_pid)) == 2 else None,
                             "Cold Explorer click did not restore the first note and create a second one")
        installed.icon_list_ready(HIDDEN_ICONS)
        print("Clicked Explorer note action with no running host", flush=True)
        toggle_settings(cold_tray, False)
        probe.wait_for(lambda: not registration_exists(), "Normal Settings did not remove the Explorer registration")
        disabled = desktop_menu(explorer)
        assert GROUP not in disabled[2] and before[2] == disabled[2], (before[2], disabled[2])
        escape()
        probe.wait_for(lambda: not list(menus(explorer)), "Disabled desktop menu did not close")
        assert probe.post(cold_tray, 0x111, 2, 0) and probe.wait(cold_host, 8000) == 0
        status = w.DWORD()
        assert probe.exit_code(cold_host, c.byref(status)) and status.value == 0
        final_icons = installed.icon_list_ready(VISIBLE_ICONS)
        assert not list(cache.glob("icon-recovery-*.bin"))
        assert sorted(path.name for path in desktop.iterdir()) == [original.name]
        assert hashlib.sha256(original.read_bytes()).hexdigest() == original_hash
        return dict(build=sys.getwindowsversion().build, explorer_pid=explorer, input="Shift+right-click / real left-click",
                    product_sha256=hashlib.sha256(args.app.read_bytes()).hexdigest(), native_labels_before=before[2],
                    explorer_commands=labels, running_host_pid=first.pid, running_host_notes=len(warm),
                    cold_host_pid=cold_pid, cold_host_notes=len(cold), icons_after_clicked_exit=recovered,
                    native_labels_after_disable=disabled[2], registration_removed=True, icons_after_disable_and_exit=final_icons,
                    desktop_fixture_unchanged=True, original_sha256=original_hash)
    finally:
        if probe.wait(cold_host, 0) == 258:
            probe.post(cold_tray, 0x111, 2, 0)
            probe.wait(cold_host, 8000)
        probe.close_handle(cold_host)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--screenshot", type=Path, required=True)
    args = parser.parse_args()
    if os.name != "nt" or os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Windows Sandbox guest required")
    assert args.app.is_file() and not args.app.with_name("portable.flag").exists()
    previous_dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous_dpi
    try:
        evidence = run(args)
        with args.output.open("x", encoding="utf-8") as output:
            print(json.dumps(evidence, ensure_ascii=False), file=output)
    finally:
        probe.probe["set_dpi"](previous_dpi)


if __name__ == "__main__":
    main()
