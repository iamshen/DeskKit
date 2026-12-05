"""Check the statement plan and its count/row snapshot under a WAL writer."""
from contextlib import closing
from pathlib import Path
import re
import sqlite3
import tempfile

source = Path("src/DeskKit.Widgets/TodoStore.cs").read_text(encoding="utf-8")
columns = dict(re.findall(r'private const string (\w+) = """\n(.*?)""";', source, re.DOTALL))
sql = source.split("RevealCompleted) ReadFolded(", 1)[1].split('$"""', 1)[1].split('"""', 1)[0].format(**columns)
schema = re.search(r'internal const string Schema = """\n(.*?)""";', source, re.DOTALL)[1]
parameters = dict(view=0, default="default", list=None, day=10, next=20, reveal=None)

with tempfile.TemporaryDirectory(prefix="DeskKit-fold-snapshot-") as folder:
    path = Path(folder) / "fixture.db"
    with closing(sqlite3.connect(path)) as writer, closing(sqlite3.connect(path)) as reader:
        writer.execute("PRAGMA journal_mode=WAL")
        writer.executescript(schema)
        with writer:
            writer.executemany("INSERT INTO todos(id,list_name,content,is_completed,due_date,created_at)"
                               " VALUES(?,?,?,?,?,?)", [
                ("p1", "", "first", None, 10, 1),
                ("p2", None, "second", 0, 11, 2),
                ("h1", "default", "history", 1, 12, 3),
                ("h2", "work", "other history", 1, 20, 4),
            ])
        plans = [row[3] for row in reader.execute("EXPLAIN QUERY PLAN " + sql, parameters)]
        for line in plans:
            print(line)
        assert sum(plan == "SCAN todos" for plan in plans) == 1
        assert any("SEARCH todos USING INTEGER PRIMARY KEY" in plan for plan in plans)
        statement = reader.execute(sql, parameters)
        first = statement.fetchone()
        with writer:
            writer.execute("UPDATE todos SET is_completed=1 WHERE id='p2'")
            writer.execute("INSERT INTO todos(id,list_name,content,is_completed,due_date,created_at)"
                           " VALUES ('p3','work','new',0,12,5)")
        assert [(row[0], row[8]) for row in [first, *statement]] == [("p1", 2), ("p2", 2)]
        assert [(row[0], row[8]) for row in reader.execute(sql, parameters)] == [("p1", 3), ("p3", 3)]
        today = parameters | {"view": 1, "reveal": "h2"}
        assert [(row[0], row[8], row[9]) for row in reader.execute(sql, today)] == [("p1", 2, 0), ("p3", 2, 0)]
        folded = parameters | {"view": 3, "list": "default", "reveal": "p2"}
        assert [(row[0], row[8], row[9]) for row in reader.execute(sql, folded)] == [
            ("p1", 2, 1), ("p2", 2, 1), ("h1", 2, 1)]
        empty = parameters | {"view": 3, "list": "missing"}
        assert [(row[0], row[8], row[9]) for row in reader.execute(sql, empty)] == [(None, 0, 0)]
        print("PASS one source scan, snapshot across WAL writes, reveal and empty/filter boundaries")
