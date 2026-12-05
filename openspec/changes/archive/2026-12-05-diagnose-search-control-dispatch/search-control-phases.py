"""Probe an actual Alt+X session, native input focus and first result in Windows Sandbox."""
import argparse
import csv
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import time

from calendar_window import child, is_window, owned, send, text

old = import_module("search-process-residency-sandbox")
host, installed, fixture = old.mounted, old.sandbox, old.fixture
ime = import_module("installed-note-ime-window-sandbox")
gui_info = c.WinDLL("user32").GetGUIThreadInfo
gui_info.argtypes, gui_info.restype = (w.DWORD, c.POINTER(old.Gui)), w.BOOL


def await_value(action, description, timeout=8):
    until = time.monotonic() + timeout
    while time.monotonic() < until:
        if value := action():
            return value
        time.sleep(.002)
    raise AssertionError(description)


def input_focused(window):
    state = old.Gui(size=c.sizeof(old.Gui))
    thread = old.owner(window, None)
    return old.foreground() == window and gui_info(thread, c.byref(state)) and state.focus == child(window, 202)


def foreground_witness(window):
    left, top, _, _ = host.bounds(window)
    point = w.POINT(left + 95, top + 18)
    assert old.ancestor(old.hit(point), 2) == window
    assert old.move_cursor(point.x, point.y)
    old.mouse_event(2, 0, 0, 0, 0)
    old.mouse_event(4, 0, 0, 0, 0)
    await_value(lambda: old.foreground() == window, "External foreground witness did not activate")


def open_and_query(proc, term, prefix, witness=None):
    if witness:
        foreground_witness(witness)
    started = host.ticks()
    old.hotkey()
    pid, window = await_value(lambda: old.search_window(proc.pid), "Alt+X did not show the real search HWND")
    visible = host.ticks()
    await_value(lambda: input_focused(window), "Search did not receive actual native input focus")
    focus = host.ticks()
    listing = child(window, 205)
    field = c.create_unicode_buffer(term)
    input_started = host.ticks()
    assert send(child(window, 202), 0x0C, 0, c.addressof(field))
    input_returned = host.ticks()

    def found():
        if send(listing, 0x18B, 0, 0) != 1:
            return False
        result = c.create_unicode_buffer(256)
        send(listing, 0x189, 0, c.addressof(result))
        return result.value == prefix + term

    await_value(found, "The query did not return the actual expected row")
    first = host.ticks()
    done = dict(visible_ms=round(host.milliseconds(started, visible), 3),
                focus_ms=round(host.milliseconds(started, focus), 3),
                input_started_ms=round(host.milliseconds(started, input_started), 3),
                input_returned_ms=round(host.milliseconds(started, input_returned), 3),
                first_result_ms=round(host.milliseconds(started, first), 3))
    return pid, window, started, first, done


def read_trace(trace, host_pid, search_pid, started, first):
    events = []
    for file in trace.glob("*.csv"):
        pid = int(file.stem)
        with file.open(encoding="utf-8") as handle:
            for row in csv.reader(handle):
                tick, stage, thread, pool, pending = row
                tick = int(tick)
                if started <= tick <= first:
                    role = "host" if pid == host_pid else "search" if pid == search_pid else "recent"
                    events.append(dict(role=role, pid=pid, time_ms=round(host.milliseconds(started, tick), 3),
                                       stage=stage, thread=int(thread), workers=int(pool), pending=int(pending)))
    return sorted(events, key=lambda event: event["time_ms"])


def real_edit_and_four(proc, tray, fence, data, witness):
    _, search, *_ = open_and_query(proc, "测量启动便签", "便签 · ", witness)
    old.key(old.VK_RETURN)
    note = owned(proc, "DeskKit.Note", "测量启动便签", descendants=True)
    await_value(lambda: old.finished(proc, search), "Note action did not release search")
    _, search, *_ = open_and_query(proc, "测量列表待办", "待办 · ", witness)
    old.key(old.VK_RETURN)
    todo = owned(proc, "#32770", "待办", descendants=True)
    await_value(lambda: old.finished(proc, search), "Todo action did not release search")
    assert send(child(todo, 104), 0x188, 0, 0) >= 0
    calendar = host.show_panel(proc, tray, 10, "桌面月历")
    send(calendar, 0x111, 8, child(calendar, 8))
    await_value(lambda: send(child(calendar, 10), 0x18B, 0, 0) > 0, "Upcoming list stayed empty")
    host.place_visible(fence, [note, todo, calendar])
    editor = child(note, 302)
    original = ime.probe.contents(editor)
    assert ime.fields(data)[0] == 0
    send(note, 0x112, 0x1140, 0)
    ime.click(note, editor, topmost=True)
    positive = []
    for _ in range(3):
        attempt = {}
        positive.append(attempt)
        if ime.probe.verify_pinyin(editor, attempt) == "你好":
            break
    else:
        raise AssertionError(f"Microsoft Pinyin topmost positive control failed: {positive}")
    assert ime.probe.contents(editor) == original + "你好"
    send(note, 0x112, 0x1140, 0)
    await_value(lambda: ime.native.embedded_in_explorer(note), "Note did not return to its ordinary layer")
    ime.click(note, editor, topmost=False)
    trial = {}
    assert ime.probe.verify_pinyin(editor, trial) == "你好", trial
    await_value(lambda: ime.fields(data) == (0, original + "你好你好"), "Physical IME edit did not persist")
    settings = host.show_panel(proc, tray, 12, "设置中心")
    host.close_panel(settings)
    time.sleep(3)
    assert all(host.visible(window) for window in [fence, note, todo, calendar])
    result = dict(four_after_ime=old.total_working_set(proc.pid), real_pinyin=trial,
                  pinyin_positive=positive, edited_text=ime.fields(data)[1])
    for window in (calendar, todo, note):
        host.close_panel(window)
    time.sleep(3)
    result["after_four_closed"] = old.total_working_set(proc.pid)
    return result


def measure(args, mode, trace_dir, data, cache, witness):
    trace_dir.mkdir()
    original = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    installed.icon_list_ready(original)
    env = dict(os.environ, DESKKIT_DIAGNOSTIC_SEARCH_PROCESS="0" if mode == "in-process" else "1",
               DESKKIT_DIAGNOSTIC_SEARCH_CONTROL="thread" if mode.startswith("dedicated") else "pool",
               DESKKIT_DIAGNOSTIC_SEARCH_OWNERLESS="1" if mode == "dedicated-ownerless" else "0")
    if args.no_trace:
        env.pop("DESKKIT_DIAGNOSTIC_SEARCH_TRACE", None)
    else:
        env["DESKKIT_DIAGNOSTIC_SEARCH_TRACE"] = str(trace_dir)
    with subprocess.Popen([args.app], cwd=args.app.parent, env=env) as proc:
        guard = None
        try:
            fence = owned(proc, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
            tray = owned(proc, "DeskKit.Tray")
            note = owned(proc, "DeskKit.Note", "测量启动便签", descendants=True)
            installed.icon_list_ready(hidden)
            guard_pid, = host.guard_ids(proc.pid)
            guard = host.open_process(0x00100410, False, guard_pid)
            assert guard and len(list(cache.glob("icon-recovery-*.bin"))) == 1
            host.close_panel(note)
            if args.full:
                for command, title in ((7, "待办"), (10, "桌面月历")):
                    host.close_panel(host.show_panel(proc, tray, command, title))
                    time.sleep(1.35)
            if witness:
                foreground_witness(witness)
            before = old.total_working_set(proc.pid)
            pid, window, began, first, timings = open_and_query(proc, "测量启动便签", "便签 · ")
            assert (pid == proc.pid) == (mode == "in-process")
            at_first = old.total_working_set(proc.pid)
            if args.full:
                fixture.lookup(window, "DeskKitUniqueDefaultFile", ".txt")
                fixture.lookup(window, "DeskKitUniqueUserApp", "", "应用 · ")
                fixture.lookup(window, "DeskKitUniqueRecent", ".txt", "最近 · ")
            time.sleep(2.5)
            open_idle = old.total_working_set(proc.pid)
            old.key(old.VK_ESCAPE)
            await_value(lambda: old.finished(proc, window), "Escape did not release the real search process")
            time.sleep(2.5)
            result = dict(mode=mode, process=proc.pid, search_process=pid, before=before, first_result=at_first,
                          searching_idle=open_idle, after_close=old.total_working_set(proc.pid), **timings,
                          stages=read_trace(trace_dir, proc.pid, pid, began, first))
            if args.full:
                pulse = args.output.with_name("pre-ime.jsonl")
                with pulse.open("a", encoding="utf-8") as stream:
                    print(json.dumps(result, ensure_ascii=False), file=stream)
                result.update(real_edit_and_four(proc, tray, fence, data, witness))
            assert host.post(tray, 0x111, 2, 0) and proc.wait(timeout=5) == 0
            status = w.DWORD()
            assert host.wait(guard, 6000) == 0 and host.exit_code(guard, c.byref(status)) and status.value == 0
            installed.icon_list_ready(original)
            assert not list(cache.glob("icon-recovery-*.bin"))
            result.update(guard_exit=status.value, icons_restored=True)
            return result
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
            if guard:
                host.wait(guard, 6000)
                host.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for entry in ("app", "cli", "output"):
        parser.add_argument(f"--{entry}", type=Path, required=True)
    parser.add_argument("--pairs", type=int, default=2)
    parser.add_argument("--full", action="store_true")
    parser.add_argument("--no-trace", action="store_true")
    parser.add_argument("--focus-witness", action="store_true")
    modes = ("in-process", "pool", "dedicated", "dedicated-ownerless")
    parser.add_argument("--variants", nargs="+", choices=modes, default=modes[:3])
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Use the isolated Sandbox desktop")
    dpi = host.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    witness, witness_thread = old.focus_probe() if args.focus_witness else (None, None)
    try:
        root, desktop, *_ = fixture.guest_paths(installed)
        data = Path(os.environ["APPDATA"]) / "DeskKit"
        cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
        with args.output.open("x", encoding="utf-8") as stream:
            for pair in range(1, args.pairs + 1):
                variants = args.variants
                for mode in (variants if pair % 2 else reversed(variants)):
                    print(f"START {pair} {mode}", flush=True)
                    installed.seed(args.cli, data, desktop)
                    (data / "settings.json").write_text('{"search":{"prefer_everything":false}}', encoding="utf-8")
                    trace = args.output.parent / f"trace-{pair}-{mode}"
                    result = measure(args, mode, trace, data, cache, witness)
                    print(json.dumps(dict(pair=pair, **result), ensure_ascii=False), file=stream, flush=True)
                    print(f"DONE {pair} {mode}: {result['first_result_ms']} ms", flush=True)
                    for name, path in (("data", data), ("cache", cache)):
                        path.rename(root / f"{pair}-{mode}-{name}")
    finally:
        if witness is not None:
            host.post(witness, 0x10, 0, 0)
            witness_thread.join(3)
        host.probe["set_dpi"](dpi)


if __name__ == "__main__":
    main()
