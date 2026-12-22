"""Exercise the native sync settings and restart with two disposable profiles."""
import base64
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time
import zipfile

from calendar_window import child, find, owned, publish, root, send, text
from settings_window import WIDGETS, select_page

app = root / "DeskKit.App" / publish / "DeskKit.exe"
cli = root / "DeskKit.Cli" / publish / "deskkit-cli.exe"
send_text = c.WinDLL("user32").SendMessageW
send_text.restype = c.c_ssize_t
send_text.argtypes = [w.HWND, w.UINT, c.c_size_t, w.LPCWSTR]


def command(*arguments):
    return subprocess.check_output([cli, *arguments], encoding="utf-8").strip()


def rows(database, query):
    with closing(sqlite3.connect(database)) as connection:
        return connection.execute(query).fetchall()


@contextmanager
def settings(data, expected_error=None):
    with subprocess.Popen([app, "--preview-widget-sync", data]) as process:
        try:
            if expected_error:
                error = owned(process, "#32770", "轻办公同步")
                static = None
                messages = []
                while static := find(error, static, "Static", None):
                    messages.append(text(static))
                assert expected_error in messages, messages
                send(find(error, None, "Button", None), 0xf5, 0, 0)
            try:
                dialog = owned(process, "#32770", "设置中心")
            except RuntimeError:
                error = owned(process, "#32770", "轻办公同步")
                static = None
                messages = []
                while static := find(error, static, "Static", None):
                    messages.append(text(static))
                raise AssertionError(messages)
            yield dialog
            send(dialog, 0x111, 2, 0)
            assert process.wait(timeout=4) == 0
        finally:
            if process.poll() is None:
                process.kill()


def sync(dialog, directory, expected):
    select_page(dialog, WIDGETS)
    assert send_text(child(dialog, 201), 0xC, 0, str(directory))
    send(dialog, 0x111, 203, 0)
    status = text(child(dialog, 204))
    assert status == expected, status


with tempfile.TemporaryDirectory(prefix="DeskKit-widget-sync-") as temporary:
    path = Path(temporary)
    first = path / "first"
    second = path / "second"
    shared = path / "共享文件夹"
    shared.mkdir()
    managed = shared / "DeskKit-Widgets"
    managed.mkdir()
    sentinel = shared / "personal.txt"
    sentinel.write_bytes(b"unrelated original")
    ignored = managed / "upload.partial"
    ignored.write_bytes(b"other incomplete file")
    first.mkdir()
    (first / "settings.json").write_text(json.dumps({"other": 17, "widgets": {"future": True}}), encoding="utf-8")
    (first / "layout.json").write_bytes(b"unrelated local layout")
    initial = command("--todo", first, "add", "default", "original todo")
    note = command("--note", first, "add", "original note", "with picture")
    png = path / "fixture.png"
    pixels = base64.b64decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jcaQAAAAASUVORK5CYII=")
    png.write_bytes(pixels)
    picture = command("--note", first, "attach", note, png)
    now = int(time.time()) + 3600
    event = command("--event", first, "add", "original event", str(now), str(now + 60))

    with closing(sqlite3.connect(first / "deskkit.db")) as wal:
        assert wal.execute("PRAGMA journal_mode=WAL").fetchone() == ("wal",)
        wal.execute("CREATE TABLE legacy(value)")
        wal.execute("INSERT INTO legacy(value) VALUES ('wal commit')")
        wal.commit()
        assert (first / "deskkit.db-wal").is_file()
        with settings(first) as dialog:
            sync(dialog, shared, "已发布本机快照。")
    manifest_files = sorted(managed.glob("snapshot-*.zip"))
    assert len(manifest_files) == 1
    with zipfile.ZipFile(manifest_files[0]) as archive:
        assert set(archive.namelist()) == {"manifest.json", "deskkit.db", picture}
        assert archive.read(picture) == pixels
    preferences = json.loads((first / "settings.json").read_text(encoding="utf-8"))
    assert preferences == {"other": 17, "widgets": {"future": True, "sync_directory": str(shared)}}

    with settings(second) as dialog:
        sync(dialog, shared, "已找到新快照。下次启动 DeskKit 时导入。")
        assert not (second / "deskkit.db").exists()
    with settings(second) as dialog:
        sync(dialog, shared, "本机和同步目录已一致。")
    assert rows(second / "deskkit.db", "SELECT id,content FROM todos") == [(initial, "original todo")]
    assert rows(second / "deskkit.db", "SELECT id,title FROM notes") == [(note, "original note")]
    assert rows(second / "deskkit.db", "SELECT id,title FROM calendar_events") == [(event, "original event")]
    assert rows(second / "deskkit.db", "SELECT value FROM legacy") == [("wal commit",)]
    assert (second / picture).read_bytes() == pixels

    update = command("--todo", first, "add", "default", "new revision")
    with settings(first) as dialog:
        sync(dialog, shared, "已发布本机快照。")
    with settings(second) as dialog:
        sync(dialog, shared, "已找到新快照。下次启动 DeskKit 时导入。")
    with settings(second) as dialog:
        assert rows(second / "deskkit.db", "SELECT id FROM todos ORDER BY rowid") == [(initial,), (update,)]
    backup = next((second / "widget-sync-recovery").glob("*.db"))
    assert rows(backup, "SELECT id FROM todos ORDER BY rowid") == [(initial,)]

    left = command("--todo", first, "add", "default", "left edits")
    right = command("--todo", second, "add", "default", "right edits")
    with settings(first) as dialog:
        sync(dialog, shared, "已发布本机快照。")
    with settings(second) as dialog:
        sync(dialog, shared, "有冲突。两端数据和快照均已保留。")
        sync(dialog, shared, "有冲突。两端数据和快照均已保留。")
    assert rows(first / "deskkit.db", "SELECT id FROM todos ORDER BY rowid") == [(initial,), (update,), (left,)]
    assert rows(second / "deskkit.db", "SELECT id FROM todos ORDER BY rowid") == [(initial,), (update,), (right,)]
    assert len(list(managed.glob("snapshot-*.zip"))) == 4
    assert {sentinel.read_bytes(), ignored.read_bytes(), (first / "layout.json").read_bytes()} == {
        b"unrelated original", b"other incomplete file", b"unrelated local layout"
    }

    changing = path / "third"
    other_shared = path / "second share"
    other_shared.mkdir()
    with settings(first) as dialog:
        sync(dialog, other_shared, "已发布本机快照。")
    with settings(changing) as dialog:
        sync(dialog, other_shared, "已找到新快照。下次启动 DeskKit 时导入。")
    late = command("--todo", changing, "add", "default", "created after import was queued")
    with settings(changing, "本机数据在登记导入后发生变化，两端版本均已保留。"):
        assert rows(changing / "deskkit.db", "SELECT id FROM todos") == [(late,)]
        assert not (changing / ".widget-sync-pending.json").exists()
    assert len(list((other_shared / "DeskKit-Widgets").glob("snapshot-*.zip"))) == 1

print("PASS: native settings, WAL-consistent DB and original image, restart import/update, local recovery, divergent versions and late edits preserved")
