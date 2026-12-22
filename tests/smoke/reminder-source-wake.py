"""Exercise real timer wakeups after CLI transactions and atomic DB replacement."""

import argparse
from contextlib import closing
from importlib import import_module
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import child, is_window, owned, process_windows

mounted = import_module("mounted-host-performance")


def cli_call(cli, data, *arguments):
    return subprocess.check_output([cli, arguments[0], data, *arguments[1:]], encoding="utf-8").strip()


def event_after(cli, data, title, seconds):
    due = int(time.time()) + seconds
    identity = cli_call(cli, data, "--event", "add", title, str(due), str(due + 90), "0", "dialog", "-", "work")
    return identity, due


def query(database, sql, params=()):
    try:
        with closing(sqlite3.connect(database.as_uri() + "?mode=ro", uri=True, timeout=.05)) as db:
            return db.execute(sql, params).fetchall()
    except sqlite3.OperationalError:
        return None


def dialog_at(process, title, due):
    matches = lambda: process_windows(process.pid, "#32770", "DeskKit · " + title)
    while time.time() < due - .1:
        assert not matches(), "The reminder was delivered before its deadline"
        time.sleep(.04)
    def visible_reminders():
        return [candidate for candidate in matches()
                if mounted.visible(candidate) and mounted.visible(child(candidate, 200))]

    window, = mounted.wait_for(visible_reminders, f"{title} not delivered by its next ordinary tick", seconds=6)
    delay = time.time() - due
    assert -.2 <= delay <= 5.85, delay
    assert mounted.post(window, 0x111, 1, child(window, 1))
    mounted.wait_for(lambda: not is_window(window), f"The {title} reminder did not close")
    return round(delay * 1000, 2)


def exercise(app, cli, data):
    data.mkdir()
    layout = {"version": 2, "displays": [{"device_id": "reminders",
              "resolution": {"width": 1920, "height": 1080}, "fences": []}]}
    (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
    (data / "settings.json").write_text('{"widgets":{"reminder_sound":false}}', encoding="utf-8")
    cli_call(cli, data, "--note", "add", "提醒测试便签", "空缓存应保留该表")
    database = data / "deskkit.db"
    with subprocess.Popen([app], cwd=app.parent) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            if note := mounted.wait_for(lambda: next(iter(process_windows(
                    process.pid, "DeskKit.Note", "提醒测试便签")), None), "The host did not restore the note"):
                mounted.close_panel(note)
            time.sleep(5.75)
            names = "SELECT name FROM sqlite_schema WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name"
            assert query(database, names) == [("notes",)]
            event_after(cli, data, "明天的日程", 86400)
            time.sleep(5.75)  # Let the timer observe the distant deadline before the earlier write.
            first, due = event_after(cli, data, "CLI 后来创建的日程", 7)
            first_latency = dialog_at(process, "日程提醒", due)
            seen = "SELECT instance_start FROM calendar_reminder_receipts WHERE event_id=?"
            mounted.wait_for(lambda: query(database, seen, (first,)) == [(due,)], "Calendar receipt missing")
            time.sleep(5.25)
            assert not process_windows(process.pid, "#32770", "DeskKit · 日程提醒"), "Duplicate calendar reminder"

            todo = cli_call(cli, data, "--todo", "add", "default", "外部未来待办")
            todo_due = int(time.time()) + 7
            with closing(sqlite3.connect(database)) as external:
                external.execute("DELETE FROM calendar_events WHERE id=?", (first,))
                external.execute("UPDATE todos SET due_date=? WHERE id=?", (todo_due, todo))
                external.execute("INSERT INTO todo_dialog_reminders VALUES (?)", (todo,))
                external.commit()
            todo_latency = dialog_at(process, "待办提醒", todo_due)
            mounted.wait_for(lambda: query(database,
                "SELECT due_at FROM todo_reminder_receipts WHERE task_id=?", (todo,)) == [(todo_due,)],
                "Todo receipt missing")
            time.sleep(5.25)
            assert not process_windows(process.pid, "#32770", "DeskKit · 待办提醒"), "Duplicate todo reminder"

            with closing(sqlite3.connect(database)) as external:
                external.execute("DELETE FROM calendar_events")
                external.execute("DELETE FROM todos")
                external.commit()
            time.sleep(5.75)
            with tempfile.TemporaryDirectory(prefix="DeskKit-reminder-replacement-", dir=data.parent) as staged:
                staging = Path(staged)
                old = database.stat()
                replacement = staging / database.name
                shutil.copyfile(database, replacement)
                second, second_due = event_after(cli, staging, "同步换库后的未来日程", 7)
                os.utime(replacement, ns=(old.st_atime_ns, old.st_mtime_ns))
                assert replacement.stat().st_size == old.st_size
                assert replacement.stat().st_mtime_ns == old.st_mtime_ns
                replacement.replace(database)
            replaced_latency = dialog_at(process, "日程提醒", second_due)
            mounted.wait_for(lambda: query(database, seen, (second,)) == [(second_due,)],
                             "Receipt missing after the atomic replacement")
            with closing(sqlite3.connect(database)) as external:
                assert external.execute("PRAGMA journal_mode=WAL").fetchone()[0] == "wal"
                external.execute("DELETE FROM calendar_events")
                external.commit()
                time.sleep(5.75)
                wal, wal_due = event_after(cli, data, "WAL 中的未来日程", 7)
                assert database.with_name(database.name + "-wal").is_file()
                wal_latency = dialog_at(process, "日程提醒", wal_due)
                mounted.wait_for(lambda: query(database, seen, (wal,)) == [(wal_due,)], "WAL receipt missing")
            assert mounted.post(tray, 0x111, 2, 0) and process.wait(5) == 0
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
    return dict(cli_event_ms=first_latency, external_todo_ms=todo_latency, atomic_replacement_ms=replaced_latency,
                wal_event_ms=wal_latency, replacement_size=old.st_size, replacement_mtime_preserved=True, no_note_side_effect=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--app", type=Path)
    parser.add_argument("--cli", type=Path)
    args = parser.parse_args()
    if args.app and args.cli:
        with tempfile.TemporaryDirectory(prefix="DeskKit-reminder-regression-") as directory:
            home = Path(directory)
            for source in (args.app, *args.app.parent.glob("*.dll")):
                shutil.copyfile(source, home / source.name)
            (home / "portable.flag").touch()
            result = exercise(home / args.app.name, args.cli.resolve(), home / "data")
    else:
        assert not args.app and not args.cli and os.environ.get("USERNAME","").casefold()=="wdagutilityaccount"
        app = Path(os.environ["LOCALAPPDATA"]) / "Programs/DeskKit/DeskKit.exe"
        data = Path(os.environ["APPDATA"]) / "DeskKit"
        result = exercise(app, app.with_name("deskkit-cli.exe"), data)
    args.output.write_text(json.dumps(result) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
