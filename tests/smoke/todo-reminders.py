"""Verify the native tray timer and Shell acceptance with an isolated database."""
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, find, owned, owner, publish, root

app = root / "DeskKit.App" / publish / "DeskKit.exe"
cli = root / "DeskKit.Cli" / publish / "deskkit-cli.exe"
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
respond = api("SendMessageTimeoutW", c.c_ssize_t, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t,
              w.UINT, w.UINT, c.POINTER(c.c_size_t))


def read_receipts(database):
    with closing(sqlite3.connect(database)) as db:
        try:
            return set(db.execute("SELECT task_id,due_at FROM todo_reminder_receipts"))
        except sqlite3.OperationalError as error:
            if "no such table" not in str(error):
                raise
            return set()


def wait_for_receipts(database, expected):
    deadline = time.monotonic() + 9
    while time.monotonic() < deadline:
        if read_receipts(database) == expected:
            return
        time.sleep(.04)
    raise AssertionError((expected, read_receipts(database)))


@contextmanager
def preview(data):
    with subprocess.Popen([app, "--preview-todo-reminders", data], stdout=subprocess.PIPE, text=True) as process:
        try:
            hwnd = owned(process, "DeskKit.Tray")
            yield process, hwnd
        finally:
            if process.poll() is None:
                process.kill()


def stop(process, hwnd, expected_lines):
    panel = None
    while panel := find(None, panel, "#32770", "待办"):
        pid = w.DWORD()
        owner(panel, c.byref(pid))
        assert pid.value != process.pid
    assert post(hwnd, 0x111, 2, 0)
    output, _ = process.communicate(timeout=4)
    assert process.returncode == 0
    assert output.splitlines() == expected_lines, output


with tempfile.TemporaryDirectory(prefix="DeskKit-todo-reminders-") as temp:
    data = Path(temp) / "data"
    database = data / "deskkit.db"
    with preview(data) as (process, hwnd):
        time.sleep(5.3)
        assert not data.exists()
        stop(process, hwnd, [])

    task_ids = {}
    for content in ["missed while closed", "due during monitoring", "completed", "undated", "still in future"]:
        result = subprocess.check_output([cli, "--todo", data, "add", "smoke", content], encoding="utf-8")
        task_ids[content] = result.strip()
    with preview(data) as (process, hwnd), closing(sqlite3.connect(database)) as locked:
        locked.execute("BEGIN EXCLUSIVE")
        assert post(hwnd, 0x113, 0xCE01, 0)
        time.sleep(.15)
        assert respond(hwnd, 0, 0, 0, 2, 1000, c.byref(c.c_size_t())), "Tray blocked behind database writer"
        stop(process, hwnd, [])
    first = task_ids["missed while closed"]
    second = task_ids["due during monitoring"]
    now = int(time.time())
    with closing(sqlite3.connect(database)) as db, db:
        db.execute("UPDATE todos SET due_date=? WHERE id=?", (now - 30, first))
        db.execute("UPDATE todos SET due_date=? WHERE id=?", (now + 2, second))
        db.execute("UPDATE todos SET due_date=?, is_completed=1 WHERE id=?", (now - 10, task_ids["completed"]))
        db.execute("UPDATE todos SET due_date=? WHERE id=?", (now + 120, task_ids["still in future"]))

    first_delivery = {(first, now - 30), (second, now + 2)}
    with preview(data) as (process, hwnd):
        # Both tasks have matured before triggering this timer; release the writer while this host stays open.
        with closing(sqlite3.connect(database)) as locked:
            locked.execute("BEGIN EXCLUSIVE")
            time.sleep(max(0, now + 2 - time.time()) + .1)
            assert post(hwnd, 0x113, 0xCE01, 0)
            time.sleep(.2)
            assert respond(hwnd, 0, 0, 0, 2, 1000, c.byref(c.c_size_t()))
            locked.rollback()
        wait_for_receipts(database, first_delivery)
        stop(process, hwnd, ["todo-reminders delivered=2"])

    with preview(data) as (process, hwnd):
        time.sleep(5.3)
        assert read_receipts(database) == first_delivery
        new_deadline = int(time.time()) + 1
        with closing(sqlite3.connect(database)) as db, db:
            db.execute("UPDATE todos SET due_date=? WHERE id=?", (new_deadline, first))
        wait_for_receipts(database, first_delivery | {(first, new_deadline)})
        stop(process, hwnd, ["todo-reminders delivered=1"])

    saved = first_delivery | {(first, new_deadline)}
    popup_task = task_ids["undated"]
    popup_deadline = int(time.time()) - 10
    with closing(sqlite3.connect(database)) as db, db:
        db.execute("UPDATE todos SET due_date=? WHERE id=?", (popup_deadline, popup_task))
        db.execute("INSERT INTO todo_dialog_reminders(task_id) VALUES (?)", (popup_task,))
    with preview(data) as (process, hwnd):
        time.sleep(.4)
        dialog = owned(process, "#32770", "DeskKit · 待办提醒")
        assert read_receipts(database) == saved
        assert post(find(dialog, None, "Button", None), 0xf5, 0, 0)
        wait_for_receipts(database, saved | {(popup_task, popup_deadline)})
        stop(process, hwnd, ["todo-reminders delivered=1"])

print("PASS: timer with closed panel, Shell accepted due batch, real modal reminder, restart dedup, changed deadline, complete/undated/future excluded")
