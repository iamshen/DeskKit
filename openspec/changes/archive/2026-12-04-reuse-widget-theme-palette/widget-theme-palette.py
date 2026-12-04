"""Count widget registry reads and native paints through the Native AOT windows."""

import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import statistics
import subprocess
import tempfile
import time

from calendar_window import api, child, is_window, owned, send, text
from working_set_pages import pages

calendar = import_module("calendar-redraw-pages")
redraw = api("RedrawWindow", w.BOOL, w.HWND, c.c_void_p, w.HANDLE, w.UINT)
update = api("UpdateWindow", w.BOOL, w.HWND)


def measure(app, cli, kind):
    with tempfile.TemporaryDirectory(prefix="DeskKit-widget-theme-palette-") as data:
        if kind == "todos":
            for index in range(8):
                subprocess.run([cli, "--todo", data, "add", "default", f"主题计量待办 {index}"],
                               check=True, timeout=5, stdout=subprocess.DEVNULL)
        with subprocess.Popen([app, f"--preview-{kind}", data], cwd=data) as process:
            try:
                tray = owned(process, "DeskKit.Tray")
                is_calendar = kind == "calendar"
                command, title, counter = (10, "桌面月历", 0) if is_calendar else (7, "待办", 2)
                readings = {}

                def counters():
                    return [send(tray, 0x80AF, counter + offset, 0) for offset in range(2)]

                previous = counters()

                def capture(name, latency=None):
                    nonlocal previous
                    current = counters()
                    assert min(current) >= 0
                    reads, draws = (after - before for after, before in zip(current, previous))
                    previous = current
                    sample = dict(queries=reads, paints=draws)
                    if latency is not None:
                        sample["elapsed_ms"] = latency
                    readings[name] = sample

                def elapsed(operation):
                    start = time.perf_counter_ns()
                    result = operation()
                    return (time.perf_counter_ns() - start) / 1e6, result

                def show():
                    send(tray, 0x111, command, 0)
                    return owned(process, "#32770", title)

                initial, panel = elapsed(show)
                time.sleep(.15)
                capture("open", initial)
                assert readings["open"]["paints"] >= (42 if is_calendar else 8)
                time.sleep(1.4)
                capture("idle")
                timings = []
                if is_calendar:
                    handles = [child(panel, index) for index in range(100, 142)]
                    assert len(set(handles)) == 42 and all(text(handle) for handle in handles)
                    selected, day = calendar.selected(panel)
                    forward = 0x27 if day.day < 25 else 0x25
                    backward = 0x25 if forward == 0x27 else 0x27

                    def arrow(key):
                        before, previous_date = calendar.selected(panel)
                        send(before, 0x100, key, 0)
                        after, changed_date = calendar.selected(panel, check_focus=True)
                        assert (changed_date - previous_date).days == (1 if key == 0x27 else -1)
                        assert update(before) and update(after)

                    cold, _ = elapsed(lambda: arrow(forward))
                    capture("cold_arrow", cold)
                    for key in (backward, forward) * 3:
                        timing, _ = elapsed(lambda: arrow(key))
                        timings.append(timing)
                    capture("warm_arrows", timings)
                    assert handles == [child(panel, index) for index in range(100, 142)]
                else:
                    todo_list = child(panel, 104)
                    assert send(todo_list, 0x18B, 0, 0) == 8 and text(child(panel, 103))
                    for _ in range(6):
                        timing, ok = elapsed(lambda: redraw(todo_list, None, None, 0x105))
                        assert ok
                        timings.append(timing)
                    capture("redraws", timings)
                time.sleep(1.4)
                capture("settled")
                total = pages(int(process._handle))["totals"]
                send(panel, 0x10, 0, 0)
                assert not is_window(panel)
                later, panel = elapsed(show)
                time.sleep(.15)
                capture("reopen", later)
                assert readings["reopen"]["paints"] >= (42 if is_calendar else 8)
                send(tray, 0x111, 2, 0)
                assert process.wait(5) == 0
                return dict(kind=kind, readings=readings, idle_by_type=total, warm_median_ms=statistics.median(timings))
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("baseline", "cli", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--candidate", type=Path)
    parser.add_argument("--rounds", type=int, default=3)
    args = parser.parse_args()
    with args.output.open("x", encoding="utf-8") as output:
        for group in range(args.rounds):
            arms = [("baseline", args.baseline)]
            if args.candidate:
                arms.append(("candidate", args.candidate))
                if group % 2:
                    arms.reverse()
            for kind in ("calendar", "todos"):
                for arm, binary in arms:
                    result = measure(binary.resolve(), args.cli.resolve(), kind)
                    print(json.dumps(dict(group=group + 1, arm=arm, **result)), file=output, flush=True)
                    print(group + 1, arm, kind, result["readings"], flush=True)


if __name__ == "__main__":
    main()
