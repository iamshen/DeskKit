"""Exercise quiet settings and both native delivery paths with isolated data."""
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, owned, publish, root

app = root / "DeskKit.App" / publish / "DeskKit.exe"
cli = root / "DeskKit.Cli" / publish / "deskkit-cli.exe"
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
send = api("SendMessageW", c.c_ssize_t, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
control = api("GetDlgItem", w.HWND, w.HWND, c.c_int)
get_style = api("GetWindowLongW", c.c_long, w.HWND, c.c_int)
visible = api("IsWindowVisible", w.BOOL, w.HWND)


def wait_for(check):
    deadline = time.monotonic() + 15
    while time.monotonic() < deadline:
        if check():
            return
        time.sleep(.05)
    raise AssertionError("Timed out waiting for reminder UI or receipt")


@contextmanager
def preview(kind, data):
    with subprocess.Popen([app, f"--preview-{kind}", data], stdout=subprocess.PIPE) as process:
        try:
            hwnd = owned(process, "DeskKit.Tray")
            yield process, hwnd
            assert post(hwnd, 0x111, 2, 0)
            assert process.wait(timeout=4) == 0
        finally:
            if process.poll() is None:
                process.kill()


def read_text(hwnd):
    text = c.create_unicode_buffer(256)
    assert send(hwnd, 0x0D, len(text), c.addressof(text))  # WM_GETTEXT
    return text.value


def sound_option(process, tray):
    assert post(tray, 0x111, 12, 0)
    dialog = owned(process, "#32770", "设置中心")
    wait_for(lambda: visible(dialog))
    pages = control(dialog, 112)
    send(pages, 0x186, 3, 0)
    send(dialog, 0x111, 0x10070, pages)
    option = control(dialog, 206)
    wait_for(lambda: visible(option))
    assert read_text(option) == "提醒提示音"
    return dialog, option


def receipts(data, table):
    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        try:
            return db.execute(f"SELECT count(*) FROM {table}").fetchone()[0]
        except sqlite3.OperationalError as error:
            if "no such table" not in str(error):
                raise
            return 0


def assert_quiet_dialog(process, title, body, data, table):
    dialog = owned(process, "#32770", title)
    wait_for(lambda: visible(control(dialog, 200)))
    message = control(dialog, 200)
    assert body in read_text(message)
    assert get_style(message, -16) & 0x0800  # ES_READONLY
    assert receipts(data, table) < 2
    button = control(dialog, 1)
    assert read_text(button) == "确定"
    assert post(button, 0xf5, 0, 0)
    wait_for(lambda: receipts(data, table) == 2)


with tempfile.TemporaryDirectory(prefix="DeskKit-reminder-sound-") as temp:
    data = Path(temp)
    settings = data / "settings.json"
    settings.write_text(json.dumps({"widgets": {"todo_auto_collapse": True}}), encoding="utf-8")
    with preview("todo-reminders", data) as (process, tray):
        dialog, option = sound_option(process, tray)
        assert send(option, 0xf0, 0, 0) == 1  # BM_GETCHECK
        send(option, 0xf1, 0, 0)  # BM_SETCHECK
        assert post(dialog, 0x111, 1, 0)
        wait_for(lambda: not visible(dialog))
        assert json.loads(settings.read_text(encoding="utf-8"))["widgets"] == {
            "todo_auto_collapse": True, "reminder_sound": False,
        }
        tasks = [
            subprocess.check_output([cli, "--todo", data, "add", "smoke", body], encoding="utf-8").strip()
            for body in ("Quiet todo popup", "Quiet todo notification")
        ]
        with closing(sqlite3.connect(data / "deskkit.db")) as db, db:
            deadline = int(time.time()) - 2
            db.execute("UPDATE todos SET due_date=? WHERE id IN (?,?)", (deadline, *tasks))
            db.execute("INSERT INTO todo_dialog_reminders(task_id) VALUES (?)", (tasks[0],))
        assert_quiet_dialog(process, "桌匣 · 待办提醒", "Quiet todo popup", data, "todo_reminder_receipts")

    with preview("calendar", data) as (process, tray):
        dialog, option = sound_option(process, tray)
        assert send(option, 0xf0, 0, 0) == 0
        assert post(dialog, 0x111, 2, 0)
        wait_for(lambda: not visible(dialog))
        now = int(time.time())
        for mode in ("dialog", "toast"):
            subprocess.run([cli, "--event", data, "add", f"Quiet calendar {mode}", str(now + 61),
                            str(now + 121), "1", mode, "-", "meeting"], check=True, capture_output=True)
        assert_quiet_dialog(process, "桌匣 · 日程提醒", "Quiet calendar dialog", data, "calendar_reminder_receipts")

print("PASS: native sound setting defaults on, applies live, persists; quiet todo/calendar dialogs, Shell receipts, unrelated setting preserved")
