"""Sample private resident pages outside independent calendar diagnostic processes."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from datetime import date, datetime, time, timedelta
from importlib import import_module
import json
import os
from pathlib import Path
from queue import Queue
import sqlite3
import struct
import subprocess
import tempfile
from threading import Thread

from calendar_window import api, child, count_cell_color, get_class_name, is_window, owned, owner, send, text
from working_set_pages import pages

mount = import_module("mounted-host-performance")
assert_focus = import_module("calendar-redraw-accessibility")
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
gui = api("GetGuiResources", w.DWORD, w.HANDLE, w.DWORD)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
fmt = struct.Struct("<6q")
stages = ("", "start", "template", "children", "subclasses", "preferences",
          "date_names", "daily_reset", "daily_query", "daily_rows", "placement",
          "show_and_focus", "before_first_draw", "first_draw", "all_dates", "drawing_idle",
          "upcoming_start", "upcoming_queries", "upcoming_rows", "upcoming_shown", "upcoming_closed",
          "d2d_factory", "dwrite_factory", "system_font_family", "text_formats", "widget_renderer",
          "before_prepare_target", "prepared_target", "bound_paint_dc", "before_text", "text_day", "text_complete")


def fixture(cli, directory):
    today = datetime.combine(date.today(), time(0))
    def epoch(days):
        return int((today + timedelta(days=days)).timestamp())
    for days, title in ((0, "今日测试日程"), (1, "明日测试日程")):
        start = epoch(days)
        subprocess.run([cli, "--event", directory, "add", title, str(start), str(start + 3600)],
                       capture_output=True, check=True)
    task = subprocess.check_output([cli, "--todo", directory, "add", "default", "近期测试待办"],
                                   encoding="utf-8").strip()
    with closing(sqlite3.connect(directory / "deskkit.db")) as connection, connection:
        connection.execute("UPDATE todos SET due_date=? WHERE id=?", (epoch(2), task))


def capture(handle):
    total = mount.working_set(handle)
    pages_read = pages(handle, detailed=True)
    return dict(total=total, gui_user=gui(handle, 1), gui_gdi=gui(handle, 0), pages=pages_read)


def exercise(app, cli, measure, warm):
    rows = []
    with tempfile.TemporaryDirectory(prefix="DeskKit-first-calendar-") as folder:
        data = Path(folder)
        fixture(cli, data)
        environment = dict(os.environ, DESKKIT_CALENDAR_PHASE_TRACE="sample" if measure else "clock")
        proc = subprocess.Popen([app, "--preview-calendar", data], env=environment, stdin=subprocess.PIPE,
                                stderr=subprocess.PIPE, bufsize=0)
        events = Queue()
        handle = int(proc._handle)
        def read_trace():
            while raw := proc.stderr.read(fmt.size):
                if len(raw) != fmt.size:
                    events.put(raw)
                    break
                events.put(fmt.unpack(raw))
            events.put(None)
        reader = Thread(target=read_trace, daemon=True)
        reader.start()

        def until(last):
            while True:
                value = events.get(timeout=6)
                assert isinstance(value, tuple), (value, proc.poll())
                number, tick, allocated, gen0, gen1, draws = value
                row = dict(stage=stages[number], tick=tick, allocated=allocated, gen0=gen0, gen1=gen1,
                           draws=draws, **(capture(handle) if measure else {}))
                rows.append(row)
                if measure:
                    assert proc.stdin.write(b"x") == 1
                if number == last:
                    break

        try:
            tray = owned(proc, "DeskKit.Tray")
            if warm:
                todo = mount.show_panel(proc, tray, 7, "待办")
                listbox = child(todo, 104)
                assert send(listbox, 0x18B, 0, 0) == 1
                # Print the current real row once, before phase timing, to verify that the shared renderer is live.
                assert count_cell_color(listbox, lambda r, g, b: r < 150 and g < 150 and b < 150) > 15
            assert post(tray, 0x111, 10, 0)
            until(15)
            window = owned(proc, "#32770", "桌面月历")
            buttons = [child(window, i) for i in range(100, 142)]
            monos = [text(button) for button in buttons]
            assert len(set(monos)) == 42
            class_name = c.create_unicode_buffer(24)
            assert all(get_class_name(button, class_name, len(class_name)) and class_name.value == "Button"
                       for button in buttons)
            today, = [i for i, label in enumerate(monos) if "今天 已选择" in label]
            focus = assert_focus.GuiThread(size=c.sizeof(assert_focus.GuiThread))
            assert assert_focus.gui(owner(window, None), c.byref(focus)) and focus.focus == buttons[today]
            assert send(child(window, 6), 0x18B, 0, 0) == 1
            assert not visible(child(window, 10))
            assert post(window, 0x111, 8, 0)
            until(19)
            assert visible(child(window, 10)) and send(child(window, 10), 0x18B, 0, 0) == 2
            assert post(window, 0x111, 8, 0)
            until(20)
            assert not visible(child(window, 10))
            paired = [today, (today + 1) % len(buttons)]
            assert assert_focus.msaa_names([buttons[i] for i in paired]) == [monos[i] for i in paired]
            ring = count_cell_color(buttons[today], lambda r, g, b: b > 180 and b - r > 100)
            assert ring > 15
            send(window, 0x10, 0, 0)
            assert not is_window(window)
            close = capture(handle) if measure else {}
            assert post(tray, 0x111, 2, 0)
            assert proc.wait(5) == 0
            baseline = rows[0]
            for row in rows:
                row["ms"] = round(mount.milliseconds(baseline["tick"], row["tick"]), 3)
                row["allocated_after_start"] = row["allocated"] - baseline["allocated"]
            assert {row["stage"] for row in rows} == set(stages[1:21] + stages[25:] + (() if warm else stages[21:25]))
            assert next(row["draws"] for row in rows if row["stage"]=="all_dates") >= 42
            return dict(records=rows, close=close, ring_pixels=ring)
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
            reader.join(1)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--pairs", default=3, type=int)
    parser.add_argument("--todo-first", action="store_true")
    args = parser.parse_args()
    with args.out.open("x", encoding="utf-8") as stream:
        for pair in range(args.pairs):
            for measure in ((True,False) if pair%2==0 else (False,True)):
                observation = exercise(args.app, args.cli, measure, args.todo_first)
                observation.update(pair=pair + 1, mode="sample" if measure else "clock")
                print(json.dumps(observation, ensure_ascii=False),file=stream,flush=True)
                print(pair+1, observation["mode"], "PASS", flush=True)


if __name__=="__main__":
    main()
