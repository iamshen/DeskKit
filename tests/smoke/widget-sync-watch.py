"""Use real Windows directory notifications and a clean restart in temporary profiles."""
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, child, owned, publish, root, send, text
from settings_window import WIDGETS, select_page

app = root / "DeskKit.App" / publish / "DeskKit.exe"
cli = root / "DeskKit.Cli" / publish / "deskkit-cli.exe"
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
send_text = c.WinDLL("user32").SendMessageW
send_text.restype = c.c_ssize_t
send_text.argtypes = [w.HWND, w.UINT, c.c_size_t, w.LPCWSTR]


def profile(directory, shared):
    directory.mkdir()
    (directory / "settings.json").write_text(json.dumps({"widgets": {"sync_directory": str(shared)}}), encoding="utf-8")


def add(directory, title):
    subprocess.run([cli, "--todo", directory, "add", "default", title], check=True, stdout=subprocess.DEVNULL)


def todos(directory):
    with closing(sqlite3.connect(directory / "deskkit.db")) as database:
        return [row[0] for row in database.execute("SELECT content FROM todos ORDER BY rowid")]


def stop_window(process, hwnd):
    assert post(hwnd, 0x111, 2, 0)
    assert process.wait(timeout=6) == 0


def publish_revision(source):
    with subprocess.Popen([app, "--preview-widget-sync", source]) as process:
        try:
            window = owned(process, "#32770", "设置中心")
            select_page(window, WIDGETS)
            send(window, 0x111, 203, 0)
            assert text(child(window, 204)) == "已发布本机快照。"
            stop_window(process, window)
        finally:
            if process.poll() is None:
                process.kill()


@contextmanager
def watch(directory):
    with subprocess.Popen([app, "--preview-widget-sync-watch", directory]) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            yield process, tray
            stop_window(process, tray)
        finally:
            if process.poll() is None:
                process.kill()


def await_pending(directory):
    marker = directory / ".widget-sync-pending.json"
    deadline = time.monotonic() + 8
    while time.monotonic() < deadline:
        if marker.exists():
            return json.loads(marker.read_text(encoding="utf-8"))
        time.sleep(.05)
    raise AssertionError(f"No import scheduled for {directory}")


with tempfile.TemporaryDirectory(prefix="DeskKit-widget-sync-watch-") as temporary:
    base = Path(temporary)
    arrival = base / "arrival"
    arrival.mkdir()
    source = base / "source"
    destination = base / "destination"
    profile(source, arrival)
    profile(destination, arrival)

    add(source, "first published")
    with watch(destination):
        time.sleep(.4)
        assert not (arrival / "DeskKit-Widgets").exists()
        publish_revision(source)
        assert await_pending(destination)["ExpectedContent"] is None
        assert not (destination / "deskkit.db").exists()

    with watch(destination):
        assert todos(destination) == ["first published"]
        add(source, "remote update")
        publish_revision(source)
        assert await_pending(destination)["ExpectedContent"] is not None
        assert todos(destination) == ["first published"]

    with watch(destination):
        assert todos(destination) == ["first published", "remote update"]
        add(destination, "local concurrent change")
        add(source, "third remote update")
        publish_revision(source)
        time.sleep(1.2)
        assert not (destination / ".widget-sync-pending.json").exists()
        assert todos(destination) == ["first published", "remote update", "local concurrent change"]

    empty = base / "empty source"
    other = base / "temporarily offline"
    other.mkdir()
    profile(empty, other)
    observed = base / "changed settings"
    profile(observed, other)
    other.rmdir()
    with watch(observed) as (process, tray):
        time.sleep(.4)
        assert not (observed / ".widget-sync-pending.json").exists()
        other.mkdir()
        add(empty, "new source from returning directory")
        publish_revision(empty)
        before_clear = await_pending(observed)
        assert before_clear["Folder"] == str(other / "DeskKit-Widgets")

        assert post(tray, 0x111, 12, 0)
        panel = owned(process, "#32770", "设置中心")
        select_page(panel, WIDGETS)
        assert send_text(child(panel, 201), 0xC, 0, "")
        send(panel, 0x111, 1, 0)
        add(empty, "old folder after clearing")
        publish_revision(empty)
        time.sleep(1.2)
        assert await_pending(observed)["Version"] == before_clear["Version"]
        assert not (observed / "deskkit.db").exists()
    with watch(observed):
        assert not (observed / "deskkit.db").exists()
        assert not (observed / ".widget-sync-pending.json").exists()

print("PASS: real folder creation and file rename, background import scheduling, safe restart, conflict retention, local offline recovery and clearing")
