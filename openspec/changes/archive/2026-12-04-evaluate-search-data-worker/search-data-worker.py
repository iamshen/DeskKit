"""Compare the host FTS index with a CLI worker while keeping the native search panel."""

import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time

from calendar_window import child, is_window, owned, send, text
from working_set_pages import pages

installed = import_module("installed-desktop-performance")
mounted = installed.probe
search = import_module("search-process-residency-sandbox")
fixture = import_module("search-known-folders-residency")


def snapshot(process):
    return {**search.total_working_set(process.pid), "host_pages": pages(int(process._handle), detailed=True)}


def observe(process, candidate):
    tree = search.process_tree(process.pid)
    workers = [pid for pid, name in tree.items() if name.casefold() == "deskkit-cli.exe"]
    assert len(workers) == int(candidate), tree
    return workers


def search_window(process, tray, real):
    start = time.perf_counter_ns()
    if real:
        search.hotkey()
    else:
        send(tray, 0x111, 11, 0)
    window = owned(process, "#32770", "桌匣快捷搜索")
    if real:
        mounted.wait_for(lambda: search.actual_focus(window), "The native search input never acquired focus", 5)
    return window, start


def record_query(window, term, kind, begin=None):
    began = time.perf_counter_ns() if begin is None else begin
    fixture.lookup(window, term, "", kind)
    return (time.perf_counter_ns() - began) / 1e6


def close_search(process, window, real):
    start = time.perf_counter_ns()
    if real:
        search.key(search.VK_ESCAPE)
    else:
        send(window, 0x10, 0, 0)
    mounted.wait_for(lambda: not is_window(window), "Search remained open")
    mounted.wait_for(lambda: not observe_if_running(process), "The CLI search process survived closing")
    return (time.perf_counter_ns() - start) / 1e6


def observe_if_running(process):
    return any(name.casefold() == "deskkit-cli.exe" for name in search.process_tree(process.pid).values())


def measure(app, candidate, data, cache=None, real=False):
    env = dict(os.environ, DESKKIT_DIAGNOSTIC_SEARCH_WORKER=str(int(candidate)))
    command = [app] if real else [app, "--preview-quick-search", data]
    original = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    if real:
        installed.icon_list_ready(original)
    with subprocess.Popen(command, cwd=app.parent, env=env) as process:
        guard = None
        try:
            tray = owned(process, "DeskKit.Tray")
            if real:
                installed.icon_list_ready(hidden)
                guard_pid, = mounted.wait_for(lambda: mounted.guard_ids(process.pid), "Missing recovery guard")
                guard = mounted.open_process(0x00100410, False, guard_pid)
                assert guard and len(list(cache.glob("icon-recovery-*.bin"))) == 1
                fence = owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
                note = owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
                todo = mounted.show_panel(process, tray, 7, "待办")
                calendar = mounted.show_panel(process, tray, 10, "桌面月历")
                mounted.send(calendar, 0x111, 8, child(calendar, 8))
                assert send(child(calendar, 10), 0x18B, 0, 0) > 0
                mounted.place_visible(fence, [note, todo, calendar])
            time.sleep(2.5)
            before = snapshot(process)

            window, start = search_window(process, tray, real)
            ready_ms = record_query(window, "测量启动便签", "便签 · ", start)
            first_worker = observe(process, candidate)
            ready = snapshot(process)
            warm = [record_query(window, "测量列表待办", "待办 · "),
                    record_query(window, "测量启动便签", "便签 · ")]
            if real:
                fixture.lookup(window, "DeskKitUniqueDefaultFile", ".txt")
                fixture.lookup(window, "DeskKitUniqueUserApp", "", "应用 · ")
                fixture.lookup(window, "DeskKitUniqueRecent", ".txt", "最近 · ")
            assert observe(process, candidate) == first_worker
            time.sleep(1.5)
            searching = snapshot(process)
            stopped_ms = close_search(process, window, real)
            time.sleep(2.5)
            after = snapshot(process)
            expected = 2 if real else 1
            assert len(after["processes"]) == expected

            window, start = search_window(process, tray, real)
            reopened_ms = record_query(window, "测量启动便签", "便签 · ", start)
            second_worker = observe(process, candidate)
            if candidate:
                assert second_worker != first_worker
            if real:
                search.key(search.VK_RETURN)
                mounted.wait_for(lambda: not is_window(window) and not observe_if_running(process),
                                 "Accepting a note did not release the search panel and worker")
                assert text(note) == "测量启动便签"
                settings = mounted.show_panel(process, tray, 12, "设置中心")
                mounted.close_panel(settings)
            else:
                close_search(process, window, real)
            time.sleep(5 if real else 1.5)
            four = snapshot(process)
            assert len(four["processes"]) == expected
            if real:
                assert all(mounted.visible(hwnd) for hwnd in (fence, note, todo, calendar))
            assert mounted.post(tray, 0x111, 2, 0) and process.wait(5) == 0
            if real:
                result = w.DWORD()
                assert mounted.wait(guard, 6000) == 0 and mounted.exit_code(guard, c.byref(result)) and result.value == 0
                installed.icon_list_ready(original)
                assert not list(cache.glob("icon-recovery-*.bin"))
            return dict(before=before, ready=ready, searching=searching, closed=after, final=four,
                        first_ms=ready_ms, warm_ms=warm, reopen_ms=reopened_ms, close_ms=stopped_ms,
                        native_host_window=True, worker_stopped=True, icons_restored=real)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
            if guard:
                mounted.wait(guard, 6000)
                mounted.close_handle(guard)


def seed_preview(cli, data):
    data.mkdir()
    (data / "settings.json").write_text('{"search":{"index_roots":[],"prefer_everything":false}}', encoding="utf8")
    for args in (("--note", data, "add", "测量启动便签", "隔离临时搜索内容"),
                 ("--todo", data, "add", "default", "测量列表待办")):
        subprocess.run([cli, *args], check=True, capture_output=True, timeout=5)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("app", "cli", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--installed", action="store_true")
    parser.add_argument("--pairs", type=int, default=2)
    options = parser.parse_args()
    real = options.installed
    if real and os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Physical hotkeys and desktop redirection are confined to the Windows Sandbox guest")
    app, cli = options.app.resolve(), options.cli.resolve()
    assert cli == app.parent / "deskkit-cli.exe"
    assert options.pairs >= 1
    old_dpi = mounted.probe["set_dpi"](w.HANDLE(-4))
    assert old_dpi
    try:
        with (
            tempfile.TemporaryDirectory(prefix="DeskKit-search-data-fixture-") as sandbox,
            options.output.open("x", encoding="utf8") as output,
        ):
            if real:
                root, desktop, *_ = fixture.guest_paths(installed)
                data = Path(os.environ["APPDATA"]) / "DeskKit"
                cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
            for pair, variants in fixture.pairs(options.pairs):
                for mode in variants:
                    if real:
                        installed.seed(cli, data, desktop)
                        (data / "settings.json").write_text('{"search":{"prefer_everything":false}}', encoding="utf8")
                        row = measure(app, mode == "candidate", data, cache, real=True)
                        for name, path in (("data", data), ("cache", cache)):
                            path.rename(root / f"{pair}-{mode}-{name}")
                    else:
                        isolated = Path(sandbox, f"{pair}-{mode}")
                        seed_preview(cli, isolated)
                        row = measure(app, mode == "candidate", isolated)
                    print(json.dumps(dict(pair=pair, variant=mode, installed=real,
                                         build=sys.getwindowsversion().build, **row), ensure_ascii=False),
                          file=output, flush=True)
                    print(pair, mode, row["first_ms"], row["warm_ms"], row["reopen_ms"],
                          row["final"]["total"], flush=True)
    finally:
        mounted.probe["set_dpi"](old_dpi)


if __name__ == "__main__":
    main()
