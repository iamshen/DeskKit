"""Count live ListBox items after collapse and verify refreshed contents on reopen."""
from pathlib import Path
from datetime import datetime, timedelta
import argparse
import json
import sqlite3
import subprocess
import tempfile
from calendar_window import child, owned, send

parser = argparse.ArgumentParser()
parser.add_argument("app", type=Path)
parser.add_argument("cli", type=Path)
parser.add_argument("--expected-hidden", type=int, required=True)
args = parser.parse_args()
with tempfile.TemporaryDirectory(prefix="DeskKit-collapsed-rows-") as folder:
    data = Path(folder)
    subprocess.run([args.cli, "--todo", data, "add", "default", "seed"], check=True, stdout=subprocess.DEVNULL)
    due = int((datetime.now() + timedelta(days=2)).timestamp())
    db = sqlite3.connect(data / "deskkit.db")
    try:
        with db:
            db.executemany("INSERT INTO todos(id,content,due_date,created_at) VALUES(?,?,?,?)",
                           ((str(i), f"task {i}", due + i, due) for i in range(12000)))
        with subprocess.Popen([args.app, "--preview-calendar", data]) as proc:
            try:
                tray = owned(proc, "DeskKit.Tray")
                send(tray, 0x111, 10, 0)
                window = owned(proc, "#32770", "桌面月历")
                toggle, rows = child(window, 8), child(window, 10)
                send(toggle, 0xf5, 0, 0)
                expanded = send(rows, 0x18b, 0, 0)
                send(toggle, 0xf5, 0, 0)
                hidden = send(rows, 0x18b, 0, 0)
                with db:
                    db.execute("DELETE FROM todos WHERE id='42'")
                send(toggle, 0xf5, 0, 0)
                reopened = send(rows, 0x18b, 0, 0)
                assert (expanded, hidden, reopened) == (12000, args.expected_hidden, 11999)
                print(json.dumps(dict(expanded=expanded, hidden=hidden, reopened=reopened)))
                send(tray, 0x111, 2, 0)
                assert proc.wait(timeout=5) == 0
            finally:
                if proc.poll() is None:
                    proc.kill()
    finally:
        db.close()
