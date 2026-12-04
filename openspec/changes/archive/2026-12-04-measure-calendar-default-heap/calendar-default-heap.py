"""Compare default-heap optimization with no operation in an instrumented calendar preview."""

import argparse
from contextlib import nullcontext
from datetime import date, datetime, time as civil_time, timedelta
from importlib import import_module
import json
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import time

import ctypes as c
from ctypes import wintypes as w

from calendar_window import child, owned, owner, send, text
from working_set_pages import PAGE_SIZE, Region, query_region

attribution = import_module("widget-private-page-attribution")
accessibility = import_module("calendar-redraw-accessibility")
installed = import_module("installed-desktop-performance")
ENTRY = struct.Struct("<QQQQ")


def probe(app, cli, arm, group, walk, verify_names, real=None):
    fixture = nullcontext(real[0]) if real else tempfile.TemporaryDirectory(prefix="DeskKit-calendar-default-heap-")
    with fixture as data:
        directory = Path(data)
        if not real:
            event = int(datetime.combine(date.today() + timedelta(days=1), civil_time(12)).timestamp())
            subprocess.run([cli, "--event", data, "add", "近期堆测量夹具", str(event), str(event + 3600)],
                           check=True, stdout=subprocess.DEVNULL, timeout=10)
        log_path = directory / "calendar-heap.bin"
        args = [app] if real else [app, "--preview-calendar", data]
        environment = dict(os.environ, DESKKIT_CALENDAR_HEAP_PROBE="1")
        baseline_icons = dict(preference_hidden=False, list_visible=True)
        mounted_icons = dict(preference_hidden=True, list_visible=False)
        with subprocess.Popen(args, env=environment, cwd=app.parent if real else directory) as process:
            guard = None
            try:
                handle = int(process._handle)
                tray = owned(process, "DeskKit.Tray")
                row = dict(arm=arm, group=group, walk=walk, installed=bool(real), stages={})
                host = installed.probe
                if real:
                    fence = owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
                    note = owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
                    installed.icon_list_ready(mounted_icons)
                    pids = host.guard_ids(process.pid)
                    assert len(pids) == 1, pids
                    guard = host.open_process(0x00100410, False, pids[0])
                    assert guard
                    status = json.loads(subprocess.check_output([cli, "--ping-host"], encoding="utf-8", timeout=5))
                    assert status["isWindow"] and status["bottomLayer"], status
                    row["parent_class"] = status["parentClass"]
                    todo = host.show_panel(process, tray, 7, "待办")
                    assert send(child(todo, 104), 0x18B, 0, 0) > 0
                offset = 0
                known = set()

                def snapshot(name):
                    nonlocal offset
                    working = host.memory(process, guard) if real else None
                    sample = attribution.resident(handle)
                    count = send(tray, 0x80AF, 3 if walk else 4, 0)
                    assert 3 <= count <= 32768, count
                    with log_path.open("rb") as stream:
                        stream.seek(offset)
                        records = list(ENTRY.iter_unpack(stream.read(count * ENTRY.size)))
                    offset += count * ENTRY.size
                    assert len(records) == count
                    heap, allocated, committed, reserved = records[0]
                    mode, mode_error, summary_error, user = records[1]
                    count_echo, walk_error, gdi, _ = records[2]
                    assert count == count_echo and mode_error == summary_error == 0, records[:3]
                    assert walk_error == (259 if walk else 0), walk_error
                    bases = set()
                    busy, busy_bytes = set(), 0
                    for address, size, flags, _ in [(heap, 0, 1, 0), *records[3:]]:
                        region = Region()
                        if query_region(handle, address, c.byref(region), c.sizeof(region)):
                            assert region.kind == 0x20000, (address, flags, region.kind)
                            bases.add(region.allocation)
                        if size and flags & 4:
                            busy.update(range(address // PAGE_SIZE, (address + size - 1) // PAGE_SIZE + 1))
                            busy_bytes += size
                    known.update(bases)
                    heap_pages = set().union(*(sample.get(base, ()) for base in known))
                    with_busy = sum(page // PAGE_SIZE in busy for page in heap_pages)
                    row["stages"][name] = dict(private=sum(map(len, sample.values())) * PAGE_SIZE,
                        default_heap=len(heap_pages) * PAGE_SIZE, with_busy=with_busy * PAGE_SIZE if walk else None,
                        busy_bytes=busy_bytes if walk else None, allocated=allocated, committed=committed,
                        reserved=reserved, mode=mode, user=user, gdi=gdi, allocation_regions=len(bases),
                        walk_records=count - 3, working=working)

                def operate(on):
                    result = send(tray, 0x80AF, 2 if on else 1, 0)
                    assert result >= 1, f"HeapOptimizeResources failed with {result}"
                    return (result - 1) / 10_000

                time.sleep(1.4)
                snapshot("tray_idle")
                send(tray, 0x111, 10, 0)
                panel = owned(process, "#32770", "桌面月历", descendants=bool(real))
                controls = [child(panel, index) for index in range(100, 142)]
                original = [text(button) for button in controls]
                assert all(controls) and len(set(controls)) == 42
                time.sleep(1.4)
                snapshot("calendar_idle")
                send(child(panel, 8), 0xF5, 0, 0)
                assert send(child(panel, 10), 0x18B, 0, 0) == 1
                if real:
                    host.place_visible(fence, [note, todo, panel])
                    search = host.show_panel(process, tray, 11, "桌匣快捷搜索")
                    host.show_search_results(search)
                    host.close_panel(search)
                    settings = host.show_panel(process, tray, 12, "设置中心")
                    host.close_panel(settings)
                time.sleep(1.4)
                snapshot("expanded_before")
                row["expanded_operation_ms"] = operate(arm == "open")
                snapshot("expanded_immediate")
                time.sleep(1.4)
                snapshot("expanded_after")

                index, = [i for i, label in enumerate(original) if "今天 已选择" in label]
                neighbor = index + (1 if int(original[index][8:10]) < 25 else -1)
                direction = 0x27 if neighbor > index else 0x25
                start = time.perf_counter()
                send(controls[index], 0x100, direction, 0)
                row["first_arrow_ms"] = (time.perf_counter() - start) * 1000
                focus = accessibility.GuiThread(size=c.sizeof(accessibility.GuiThread))
                assert accessibility.gui(owner(panel, None), c.byref(focus)) and focus.focus == controls[neighbor]
                assert controls == [child(panel, index) for index in range(100, 142)]
                names = [text(controls[i]) for i in (index, neighbor)]
                assert "已选择" not in names[0] and "已选择" in names[1]
                time.sleep(1.4)
                snapshot("expanded_after_arrow")

                send(panel, 0x10, 0, 0)
                time.sleep(1.4)
                snapshot("closed_before")
                row["closed_operation_ms"] = operate(arm == "closed")
                snapshot("closed_immediate")
                time.sleep(1.4)
                snapshot("closed_after")
                start = time.perf_counter()
                send(tray, 0x111, 10, 0)
                reopened = owned(process, "#32770", "桌面月历", descendants=bool(real))
                assert len({child(reopened, id) for id in range(100, 142)}) == 42 and child(reopened, 141)
                row["reopen_ms"] = (time.perf_counter() - start) * 1000
                time.sleep(1.4)
                snapshot("reopened_idle")
                if verify_names:
                    # MSAA loads additional native libraries. Keep it after all page samples.
                    if arm == "open":
                        operate(True)
                    ids = [100 + index, 100 + neighbor]
                    windows = [child(reopened, id) for id in ids]
                    assert accessibility.msaa_names(windows) == [text(button) for button in windows]
                row["verified"] = dict(date_buttons=42, focus=True, recent_item=True, reopened=True,
                                       msaa=verify_names)
                send(tray, 0x111, 2, 0)
                assert process.wait(5) == 0
                if real:
                    assert host.wait(guard, 6000) == 0
                    installed.icon_list_ready(baseline_icons)
                    row["verified"]["explorer_recovery"] = True
                return row
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait()
                if guard:
                    host.wait(guard, 6000)
                    host.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("app", "cli", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--groups", type=int, default=3)
    parser.add_argument("--summary-only", action="store_true")
    parser.add_argument("--installed", action="store_true")
    args = parser.parse_args()
    groups = [("control", "open", "closed"), ("closed", "open", "control"), ("open", "closed", "control")]
    real = None
    if args.installed:
        assert os.environ.get("USERNAME", "").casefold() == "wdagutilityaccount"
        install_home = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "DeskKit"
        assert args.app.resolve() == install_home / "DeskKit.exe"
        assert args.cli.resolve() == install_home / "deskkit-cli.exe"
        assert not (install_home / "portable.flag").exists()
        data = Path(os.environ["APPDATA"]) / "DeskKit"
        cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
        assert not data.exists() and not cache.exists()
        home = Path.home() / "DeskKitCalendarHeapFixture"
        home.mkdir()
        desktop = home / "RedirectedDesktop"
        installed.redirect_desktop(desktop)
        for index in range(12):
            (desktop / f"z{index:02d}.txt").write_text("DeskKit calendar heap fixture", encoding="utf-8")
        assert installed.probe.probe["set_dpi"](w.HANDLE(-4))
        real = data, cache
    with args.output.open("x", encoding="utf-8") as output:
        for index in range(args.groups):
            for arm in groups[index % len(groups)]:
                if real:
                    installed.seed(args.cli, data, desktop)
                row = probe(args.app.resolve(), args.cli.resolve(), arm, index + 1,
                            not args.summary_only, index == args.groups - 1, real)
                if real:
                    row["windows_build"] = sys.getwindowsversion().build
                    data.rename(home / f"{index}-{arm}-data")
                    cache.rename(home / f"{index}-{arm}-cache")
                print(json.dumps(row, ensure_ascii=False), file=output, flush=True)
                stages = row["stages"]
                print(index + 1, arm, row["expanded_operation_ms"], row["closed_operation_ms"],
                      [(name, value["default_heap"], value["committed"], value["busy_bytes"], value["user"])
                       for name, value in stages.items()], flush=True)


if __name__ == "__main__":
    main()
