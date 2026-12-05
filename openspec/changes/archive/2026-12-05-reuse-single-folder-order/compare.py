"""Compare native product folder snapshots byte-for-byte in disposable roots."""
from pathlib import Path
import ctypes
import json
import random
import subprocess
import sys
import tempfile

before, after, output = map(Path, sys.argv[1:])
with tempfile.TemporaryDirectory(prefix="DeskKit-order-") as temp, output.open("x", encoding="utf8") as log:
    home = Path(temp)
    for count in (12, 4096):
        root = home / str(count)
        root.mkdir()
        indices = list(range(count))
        random.Random(15).shuffle(indices)
        for i in indices:
            suffix = (".txt", ".md", ".zip")[i % 3]
            (root / f"{'A' if i % 2 else 'a'}{i:05}{suffix}").write_bytes(bytes(i % 23))
        hidden = root / "hidden.txt"
        hidden.touch()
        assert ctypes.windll.kernel32.SetFileAttributesW(str(hidden), 2)
        other = root / "subfolder"
        other.mkdir()
        (other / "same.txt").touch()
        configs = [("Name", False, False, [root])] * 4 + [
            ("Name", False, True, [root]), ("Name", True, False, [root]), ("Name", False, False, [root, other, root]),
            ("Time", True, False, [root]), ("Size", False, False, [root]), ("Type", True, False, [root]),
            ("Manual", False, False, [root]), ("Name", False, False, [root, home/"missing"])]
        for n,(sort, desc, filtered, roots) in enumerate(configs):
            snapshots = []
            metrics = {}
            for exe in ((before,after) if n % 2 == 0 else (after,before)):
                rows, stats = home / "rows.txt", home / "stats.txt"
                subprocess.run([exe,"--folder-order-probe",rows,stats,sort,str(desc),str(filtered),*roots],check=True)
                snapshots.append(rows.read_bytes())
                allocation, ms = stats.read_text().split()
                metrics["baseline" if exe == before else "candidate"] = [int(allocation),float(ms)]
            assert snapshots[0] == snapshots[1] and b"hidden.txt" not in snapshots[0]
            if sort == "Name" and not desc and not filtered and roots == [root]:
                assert len(snapshots[0].splitlines()) == count + 1
            print(json.dumps(dict(files=count, trial=n, sort=sort, descending=desc, filtered=filtered, sources=len(roots), **metrics)),file=log)
