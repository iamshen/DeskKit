"""Isolate real native editor focus order in a normally installed DeskKit guest."""

import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import sys
import threading
import time

from calendar_window import api, child, owner, process_windows, send
from settings_window import RULES, select_page
from working_set_pages import pages

installed = import_module("installed-desktop-performance")
probe = installed.probe
foreground = api("GetForegroundWindow", w.HWND)
set_foreground = api("SetForegroundWindow", w.BOOL, w.HWND)
hit = api("WindowFromPoint", w.HWND, w.POINT)
move_cursor = api("SetCursorPos", w.BOOL, c.c_int, c.c_int)
mouse_event = api("mouse_event", None, w.DWORD, w.DWORD, w.DWORD, w.DWORD, c.c_size_t)
key_event = api("keybd_event", None, w.BYTE, w.BYTE, w.DWORD, c.c_size_t)


class Gui(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD)] + [
        (name, w.HWND) for name in ("active", "focus", "capture", "menu", "move", "caret")
    ] + [("rect", w.RECT)]


gui = api("GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(Gui))


def focus(window):
    info = Gui(size=c.sizeof(Gui))
    return info.focus if gui(owner(window, None), c.byref(info)) else None


def click(window, caption=False):
    left, top, right, bottom = probe.bounds(window)
    point = w.POINT((left + right) // 2, top + 15 if caption else (top + bottom) // 2)
    assert hit(point) == window, f"Real pointer did not hit the expected window {window}"
    assert move_cursor(point.x, point.y)
    mouse_event(2, 0, 0, 0, 0)
    mouse_event(4, 0, 0, 0, 0)


def input_text(window):
    tx = c.create_unicode_buffer(1024)
    send(window, 0xD, len(tx), c.addressof(tx))
    return tx.value


def focus_sink():
    create = api("CreateWindowExW", w.HWND, w.DWORD, w.LPCWSTR, w.LPCWSTR, w.DWORD,
                 c.c_int, c.c_int, c.c_int, c.c_int, w.HWND, w.HMENU, w.HINSTANCE, w.LPVOID)
    destroy = api("DestroyWindow", w.BOOL, w.HWND)
    get_message = api("GetMessageW", c.c_int, c.POINTER(w.MSG), w.HWND, w.UINT, w.UINT)
    translate = api("TranslateMessage", w.BOOL, c.POINTER(w.MSG))
    dispatch = api("DispatchMessageW", c.c_ssize_t, c.POINTER(w.MSG))
    ready = threading.Event()
    windows = []

    work = w.RECT()
    assert probe.system_info(0x30, 0, c.byref(work), 0)

    def run():
        window = create(8, "STATIC", "DeskKit focus control fixture", 0x10CF0000,
                        work.right - 238, work.bottom - 138, 210, 112, None, None, None, None)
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
    assert ready.wait(5) and windows[0], "Failed to create independent focus window"
    return windows[0], thread


def snapshot(process, guard, name, delay=.65):
    time.sleep(delay)
    raw = probe.memory(process, guard)
    return dict(phase=name, working_set=raw, host=pages(int(process._handle), detailed=True))


def activate_fixture(sink):
    def activated():
        return foreground() == sink

    try:
        click(sink, caption=True)
        probe.wait_for(activated, "The sink caption did not activate", seconds=.35)
        return "caption"
    except AssertionError:
        # Toasts or other system windows can briefly cover the external control window.
        set_foreground(sink)
        probe.wait_for(activated, "The independent window did not receive focus")
        return "fixture_foreground"


def exercise_editor(proc, guard, dialog, edit, sink, label, samples, before_type):
    if focus(dialog) != edit:
        click(edit)
    probe.wait_for(lambda: focus(dialog) == edit, f"{label} did not acquire the actual EDIT focus")
    assert foreground() != sink
    samples.append(snapshot(proc, guard, f"{label}_focus"))
    previous = input_text(edit)
    key_event(0x5A, 0, 0, 0)
    key_event(0x5A, 0, 2, 0)
    probe.wait_for(lambda: input_text(edit) != previous, f"{label} did not accept the keyboard input")
    assert "z" in input_text(edit).casefold()
    if before_type is not None:
        before_type()
    samples.append(snapshot(proc, guard, f"{label}_input"))
    blur = activate_fixture(sink)
    samples.append(snapshot(proc, guard, f"{label}_blur", delay=1.35) | {"trigger": blur})


def measure(app, cli, cache, data, scenario, terminate):
    original = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    installed.icon_list_ready(original)
    sink, thread = focus_sink()
    samples = []
    try:
        with subprocess.Popen([app], cwd=app.parent, stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
            guard = None
            try:
                fence = probe.owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
                tray = probe.owned(process, "DeskKit.Tray")
                probe.wait_for(lambda: probe.visible(fence), "Mapped fence was not visible")
                installed.icon_list_ready(hidden)
                pids = probe.wait_for(lambda: probe.guard_ids(process.pid), "Recovery guard not started")
                assert len(pids) == 1
                guard = probe.open_process(0x00100410, False, pids[0])
                if not guard:
                    raise c.WinError(c.get_last_error())
                fault = None
                try:
                    if scenario == "no_note":
                        assert not process_windows(process.pid, "DeskKit.Note")
                        samples.append(snapshot(process, guard, "no_note_start", delay=5))
                    else:
                        note = probe.owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
                        area = w.RECT()
                        assert probe.system_info(0x30, 0, c.byref(area), 0)
                        left, _, right, _ = probe.bounds(note)
                        # Keep the independent note outside the centered search and settings dialogs.
                        assert probe.probe["set_position"](note, None, area.right - (right - left) - 28,
                                                           area.top + 80, 0, 0, 0x15)
                        editor = child(note, 302)
                        assert editor and focus(note) != editor and probe.visible(note)
                        samples.append(snapshot(process, guard, "note_passive", delay=5))

                        if scenario == "search_first":
                            dialog = probe.show_panel(process, tray, 11, "DeskKit 快捷搜索")
                            edit = child(dialog, 202)
                            results = child(dialog, 205)
                            exercise_editor(process, guard, dialog, edit, sink, "search", samples, lambda: probe.wait_for(
                                lambda: send(results, 0x18B, 0, 0) > 0, "The physical search query did not return fixture files"))
                            # The product may already have closed the panel on real focus loss.
                            if probe.is_window(dialog):
                                probe.close_panel(dialog)
                            samples.append(snapshot(process, guard, "search_closed", delay=1.35))
                        elif scenario == "settings_first":
                            before = (data / "settings.json").read_bytes()
                            settings = probe.show_panel(process, tray, 12, "设置中心")
                            samples.append(snapshot(process, guard, "settings_general"))
                            select_page(settings, RULES)
                            samples.append(snapshot(process, guard, "settings_rules_unfocused"))
                            edit = probe.wait_for(lambda: child(settings, 121) if probe.visible(child(settings, 121)) else None,
                                                  "Rules exclusion edit did not become visible")
                            exercise_editor(process, guard, settings, edit, sink, "settings", samples, None)
                            assert probe.post(settings, 0x111, 2, 0)
                            probe.wait_for(lambda: not probe.is_window(settings), "Settings did not cancel")
                            assert (data / "settings.json").read_bytes() == before
                            samples.append(snapshot(process, guard, "settings_closed", delay=1.35))

                        exercise_editor(process, guard, note, editor, sink, "note", samples, None)
                        probe.close_panel(note)
                        samples.append(snapshot(process, guard, "note_closed", delay=1.35))

                except (AssertionError, OSError, RuntimeError) as failure:
                    fault = str(failure) or type(failure).__name__

                info = json.loads(subprocess.check_output([cli, "--ping-host"], encoding="utf-8", timeout=5))
                assert info["isWindow"] and info["bottomLayer"]
                stopping = probe.ticks()
                if terminate:
                    process.kill()
                    assert process.wait(5) != 0
                else:
                    assert probe.post(tray, 0x111, 2, 0) and process.wait(5) == 0
                code = w.DWORD()
                assert probe.wait(guard, 6000) == 0 and probe.exit_code(guard, c.byref(code)) and code.value == 0
                installed.icon_list_ready(original)
                assert not list(cache.glob("icon-recovery-*.bin"))
                return dict(scenario=scenario, samples=samples, exit="forced" if terminate else "normal",
                            guard_exit=code.value, recovered=installed.icon_state(), error=fault,
                            recovery_ms=round(probe.milliseconds(stopping, probe.ticks()), 2))
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait()
                if guard:
                    probe.wait(guard, 6000)
                    probe.close_handle(guard)
    finally:
        probe.post(sink, 0x10, 0, 0)
        thread.join(2)


def main():
    arms = ("no_note", "note_first", "search_first", "settings_first")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--rounds", type=int, default=2)
    parser.add_argument("--only", choices=arms)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run only inside an isolated Windows Sandbox")
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs/DeskKit/DeskKit.exe"
    cli = app.with_name("deskkit-cli.exe")
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
    assert app.is_file() and cli.is_file() and not data.exists() and not cache.exists()
    workspace = Path.home() / "DeskKitFocusFixture"
    workspace.mkdir()
    desktop = workspace / "RedirectedDesktop"
    installed.redirect_desktop(desktop)
    for number in range(12):
        (desktop / f"z{number:02d}.txt").write_text("Isolated DeskKit input probe", encoding="utf-8")

    previous_dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous_dpi
    if args.only:
        arms = (args.only,)
    complete = True
    try:
        with args.output.open("x", encoding="utf-8") as output:
            for round_number in range(1, args.rounds + 1):
                for arm in arms if round_number % 2 else arms[::-1]:
                    installed.seed(cli, data, desktop, include_note=arm != "no_note")
                    if arm != "no_note":
                        with closing(sqlite3.connect(data / "deskkit.db")) as store:
                            assert store.execute("UPDATE notes SET is_topmost=1").rowcount == 1
                            store.commit()
                    row = measure(app, cli, cache, data, arm, terminate=round_number % 2 == 0)
                    complete &= row["error"] is None
                    row.update(round=round_number, windows_build=sys.getwindowsversion().build)
                    print(json.dumps(row, ensure_ascii=False), file=output, flush=True)
                    print(round_number, arm, len(row["samples"]), file=sys.stderr, flush=True)
                    data.rename(workspace / f"data-{round_number}-{arm}")
                    cache.rename(workspace / f"cache-{round_number}-{arm}")
    finally:
        probe.probe["set_dpi"](previous_dpi)
    if not complete:
        raise SystemExit("One or more focus arms failed; available stage and recovery metrics are retained")


if __name__ == "__main__":
    main()
