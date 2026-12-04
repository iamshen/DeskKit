"""Use real guest mouse events on Explorer background and verify both exit paths."""
import argparse
import ctypes as c
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import time
from ctypes import wintypes as w
from importlib import import_module

from calendar_window import api, child, get_class_name, owned, send
from settings_window import GENERAL, select_page

mouse = import_module("explorer-desktop-menu-sandbox")
installed = mouse.installed
probe = installed.probe
system_double_click = api("GetDoubleClickTime", w.UINT)
system_metric = api("GetSystemMetrics", c.c_int, c.c_int)
CAPTIONS = ("Desktop probe A", "Desktop probe B")


def background(explorer):
    work = w.RECT()
    assert probe.system_info(0x30, 0, c.byref(work), 0)
    for x, y in ((.28, .76), (.32, .55), (.24, .65), (.45, .82)):
        point = w.POINT(round(work.left + (work.right - work.left) * x),
                        round(work.top + (work.bottom - work.top) * y))
        hwnd = mouse.window_at(point)
        role = c.create_unicode_buffer(64)
        if (hwnd and mouse.pid(hwnd) == explorer and get_class_name(hwnd, role, len(role)) and
                role.value in ("Progman", "WorkerW", "SHELLDLL_DefView")):
            mouse.move(point)
            assert mouse.window_at(point) == hwnd
            return point, role.value
    raise AssertionError("Could not locate a verified empty Explorer surface")


def seed(data, desktop, second):
    data.mkdir()
    fences = [dict(id=f"fence{index}", title=caption, rect=dict(x=x, y=y, width=310, height=250),
                   tabs=[dict(tab_id="mapped", target_path=str(folder), is_mapped_folder=True)])
              for index, (caption, folder, x, y) in enumerate(zip(CAPTIONS, (desktop, second), (530, 875), (85, 152)))]
    layout = dict(version=2, theme=dict(mode="light", global_opacity=1, double_click_hide_icons=True),
                  displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080), fences=fences)])
    (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")


def pair(explorer):
    point, role = background(explorer)
    mouse.left_click()
    time.sleep(.075)
    assert mouse.pid(mouse.window_at(point)) == explorer
    mouse.left_click()
    return [point.x, point.y, role]


def is_visible(windows, value):
    return all(bool(probe.visible(hwnd)) == value for hwnd in windows)


def observe(windows, value):
    try:
        return probe.wait_for(lambda: is_visible(windows, value), "DeskKit windows did not toggle", 2)
    except AssertionError:
        return False


def capture(views):
    return [tuple(hashlib.sha256(region).hexdigest() for region in view.capture()) for view in views]


def round_trip(app, cache, explorer, force, widget_test=False):
    installed.icon_list_ready(mouse.VISIBLE_ICONS)
    process = subprocess.Popen([app], cwd=app.parent, stdout=subprocess.PIPE, encoding="utf-8")
    guard = None
    views = []
    try:
        windows = [owned(process, "DeskKit.DesktopFence", "↗ " + title, descendants=True) for title in CAPTIONS]
        tray = owned(process, "DeskKit.Tray")
        probe.wait_for(lambda: is_visible(windows, True), "Mapped fences did not render")
        installed.icon_list_ready(mouse.HIDDEN_ICONS)
        guard_ids = probe.guard_ids(process.pid)
        assert len(guard_ids) == 1
        guard = probe.open_process(0x00100410, False, guard_ids[0])
        assert guard and len(list(cache.glob("icon-recovery-*.bin"))) == 1
        for hwnd in windows:
            views.append(probe.Preview(process, hwnd))
        assert all(all(len(set(region)) > 4 for region in view.capture()) for view in views), "Mapped file pixels missing"
        widgets = []
        if widget_test:
            note = owned(process, "DeskKit.Note", "联动便签", descendants=True)
            widgets = [note, probe.show_panel(process, tray, 7, "待办"), probe.show_panel(process, tray, 10, "桌面月历")]
            editor = child(note, 302)
            assert send(editor, 0x0E, 0, 0) == len("原正文")
            geometry = [probe.bounds(hwnd) for hwnd in widgets]
        before = capture(views)
        delay = system_double_click() / 1000
        point, _ = background(explorer)
        mouse.left_click()
        time.sleep(delay + .1)
        assert mouse.pid(mouse.window_at(point)) == explorer and is_visible(windows, True)
        first = pair(explorer)
        hidden = observe(windows, False)
        if widgets:
            assert observe(widgets, not force), "Widget visibility did not respect saved opt-in"
        assert installed.icon_state() == mouse.HIDDEN_ICONS
        time.sleep(delay + .1)
        second = pair(explorer)
        shown = hidden and observe(windows, True)
        if widgets:
            assert observe(widgets, True)
            assert [probe.bounds(hwnd) for hwnd in widgets] == geometry
            assert send(editor, 0x0E, 0, 0) == len("原正文")
            if not force:
                settings = probe.show_panel(process, tray, 12, "设置中心")
                select_page(settings, GENERAL)
                checkbox = child(settings, 155)
                assert send(checkbox, 0xF0, 0, 0) == 0
                send(checkbox, 0xF1, 1, 0)
                assert probe.post(settings, 0x111, 1, 0)
                probe.wait_for(lambda: not probe.is_window(settings), "Settings did not save")
        after = capture(views) if shown else None
        pixels_restored = after == before
        if not force and shown:
            time.sleep(delay + .1)
            pair(explorer)
            assert observe(windows, False)
            if widgets:
                assert observe(widgets, False), "Saving the preference did not apply it to the running session"
                probe.close_panel(widgets[2])
                time.sleep(delay + .1)
                pair(explorer)
                assert observe(windows + widgets[:2], True)
                assert not probe.process_windows(process.pid, "#32770", "桌面月历")
        visibility_before_exit = [bool(probe.visible(hwnd)) for hwnd in windows]
        native_before_exit = installed.icon_state()
        assert native_before_exit == mouse.HIDDEN_ICONS
        if force:
            process.kill()
            assert process.wait(timeout=6) != 0
        else:
            assert probe.post(tray, 0x111, 2, 0) and process.wait(timeout=6) == 0
        assert probe.wait(guard, 6000) == 0
        status = w.DWORD()
        assert probe.exit_code(guard, c.byref(status)) and status.value == 0
        installed.icon_list_ready(mouse.VISIBLE_ICONS)
        assert not list(cache.glob("icon-recovery-*.bin"))
        return dict(host_pid=process.pid, guard_pid=guard_ids[0], guard_exit=status.value, mode="forced" if force else "normal",
                    actual_points=[first, second], desktop_native_before_exit=native_before_exit, widgets_verified=bool(widgets),
                    fence_dpis=[round(view.scale * 96) for view in views],
                    single_click_kept_fences=True, mouse_pair_hid=hidden, second_pair_showed=shown,
                    restored_pixels=pixels_restored, file_pixel_hashes_before=before, file_pixel_hashes_after=after,
                    fences_visible_before_exit=visibility_before_exit,
                    icon_state_after_exit=installed.icon_state(), recovery_record_removed=True)
    finally:
        for view in views:
            view.close()
        if process.poll() is None:
            process.kill()
            process.wait()
        if guard:
            probe.wait(guard, 6000)
            probe.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--widgets", action="store_true")
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Windows Sandbox guest required")
    assert args.app.is_file() and not args.app.with_name("portable.flag").exists()
    explorer = mouse.pid(installed.get_shell_window())
    root = Path.home() / "DeskKitBlankDoubleClickFixture"
    root.mkdir()
    desktop, second = root / "Desktop", root / "Mapped"
    installed.redirect_desktop(desktop)
    second.mkdir()
    files = (desktop / "原始桌面.txt", second / "原始映射.txt")
    for file in files:
        file.write_text("DeskKit double click acceptance", encoding="utf-8")
    original = [hashlib.sha256(file.read_bytes()).hexdigest() for file in files]
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
    assert not data.exists() and not cache.exists()
    seed(data, desktop, second)
    if args.widgets:
        subprocess.run([args.app.with_name("deskkit-cli.exe"), "--note", data, "add", "联动便签", "原正文"],
                       check=True, capture_output=True)
    previous_dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous_dpi
    try:
        rounds = [round_trip(args.app, cache, explorer, force, args.widgets) for force in (False, True)]
    finally:
        probe.probe["set_dpi"](previous_dpi)
    assert original == [hashlib.sha256(file.read_bytes()).hexdigest() for file in files]
    assert [sorted(file.name for file in folder.iterdir()) for folder in (desktop, second)] == [[file.name] for file in files]
    with args.output.open("x", encoding="utf-8") as evidence:
        print(json.dumps(dict(windows_build=sys.getwindowsversion().build, monitor_count=system_metric(80),
                              explorer_pid=explorer,
                              mouse_input="guest mouse_event", app_sha256=hashlib.sha256(args.app.read_bytes()).hexdigest(),
                              source_unchanged=True, rounds=rounds), ensure_ascii=False), file=evidence)
    if not all(row["mouse_pair_hid"] and row["second_pair_showed"] and row["restored_pixels"] for row in rounds):
        raise AssertionError("Guest mouse events did not complete visibility toggle and pixel recovery; see JSON")


if __name__ == "__main__":
    main()
