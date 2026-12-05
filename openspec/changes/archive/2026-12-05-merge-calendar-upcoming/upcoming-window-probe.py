"""Check every upcoming label through the real AOT ListBox and pair timings."""
import argparse
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
from datetime import date, datetime, time, timedelta
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import tempfile
from time import perf_counter

from calendar_window import api, child, owned, send, text

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)


def seed(data, cli, count):
    today = date.today()
    day = today + timedelta(days=2)
    start = int(datetime.combine(day, time(12)).timestamp())
    subprocess.run([cli, "--event", data, "add", "seed", str(start), str(start + 5)],
                   check=True, stdout=subprocess.DEVNULL)
    subprocess.run([cli, "--todo", data, "add", "default", "seed"],
                   check=True, stdout=subprocess.DEVNULL)
    (data / "settings.json").write_text(json.dumps({"calendar": {"milestone": {
        "title": "校验里程碑", "date": day.isoformat(), "annual": False}}}), encoding="utf-8")

    calendar = [(f"{i:05}", f"日程-{i:05}", start + 60 * (i % 37)) for i in reversed(range(count))]
    todos = [(f"{i:05}", f"任务-{i:05}", start + 60 * (i % 37), 1 + i % 3, 0)
             for i in reversed(range(count))]
    event_tail = start + 38 * 60
    todo_tail = start + 39 * 60
    calendar.append(("last-event", "日程-末尾", event_tail))
    todos.extend([("last-todo", "任务-末尾", todo_tail, 3, 0),
                  ("completed", "任务-已完成", start, 3, 1),
                  ("outside", "任务-超期", start + 8 * 86400, 3, 0)])
    with closing(sqlite3.connect(data / "deskkit.db")) as db, db:
        db.execute("DELETE FROM calendar_events")
        db.execute("DELETE FROM todos")
        db.executemany("INSERT INTO calendar_events(id,title,start_at,end_at,created_at) VALUES(?,?,?,?,?)",
                       [(id_, title, at, at + 5, start) for id_, title, at in calendar])
        db.executemany("INSERT INTO todos(id,content,due_date,priority,is_completed,created_at)"
                       " VALUES(?,?,?,?,?,?)", [(*row, start) for row in todos])
    event_labels = [(at, "日程", title) for _, title, at in sorted(calendar, key=lambda r: (r[2], r[0]))]
    todo_labels = [(at, "待办", title) for _, title, at, _, done in sorted(todos, key=lambda r: (r[2], -r[3]))
                   if not done and at <= todo_tail]
    dated_labels = sorted([*event_labels, *todo_labels], key=lambda r: r[0])
    labels = [f"倒数日  校验里程碑  {day.isoformat()}  还有 2 天"]
    for at, kind, label in dated_labels:
        local = datetime.fromtimestamp(at)
        labels.append(f"{kind}  {local.month}月{local.day}日 {local:%H:%M}  {label}")
    updated = datetime.fromtimestamp(todo_tail + 60)
    addition = f"待办  {updated.month}月{updated.day}日 {updated:%H:%M}  任务-随后写入"
    return labels, (date.today() + timedelta(days=1)).isoformat(), todo_tail + 60, addition


def assert_labels(control, expected):
    assert send(control, 0x18B, 0, 0) == len(expected)
    buffer = c.create_unicode_buffer(max(map(len, expected)) + 1)
    for index, label in enumerate(expected):
        assert send(control, 0x18A, index, 0) == len(label), (index, label)
        send(control, 0x189, index, c.addressof(buffer))
        assert buffer.value == label, (index, buffer.value, label)


@contextmanager
def opened(app, data, timings):
    env = os.environ | {"DESKKIT_UPCOMING_TIMINGS": str(timings)}
    with subprocess.Popen([app, "--preview-calendar", data], env=env) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            assert post(tray, 0x111, 10, 0)
            yield owned(process, "#32770", "桌面月历")
            assert post(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()


def trial(app, cli, count, repeat, diagnostic=True):
    with tempfile.TemporaryDirectory(prefix="DeskKit-upcoming-merge-") as tmp:
        data = Path(tmp)
        expected, tomorrow, new_due, new_label = seed(data, cli, count)
        timings = data / "timings.csv"
        phases = []

        def measured(phase, hwnd, message, command):
            begin = perf_counter()
            send(hwnd, message, command, 0)
            phases.append(dict(phase=phase, command_ms=round((perf_counter() - begin) * 1000, 4)))

        with opened(app, data, timings) as window:
            toggle, preview = child(window, 8), child(window, 10)
            assert not visible(preview)
            measured("expand", toggle, 0xf5, 0)
            assert visible(preview)
            assert_labels(preview, expected)
            selected = next(day for day in range(100, 142) if text(child(window, day)).startswith(tomorrow))
            for _ in range(repeat):
                measured("date_refresh", window, 0x111, selected)
            assert_labels(preview, expected)
            with closing(sqlite3.connect(data / "deskkit.db")) as db, db:
                db.execute("INSERT INTO todos(id,content,due_date,created_at) VALUES(?,?,?,?)",
                           ("new", "任务-随后写入", new_due, new_due))
            expected.append(new_label)
            measured("data_refresh", window, 0x111, selected)
            assert_labels(preview, expected)
        with opened(app, data, timings) as window:
            toggle, preview = child(window, 8), child(window, 10)
            assert not visible(preview)
            measured("reopen", toggle, 0xf5, 0)
            assert_labels(preview, expected)
        if diagnostic:
            readings = timings.read_text(encoding="utf-8").splitlines()
            for stage, line in zip(phases, readings, strict=True):
                allocated, elapsed = line.split(",")
                stage.update(allocated_bytes=int(allocated), refresh_ms=float(elapsed))
        return dict(updated_labels=len(expected), phases=phases)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--small", type=int, default=3, help="Rows per source in the small database")
    parser.add_argument("--large", type=int, default=6000, help="Rows per source in the large database")
    parser.add_argument("--pairs", type=int, default=3)
    parser.add_argument("--repeat", type=int, default=3)
    args = parser.parse_args()
    with args.out.open("x", encoding="utf-8") as stream:
        for size in (args.small, args.large):
            for pair in range(args.pairs):
                order = [("candidate", args.candidate)]
                if args.baseline:
                    order.insert(pair % 2, ("baseline", args.baseline))
                for name, app in order:
                    record = trial(app, args.cli, size, args.repeat, diagnostic=args.baseline is not None)
                    print(json.dumps(dict(pair=pair + 1, variant=name, size=size, **record)), file=stream, flush=True)
                    print(f"PASS pair={pair + 1} {name}: {record['updated_labels']} labels", flush=True)


if __name__ == "__main__":
    main()
