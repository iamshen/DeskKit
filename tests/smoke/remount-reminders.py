"""Restart the normal portable host while its old reminder reader is waiting on SQLite."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time
from zipfile import ZipFile

from calendar_window import api, find, is_window, owned, process_windows, send
from portable_fixture import prepare_empty_layout

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)

def wait(check, seconds, failure):
    until = time.monotonic() + seconds
    while time.monotonic() < until:
        if check():
            return
        time.sleep(.025)
    raise AssertionError(failure)

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("archive", type=Path)
args = parser.parse_args()
with tempfile.TemporaryDirectory(prefix="DeskKit-remount-reminders-") as directory:
    home = Path(directory)
    with ZipFile(args.archive) as archive:
        assert sorted(archive.namelist()) == sorted(("DeskKit.exe", "DeskKit.Guard.exe", "deskkit-cli.exe",
                                                     "e_sqlite3.dll", "portable.flag"))
        archive.extractall(home)
    prepare_empty_layout(home)
    data = home / "data"
    todo = subprocess.check_output([home / "deskkit-cli.exe", "--todo", data, "add", "default", "restart fixture"],
                                   encoding="utf-8").strip()
    # The dialog stays visible until we acknowledge it, allowing us to count deliveries.
    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        db.execute("INSERT INTO todo_dialog_reminders(task_id) VALUES (?)", (todo,))
        db.commit()
        with subprocess.Popen([home / "DeskKit.exe"], cwd=home) as proc:
            try:
                old = owned(proc, "DeskKit.Tray")
                # Verify that the normal host can service messages before holding the lock.
                send(old, 0, 0, 0)
                db.execute("BEGIN EXCLUSIVE")
                deadline = int(time.time()) - 10
                db.execute("UPDATE todos SET due_date=? WHERE id=?", (deadline, todo))
                assert post(old, 0x113, 0xCE01, 0)
                time.sleep(.2)
                assert post(old, 0x111, 1, 0)
                wait(lambda: not is_window(old), 3, "Old tray did not close during database contention")
                db.commit()
                new = owned(proc, "DeskKit.Tray")
                assert new != old
                assert post(new, 0x113, 0xCE01, 0)
                dialog = owned(proc, "#32770", "DeskKit · 待办提醒")
                assert post(find(dialog, None, "Button", None), 0xF5, 0, 0)
                def receipt():
                    try:
                        return db.execute("SELECT task_id,due_at FROM todo_reminder_receipts").fetchall() == [(todo, deadline)]
                    except sqlite3.OperationalError as error:
                        if "no such table" not in str(error):
                            raise
                        return False
                wait(receipt, 5, "New host did not record the reminder")
                assert post(new, 0x113, 0xCE01, 0)
                time.sleep(.4)
                assert not process_windows(proc.pid, "#32770", "DeskKit · 待办提醒")
                assert post(new, 0x111, 2, 0) and proc.wait(timeout=5) == 0
                print("PASS: old tray released while locked; new tray delivered and recorded the reminder once")
            finally:
                if proc.poll() is None:
                    proc.kill()
                    proc.wait()
