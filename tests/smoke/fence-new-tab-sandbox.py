"""Create a mapped tab through the normal title popup and Windows folder picker in Sandbox."""
import argparse
import base64
from ctypes import byref, sizeof, wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time

from calendar_window import api, child, is_window, owned, process_windows, text

native = import_module("note-explorer-drop-sandbox")
header = import_module("fence-header-actions")
installed = import_module("installed-desktop-performance")
item_rect = api("GetMenuItemRect", w.BOOL, w.HWND, w.HMENU, w.UINT, w.LPRECT)
CAPTION = "目录标签冒烟"
ACTION = "新建标签页…"
PICKER = "选择标签页文件夹"
ICONS_VISIBLE = dict(preference_hidden=False, list_visible=True)
ICONS_HIDDEN = dict(preference_hidden=True, list_visible=False)


def window_at(parent, point):
    target = native.at(w.POINT(*point))
    return target == parent or native.is_child(parent, target)


def hit_click(x, y, parent, down=2, up=4):
    native.wait(lambda: window_at(parent, (x, y)), f"Target window {parent} was occluded at {(x, y)}")
    native.move(x, y)
    assert window_at(parent, (x, y)), (x, y, parent)
    native.inject(native.button(down), native.button(up))


def expose_title(fence, point):
    if not window_at(fence, point):
        native.show_desktop()


def click_dialog_button(dialog, identifier):
    def located():
        button = child(dialog, identifier)
        if button and native.visible(button):
            point = native.middle(button)
            if window_at(button, point):
                return point
        return None

    point = native.wait(located, f"Dialog button {identifier} did not become clickable")
    hit_click(*point, dialog)


def title_pick(process, fence):
    left, top, _, _ = native.frame(fence)
    scale = native.dpi(fence) / 96
    point = left + round(24 * scale), top + round(16 * scale)
    expose_title(fence, point)
    hit_click(*point, fence, 8, 16)
    popup = owned(process, "#32768")
    labels = native.wait(lambda: header.menu_labels(popup), "Native title popup never became readable")
    index = labels.index(ACTION)
    state = header.MenuBarInfo(size=sizeof(header.MenuBarInfo))
    assert header.menu_info(popup, -4, 0, byref(state)) and state.menu
    rect = w.RECT()
    assert item_rect(popup, state.menu, index, byref(rect))
    hit_click((rect.left + rect.right) // 2, (rect.top + rect.bottom) // 2, popup)
    dialog = owned(process, "#32770", PICKER)
    return native.wait(lambda: native.visible(dialog) and dialog, "Native folder picker was never shown")


def picker_folder_point(dialog, name):
    script = f"""
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$window = [Windows.Automation.AutomationElement]::FromHandle([IntPtr]{dialog})
$condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, '{name}')
$end = (Get-Date).AddSeconds(8)
do {{
    foreach ($item in $window.FindAll([Windows.Automation.TreeScope]::Descendants, $condition)) {{
        $box = $item.Current.BoundingRectangle
        if (!$item.Current.IsOffscreen -and $box.Width -gt 0 -and $box.Height -gt 0) {{
            @([int]($box.Left + $box.Width / 2), [int]($box.Top + $box.Height / 2)) | ConvertTo-Json -Compress
            exit 0
        }}
    }}
    Start-Sleep -Milliseconds 100
}} while ((Get-Date) -lt $end)
throw 'Mapped folder item did not appear in the native chooser.'
"""
    encoded = base64.b64encode(script.encode("utf-16-le")).decode("ascii")
    return json.loads(subprocess.check_output(["powershell.exe", "-NoProfile", "-NonInteractive", "-EncodedCommand", encoded],
                                              creationflags=subprocess.CREATE_NO_WINDOW, timeout=15, encoding="utf-8"))


def click_tab(fence, fraction):
    left, top, right, _ = native.frame(fence)
    hit_click(left + int((right - left) * fraction), top + round(48 * native.dpi(fence) / 96), fence)


def open_first_item(fence):
    left, top, _, _ = native.frame(fence)
    scale = native.dpi(fence) / 96
    point = left + round(32 * scale), top + round(92 * scale)
    hit_click(*point, fence)
    time.sleep(.08)
    hit_click(*point, fence)


def fence_for(process, tab=None, subdirectory=None):
    title = " · ".join(item for item in (f"↗ {CAPTION}", subdirectory, tab) if item)
    fence = owned(process, "DeskKit.DesktopFence", title, descendants=True)
    native.wait(lambda: native.visible(fence), "Fence was never visible")
    assert native.embedded_in_explorer(fence)
    return fence


def exit_host(process, home):
    tray = owned(process, "DeskKit.Tray")
    assert native.post(tray, 0x111, 2, 0)
    assert process.wait(8) == 0
    installed.icon_list_ready(ICONS_VISIBLE)
    assert not list((home / "cache").glob("icon-recovery-*.bin"))


def exercise(args, home):
    desktop = home / "guest-desktop"
    installed.redirect_desktop(desktop)
    (desktop / "isolated.txt").write_text("Guest desktop fixture", encoding="utf-8")
    original = home / "mapped-root"
    incoming = original / "incoming-tab"
    nested = incoming / "nested"
    nested.mkdir(parents=True)
    source_a, source_b = original / "old-fixture.txt", incoming / "new-fixture.txt"
    source_a.write_bytes(b"keep-original")
    source_b.write_bytes(b"keep-new")
    saved = home / "data"
    saved.mkdir()
    layout = saved / "layout.json"
    original_tab = dict(tab_id="source", name="原标签", target_path=str(original), is_mapped_folder=True, extension=7)
    fence = dict(id="original", title=CAPTION, rect=dict(x=570, y=118, width=320, height=410), tabs=[original_tab])
    layout.write_text(json.dumps(dict(version=2, displays=[
        dict(device_id="fixture", resolution=dict(width=1920, height=1080), fences=[fence])
    ])), encoding="utf-8")
    (saved / "settings.json").write_text('{"search":{"index_roots":[]}}', encoding="utf-8")
    (home / "portable.flag").touch()
    app = home / "DeskKit.exe"
    shutil.copyfile(args.app, app)
    for companion in (args.app.with_name("DeskKit.Guard.exe"), *args.app.parent.glob("*.dll")):
        shutil.copy(companion, home)
    installed.icon_list_ready(ICONS_VISIBLE)

    def active_tabs():
        items = [item for display in json.loads(layout.read_text(encoding="utf-8"))["displays"] for item in display["fences"]
                 if item["id"] == "original" and len(item["tabs"]) > 1]
        if items:
            assert len(items) == 1, items
            return items[0]
        return None

    for reopen in (False, True):
        process = subprocess.Popen([app])
        try:
            installed.icon_list_ready(ICONS_HIDDEN)
            if reopen:
                pane = fence_for(process, incoming.name)
                assert active_tabs()["active_tab_id"] == tab_id
                assert len(process_windows(process.pid, "DeskKit.DesktopFence")) == 1
                assert native.visible(pane)
            else:
                pane = fence_for(process)
                binary, mtime = layout.read_bytes(), layout.stat().st_mtime_ns
                dlg = title_pick(process, pane)
                print("Physical title right-click opened the native menu and picker", flush=True)
                click_dialog_button(dlg, 2)
                native.wait(lambda: not is_window(dlg), "Cancelling the chooser left it open")
                assert layout.read_bytes() == binary and layout.stat().st_mtime_ns == mtime
                assert active_tabs() is None and fence_for(process) == pane
                print("Cancelling the real chooser preserved layout bytes/mtime", flush=True)

                dlg = title_pick(process, pane)
                hit_click(*picker_folder_point(dlg, incoming.name), dlg)
                click_dialog_button(dlg, 1)
                native.wait(lambda: not is_window(dlg), "Selecting the folder left the chooser open")
                current = native.wait(active_tabs, "New tab was not saved on the original fence")
                first, new = current["tabs"]
                tab_id = new["tab_id"]
                assert first == original_tab and new["name"] == incoming.name and new["is_mapped_folder"], current
                assert Path(new["target_path"]).samefile(incoming), current
                assert current["active_tab_id"] == tab_id and current["rect"] == fence["rect"]
                print("Confirmed new directory tab in the original display snapshot", flush=True)
                pane = fence_for(process, incoming.name)
                open_first_item(pane)
                pane = fence_for(process, incoming.name, nested.name)
                click_tab(pane, .24)
                pane = fence_for(process, original_tab["name"])
                assert active_tabs()["active_tab_id"] == original_tab["tab_id"]
                click_tab(pane, .74)
                assert fence_for(process, incoming.name)
                assert active_tabs()["active_tab_id"] == tab_id
            exit_host(process, home)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
    assert source_a.read_bytes() == b"keep-original" and source_b.read_bytes() == b"keep-new"
    assert set(item.name for item in original.iterdir()) == {source_a.name, incoming.name}
    assert set(incoming.iterdir()) == {source_b, nested} and not list(nested.iterdir())
    print("PASS physical right click; real menu and picker; cancel preserves bytes/mtime; tab switch and restart; original files and Explorer recovered")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", required=True, type=Path)
    args = parser.parse_args()
    if os.environ.get("USERNAME") != "WDAGUtilityAccount":
        parser.error("This test uses physical input and Explorer takeover in Windows Sandbox")
    previous_dpi = header.set_dpi(w.HANDLE(-4))
    assert previous_dpi
    try:
        with tempfile.TemporaryDirectory(prefix="DeskKit-new-tab-", ignore_cleanup_errors=True) as tmp:
            exercise(args, Path(tmp).resolve(strict=True))
    finally:
        header.set_dpi(previous_dpi)


if __name__ == "__main__":
    main()
