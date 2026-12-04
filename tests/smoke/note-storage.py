"""Exercise note persistence with separate Native AOT processes in a temporary data directory."""
import base64
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile

exe = Path(__file__).resolve().parents[2] / "src/DeskKit.Cli/bin/Release/net11.0-windows/win-x64/publish/deskkit-cli.exe"
with tempfile.TemporaryDirectory(prefix="DeskKit-notes-") as directory:
    data = Path(directory) / "data"
    png = Path(directory) / "原图.png"
    png.write_bytes(base64.b64decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/KXkAAAAASUVORK5CYII="))

    def run(*args):
        return subprocess.check_output([exe, "--note", data, *args], encoding="utf-8").strip()

    ident = run("add", "第一张", "旧正文")
    other = run("add", "另一张", "保持原样")
    with closing(sqlite3.connect(data / "deskkit.db")) as db, db:
        db.execute("UPDATE notes SET image_paths=NULL,is_deleted=NULL WHERE id=?", (ident,))
    run("edit", ident, "工作", "**摘要**\n- [ ] 检查")
    run("move", ident, "虚拟副屏", "-40", "120", "400", "260")
    with ThreadPoolExecutor(2) as pool:
        paths = list(pool.map(lambda _: run("attach", ident, str(png)), range(2)))
    assert len(set(paths)) == 2
    for relative in paths:
        assert Path(relative).parts[0] == "images" and (data / relative).read_bytes() == png.read_bytes()
    run("trash", ident)
    assert [item["Id"] for item in json.loads(run("list"))] == [other]
    note, = json.loads(run("list", "trash"))
    assert note["Deleted"] and set(note["Images"]) == set(paths)
    assert subprocess.run([exe, "--note", data, "attach", ident, png], capture_output=True).returncode != 0
    assert len(list((data / "images").iterdir())) == 2
    run("restore", ident)
    restored = next(item for item in json.loads(run("list")) if item["Id"] == ident)
    assert restored["Markdown"] == "**摘要**\n- [ ] 检查" and restored["Bounds"] == {
        "Display": "虚拟副屏", "X": -40, "Y": 120, "Width": 400, "Height": 260}
    assert not restored["Deleted"] and set(restored["Images"]) == set(paths)
print("notes=2 concurrent_originals=2 rollback=clean markdown/monitor/trash/restore=passed")
