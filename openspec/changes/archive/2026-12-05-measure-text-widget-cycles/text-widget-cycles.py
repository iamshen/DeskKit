"""Measure repeated native text-widget operations on the same Windows host process."""
import argparse
from collections import Counter
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import struct
import subprocess
import time

from calendar_window import api, child, is_window, owned, send
from working_set_pages import bind, kernel, pages

host = import_module("mounted-host-performance")
get_gui = api("GetGuiResources", w.DWORD, w.HANDLE, w.DWORD)
get_handles = bind(kernel, "GetProcessHandleCount", w.BOOL, w.HANDLE, c.POINTER(w.DWORD))
note_title = "测量启动便签"
ntdll = c.WinDLL("ntdll")
query_process = bind(ntdll, "NtQueryInformationProcess", c.c_long, w.HANDLE, w.ULONG, c.c_void_p,
                     w.ULONG, c.POINTER(w.ULONG))
query_object = bind(ntdll, "NtQueryObject", c.c_long, w.HANDLE, w.ULONG, c.c_void_p,
                    w.ULONG, c.POINTER(w.ULONG))
duplicate = bind(kernel, "DuplicateHandle", w.BOOL, w.HANDLE, w.HANDLE, w.HANDLE,
                 c.POINTER(w.HANDLE), w.DWORD, w.BOOL, w.DWORD)
current = bind(kernel, "GetCurrentProcess", w.HANDLE)()
close = bind(kernel, "CloseHandle", w.BOOL, w.HANDLE)
file_type = bind(kernel, "GetFileType", w.DWORD, w.HANDLE)


def object_type_names():
    buffer = c.create_string_buffer(65536)
    length = w.ULONG()
    assert query_object(None, 3, buffer, len(buffer), c.byref(length)) == 0
    count, = struct.unpack_from("<I", buffer)
    labels = {}
    offset = 8
    for _ in range(count):
        size, reserved, address = struct.unpack_from("<HH4xQ", buffer, offset)
        assert address - c.addressof(buffer) == offset + 104
        kind = buffer[offset + 90][0]
        labels[kind] = c.wstring_at(address, size // 2)
        offset = (address - c.addressof(buffer) + reserved + 7) & ~7
    return labels


def handle_types(handle, labels):
    capacity = 32768
    length = w.ULONG()
    while True:
        snapshot = c.create_string_buffer(capacity)
        status = query_process(handle, 51, snapshot, capacity, c.byref(length)) & 0xFFFFFFFF
        if status not in (0xC0000004, 0xC0000023):
            assert status == 0, hex(status)
            break
        capacity = max(capacity * 2, length.value)
    count, = struct.unpack_from("<Q", snapshot)
    totals, pipes = Counter(), []
    for index in range(count):
        # PROCESS_HANDLE_TABLE_ENTRY_INFO on win-x64.
        value, _, _, _, kind, _, _ = struct.unpack_from("<QQQIIII", snapshot, 16 + index * 40)
        name = labels.get(kind, str(kind))
        if name == "File":
            reference = w.HANDLE()
            if duplicate(handle, value, current, c.byref(reference), 0, False, 2):
                try:
                    if file_type(reference) == 3:
                        pipes.append(value)
                finally:
                    close(reference)
        totals[name] += 1
    return dict(types=totals, pipes=sorted(pipes))


def text_value(hwnd, message=0xD, index=512):
    buffer = c.create_unicode_buffer(512)
    if message == 0xD:
        send(hwnd, message, len(buffer), c.addressof(buffer))
    else:
        send(hwnd, message, index, c.addressof(buffer))
    return buffer.value


def set_text(hwnd, value, replace=False):
    buffer = c.create_unicode_buffer(value)
    if replace:
        send(hwnd, 0xB1, 0, -1)
        send(hwnd, 0xC2, 1, c.addressof(buffer))
    else:
        assert send(hwnd, 0xC, 0, c.addressof(buffer))
    assert text_value(hwnd) == value


def settled_pages(process, guard, begin):
    raw = host.memory(process, guard)
    completed = host.ticks()
    handle = int(process._handle)
    classified = pages(handle, detailed=True)
    elapsed = round(host.milliseconds(begin, completed), 3)
    count = w.DWORD()
    assert get_handles(handle, c.byref(count))
    return dict(elapsed_ms=elapsed, memory=raw, pages=classified,
                user=get_gui(handle, 1), gdi=get_gui(handle, 0), handles=count.value)


def reopen_note(process, tray, expected):
    search = host.show_panel(process, tray, 11, "桌匣快捷搜索")
    editor, results = child(search, 202), child(search, 205)
    set_text(editor, note_title)
    host.wait_for(lambda: send(results, 0x18B, 0, 0) == 1, "Unique earlier note was not found")
    assert note_title in text_value(results, 0x189, 0)
    assert host.post(editor, 0x100, 13, 0)
    note = owned(process, "DeskKit.Note", note_title, descendants=True)
    host.wait_for(lambda: not is_window(search), "Opening the note did not close search")
    host.wait_for(lambda: text_value(child(note, 302)) == expected, "The reopened note has different saved text")
    return note


def open_work_widgets(process, tray, fence, note):
    reply = c.c_size_t()
    assert host.respond(tray, 0x111, 7, 0, 2, 2000, c.byref(reply))
    todo = owned(process, "#32770", "待办", descendants=True)
    assert host.respond(tray, 0x111, 10, 0, 2, 2000, c.byref(reply))
    calendar = owned(process, "#32770", "桌面月历", descendants=True)
    host.wait_for(lambda: send(child(todo, 104), 0x18B, 0, 0) == 1, "Fixture todo not shown")
    upcoming = child(calendar, 8)
    assert upcoming and host.respond(calendar, 0x111, 8, upcoming, 2, 2000, c.byref(reply))
    host.wait_for(lambda: send(child(calendar, 10), 0x18B, 0, 0) > 0, "Fixture calendar not shown")
    host.place_visible(fence, [note, todo, calendar])
    return todo, calendar


def edit_todo(process, todo, title):
    listing = child(todo, 104)
    assert send(listing, 0x186, 0, 0) == 0
    assert host.post(todo, 0x111, 109, 0)
    editor = owned(process, "#32770", "编辑待办", descendants=True)
    set_text(child(editor, 102), title)
    assert host.post(editor, 0x111, 1, 0)
    host.wait_for(lambda: not is_window(editor) and title in text_value(listing, 0x189, 0),
                  "Todo details did not save to the native row")


def switch_dates(calendar):
    send(calendar, 0x111, 2, 0)
    assert send(child(calendar, 10), 0x18B, 0, 0) > 0
    send(calendar, 0x111, 3, 0)
    assert send(child(calendar, 10), 0x18B, 0, 0) > 0


def exercise(args, stream, pair, editing, forced):
    with host.fixture(args.app, args.cli) as (home, _):
        original = host.desktop_icon_preference()
        with subprocess.Popen([home / "DeskKit.exe", "--measure-mounted-host"], cwd=home,
                              stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
            guard = view = None
            try:
                begin = host.ticks()
                tray = owned(process, "DeskKit.Tray")
                fence = owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
                note = owned(process, "DeskKit.Note", note_title, descendants=True)
                pid, = host.wait_for(lambda: host.guard_ids(process.pid), "Recovery guard did not start")
                guard = host.open_process(0x00100410, False, pid)
                assert guard
                view = host.Preview(process, fence)
                view.submitted(begin, 12, 12)
                assert host.wait_for(lambda: view.mounted_tick, "Host initialization did not finish")
                expected_note = text_value(child(note, 302))
                assert expected_note
                expected_todo = "测量列表待办"
                todo, calendar = open_work_widgets(process, tray, fence, note)
                labels = object_type_names() if args.handle_types else None

                def handle_stage(cycle, stage):
                    if labels is not None:
                        row = dict(pair=pair, edit=editing, forced=forced, cycle=cycle, stage=stage,
                                   handle_types=handle_types(int(process._handle), labels))
                        print(json.dumps(row, ensure_ascii=False), file=stream, flush=True)

                def row(cycle, stage, delay=1.45):
                    time.sleep(delay)
                    result = settled_pages(process, guard, begin)
                    if labels is not None:
                        result["handle_types"] = handle_types(int(process._handle), labels)
                    record = dict(pair=pair, edit=editing, forced=forced, cycle=cycle, stage=stage, **result)
                    print(json.dumps(record, ensure_ascii=False), file=stream, flush=True)
                    print(pair, editing, cycle, stage, result["memory"]["total"], result["pages"]["totals"]["private"],
                          result["user"], result["gdi"], result["handles"], flush=True)

                row(0, "first_four")
                for cycle in range(1, args.cycles + 1):
                    if editing:
                        expected_note = f"便签真实编辑 {pair} / {cycle} " + "留存测试" * 16
                        expected_todo = f"待办编辑后持久化 {pair} / {cycle}"
                        set_text(child(note, 302), expected_note, replace=True)
                        edit_todo(process, todo, expected_todo)
                        handle_stage(cycle, "after_edits")
                    switch_dates(calendar)
                    handle_stage(cycle, "after_dates")
                    search = host.show_panel(process, tray, 11, "桌匣快捷搜索")
                    set_text(child(search, 202), note_title)
                    host.wait_for(lambda: send(child(search, 205), 0x18B, 0, 0) == 1,
                                  "Search fixture query returned no result")
                    host.close_panel(search)
                    handle_stage(cycle, "after_search")
                    settings = host.show_panel(process, tray, 12, "设置中心")
                    host.close_panel(settings)
                    handle_stage(cycle, "after_settings")
                    assert all(host.visible(hwnd) for hwnd in (fence, note, todo, calendar))
                    row(cycle, "visible_after_actions")
                    close_order = (calendar, todo, note) if pair % 2 else (note, todo, calendar)
                    for window in close_order:
                        host.close_panel(window)
                        handle_stage(cycle, dict(zip((calendar, todo, note),
                                                     ("calendar_closed", "todo_closed", "note_closed")))[window])
                    assert host.visible(fence)
                    row(cycle, "only_fence")
                    note = reopen_note(process, tray, expected_note)
                    handle_stage(cycle, "note_reopened_by_search")
                    todo, calendar = open_work_widgets(process, tray, fence, note)
                    assert expected_todo in text_value(child(todo, 104), 0x189, 0)
                    row(cycle, "visible_again")

                row(args.cycles, "natural_quiet", args.final_idle)
                assert all(host.visible(hwnd) for hwnd in (fence, note, todo, calendar))
                assert all(not host.overlaps(host.bounds(hwnd), host.bounds(peer))
                           for index, hwnd in enumerate((fence, note, todo, calendar))
                           for peer in (fence, note, todo, calendar)[index + 1:])
                label, icon = view.capture()
                assert min(len(set(label)), len(set(icon))) > 4
                assert host.desktop_icon_preference() == original
                assert host.guard_ids(process.pid) == [pid]
                if forced:
                    process.kill()
                    assert process.wait(5) != 0
                else:
                    assert host.post(tray, 0x111, 2, 0) and process.wait(5) == 0
                status = w.DWORD()
                assert host.wait(guard, 6000) == 0 and host.exit_code(guard, c.byref(status)) and status.value == 0
                assert host.desktop_icon_preference() == original
                print(json.dumps(dict(pair=pair, edit=editing, forced=forced, stage="exit", guard_exit=status.value)),
                      file=stream, flush=True)
            finally:
                if view:
                    view.close()
                if process.poll() is None:
                    process.kill()
                    process.wait()
                if guard:
                    host.wait(guard, 6000)
                    host.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("app", "cli", "out"):
        parser.add_argument(f"--{option}", required=True, type=Path)
    parser.add_argument("--pairs", type=int, default=2)
    parser.add_argument("--cycles", type=int, default=3)
    parser.add_argument("--final-idle", type=float, default=8)
    parser.add_argument("--handle-types", action="store_true")
    parser.add_argument("--variant", choices=("both", "navigation", "edit"), default="both")
    args = parser.parse_args()
    dpi = host.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    try:
        with args.out.open("x", encoding="utf-8") as output:
            for pair in range(1, args.pairs + 1):
                variants = (False, True) if pair % 2 else (True, False)
                if args.variant != "both":
                    variants = (args.variant == "edit",)
                for index, editing in enumerate(variants):
                    exercise(args, output, pair, editing, forced=bool(index))
    finally:
        host.probe["set_dpi"](dpi)


if __name__ == "__main__":
    main()
