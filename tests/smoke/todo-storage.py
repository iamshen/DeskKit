"""Verify the Native AOT todo CLI against a disposable database."""
from contextlib import closing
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
print("add/list/done/repeat/reopen=passed other_table=preserved temporary_database=released")
