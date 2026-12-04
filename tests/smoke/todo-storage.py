"""Verify the Native AOT todo CLI against a disposable database."""
from contextlib import closing
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta
from pathlib import Path
import json
import sqlite3
import subprocess
import tempfile

exe = Path(__file__).resolve().parents[2] / "src/DeskKit.Cli/bin/Release/net11.0-windows/win-x64/publish/deskkit-cli.exe"
with tempfile.TemporaryDirectory(prefix="DeskKit-todos-") as directory:
    database = Path(directory) / "deskkit.db"
    with closing(sqlite3.connect(database)) as connection, connection:
        connection.execute("CREATE TABLE untouched(value)")
        connection.execute("INSERT INTO untouched VALUES(17)")

    def run(*args):
        return subprocess.check_output([exe, "--todo", directory, *args], encoding="utf-8").strip()

    identifier = run("add", "工作", "核对清单")
    assert json.loads(run("list", "工作")) == [
        {"Id": identifier, "ListName": "工作", "Content": "核对清单", "Completed": False}
    ]
    for action, expected in [("done", True), ("done", True), ("open", False)]:
        run(action, identifier)
        assert json.loads(run("list", "工作"))[0]["Completed"] == expected
    assert json.loads(run("list", "私人")) == []
    with closing(sqlite3.connect(database)) as connection:
        assert connection.execute("SELECT value FROM untouched").fetchone() == (17,)
        assert connection.execute("SELECT completed_at FROM todos").fetchone() == (None,)

    now = datetime.now()
    for rule, first, step in [("daily", now + timedelta(days=1), 1), ("weekly", now - timedelta(days=10), 7)]:
        source = run("add", "周期", rule)
        first = first.replace(second=0, microsecond=0)
        expected = first + timedelta(days=step)
        while expected <= now:
            expected += timedelta(days=step)
        with closing(sqlite3.connect(database)) as connection, connection:
            connection.execute("UPDATE todos SET priority=3,due_date=?,repeat_rule=? WHERE id=?", (int(first.timestamp()), rule, source))
        with ThreadPoolExecutor(max_workers=2) as workers:
            list(workers.map(lambda _: run("done", source), range(2)))
        run("open", source)
        run("done", source)
        with closing(sqlite3.connect(database)) as connection:
            original = connection.execute("SELECT is_completed FROM todos WHERE id=?", (source,)).fetchone()
            next_round = connection.execute("SELECT is_completed,due_date,priority,repeat_rule FROM todos WHERE id<>? AND content=?", (source, rule)).fetchall()
            assert original == (1,)
            assert next_round == [(0, int(expected.timestamp()), 3, rule)], next_round
print("add/list/done/reopen=passed daily/weekly=passed concurrent/duplicate-completion=passed other_table=preserved")
