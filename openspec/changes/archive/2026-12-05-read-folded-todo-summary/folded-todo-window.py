"""Measure real AOT todo filtering and check the native row/count consistency."""
import argparse
from contextlib import closing
import ctypes as c
from datetime import date, datetime, time, timedelta
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import tempfile
from time import perf_counter, sleep

from calendar_window import api, child, is_window, owned, send, text
from ctypes import wintypes as w

visible = api("IsWindowVisible", w.BOOL, w.HWND)
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)


def fixture(data, cli, history):
    subprocess.run([cli, "--todo", data, "add", "default", "seed"],
                   check=True, stdout=subprocess.DEVNULL)
    (data / "settings.json").write_text(json.dumps({"widgets": {"todo_auto_collapse": True}}), encoding="utf-8")
    now = datetime.combine(date.today(), time(12))
    today = int(now.timestamp())
    tomorrow = int((now + timedelta(days=1)).timestamp())
    pending = [
        ("p1", None, "legacy null", None, None, today, None, 1),
        ("p2", "", "legacy empty", 0, 1, today, None, 1),
        ("p3", "work", "work urgent", 0, 3, tomorrow, "weekly", 2),
        ("p4", "default", "default priority", 0, 2, None, None, 2),
    ]
    groups, dates = [None, "", "default", "work", "history"], [today, tomorrow, None]
    completed = [
        (f"h{i:05}", groups[i % len(groups)], f"archive {i:05} " + "过往任务及交付记录" * 15, 1,
         (i % 3) + 1, dates[i % len(dates)], "weekly", i // 4)
        for i in reversed(range(history))
    ]
    with closing(sqlite3.connect(data / "deskkit.db")) as db, db:
        db.execute("DELETE FROM todos")
        db.execute("INSERT INTO todo_lists(name) VALUES('work'),('history'),('empty')")
        db.executemany("INSERT INTO todos(id,list_name,content,is_completed,priority,due_date,repeat_rule,created_at)"
                       " VALUES(?,?,?,?,?,?,?,?)", [*pending, *completed])
        db.executemany("INSERT INTO todo_dialog_reminders VALUES(?)", [(r[0],) for r in completed[::4]])
    return pending, completed, today


def list_text(control, message, index):
    buffer = c.create_unicode_buffer(512)
    assert send(control, message, index, c.addressof(buffer)) >= 0
    return buffer.value


def check_rows(listing, matches):
    assert send(listing, 0x18B, 0, 0) == len(matches)
    for index, task in enumerate(matches):
        assert task[2] in list_text(listing, 0x189, index), (index, task[0])


def ordered(items):
    return sorted(items, key=lambda row: (row[3] or 0, -(row[4] or 1), row[7]))


def trial(app, cli, count, diagnostic):
    with tempfile.TemporaryDirectory(prefix="DeskKit-fold-todo-") as tmp:
        data = Path(tmp)
        pending, completed, today = fixture(data, cli, count)
        readings = data / "reload.csv"
        stages = []
        env = os.environ | {"DESKKIT_TODO_FOLD_TIMINGS": str(readings)}

        def measure(phase, hwnd, message, command, payload=0):
            start = perf_counter()
            send(hwnd, message, command, payload)
            stages.append(dict(phase=phase, command_ms=round((perf_counter() - start) * 1000, 4)))

        with subprocess.Popen([app, "--preview-todos", data], env=env) as process:
            try:
                tray = owned(process, "DeskKit.Tray")
                measure("open", tray, 0x111, 7)
                window = owned(process, "#32770", "待办")
                listing, combo, fold = (child(window, identifier) for identifier in (104, 106, 110))

                def verify(visible_items, completed_count, expanded=False):
                    assert bool(visible(fold)) == bool(completed_count)
                    if completed_count:
                        verb = "收起" if expanded else "展开"
                        assert text(fold) == f"{verb}已完成（{completed_count}）", text(fold)
                    check_rows(listing, ordered(visible_items))

                verify(pending, count)
                choices = {list_text(combo, 0x148, i): i for i in range(send(combo, 0x146, 0, 0))}

                def select(phase, label):
                    send(combo, 0x14e, choices[label], 0)
                    measure(phase, window, 0x111, 0x10000 + 106, combo)

                select("today", "今日")
                verify([task for task in pending if task[5] == today],
                       sum(task[5] == today for task in completed))
                select("default", "默认清单")
                verify([task for task in pending if task[1] in (None, "", "default")],
                       sum(task[1] in (None, "", "default") for task in completed))
                select("history", "history")
                verify([], sum(task[1] == "history" for task in completed))
                select("empty", "empty")
                verify([], 0)
                select("completed", "已完成")
                # Read full strings in small runs. Large runs spot-check order and full count.
                assert send(listing, 0x18B, 0, 0) == count and not visible(fold)
                full = ordered(completed)
                for index in range(count) if count < 100 else (0, count // 2, count - 1):
                    assert full[index][2] in list_text(listing, 0x189, index)
                select("back", "全部")
                verify(pending, count)

                if not diagnostic:
                    # Exercise the normal editor while the historical rows remain folded.
                    assert send(listing, 0x186, 0, 0) == 0
                    assert post(window, 0x111, 109, 0)
                    editor = owned(process, "#32770", "编辑待办")
                    content = c.create_unicode_buffer("work updated")
                    assert send(child(editor, 102), 0x0C, 0, c.addressof(content))
                    assert post(editor, 0x111, 1, 0)
                    until = perf_counter() + 5
                    while is_window(editor) and perf_counter() < until:
                        sleep(.02)
                    assert not is_window(editor)
                    pending = [(r[:2] + (content.value,) + r[3:]) if r[0] == "p3" else r for r in pending]
                    verify(pending, count)
                    assert send(listing, 0x188, 0, 0) == 0

                # Toggle the completion state in the native list and verify collapsed refresh.
                index = next(i for i, task in enumerate(ordered(pending)) if task[0] == "p1")
                send(listing, 0x186, index, 0)
                measure("edit", listing, 0x100, 32, 1)
                verify([task for task in pending if task[0] != "p1"], count + 1)
                send(tray, 0x111, 2, 0)
                assert process.wait(timeout=5) == 0
            finally:
                if process.poll() is None:
                    process.kill()

        if diagnostic:
            samples = readings.read_text(encoding="utf-8").splitlines()
            for stage, line in zip(stages, samples, strict=True):
                allocated, elapsed = line.split(",")
                stage.update(allocated_bytes=int(allocated), reload_ms=float(elapsed))
        else:
            rows = subprocess.check_output([cli, "--todo", data, "list", "default"], encoding="utf-8")
            records = json.loads(rows)
            assert len(records) == sum(r[1] in (None, "", "default") for r in [*pending, *completed])
            assert any(r["Content"] == "legacy null" and r["Completed"] for r in records), records[:4]
        return stages


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--small", type=int, default=5)
    parser.add_argument("--large", type=int, default=12000)
    parser.add_argument("--pairs", type=int, default=4)
    args = parser.parse_args()
    with args.out.open("x", encoding="utf-8") as stream:
        for count in (args.small, args.large):
            for pair in range(args.pairs):
                variants = [("candidate", args.candidate)]
                if args.baseline:
                    variants.insert(pair % 2, ("baseline", args.baseline))
                for name, app in variants:
                    stages = trial(app, args.cli, count, diagnostic=args.baseline is not None)
                    print(json.dumps(dict(pair=pair + 1, variant=name, completed=count, stages=stages)),
                          file=stream, flush=True)
                    print(f"PASS pair={pair + 1} {name}: {count} completed", flush=True)


if __name__ == "__main__":
    main()
