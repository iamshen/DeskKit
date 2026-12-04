"""Verify title lock and collapse target the shown offline-display snapshot."""
import argparse
from ctypes import byref, sizeof, wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

from calendar_window import api, child, is_window, owned

header = import_module("fence-header-actions")
native = import_module("note-explorer-drop-sandbox")
title_input = import_module("fence-new-tab-sandbox")
WINDOW_ID = "historical"
TITLE = "离线回退验证"
LOCK = "锁定位置与大小"
menu_id = api("GetMenuItemID", w.UINT, w.HMENU, w.INT)
menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)


def lock_menu(process, pane, expected_checked, toggle=False, physical=False):
    left, top, _, _ = native.frame(pane)
    scale = native.dpi(pane) / 96
    point = left + round(24 * scale), top + round(16 * scale)
    if physical:
        title_input.expose_title(pane, point)
        title_input.hit_click(*point, pane, 8, 16)
    else:
        assert native.post(pane, 0x7B, pane, point[0] | point[1] << 16)  # WM_CONTEXTMENU
    popup = owned(process, "#32768")
    labels = native.wait(lambda: header.menu_labels(popup), "Fence title menu was not shown")
    info = header.MenuBarInfo(size=sizeof(header.MenuBarInfo))
    assert header.menu_info(popup, -4, 0, byref(info))
    index = labels.index(LOCK)
    command = menu_id(info.menu, index)
    assert 0 < command < 65535
    state = menu_state(info.menu, command, 0)
    assert state != 0xffffffff and bool(state & 8) == expected_checked
    if physical and toggle:
        rect = w.RECT()
        assert title_input.item_rect(popup, info.menu, index, byref(rect))
        title_input.hit_click((rect.left + rect.right) // 2, (rect.top + rect.bottom) // 2, popup)
        return
    assert native.post(pane, 0x1F, 0, 0)  # WM_CANCELMODE; then dispatch the observed native command.
    native.wait(lambda: not is_window(popup), "Menu did not dismiss")
    if toggle:
        assert native.post(pane, 0x111, command, 0)


def exercise(app, home, mounted, expect_wrong):
    root = home / "source"
    root.mkdir()
    (root / "fixture.txt").write_text("offline fixture", encoding="utf-8")
    profile = home / "data"
    profile.mkdir()
    layout = profile / "layout.json"
    base = dict(id=WINDOW_ID, title=TITLE, rect=dict(x=570, y=118, width=320, height=260),
                tabs=[dict(tab_id="source", name="scope", target_path=str(root), is_mapped_folder=True)])
    shared = "test-offline-A"
    hidden = dict(base, title="仅历史版本")
    displays = [
        dict(device_id=shared, resolution=dict(width=640, height=480), fences=[hidden]),
        dict(device_id=shared, resolution=dict(width=1920, height=1080), fences=[]),
        dict(device_id="test-offline-B", resolution=dict(width=1920, height=1080), fences=[base])
    ]
    layout.write_text(json.dumps(dict(version=2, displays=displays)), encoding="utf-8")

    installed = None
    if mounted:
        installed = import_module("installed-desktop-performance")
        installed.redirect_desktop(home / "guest-desktop")
        installed.icon_list_ready(dict(preference_hidden=False, list_visible=True))
        (home / "portable.flag").touch()
        (profile / "settings.json").write_text('{"search":{"index_roots":[]}}', encoding="utf-8")
        for path in (app, app.with_name("DeskKit.Guard.exe"), *app.parent.glob("*.dll")):
            shutil.copy(path, home)
    launch = [home / app.name] if mounted else [app, "--preview-fences", profile]

    def snapshots():
        return json.loads(layout.read_text(encoding="utf-8"))["displays"]

    def pane(process, previous=None):
        current = owned(process, "DeskKit.DesktopFence", "↗ " + TITLE, descendants=mounted)
        native.wait(lambda: native.visible(current), "Fallback fence never visible")
        if previous is not None:
            assert current != previous
        return current

    def close(process):
        tray = owned(process, "DeskKit.Tray")
        assert native.post(tray, 0x111, 2, 0)
        assert process.wait(6) == 0
        if installed:
            installed.icon_list_ready(dict(preference_hidden=False, list_visible=True))

    for restart in (False, True):
        process = subprocess.Popen(launch)
        try:
            if installed:
                installed.icon_list_ready(dict(preference_hidden=True, list_visible=False))
            current = pane(process)
            original_height = native.frame(current)[3] - native.frame(current)[1]
            if not restart:
                lock_menu(process, current, expected_checked=False, toggle=True, physical=mounted)
                native.wait(lambda: not is_window(current), "Lock command did not rebuild the fence")
                current = pane(process, current)
                assert native.post(child(current, header.COLLAPSE), 0xF5, 0, 0)
                native.wait(lambda: not is_window(current), "Collapse command did not rebuild the fence")
                current = pane(process, current)
                height = native.frame(current)[3] - native.frame(current)[1]
                assert height == (original_height if expect_wrong else round(32 * native.dpi(current) / 96))
            else:
                height = native.frame(current)[3] - native.frame(current)[1]
                assert height == round((260 if expect_wrong else 32) * native.dpi(current) / 96)
                lock_menu(process, current, expected_checked=not expect_wrong)

            all_displays = snapshots()
            old, current = all_displays[0]["fences"][0], all_displays[2]["fences"][0]
            assert len(all_displays) == 3 and not all_displays[1]["fences"]
            assert current["rect"] == base["rect"] and old["rect"] == hidden["rect"]
            for flag in ("is_locked", "is_collapsed"):
                assert bool(old.get(flag)) == expect_wrong and bool(current.get(flag)) != expect_wrong, (flag, all_displays)
            close(process)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()

    print(f"PASS mounted={mounted} historical_wrong={expect_wrong}; native lock and collapse, persisted owner, same geometry and restart")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", required=True, type=Path)
    parser.add_argument("--mounted", action="store_true")
    parser.add_argument("--expect-wrong", action="store_true")
    args = parser.parse_args()
    if args.mounted and os.environ.get("USERNAME") != "WDAGUtilityAccount":
        parser.error("Explorer takeover is only tested in the isolated Windows Sandbox")
    previous = header.set_dpi(w.HANDLE(-4))
    assert previous
    try:
        with tempfile.TemporaryDirectory(prefix="DeskKit-fence-owner-", ignore_cleanup_errors=True) as tmp:
            exercise(args.app.resolve(), Path(tmp), args.mounted, args.expect_wrong)
    finally:
        header.set_dpi(previous)


if __name__ == "__main__":
    main()
