"""Attribute live private pages using a locally instrumented Native AOT host."""
import argparse
from collections import Counter, defaultdict
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import struct
import subprocess
import time

from calendar_window import child, owned, send
from working_set_pages import PAGE_SIZE, Region, guarded_allocation, pages, query_region, query_ws

host = import_module("mounted-host-performance")
ENTRY = struct.Struct("<QQQQ")


def native_region(handle, address):
    region = Region()
    if query_region(handle, address, c.byref(region), c.sizeof(region)) and region.kind == 0x20000:
        return region
    return None


def resident(handle):
    items = (c.c_size_t * 65536)()
    if not query_ws(handle, items, c.sizeof(items)):
        raise c.WinError(c.get_last_error())
    result = defaultdict(set)
    current = None
    for address in sorted((value >> 12) * PAGE_SIZE for value in items[1:items[0] + 1]):
        if not current or not (current.base <= address < current.base + current.size):
            current = native_region(handle, address)
        if current:
            result[current.allocation].add(address)
    return result


def heap_dump(tray, sequence, path, offset):
    count = c.c_size_t()
    assert host.respond(tray, 0x80AF, sequence, 0, 2, 5000, c.byref(count))
    assert 4 <= count.value <= 131072, f"Diagnostic snapshot status {c.c_ssize_t(count.value).value}"
    with path.open("rb") as data:
        data.seek(offset)
        raw = data.read()
    entries = list(ENTRY.iter_unpack(raw))
    assert len(entries) == count.value and entries[0][0] == sequence and entries[3][0] == len(entries) - 6
    return entries, offset + len(raw)


def classify(handle, allocations, records, known_gc):
    _, managed_marker, occupied, allocated = records[0]
    gen0, gen1, gen2, sqlite = records[1]
    gdi, user, calendar_renderer, search_renderer = records[2]
    widget_read, shortcut_read, recent_read, combined_index = records[4]
    file_index, shortcut_count, _, _ = records[5]
    managed = native_region(handle, managed_marker)
    assert managed is not None
    known_gc.add(managed.allocation)
    search_marker = records[3][2]
    if search_marker and (search_managed := native_region(handle, search_marker)):
        known_gc.add(search_managed.allocation)
    native, busy = {}, defaultdict(set)
    live = Counter()
    errors = []
    default_heap, = [heap for _, _, heap, mark in records[6:] if mark == 1]
    for address, size, heap, role in records[6:]:
        if role == 5:
            errors.append(size)
            continue
        if region := native_region(handle, address):
            native[region.allocation] = "default_heap" if heap == default_heap else "other_heaps"
            if role == 3 and size:
                lazy = busy[region.allocation]
                start = address // PAGE_SIZE * PAGE_SIZE
                end = (address + size - 1) // PAGE_SIZE * PAGE_SIZE
                lazy.update(range(start, end + 1, PAGE_SIZE))
                live[native[region.allocation]] += size

    resident_bytes, busy_pages = Counter(), Counter()
    regions = {}
    for base, keys in allocations.items():
        kind = native.get(base, "managed_marker" if base in known_gc else
                          "guarded_private" if guarded_allocation(handle, base) else "unknown")
        resident_bytes[kind] += len(keys) * PAGE_SIZE
        busy_pages[kind] += len(keys & busy[base]) * PAGE_SIZE
        regions[hex(base)] = dict(kind=kind, resident=len(keys) * PAGE_SIZE,
                                  with_busy_block=len(keys & busy[base]) * PAGE_SIZE)
    return dict(resident_private=resident_bytes, native_busy_bytes=live,
                residency_with_native_busy_block=busy_pages, heap_walk_errors=errors,
                managed_allocated=allocated, managed_occupied=occupied,
                managed_collections=[gen0, gen1, gen2], sqlite_live=sqlite,
                managed_search=dict(widget_read=widget_read, shortcut_read=shortcut_read, recent_read=recent_read,
                                    index_total=combined_index, file_index=file_index, shortcut_count=shortcut_count),
                gdi=gdi, user=user, calendar_renderer=calendar_renderer, search_renderer=search_renderer,
                allocations=regions)


def measure(app, cli, output):
    with host.fixture(app, cli) as (home, _):
        with subprocess.Popen([home / "DeskKit.exe", "--measure-mounted-host"], cwd=home) as process:
            guard = None
            try:
                tray = owned(process, "DeskKit.Tray")
                fence = owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
                note = owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
                guard_pid, = host.wait_for(lambda: host.guard_ids(process.pid), "Recovery guard did not start")
                guard = host.open_process(0x00100410, False, guard_pid)
                assert guard
                state_count, offset = 0, 0
                known_gc = set()
                handle = int(process._handle)
                capture_path = home / ".widget-private-probe.bin"

                def capture(stage, settle=1.4):
                    nonlocal offset, state_count
                    time.sleep(settle)
                    working = host.memory(process, guard)
                    allocations = resident(handle)
                    modules = pages(handle)["images"]
                    state_count += 1
                    records, offset = heap_dump(tray, state_count, capture_path, offset)
                    info = classify(handle, allocations, records, known_gc)
                    print(json.dumps(dict(stage=stage, working=working, modules=modules, **info)),
                          file=output, flush=True)
                    print(stage, working["total"], info["resident_private"], flush=True)

                capture("startup")
                host.close_panel(note)
                capture("fence_only")
                note = host.show_panel(process, tray, 9, "便签", "DeskKit.Note")
                editor = child(note, 302)
                value = c.create_unicode_buffer("测量组合中的可见便签")
                send(editor, 0xC2, 1, c.addressof(value))
                assert send(editor, 0xE, 0, 0) == len(value.value)
                capture("note_open")
                todo = host.show_panel(process, tray, 7, "待办")
                host.wait_for(lambda: send(child(todo, 104), 0x18B, 0, 0) > 0, "The todo pane was empty")
                capture("todo_open")
                calendar = host.show_panel(process, tray, 10, "桌面月历")
                capture("calendar_collapsed")
                upcoming = child(calendar, 8)
                response = c.c_size_t()
                assert upcoming and host.respond(calendar, 0x111, 8, upcoming, 2, 2000, c.byref(response))
                host.wait_for(lambda: send(child(calendar, 10), 0x18B, 0, 0) > 0, "Upcoming event did not show")
                host.place_visible(fence, [note, todo, calendar])
                capture("calendar_open")
                search = host.show_panel(process, tray, 11, "DeskKit 快捷搜索")
                host.show_search_results(search)
                capture("search_open")
                host.close_panel(search)
                capture("search_closed")
                capture("search_closed_rest", 4)
                host.close_panel(calendar)
                capture("calendar_closed")
                for panel in (todo, note):
                    host.close_panel(panel)
                capture("widgets_closed")
                assert host.post(tray, 0x111, 2, 0) and process.wait(5) == 0
                assert host.wait(guard, 6000) == 0
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait()
                if guard:
                    host.wait(guard, 6000)
                    host.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("app", "cli", "output"):
        parser.add_argument(f"--{key}", type=Path, required=True)
    args = parser.parse_args()
    dpi = host.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    try:
        with args.output.open("x", encoding="utf-8") as output:
            measure(args.app, args.cli, output)
    finally:
        host.probe["set_dpi"](dpi)


if __name__ == "__main__":
    main()
