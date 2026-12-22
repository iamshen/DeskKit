"""Deliver snapshots to the production live-sync coordinator in a disposable native host."""
import argparse
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
from datetime import datetime
import json
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import api, child, is_window, owned, publish, root, send, text
from portable_fixture import prepare_empty_layout
from settings_window import WIDGETS, select_page

app = root / "DeskKit.App" / publish / "DeskKit.exe"
cli = root / "DeskKit.Cli" / publish / "deskkit-cli.exe"
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--mounted", action="store_true", help="Use the normal entry point with an empty portable layout.")
parser.add_argument("--package", type=Path, help="Extracted portable ZIP containing both executables and SQLite.")
args = parser.parse_args()
if args.package:
    package = args.package.resolve()
    for name in ("DeskKit.exe", "deskkit-cli.exe", "DeskKit.Guard.exe", "e_sqlite3.dll", "portable.flag"):
        if not (package / name).is_file():
            parser.error(f"Incomplete portable package: missing {name}")
    app = package / "DeskKit.exe"
    cli = package / "deskkit-cli.exe"


def await_result(predicate, label):
    end = time.monotonic() + 10
    while time.monotonic() < end:
        if predicate():
            return
        time.sleep(.05)
    raise AssertionError(label)


def command(*arguments):
    return subprocess.check_output([cli, *arguments], encoding="utf-8").strip()


def profile(location, share):
    location.mkdir(exist_ok=True)
    (location / "settings.json").write_text(
        json.dumps({"widgets": {"sync_directory": str(share), "todo_auto_collapse": True}}), encoding="utf-8")


@contextmanager
def native(*launch):
    with subprocess.Popen(launch) as process:
        try:
            yield process
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()


def publish_revision(source):
    with native(app, "--preview-widget-sync", source) as process:
        panel = owned(process, "#32770", "设置中心")
        select_page(panel, WIDGETS)
        send(panel, 0x111, 203, 0)
        assert text(child(panel, 204)) == "已发布本机快照。", text(child(panel, 204))
        send(panel, 0x111, 2, 0)


def deliver(outbox, inbox):
    packets = [entry for entry in outbox.glob("snapshot-*.zip") if not (inbox / entry.name).exists()]
    assert len(packets) == 1, packets
    incoming = inbox / "partially-copied.tmp"
    shutil.copyfile(packets[0], incoming)
    incoming.rename(inbox / packets[0].name)


def set_text(hwnd, value):
    buffer = c.create_unicode_buffer(value)
    assert send(hwnd, 0x0C, 0, c.addressof(buffer))


def contents(hwnd, message, index=256):
    buffer = c.create_unicode_buffer(256)
    assert send(hwnd, message, index, c.addressof(buffer)) >= 0
    return buffer.value


def list_items(hwnd):
    return [contents(hwnd, 0x189, index) for index in range(send(hwnd, 0x18B, 0, 0))]


with tempfile.TemporaryDirectory(prefix="DeskKit-widget-sync-live-") as temporary:
    base = Path(temporary)
    shared_source = base / "sender share"
    shared_target = base / "receiver share"
    inbox = shared_target / "DeskKit-Widgets"
    outbox = shared_source / "DeskKit-Widgets"
    shared_source.mkdir()
    inbox.mkdir(parents=True)
    source, target = base / "sender", base / "receiver"
    if args.mounted:
        portable = target
        portable.mkdir()
        for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
            shutil.copy2(app.with_name(name), portable / name)
        (portable / "portable.flag").touch()
        prepare_empty_layout(portable)
        target = portable / "data"
    profile(source, shared_source)
    profile(target, shared_target)
    database = target / "deskkit.db"
    pending = target / ".widget-sync-pending.json"
    note = command("--note", source, "add", "同步便签", "original note body")
    command("--todo", source, "add", "default", "original todo")
    publish_revision(source)
    deliver(outbox, inbox)

    launch = [portable / "DeskKit.exe"] if args.mounted else [app, "--preview-widget-sync-live", target]
    with native(*launch) as process:
        tray = owned(process, "DeskKit.Tray")
        initial_note = owned(process, "DeskKit.Note", "同步便签", descendants=args.mounted)
        assert contents(child(initial_note, 302), 0x0D) == "original note body"
        send(tray, 0x111, 7, 0)
        todo = owned(process, "#32770", "待办", descendants=args.mounted)
        todo_input, todo_list = child(todo, 102), child(todo, 104)
        assert send(todo_list, 0x186, 0, 0) == 0  # LB_SETCURSEL on the original task
        send(tray, 0x111, 10, 0)
        calendar = owned(process, "#32770", "桌面月历", descendants=args.mounted)
        event_list = child(calendar, 6)
        assert todo_input and todo_list and event_list

        now = int(datetime.now().replace(hour=13, minute=0, second=0).timestamp())
        command("--event", source, "add", "incoming event", str(now), str(now + 600))
        command("--note", source, "edit", note, "更新的同步便签", "incoming note body")
        incoming_id = command("--todo", source, "add", "default", "incoming todo")
        with closing(sqlite3.connect(source / "deskkit.db")) as writer:
            writer.execute("UPDATE todos SET priority=3 WHERE id=?", (incoming_id,))
            writer.commit()
        publish_revision(source)

        assert post(calendar, 0x111, 7, 0)
        editor = owned(process, "#32770", "新建日程")
        field = child(editor, 200)
        set_text(field, "unsaved calendar draft")
        with closing(sqlite3.connect(database)) as reader:
            assert reader.execute("PRAGMA journal_mode=WAL").fetchone() == ("wal",)
            reader.execute("BEGIN")
            assert reader.execute("SELECT count(*) FROM todos").fetchone() == (1,)
            deliver(outbox, inbox)
            await_result(pending.is_file, "no live import waiting")
            time.sleep(1.0)
            assert pending.is_file() and contents(field, 0x0D) == "unsaved calendar draft", (
                pending.is_file(), contents(field, 0x0D), list_items(todo_list), list_items(event_list))
            assert list_items(todo_list) == ["未完成：original todo"] and not list_items(event_list)
            assert post(editor, 0x111, 2, 0)
            await_result(lambda: any("incoming todo" in row for row in list_items(todo_list)), "running todo did not refresh")
            refreshed = list_items(todo_list)
            selected = send(todo_list, 0x188, 0, 0)  # LB_GETCURSEL
            assert selected == 1 and refreshed[selected] == "未完成：original todo", (selected, refreshed)
            await_result(lambda: any("incoming event" in row for row in list_items(event_list)),
                         "running calendar did not refresh")
            updated_note = owned(process, "DeskKit.Note", "更新的同步便签", descendants=args.mounted)
            assert contents(child(updated_note, 302), 0x0D) == "incoming note body"
            assert reader.execute("SELECT count(*) FROM todos").fetchone() == (1,)
            assert (target / "deskkit.db-wal").is_file()
            reader.rollback()
            assert reader.execute("SELECT count(*) FROM todos").fetchone() == (2,)

        assert post(todo, 0x111, 109, 0)
        details = owned(process, "#32770", "编辑待办")
        assert contents(child(details, 102), 0x0D) == "original todo"
        assert post(details, 0x111, 2, 0)
        await_result(lambda: not is_window(details), "todo editor did not close")

        completed_id = command("--todo", source, "add", "default", "third incoming todo")
        command("--todo", source, "done", completed_id)
        publish_revision(source)
        set_text(todo_input, "unsaved todo draft")
        assert post(tray, 0x111, 11, 0)
        search = owned(process, "#32770", "DeskKit 快捷搜索")
        set_text(child(search, 202), "third incoming todo")
        assert not list_items(child(search, 205))
        note_body = child(updated_note, 302)
        send(note_body, 0x010D, 0, 0)  # WM_IME_STARTCOMPOSITION
        deliver(outbox, inbox)
        await_result(pending.is_file, "third revision was not queued")
        time.sleep(1.0)
        assert pending.is_file() and contents(todo_input, 0x0D) == "unsaved todo draft"
        set_text(todo_input, "")
        time.sleep(1.0)
        assert pending.is_file() and contents(note_body, 0x0D) == "incoming note body"
        send(note_body, 0x010E, 0, 0)  # WM_IME_ENDCOMPOSITION
        await_result(lambda: any("third incoming todo" in row for row in list_items(child(search, 205))),
                     "open search results did not refresh")
        fold = child(todo, 110)
        assert text(fold) == "展开已完成（1）"
        assert all("third incoming todo" not in row for row in list_items(todo_list))
        assert is_window(search)
        send(search, 0x10, 0, 0)
        send(fold, 0xf5, 0, 0)
        assert "已完成：third incoming todo" in list_items(todo_list)

        command("--todo", source, "add", "default", "competing remote todo")
        publish_revision(source)
        set_text(todo_input, "unsaved todo draft")
        deliver(outbox, inbox)
        await_result(pending.is_file, "competing revision was not queued")
        with closing(sqlite3.connect(database)) as writer:
            writer.execute("BEGIN IMMEDIATE")
            writer.execute("UPDATE todos SET content='local concurrent write' WHERE content='original todo'")
            set_text(todo_input, "")
            time.sleep(1.4)
            assert pending.is_file()
            writer.commit()
        await_result(lambda: not pending.exists(), "conflicting pending marker was not resolved")
        with closing(sqlite3.connect(database)) as readback:
            rows = readback.execute("SELECT content FROM todos ORDER BY rowid").fetchall()
            assert rows == [("local concurrent write",), ("incoming todo",), ("third incoming todo",)], rows
        assert len(list(inbox.glob("snapshot-*.zip"))) == 4
        assert len(list((target / "widget-sync-recovery").glob("*.db"))) == 2
        assert post(tray, 0x111, 2, 0)

print(f"PASS: {'normal portable host' if args.mounted else 'isolated native preview'}; live arrival, "
      "open note/todo/calendar/search refresh, dialog and input drafts, WAL reader, concurrent writer, and recovery")
