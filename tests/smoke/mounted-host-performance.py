"""Measure a mounted Native AOT host and its real watchdog in temporary portable profiles."""
import argparse
from contextlib import contextmanager
import ctypes as c
from ctypes import wintypes as w
from datetime import datetime, timedelta
import json
from pathlib import Path
import runpy
import shutil
import subprocess
import tempfile
import time
import winreg

from calendar_window import api, child, is_window, owned, process_windows, publish, root, send

probe = runpy.run_path(str(Path(__file__).with_name("fence-refresh.py")))
Preview, ticks, milliseconds = (probe[key] for key in ("Preview", "ticks", "milliseconds"))
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
parent_window = api("GetParent", w.HWND, w.HWND)
to_client = api("ScreenToClient", w.BOOL, w.HWND, c.POINTER(w.POINT))
system_info = api("SystemParametersInfoW", w.BOOL, w.UINT, w.UINT, c.c_void_p, w.UINT)
respond = api("SendMessageTimeoutW", c.c_ssize_t, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t,
              w.UINT, w.UINT, c.POINTER(c.c_size_t))
kernel = c.WinDLL("kernel32", use_last_error=True)
psapi = c.WinDLL("psapi", use_last_error=True)


class ProcessEntry(c.Structure):
    _fields_ = [("size", w.DWORD), ("usage", w.DWORD), ("pid", w.DWORD), ("heap", c.c_size_t),
                ("module", w.DWORD), ("threads", w.DWORD), ("parent", w.DWORD), ("priority", w.LONG),
                ("flags", w.DWORD), ("executable", w.WCHAR * 260)]


class Counters(c.Structure):
    _fields_ = [("size", w.DWORD), ("faults", w.DWORD)] + [
        (name, c.c_size_t) for name in ("peak", "working", "peak_paged", "paged", "peak_nonpaged",
                                       "nonpaged", "pagefile", "peak_pagefile")]


native = probe["native"]
snapshot = native(kernel, "CreateToolhelp32Snapshot", w.HANDLE, w.DWORD, w.DWORD)
first = native(kernel, "Process32FirstW", w.BOOL, w.HANDLE, c.POINTER(ProcessEntry))
next_proc = native(kernel, "Process32NextW", w.BOOL, w.HANDLE, c.POINTER(ProcessEntry))
open_process = native(kernel, "OpenProcess", w.HANDLE, w.DWORD, w.BOOL, w.DWORD)
close_handle = native(kernel, "CloseHandle", w.BOOL, w.HANDLE)
wait = native(kernel, "WaitForSingleObject", w.DWORD, w.HANDLE, w.DWORD)
exit_code = native(kernel, "GetExitCodeProcess", w.BOOL, w.HANDLE, c.POINTER(w.DWORD))
sample_memory = native(psapi, "GetProcessMemoryInfo", w.BOOL, w.HANDLE, c.POINTER(Counters), w.DWORD)


def wait_for(check, failure, seconds=5):
    deadline = time.monotonic() + seconds
    while time.monotonic() < deadline:
        if result := check():
            return result
        time.sleep(.005)
    raise AssertionError(failure)


def child_ids(parent, executable):
    handle = snapshot(2, 0)  # TH32CS_SNAPPROCESS
    if handle == w.HANDLE(-1).value:
        raise c.WinError(c.get_last_error())
    try:
        entry = ProcessEntry(size=c.sizeof(ProcessEntry))
        pids = []
        exists = first(handle, c.byref(entry))
        while exists:
            if entry.parent == parent and entry.executable.casefold() == executable:
                pids.append(entry.pid)
            exists = next_proc(handle, c.byref(entry))
        return pids
    finally:
        close_handle(handle)


def guard_ids(parent):
    return child_ids(parent, "deskkit.guard.exe")


def working_set(handle):
    counters = Counters(size=c.sizeof(Counters))
    if not sample_memory(handle, c.byref(counters), counters.size):
        raise c.WinError(c.get_last_error())
    return counters.working


def memory(process, guard):
    assert process.poll() is None and wait(guard, 0) == 258, "Owner or guard stopped before sampling"
    owner_bytes = working_set(int(process._handle))
    guard_bytes = working_set(guard)
    assert guard_bytes > 0 and wait(guard, 0) == 258
    return dict(host=owner_bytes, guard=guard_bytes, total=owner_bytes + guard_bytes)


def desktop_icon_preference():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced") as key:
            return winreg.QueryValueEx(key, "HideIcons")[0]
    except FileNotFoundError:
        return None


@contextmanager
def fixture(app, cli, sync_watcher=False):
    temporary = tempfile.TemporaryDirectory(prefix="DeskKit-m5-mounted-")
    try:
        home = Path(temporary.name)
        for source in (app, app.with_name("DeskKit.Guard.exe"), *app.parent.glob("*.dll")):
            shutil.copyfile(source, home / source.name)
        (home / "portable.flag").touch()
        data = home / "data"
        files = data / "files"
        files.mkdir(parents=True)
        for number in range(12):
            (files / f"z{number:02d}.txt").write_text("Isolated file fixture", encoding="utf-8")
        fence = dict(id="files", title="性能映射格", rect=dict(x=570, y=118, width=320, height=410),
                     tabs=[dict(tab_id="root", target_path=str(files), is_mapped_folder=True)])
        layout = dict(version=2, theme=dict(mode="light", global_opacity=1),
                      displays=[dict(device_id="measure", resolution=dict(width=1920, height=1080), fences=[fence])])
        (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
        settings = {"search": {"index_roots": [str(files)], "prefer_everything": False}}
        if sync_watcher:
            share = home / "sync-folder"
            (share / "DeskKit-Widgets").mkdir(parents=True)
            settings["widgets"] = {"sync_directory": str(share)}
        (data / "settings.json").write_text(json.dumps(settings), encoding="utf-8")
        for command in (
            ("--note", data, "add", "测量启动便签", "恢复与搜索测量"),
            ("--todo", data, "add", "default", "测量列表待办"),
        ):
            subprocess.run([cli, *command], check=True, capture_output=True)
        start = int((datetime.now() + timedelta(days=1)).timestamp())
        subprocess.run([cli, "--event", data, "add", "测量月历日程", str(start), str(start + 3600)],
                       check=True, capture_output=True)
        yield home, files
    finally:
        for attempt in range(30):
            try:
                temporary.cleanup()
                break
            except PermissionError:
                if attempt == 29:
                    raise
                time.sleep(.1)


def close_panel(hwnd):
    assert post(hwnd, 0x10, 0, 0)
    wait_for(lambda: not is_window(hwnd), "Panel did not close")


def show_search_results(hwnd):
    search = child(hwnd, 202)
    value = c.create_unicode_buffer("测量")
    assert send(search, 0xC, 0, c.addressof(value))
    wait_for(lambda: send(child(hwnd, 205), 0x18B, 0, 0) > 0, "Search fixture query returned no results")


def show_panel(process, tray, command, name, kind="#32770"):
    assert post(tray, 0x111, command, 0)
    panel = owned(process, kind, name, descendants=True)
    wait_for(lambda: visible(panel), f"{name} was not visible")
    return panel


def bounds(hwnd):
    rect = w.RECT()
    assert probe["window_rect"](hwnd, c.byref(rect))
    return rect.left, rect.top, rect.right, rect.bottom


def overlaps(left, right):
    return left[0] < right[2] and right[0] < left[2] and left[1] < right[3] and right[1] < left[3]


def place_visible(fence, panels):
    area = w.RECT()
    assert system_info(0x30, 0, c.byref(area), 0)  # SPI_GETWORKAREA
    placed = [bounds(fence)]

    def height(panel):
        _, top, _, bottom = bounds(panel)
        return bottom - top

    for panel in sorted(panels, key=height, reverse=True):
        left, top, right, bottom = bounds(panel)
        width, height = right - left, bottom - top
        xs = sorted({area.left + 8, *(item[2] + 8 for item in placed)})
        ys = sorted({area.top + 8, *(item[3] + 8 for item in placed)})
        target = next(((x, y, x + width, y + height) for y in ys for x in xs
                       if x + width <= area.right and y + height <= area.bottom and
                       all(not overlaps((x, y, x + width, y + height), item) for item in placed)), None)
        assert target, "The work area is too small to display the required windows without overlap"
        origin = w.POINT(target[0], target[1])
        if parent := parent_window(panel):
            assert to_client(parent, c.byref(origin))
        assert probe["set_position"](panel, 0, origin.x, origin.y, 0, 0, 0x15)
        existing = bounds(panel)
        assert all(not overlaps(existing, item) for item in placed), (existing, placed)
        placed.append(existing)


def visible_widgets(process, guard, tray, fence, settle, on_phase=None, restored_note=None):
    note = restored_note
    if note is None:
        note = show_panel(process, tray, 9, "便签", "DeskKit.Note")
        editor = child(note, 302)
        value = c.create_unicode_buffer("测量组合中的可见便签")
        send(editor, 0xC2, 1, c.addressof(value))
        assert send(editor, 0xE, 0, 0) == len(value.value)
    if on_phase:
        on_phase("note_open")
    todo = show_panel(process, tray, 7, "待办")
    wait_for(lambda: send(child(todo, 104), 0x18B, 0, 0) > 0, "The visible todo pane was empty")
    if on_phase:
        on_phase("todo_open")
    calendar = show_panel(process, tray, 10, "桌面月历")
    upcoming = child(calendar, 8)
    calendar_result = c.c_size_t()
    assert upcoming and respond(calendar, 0x111, 8, upcoming, 2, 2000, c.byref(calendar_result)), "Calendar upcoming control did not respond"
    wait_for(lambda: send(child(calendar, 10), 0x18B, 0, 0) > 0, "The visible calendar preview was empty")
    panels = [note, todo, calendar]
    place_visible(fence, panels)
    if on_phase:
        on_phase("calendar_open")
    search = show_panel(process, tray, 11, "DeskKit 快捷搜索")
    show_search_results(search)
    if on_phase:
        on_phase("search_open")
    close_panel(search)
    if on_phase:
        on_phase("search_closed")
    settings = show_panel(process, tray, 12, "设置中心")
    if on_phase:
        on_phase("settings_open")
    close_panel(settings)
    if on_phase:
        on_phase("settings_closed")
    time.sleep(settle)
    assert all(visible(hwnd) for hwnd in [fence, *panels])
    assert all(not overlaps(bounds(hwnd), bounds(peer)) for i, hwnd in enumerate([fence, *panels])
               for peer in [fence, *panels][i + 1:])
    return memory(process, guard)


def refresh_latency(view, files):
    path = files / "sample.txt"
    previous = view.capture()
    assert previous[0] and len(set(previous[0])) > 1
    results = []
    for delay in (1.3, .12):
        time.sleep(delay)
        start = ticks()
        path.write_text("A real directory change", encoding="utf-8")
        added = view.submitted(start, 13)
        pixel_added = view.changed(previous, lambda current, base: current[0] != base[0])
        time.sleep(delay)
        start_delete = ticks()
        path.unlink()
        deleted = view.submitted(start_delete, 12)
        pixel_deleted = view.changed(previous, lambda current, base: current[0] == base[0])
        results.append(dict(delay=delay, add_ms=round(milliseconds(start, added), 2),
                            add_pixel_upper_ms=round(milliseconds(start, pixel_added), 2),
                            delete_ms=round(milliseconds(start_delete, deleted), 2),
                            delete_pixel_upper_ms=round(milliseconds(start_delete, pixel_deleted), 2)))
    # Same-extension files can have identical icons. Calibrate against a distinct
    # directory and require its actual Shell pixels, including after a cold worker start.
    folder = files / "a-folder"
    start = ticks()
    folder.mkdir()
    view.submitted(start, 13, 13)
    reference = view.capture()
    assert all(new != old for new, old in zip(reference, previous))
    folder.rmdir()
    view.changed(previous, lambda pixels, expected: pixels == expected)
    for delay in (1.3, .12):
        time.sleep(delay)
        start = ticks()
        folder.mkdir()
        name_seen = None
        def complete_frame():
            nonlocal name_seen
            pixels = view.capture()
            observed = ticks()
            if name_seen is None and pixels[0] == reference[0]:
                name_seen = observed
            return observed if pixels == reference else None
        submitted = view.submitted(start, 13, 13)
        complete = wait_for(complete_frame, "The mounted directory icon did not match its Shell pixels")
        time.sleep(delay)
        removed = ticks()
        folder.rmdir()
        deleted = view.submitted(removed, 12, 12)
        restored = view.changed(previous, lambda current, expected: current == expected)
        results.append(dict(item="folder", delay=delay, add_ms=round(milliseconds(start, submitted), 2),
                            add_pixel_upper_ms=round(milliseconds(start, name_seen), 2),
                            icon_pixel_upper_ms=round(milliseconds(start, complete), 2),
                            delete_ms=round(milliseconds(removed, deleted), 2),
                            delete_pixel_upper_ms=round(milliseconds(removed, restored), 2)))
    return results


def measure(home, files, cli, settle, terminate, sync_watcher=False):
    sync_lock = home / "data" / ".widget-sync.lock"
    if sync_watcher:
        assert not sync_lock.exists(), "Sync lock already existed before launch"
    original_icon_preference = desktop_icon_preference()
    start = ticks()
    with subprocess.Popen([home / "DeskKit.exe", "--measure-mounted-host"], cwd=home,
                          stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
        view = guard = None
        try:
            hwnd = owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
            wait_for(lambda: visible(hwnd), "First mapped fence was not visible")
            visible_at = ticks()
            view = Preview(process, hwnd)
            frame = view.submitted(start, 12)
            mounted_tick = wait_for(lambda: view.mounted_tick, "Normal host initialization did not finish")
            tray = owned(process, "DeskKit.Tray")
            note = owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
            wait_for(lambda: visible(note), "Restored note was not visible")
            result = c.c_size_t()
            assert respond(tray, 0, 0, 0, 2, 2000, c.byref(result)), "Tray did not respond"
            ready = ticks()
            info = json.loads(subprocess.check_output([cli, "--ping-host"], encoding="utf-8", timeout=5))
            assert info["isWindow"] and info["bottomLayer"], info
            pids = guard_ids(process.pid)
            assert len(pids) == 1, pids
            guard = open_process(0x00100410, False, pids[0])
            if not guard:
                raise c.WinError(c.get_last_error())
            assert not list((home / "cache").glob("icon-recovery-*.bin"))
            assert desktop_icon_preference() == original_icon_preference

            if sync_watcher:
                wait_for(sync_lock.exists, "Initial widget sync observation did not run")
            time.sleep(settle)
            first_idle = memory(process, guard)
            close_panel(note)
            panels = []
            for command, name, kind in ((9, "便签", "DeskKit.Note"), (7, "待办", "#32770"),
                                        (10, "桌面月历", "#32770"), (11, "DeskKit 快捷搜索", "#32770"),
                                        (12, "设置中心", "#32770")):
                panel = show_panel(process, tray, command, name, kind)
                if command == 11:
                    show_search_results(panel)
                opened = memory(process, guard)
                close_panel(panel)
                time.sleep(1.35)
                panels.append(dict(panel=name, open=opened, closed=memory(process, guard)))
            time.sleep(settle)
            final_idle = [memory(process, guard)]
            for _ in range(2):
                time.sleep(.35)
                final_idle.append(memory(process, guard))
            assert not process_windows(process.pid, "DeskKit.Note"), "Note windows remained after closing"
            assert guard_ids(process.pid) == pids
            latency = refresh_latency(view, files)
            after_refresh = memory(process, guard)
            time.sleep(settle)
            settled_refresh = memory(process, guard)
            combined_visible = visible_widgets(process, guard, tray, hwnd, settle)

            if terminate:
                process.kill()
                assert process.wait(timeout=5) != 0
            else:
                assert post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            assert wait(guard, 6000) == 0, "Native watchdog remained after the host exited"
            status = w.DWORD()
            assert exit_code(guard, c.byref(status)) and status.value == 0
            assert not list((home / "cache").glob("icon-recovery-*.bin"))
            assert desktop_icon_preference() == original_icon_preference
            return dict(frame_ms=round(milliseconds(start, frame), 2),
                        visible_observed_ms=round(milliseconds(start, visible_at), 2),
                        mounted_ms=round(milliseconds(start, mounted_tick), 2),
                        usable_observed_ms=round(milliseconds(start, ready), 2),
                        parent=info["parentClass"], guard_pid=pids[0], first_idle=first_idle,
                        panels=panels, final_idle=final_idle, latency=latency, after_refresh=after_refresh,
                        settled_refresh=settled_refresh, combined_visible=combined_visible,
                        exit="forced" if terminate else "normal")
        finally:
            if view is not None:
                view.close()
            if process.poll() is None:
                process.kill()
                process.wait()
            if guard:
                wait(guard, 6000)
                close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, default=root / "DeskKit.App" / publish / "DeskKit.exe")
    parser.add_argument("--cli", type=Path, default=root / "DeskKit.Cli" / publish / "deskkit-cli.exe")
    parser.add_argument("--rounds", type=int, default=3)
    parser.add_argument("--settle", type=float, default=5)
    parser.add_argument("--check-thresholds", action="store_true")
    parser.add_argument("--sync-watcher", action="store_true", help="Enable isolated widget folder sync during measurement")
    args = parser.parse_args()
    assert args.rounds > 0 and args.settle >= 3
    prior_dpi = probe["set_dpi"](w.HANDLE(-4))
    assert prior_dpi
    try:
        measurements = []
        for trial in range(1, args.rounds + 1):
            with fixture(args.app, args.cli, args.sync_watcher) as (home, files):
                report = measure(home, files, args.cli, args.settle, terminate=trial == args.rounds,
                                 sync_watcher=args.sync_watcher)
                if args.sync_watcher:
                    report["sync_observed"] = True
                report["trial"] = trial
                print(json.dumps(report, ensure_ascii=False), flush=True)
                measurements.append(report)
        over = dict(startup=[r["trial"] for r in measurements if r["usable_observed_ms"] >= 500],
                    memory=[r["trial"] for r in measurements if max(
                        [r["first_idle"]["total"], r["settled_refresh"]["total"], r["combined_visible"]["total"]] +
                        [s["total"] for s in r["final_idle"]]) > 25_000_000],
                    refresh=[r["trial"] for r in measurements if any(
                        max(s["add_ms"], s["delete_ms"], s["add_pixel_upper_ms"], s["delete_pixel_upper_ms"], s.get("icon_pixel_upper_ms", 0)) > 200
                        for s in r["latency"])])
        print(json.dumps({"over_threshold": over}), flush=True)
        if args.check_thresholds:
            assert not any(over.values()), "One or more measurements exceeded the performance target"
    finally:
        probe["set_dpi"](prior_dpi)


if __name__ == "__main__":
    main()
