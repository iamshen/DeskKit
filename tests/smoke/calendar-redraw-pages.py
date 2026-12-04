"""Exercise a diagnostic AOT calendar and read its real native date paints."""

import argparse
import ctypes as c
from ctypes import wintypes as w
from datetime import date
from importlib import import_module
import json
from pathlib import Path
from queue import Queue
import subprocess
import tempfile
import threading
import time

from calendar_window import api, child, count_cell_color, is_window, owned, owner, send, text
from working_set_pages import pages

mounted = import_module("mounted-host-performance")
dpi_for = api("GetDpiForWindow", w.UINT, w.HWND)
window_dpi_context = api("GetWindowDpiAwarenessContext", w.HANDLE, w.HWND)
equal_dpi = api("AreDpiAwarenessContextsEqual", w.BOOL, w.HANDLE, w.HANDLE)


class GuiThread(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD)] + [
        (field, w.HWND) for field in ("active", "focus", "capture", "menu", "move", "caret")
    ] + [("rect", w.RECT)]


gui = api("GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(GuiThread))


def selected(panel, check_focus=False):
    chosen, = [child(panel, i) for i in range(100, 142) if "已选择" in text(child(panel, i))]
    if check_focus:
        info = GuiThread(size=c.sizeof(GuiThread))
        assert gui(owner(panel, None), c.byref(info)) and info.focus == chosen
    return chosen, date.fromisoformat(text(chosen).split()[0])


def measure(app):
    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-redraw-") as data:
        proc = subprocess.Popen([app, "--preview-calendar", data], stdout=subprocess.PIPE,
                                text=True, encoding="utf-8")
        log = Queue()
        def read_paints():
            for line in proc.stdout:
                if line.startswith("calendar_paint "):
                    log.put(line)

        thread = threading.Thread(target=read_paints, daemon=True)
        thread.start()
        results = {}
        try:
            tray = owned(proc, "DeskKit.Tray")
            send(tray, 0x111, 10, 0)
            panel = owned(proc, "#32770", "桌面月历")
            assert dpi_for(panel) and equal_dpi(window_dpi_context(panel), -4)
            assert len({text(child(panel, index)) for index in range(100, 142)}) == 42

            def read(stage, delay=.20):
                time.sleep(delay)
                raw = mounted.working_set(int(proc._handle))
                send(panel, 0x8230, 0, 0)
                line = log.get(timeout=5).split()[1:]
                observation = dict((name, int(value)) for name, value in (item.split("=") for item in line))
                observation["unique"] = observation["mask"].bit_count()
                observation["working_set"] = raw
                results[stage] = observation

            def arrow(direction):
                previous, old = selected(panel)
                send(previous, 0x100, direction, 0)
                button, new = selected(panel, check_focus=True)
                assert button != previous and (new-old).days == (1 if direction == 0x27 else -1)

            read("open")
            read("idle_after_open", 1.30)
            base_day = selected(panel)[1]
            direction = 0x27 if base_day.day < 25 else 0x25
            reverse = 0x25 if direction == 0x27 else 0x27
            arrow(direction)
            read("same_month_cold")
            for key in (reverse, direction, reverse, direction, reverse, direction):
                arrow(key)
                time.sleep(.08)
            read("same_month_hot_six")
            read("idle_after_arrows", 1.30)

            today = next(child(panel, index) for index in range(100, 142) if "今天" in text(child(panel, index)))
            ring = count_cell_color(today, lambda r, g, b: b > 180 and b - r > 100)
            assert ring > 15
            read("print_today")
            send(child(panel, 2), 0xF5, 0, 0)
            assert selected(panel)[1].month != base_day.month
            read("month_forward")
            read("idle_after_month", 1.30)

            send(panel, 0x10, 0, 0)
            assert not is_window(panel)
            send(tray, 0x111, 10, 0)
            panel = owned(proc, "#32770", "桌面月历")
            assert "今天 已选择" in text(selected(panel)[0])
            read("reopen")
            read("idle_reopen", 1.30)
            final_pages = pages(int(proc._handle), detailed=True)
            assert not any(final_pages["images"].get(name) for name in ("dwrite.dll", "d2d1.dll"))
            send(panel, 0x10, 0, 0)
            send(tray, 0x111, 2, 0)
            assert proc.wait(5) == 0
            return dict(stages=results, ring_pixels=ring, idle_pages=final_pages)
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
            thread.join(2)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--candidate", type=Path)
    parser.add_argument("--rounds", type=int, default=3)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    builds = [("baseline", args.baseline)]
    if args.candidate:
        builds.append(("candidate", args.candidate))
    dpi = mounted.probe["set_dpi"](-4)
    assert dpi
    try:
        with args.output.open("x", encoding="utf-8") as output:
            for trial in range(1, args.rounds + 1):
                for label, app in builds if trial % 2 else reversed(builds):
                    result = measure(app)
                    result.update(trial=trial, build=label)
                    print(json.dumps(result), file=output, flush=True)
    finally:
        mounted.probe["set_dpi"](dpi)


if __name__ == "__main__":
    main()
