"""Run a freshly extracted portable bundle on a real Windows desktop with an empty layout."""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile
from zipfile import ZipFile

from portable_fixture import prepare_empty_layout
from calendar_window import owned, send

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("archive", type=Path)
args = parser.parse_args()
with tempfile.TemporaryDirectory(prefix="DeskKit 便携冒烟 ") as directory:
    target = Path(directory)
    with ZipFile(args.archive) as archive:
        assert archive.testzip() is None
        names = set(archive.namelist())
        assert {"DeskKit.exe", "DeskKit.Guard.exe", "deskkit-cli.exe", "e_sqlite3.dll", "portable.flag"} <= names
        assert all(Path(name).name == name and not name.lower().endswith(".pdb") for name in names)
        archive.extractall(target)
    prepare_empty_layout(target)
    cli = target / "deskkit-cli.exe"
    proc = subprocess.Popen([target / "DeskKit.exe"], cwd=target.parent)
    try:
        tray = owned(proc, "DeskKit.Tray")
        status = subprocess.check_output([cli, "--ping-host"], encoding="utf-8").strip()
        print("Host:", status)
        assert (target / "data").is_dir() and (target / "cache").is_dir()
        def todo(*args):
            return subprocess.check_output([cli, "--todo", target / "data", *args], encoding="utf-8").strip()
        todo("add", "default", "便携验证")
        assert "便携验证" in [task["Content"] for task in json.loads(todo("list", "default"))]
        assert (target / "data" / "deskkit.db").is_file()
        send(tray, 0x111, 7, 0)
        owned(proc, "#32770", "待办", descendants=True)
        send(tray, 0x111, 2, 0)
        assert proc.wait(timeout=5) == 0
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()
    subprocess.run(["pwsh", "-NoProfile", "-File", Path(__file__).with_name("icon-watchdog.ps1"),
                    "-Published", target], check=True)
print("PASS: ZIP payload, clean normal launch, portable directories, host pipe, SQLite and desktop todo panel")
