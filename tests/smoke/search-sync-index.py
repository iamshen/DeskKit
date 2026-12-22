"""Deliver quick successive live-sync snapshots while the real search index is building."""
import argparse
from contextlib import closing
import ctypes as c
from importlib import import_module
import json
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time

from calendar_window import child, is_window, owned, publish, root, send, text
from settings_window import WIDGETS, select_page

worker = import_module("recent-worker")
processes = import_module("search-process-residency-sandbox")


def profile(folder, share):
    folder.mkdir(exist_ok=True)
    (folder / "settings.json").write_text(json.dumps({
        "widgets": {"sync_directory": str(share)},
        "search": {"index_roots": [], "prefer_everything": False},
    }), encoding="utf-8")


def prepare_packets(app, cli, source, share, versions):
    identifier = subprocess.check_output([cli, "--todo", source, "add", "default", versions[0]], encoding="utf8").strip()
    outbox = share / "DeskKit-Widgets"
    seen = set()
    for content in versions:
        with closing(sqlite3.connect(source / "deskkit.db")) as database:
            database.execute("UPDATE todos SET content=? WHERE id=?", (content, identifier))
            database.commit()
        with subprocess.Popen([app, "--preview-widget-sync", source]) as process:
            try:
                dialog = owned(process, "#32770", "设置中心")
                select_page(dialog, WIDGETS)
                send(dialog, 0x111, 203, 0)
                assert text(child(dialog, 204)) == "已发布本机快照。"
                assert worker.post(dialog, 0x111, 2, 0) and process.wait(5) == 0
            finally:
                if process.poll() is None:
                    process.kill()
        current = set(outbox.glob("snapshot-*.zip"))
        packet, = current - seen
        seen = current
        yield packet


def deliver(packet, inbox, data, expected):
    staging = inbox / "partially-copied.tmp"
    shutil.copyfile(packet, staging)
    staging.rename(inbox / packet.name)

    def imported():
        path = (data / "deskkit.db").as_uri() + "?mode=ro"
        try:
            with closing(sqlite3.connect(path, uri=True, timeout=.01)) as database:
                return database.execute("SELECT content FROM todos").fetchall() == [(expected,)]
        except sqlite3.OperationalError as error:
            if (error.sqlite_errorcode & 255) in (sqlite3.SQLITE_CANTOPEN, sqlite3.SQLITE_BUSY, sqlite3.SQLITE_LOCKED):
                return False
            raise

    worker.wait_for(imported, f"Live import did not commit {expected}")


def results(panel):
    listing = child(panel, 205)
    rows = []
    for index in range(send(listing, 0x18B, 0, 0)):
        show = c.create_unicode_buffer(512)
        assert send(listing, 0x189, index, c.addressof(show)) >= 0
        rows.append(show.value)
    return rows


def exercise(app, data, inbox, packets, versions, expect_overlap):
    held = {}
    with subprocess.Popen([app, "--preview-widget-sync-live", data]) as host:
        try:
            tray = owned(host, "DeskKit.Tray")

            def hold_worker():
                def try_hold():
                    for pid, name in processes.process_tree(host.pid).items():
                        if pid == host.pid or pid in held or name.casefold() != "deskkit.exe":
                            continue
                        handle = worker.open_process(0x00100001, False, pid)
                        if handle:
                            if worker.pause_child(pid) > 0 and worker.wait(handle, 0) == 258:
                                held[pid] = handle
                                return handle
                            worker.close(handle)
                    return None

                return worker.wait_for(try_hold, "Could not hold test-owned Recent worker", 1)

            deliver(packets[0], inbox, data, versions[0])
            assert worker.post(tray, 0x111, 11, 0)
            first = hold_worker()
            panel = owned(host, "#32770", "DeskKit 快捷搜索")
            query = c.create_unicode_buffer("Snapshot ")
            assert send(child(panel, 202), 0x0C, 0, c.addressof(query))

            deliver(packets[1], inbox, data, versions[1])
            second = hold_worker()
            overlap = worker.wait(first, 500) == 258
            print(f"First superseded Recent worker still alive after its replacement: {overlap}", flush=True)
            assert overlap == expect_overlap, "Superseded build was not cancelled"
            assert worker.wait(second, 0) == 258

            deliver(packets[2], inbox, data, versions[2])
            overlap = worker.wait(second, 500) == 258
            print(f"Second superseded Recent worker still alive after its replacement: {overlap}", flush=True)
            assert overlap == expect_overlap, "Second superseded build was not cancelled"
            worker.wait_for(lambda: results(panel) == [f"待办 · {versions[2]}"],
                            "Newest widget data did not replace older search results")
            assert is_window(panel)

            deliver(packets[3], inbox, data, versions[3])
            latest = hold_worker()
            assert worker.post(panel, 0x10, 0, 0)
            worker.wait_for(lambda: not is_window(panel), "Search panel did not close")
            assert worker.wait(latest, 1000) == 0, "Closing search left the current index worker"
            assert all(worker.wait(handle, 1000) == 0 for handle in held.values())

            assert worker.post(tray, 0x111, 11, 0)
            reopened = owned(host, "#32770", "DeskKit 快捷搜索")
            assert send(child(reopened, 202), 0x0C, 0, c.addressof(query))
            worker.wait_for(lambda: results(reopened) == [f"待办 · {versions[3]}"],
                            "Reopened search did not show the newest synchronized data")
            assert worker.post(reopened, 0x10, 0, 0)
            assert worker.post(tray, 0x111, 2, 0) and host.wait(5) == 0
        finally:
            for handle in held.values():
                if worker.wait(handle, 0) == 258:
                    worker.terminate(handle, 99)
                    worker.wait(handle, 2000)
                worker.close(handle)
            if host.poll() is None:
                host.kill()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, default=root / "DeskKit.App" / publish / "DeskKit.exe")
    parser.add_argument("--cli", type=Path, default=root / "DeskKit.Cli" / publish / "deskkit-cli.exe")
    parser.add_argument("--expect-overlap", action="store_true", help="Reproduce the old behavior before the fix")
    args = parser.parse_args()
    versions = [f"Snapshot {word}" for word in ("initial", "middle", "newest", "after reopen")]
    with tempfile.TemporaryDirectory(prefix="DeskKit-search-live-sync-") as directory:
        base = Path(directory)
        send_root, receive_root = base / "outgoing", base / "incoming"
        send_root.mkdir()
        inbox = receive_root / "DeskKit-Widgets"
        inbox.mkdir(parents=True)
        source, data = base / "source", base / "profile"
        profile(source, send_root)
        data.mkdir()
        worker.create_fixture(data)
        profile(data, receive_root)
        packets = list(prepare_packets(args.app, args.cli, source, send_root, versions))
        exercise(args.app, data, inbox, packets, versions, args.expect_overlap)
    print("PASS: successive live revisions, newest search results, worker cleanup and reopen")


if __name__ == "__main__":
    main()
