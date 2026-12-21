"""Measure an experimental external search session in a disposable Windows Sandbox."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import sys
import threading
import time

from calendar_window import api, child, is_window, owner, owned, process_windows, send, text

mounted = import_module("mounted-host-performance")
sandbox = import_module("installed-desktop-performance")
fixture = import_module("search-known-folders-residency")

VK_ALT, VK_X, VK_ESCAPE, VK_RETURN = 0x12, 0x58, 0x1B, 0x0D
key_event = api("keybd_event", None, w.BYTE, w.BYTE, w.DWORD, c.c_size_t)
mouse_event = api("mouse_event", None, w.DWORD, w.DWORD, w.DWORD, w.DWORD, c.c_size_t)
foreground = api("GetForegroundWindow", w.HWND)
move_cursor = api("SetCursorPos", w.BOOL, c.c_int, c.c_int)
hit = api("WindowFromPoint", w.HWND, w.POINT)
ancestor = api("GetAncestor", w.HWND, w.HWND, w.UINT)


def focus_probe():
    create = api("CreateWindowExW", w.HWND, w.DWORD, w.LPCWSTR, w.LPCWSTR, w.DWORD,
                 c.c_int, c.c_int, c.c_int, c.c_int, w.HWND, w.HMENU, w.HINSTANCE, w.LPVOID)
    show = api("ShowWindow", w.BOOL, w.HWND, c.c_int)
    destroy = api("DestroyWindow", w.BOOL, w.HWND)
    get_message = api("GetMessageW", c.c_int, c.POINTER(w.MSG), w.HWND, w.UINT, w.UINT)
    translate = api("TranslateMessage", w.BOOL, c.POINTER(w.MSG))
    dispatch = api("DispatchMessageW", c.c_ssize_t, c.POINTER(w.MSG))
    ready = threading.Event()
    windows = []

    def run():
        window = create(0, "STATIC", "Search focus probe", 0x00CF0000, 32, 48, 220, 110,
                        None, None, None, None)
        if window:
            show(window, 4)
        windows.append(window)
        ready.set()
        if not window:
            return
        message = w.MSG()
        while get_message(c.byref(message), window, 0, 0) > 0 and message.message != 0x10:
            translate(c.byref(message))
            dispatch(c.byref(message))
        destroy(window)

    thread = threading.Thread(target=run, daemon=True)
    thread.start()
    assert ready.wait(5) and windows[0], "Native focus probe could not create its window"
    return windows[0], thread


class Gui(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD)] + [
        (name, w.HWND) for name in ("active", "focus", "capture", "menu", "move", "caret")
    ] + [("rect", w.RECT)]


gui_info = api("GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(Gui))


def key(vk):
    key_event(vk, 0, 0, 0)
    key_event(vk, 0, 2, 0)


def hotkey():
    key_event(VK_ALT, 0, 0, 0)
    key(VK_X)
    key_event(VK_ALT, 0, 2, 0)


def actual_focus(window):
    info = Gui(size=c.sizeof(Gui))
    thread = owner(window, None)
    return foreground() == window and gui_info(thread, c.byref(info)) and info.focus == child(window, 202)


def process_tree(root):
    snapshot = mounted.snapshot(2, 0)
    if snapshot == w.HANDLE(-1).value:
        raise c.WinError(c.get_last_error())
    try:
        item = mounted.ProcessEntry(size=c.sizeof(mounted.ProcessEntry))
        entries = {}
        more = mounted.first(snapshot, c.byref(item))
        while more:
            entries[item.pid] = (item.parent, item.executable)
            more = mounted.next_proc(snapshot, c.byref(item))
        pids, found = {root}, {}
        while True:
            new = {pid for pid, (parent, _) in entries.items() if parent in pids} - pids
            if not new:
                return {root: entries[root][1], **found}
            pids.update(new)
            found.update((pid, entries[pid][1]) for pid in new)
    finally:
        mounted.close_handle(snapshot)


def total_working_set(root):
    processes = []
    for pid, name in process_tree(root).items():
        handle = mounted.open_process(0x00100410, False, pid)
        if not handle:
            if pid in process_tree(root):
                raise c.WinError(c.get_last_error())
            continue
        try:
            if mounted.wait(handle, 0) == 258:
                try:
                    measured = mounted.working_set(handle)
                except OSError:
                    if mounted.wait(handle, 0) == 258:
                        raise
                else:
                    processes.append(dict(pid=pid, name=name, bytes=measured))
        finally:
            mounted.close_handle(handle)
    return dict(total=sum(item["bytes"] for item in processes), processes=processes)


def search_window(root):
    for pid in process_tree(root):
        for hwnd in process_windows(pid, "#32770", "桌匣快捷搜索"):
            if mounted.visible(hwnd):
                return pid, hwnd
    return None


def open_and_query(process, term, kind, sample_peak=False):
    measurements, errors = [], []
    stopping = threading.Event()

    def poll():
        while not stopping.is_set():
            try:
                measurements.append(total_working_set(process.pid))
            except (KeyError, OSError) as error:
                errors.append(error)
                return
            stopping.wait(.02)

    worker = threading.Thread(target=poll)
    if sample_peak:
        worker.start()
    try:
        freq=c.c_longlong()
        c.windll.kernel32.QueryPerformanceCounter(c.byref(freq))
        began = time.perf_counter()
        hotkey()
        pid, window = mounted.wait_for(lambda: search_window(process.pid), "Real Alt+X did not open search", 8)
        visible=(time.perf_counter()-began)*1000
        mounted.wait_for(lambda: actual_focus(window), "Search never owned foreground and edit focus", 5)
        focused=(time.perf_counter()-began)*1000
        fixture.lookup(window, term, "", kind)
        ready_ms = (time.perf_counter() - began) * 1000
        with Path("C:/results/timing.jsonl").open("a", encoding="utf8") as log:
            print(json.dumps(dict(qpc=freq.value,host=process.pid,pid=pid,visible=visible,focus=focused,result=ready_ms)),file=log)
        return pid, window, ready_ms, measurements, errors
    finally:
        if sample_peak:
            stopping.set()
            worker.join(3)


def finished(process, window):
    return not is_window(window) and set(process_tree(process.pid)) == {process.pid, *mounted.guard_ids(process.pid)}


def guest_measure(app, cache, variant, focus_window):
    original = {"preference_hidden": False, "list_visible": True}
    hidden = {"preference_hidden": True, "list_visible": False}
    sandbox.icon_list_ready(original)
    with subprocess.Popen([app], cwd=app.parent,
                          env=dict(os.environ, DESKKIT_DEDICATED_INPUT=str(int(variant == "dedicated")), DESKKIT_DIAGNOSTIC_SEARCH_PROCESS="1" if variant != "in-process" else "0")) as host:
        guard = None
        try:
            fence = owned(host, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
            tray = owned(host, "DeskKit.Tray")
            note = owned(host, "DeskKit.Note", "测量启动便签", descendants=True)
            sandbox.icon_list_ready(hidden)
            guards = mounted.guard_ids(host.pid)
            assert len(guards) == 1 and len(list(cache.glob("icon-recovery-*.bin"))) == 1
            guard = mounted.open_process(0x00100410, False, guards[0])
            assert guard
            mounted.close_panel(note)
            for command, caption in ((7, "待办"), (10, "桌面月历")):
                mounted.close_panel(mounted.show_panel(host, tray, command, caption))
                time.sleep(1.35)
            before = total_working_set(host.pid)

            pid, window, ready_ms, samples, errors = open_and_query(host, "测量启动便签", "便签 · ", True)
            assert not errors, errors
            assert (pid != host.pid) == (variant != "in-process")
            ready = total_working_set(host.pid)
            if variant != "in-process":
                assert any(item["pid"] == pid for item in ready["processes"])
            peak = max([ready, *samples], key=lambda sample: sample["total"])
            fixture.lookup(window, "DeskKitUniqueDefaultFile", ".txt")
            fixture.lookup(window, "DeskKitUniqueUserApp", "", "应用 · ")
            fixture.lookup(window, "DeskKitUniqueRecent", ".txt", "最近 · ")
            time.sleep(2.5)
            searching_idle = total_working_set(host.pid)

            left, top, _, _ = mounted.bounds(focus_window)
            point = w.POINT(left + 95, top + 18)
            assert ancestor(hit(point), 2) == focus_window
            stopped = time.perf_counter()
            assert move_cursor(point.x, point.y)
            mouse_event(2, 0, 0, 0, 0)
            mouse_event(4, 0, 0, 0, 0)
            mounted.wait_for(lambda: foreground() == focus_window, "Focus probe did not activate", 5)
            try:
                mounted.wait_for(lambda: finished(host, window), "Real focus loss did not release search", 2)
                defocus_ms = round((time.perf_counter() - stopped) * 1000, 2)
            except AssertionError:
                print(f"Focus loss did not release: window={bool(is_window(window))}; "
                      f"tree={process_tree(host.pid)}", file=sys.stderr, flush=True)
                if is_window(window):
                    mounted.close_panel(window)
                mounted.wait_for(lambda: finished(host, window), "Explicit close did not release search", 5)
                defocus_ms = None
            time.sleep(max(0, 2.5 - (time.perf_counter() - stopped)))
            after_defocus = total_working_set(host.pid)

            _, window, _, _, _ = open_and_query(host, "测量启动便签", "便签 · ")
            key(VK_RETURN)
            note = owned(host, "DeskKit.Note", "测量启动便签", descendants=True)
            assert text(note) == "测量启动便签"
            mounted.wait_for(lambda: finished(host, window), "Note action left a search process")

            _, window, _, _, _ = open_and_query(host, "测量列表待办", "待办 · ")
            key(VK_RETURN)
            todo = owned(host, "#32770", "待办", descendants=True)
            mounted.wait_for(lambda: send(child(todo, 104), 0x188, 0, 0) >= 0,
                             "Todo result did not select an item")
            mounted.wait_for(lambda: finished(host, window), "Todo action left a search process")

            _, window, _, _, _ = open_and_query(host, "测量启动便签", "便签 · ")
            key(VK_ESCAPE)
            mounted.wait_for(lambda: finished(host, window), "Escape did not release search")
            calendar = mounted.show_panel(host, tray, 10, "桌面月历")
            mounted.place_visible(fence, [note, todo, calendar])
            settings = mounted.show_panel(host, tray, 12, "设置中心")
            mounted.close_panel(settings)
            time.sleep(3)
            assert all(mounted.visible(hwnd) for hwnd in (fence, note, todo, calendar))
            four = total_working_set(host.pid)
            assert len(four["processes"]) == 2
            for panel in (calendar, todo, note):
                mounted.close_panel(panel)
            time.sleep(3)
            final = total_working_set(host.pid)
            assert len(final["processes"]) == 2
            assert mounted.post(tray, 0x111, 2, 0) and host.wait(timeout=5) == 0
            assert mounted.wait(guard, 6000) == 0
            result = w.DWORD()
            assert mounted.exit_code(guard, c.byref(result)) and result.value == 0
            sandbox.icon_list_ready(original)
            assert not list(cache.glob("icon-recovery-*.bin"))
            return dict(before=before, ready=ready, observed_peak=peak, searching_idle=searching_idle,
                        after_defocus=after_defocus, four=four, final=final, search_ready_ms=round(ready_ms, 2),
                        defocus_exit_ms=defocus_ms, peak_samples=len(samples), icons_restored=True)
        finally:
            if host.poll() is None:
                host.kill()
                host.wait()
            if guard:
                mounted.wait(guard, 6000)
                mounted.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("app", "cli", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--pairs", type=int, default=2)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Physical input and Known Folder redirection require an isolated Windows Sandbox guest")
    assert args.pairs >= 1 and not args.output.exists()
    prior = mounted.probe["set_dpi"](w.HANDLE(-4))
    assert prior
    focus_window, focus_thread = focus_probe()
    try:
        root, desktop, *_ = fixture.guest_paths(sandbox)
        data = Path(os.environ["APPDATA"]) / "DeskKit"
        cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
        for trial, variants in fixture.pairs(args.pairs):
            for variant in (("in-process","process","dedicated") if trial % 2 else ("dedicated","process","in-process")):
                print(f"Measuring {trial} {variant}", file=sys.stderr, flush=True)
                sandbox.seed(args.cli, data, desktop)
                (data / "settings.json").write_text('{"search":{"prefer_everything":false}}', encoding="utf-8")
                result = guest_measure(args.app, cache, variant, focus_window)
                row = dict(trial=trial, variant=variant, build=sys.getwindowsversion().build, **result)
                with args.output.open("a", encoding="utf-8") as stream:
                    print(json.dumps(row, ensure_ascii=False), file=stream, flush=True)
                print(json.dumps(row, ensure_ascii=False), flush=True)
                for name, path in (("data", data), ("cache", cache)):
                    path.rename(root / f"{trial}-{variant}-{name}")
    finally:
        mounted.post(focus_window, 0x10, 0, 0)
        focus_thread.join(3)
        mounted.probe["set_dpi"](prior)


if __name__ == "__main__":
    main()
