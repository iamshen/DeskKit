"""Exercise real per-user MSI upgrade with previously opened Windows Sandbox data."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess

picture = import_module("installed-image-note-performance")
installed = picture.installed
probe = installed.probe


def digest(file):
    return sha256(file.read_bytes()).hexdigest()


def user_install():
    msi = c.WinDLL("msi")
    related = probe.native(msi, "MsiEnumRelatedProductsW", w.UINT, w.LPCWSTR, w.DWORD, w.DWORD, w.LPWSTR)
    info = probe.native(msi, "MsiGetProductInfoW", w.UINT, w.LPCWSTR, w.LPCWSTR, w.LPWSTR, c.POINTER(w.DWORD))
    upgrade_code = "{6D326D1A-302E-4B65-8365-67082DF71C05}"
    matches = []
    code = c.create_unicode_buffer(39)
    while (status := related(upgrade_code, 0, len(matches), code)) == 0:
        version = c.create_unicode_buffer(64)
        length = w.DWORD(len(version))
        assert info(code.value, "VersionString", version, c.byref(length)) == 0
        matches.append(dict(product=code.value, version=version.value))
    assert status == 259, status  # ERROR_NO_MORE_ITEMS
    assert len(matches) == 1, matches
    return matches[0]


def fingerprints(data):
    return {str(path.relative_to(data)): digest(path)
            for path in sorted(data.rglob("*")) if path.is_file()}


def read_records(data):
    uri = (data / "deskkit.db").as_uri() + "?mode=ro"
    with closing(sqlite3.connect(uri, uri=True)) as db:
        assert db.execute("PRAGMA quick_check").fetchone() == ("ok",)
        return {table: db.execute(query).fetchall() for table, query in (
            ("notes", "SELECT id,title,content_markdown FROM notes ORDER BY id"),
            ("todos", "SELECT id,list_name,content,is_completed FROM todos ORDER BY id"),
            ("events", "SELECT id,title,start_at,end_at FROM calendar_events ORDER BY id"),
        )}


def native_cli(exe, data, command, *args):
    return subprocess.check_output([exe, command, data, *args], encoding="utf-8").strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage", choices=("before", "after"))
    parser.add_argument("--sha256", required=True)
    parser.add_argument("--results", required=True, type=Path)
    args = parser.parse_args()
    assert os.environ.get("USERNAME", "").casefold() == "wdagutilityaccount"
    local, roaming = (Path(os.environ[key]) for key in ("LOCALAPPDATA", "APPDATA"))
    app = local / "Programs" / "DeskKit" / "DeskKit.exe"
    cli, data, cache = app.with_name("deskkit-cli.exe"), roaming / "DeskKit", local / "DeskKit"
    desktop = Path.home() / "DeskKitUpgradeDesktop"
    shortcut = roaming / "Microsoft" / "Windows" / "Start Menu" / "Programs" / "桌匣.lnk"
    registration = user_install()
    app_hash = digest(app)
    assert app_hash == args.sha256.lower() and shortcut.is_file()
    assert not app.with_name("portable.flag").exists()
    output = args.results / f"{args.stage}-upgrade.json"
    payload = dict(registration=registration, executable_sha256=app_hash, shortcut=shortcut.name)
    previous_dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous_dpi
    try:
        if args.stage == "before":
            assert registration["version"] == "1.0.18"
            installed.redirect_desktop(desktop)
            for index in range(12):
                (desktop / f"z{index:02d}.txt").write_text("DeskKit upgrade fixture", encoding="utf-8")
            installed.seed(cli, data, desktop)
            settings = data / "settings.json"
            configuration = json.loads(settings.read_text(encoding="utf-8"))
            configuration["widgets"] = dict(todo_auto_collapse=True)
            settings.write_text(json.dumps(configuration), encoding="utf-8")
            (data / "upgrade-user-data.txt").write_text("保留真实旧版资料", encoding="utf-8")
            original = desktop.parent / "DeskKitUpgrade.png"
            original.write_bytes(picture.fixture_png())
            note_id, = (note[0] for note in read_records(data)["notes"])
            native_cli(cli, data, "--note", "attach", note_id, original)
            todo_id = native_cli(cli, data, "--todo", "add", "旧版清单", "旧版已完成待办")
            native_cli(cli, data, "--todo", "done", todo_id)
            old = picture.reopen_picture(app, cache)
            picture.require_reopened_picture(old)
            attachment, = picture.stored_images(data)
            assert digest(attachment) == digest(original)
            payload.update(attachment_sha256=digest(attachment), reopen=old,
                           files=fingerprints(data), records=read_records(data))
        else:
            assert registration["version"] == "1.0.19"
            old = json.loads((args.results / "before-upgrade.json").read_text(encoding="utf-8"))
            assert old["registration"]["product"] != registration["product"]
            assert old["executable_sha256"] != app_hash
            files = fingerprints(data)
            assert files == old["files"], (files, old["files"])
            records = {name: [tuple(row) for row in rows] for name, rows in old["records"].items()}
            assert read_records(data) == records
            attachment, = picture.stored_images(data)
            assert digest(attachment) == old["attachment_sha256"]
            todo, = json.loads(native_cli(cli, data, "--todo", "list", "旧版清单"))
            assert todo["Content"] == "旧版已完成待办" and todo["Completed"]
            native_windows = installed.measure(app, cli, cache, desktop, terminate=False,
                                               inspect_restored_note=lambda note: picture.observe_note(note, True))
            assert native_windows["restored_note"]["combined_visible"]["center_hits_note"]
            assert read_records(data) == records
            payload.update(files_unchanged_by_msi=True, records_preserved=True, attachment_sha256=digest(attachment),
                           windows=native_windows)
        output.write_text(json.dumps(payload, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    finally:
        probe.probe["set_dpi"](previous_dpi)


if __name__ == "__main__":
    main()
