"""Compare an unchanged refresh of the same on-disk SQLite contents in baseline and candidate."""
from contextlib import closing
import argparse
import ctypes
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile

parser = argparse.ArgumentParser()
parser.add_argument("baseline", type=Path)
parser.add_argument("candidate", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
with tempfile.TemporaryDirectory(prefix="DeskKit-overlapping-roots-") as temp:
    home = Path(temp).resolve()
    root = home / "root"
    branch = root / "Projects"
    deep = branch / "Archive"
    hidden = root / "Hidden"
    sibling = root / "Projects2"
    for folder in (deep, hidden, sibling):
        folder.mkdir(parents=True)
    assert ctypes.windll.kernel32.SetFileAttributesW(str(hidden), 2)
    cache = root / "cache"
    cache.mkdir()
    (cache / "private.txt").touch()
    (hidden / "explicit-only.txt").touch()
    (sibling / "prefix-match.txt").touch()
    (sibling / "Projects").touch()
    for number in range(6000):
        ((deep if number % 2 else branch) / f"sample-{number}.txt").touch()

    def rows():
        with closing(sqlite3.connect((cache / "search-files.db").as_uri() + "?mode=ro", uri=True)) as connection:
            return connection.execute("select file_path,is_directory from indexed_files order by file_path").fetchall()

    def run(app, roots):
        return float(subprocess.check_output([app, cache, *roots], text=True).strip())

    outcomes = []
    for nested in (False, True):
        # Hidden is an explicit root even when its parent enumeration skips it.
        roots = [root, hidden, cache]
        if nested:
            roots += [deep, branch]
        run(args.baseline, roots)
        original = rows()
        run(args.candidate, roots)
        assert rows() == original
        expected = {str(path): int(path.is_dir()) for path in root.rglob("*")
                    if path != cache and cache not in path.parents and path != hidden}
        assert dict(original) == expected
        for pair in range(3):
            order = (args.baseline, args.candidate) if pair % 2 == 0 else (args.candidate, args.baseline)
            for app in order:
                ms = run(app, roots if pair % 2 == 0 else roots[::-1])
                assert rows() == original
                outcomes.append(dict(nested=nested, pair=pair+1, candidate=app == args.candidate, rows=len(original), ms=ms))
    args.output.write_text(json.dumps(outcomes, indent=2) + "\n", encoding="utf-8")
