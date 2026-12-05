"""Run the three native note-opening commands on paired safe-mounted AOT hosts."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import shutil
import sqlite3
import struct
import subprocess
import tempfile
import time
import zlib

from calendar_window import api, child, is_window, owned, process_windows, send, text
from portable_fixture import prepare_empty_layout


mounted = import_module("mounted-host-performance")
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
title = "星桥主键样本"
body = "还原后的便签正文，应保留两张原图。"
target = "selected-note"


def wait(check, message, timeout=8):
    deadline = time.perf_counter() + timeout
    while time.perf_counter() < deadline:
        if value := check():
            return value
        time.sleep(.001)
    raise AssertionError(message)


def note_window(process, caption):
    for window in process_windows(process.pid, "DeskKit.Note", caption):
        if visible(window) and visible(child(window, 302)):
            return window
    return None


def rows(window, control):
    listing = child(window, control)
    values = []
    for i in range(send(listing, 0x18B, 0, 0)):
        buffer = c.create_unicode_buffer(1024)
        send(listing, 0x189, i, c.addressof(buffer))
        values.append(buffer.value)
    return values


def png(color):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", 32, 32, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress((b"\x00" + bytes(color) * 32) * 32)) + chunk(b"IEND", b""))


def seed(data, peers):
    pairs = [("z.png", png((201, 53, 61))), ("a.png", png((50, 147, 204)))]
    files = data / "images"
    files.mkdir()
    for name, image in pairs:
        (files / name).write_bytes(image)
    images = json.dumps([f"images/{name}" for name, _ in pairs])
    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        db.executemany("""
            INSERT INTO notes(id,title,content_markdown,image_paths,pos_x,pos_y,width,height,created_at,updated_at)
            VALUES(?,?,?,'["images/fixture1.png","images/fixture2.png","images/fixture3.png"]',80,80,320,240,?,?)
            """, ((f"peer-{i:05d}", f"对照便签{i:05d}", "旧资料内容" * 107, i, i) for i in range(peers)))
        db.execute("""
            INSERT INTO notes(id,title,content_markdown,image_paths,pos_x,pos_y,width,height,created_at,updated_at)
            VALUES(?,?,?,?,80,80,330,245,50000,50000)
            """, (target, title, body, images))
        db.commit()
    return pairs


def get_text(control):
    value = c.create_unicode_buffer(1024)
    send(control, 0x0D, len(value), c.addressof(value))
    return value.value


def opened(process, caption, fire):
    start = time.perf_counter_ns()
    fire()
    hwnd = wait(lambda: note_window(process, caption), f"No visible note {caption}")
    send(hwnd, 0, 0, 0)
    return hwnd, (time.perf_counter_ns() - start) / 1e6


def close(hwnd):
    assert post(hwnd, 0x10, 0, 0)
    wait(lambda: not is_window(hwnd), "Note did not close")


def command(tray, number):
    assert post(tray, 0x111, number, 0)


def verify_note(note):
    editor, image = child(note, 302), child(note, 303)
    assert get_text(editor) == body
    assert visible(image) and text(image) == "查看图片 2/2"
    send(child(note, 304), 0xf5, 0, 0)
    assert text(image) == "查看图片 1/2"
    send(child(note, 305), 0xf5, 0, 0)
    assert text(image) == "查看图片 2/2"


def measure(binary, folder, peers):
    folder.mkdir()
    prepare_empty_layout(folder)
    (folder / "portable.flag").touch()
    data = folder / "data"
    (data / "settings.json").write_text('{"desktop":{"detect_conflicts":false},"search":{"index_roots":[],"prefer_everything":false}}',
                                       encoding="utf8")
    for file in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
        shutil.copy2(binary.with_name(file), folder / file)
    preference = mounted.desktop_icon_preference()
    with subprocess.Popen([folder / "DeskKit.exe", "--measure-mounted-host"], stdout=subprocess.DEVNULL) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            send(tray, 0, 0, 0)
            blank, _ = opened(process, "便签", lambda: command(tray, 9))
            close(blank)
            files = seed(data, peers)

            new_note, create_ms = opened(process, "便签", lambda: command(tray, 9))
            assert get_text(child(new_note, 302)) == ""
            close(new_note)

            command(tray, 11)
            search = owned(process, "#32770", "桌匣快捷搜索")
            query = c.create_unicode_buffer(title)
            assert send(child(search, 202), 0x0C, 0, c.addressof(query))
            wait(lambda: rows(search, 205) == [f"便签 · {title}"], "Search returned the wrong note", 15)
            selected, search_ms = opened(process, title, lambda: post(child(search, 202), 0x100, 13, 0))
            assert not is_window(search)
            verify_note(selected)

            assert post(selected, 0x112, 0x1100, 0)
            wait(lambda: not is_window(selected), "Move to recycle bin did not close the note")
            command(tray, 13)
            recycle = owned(process, "#32770", "便签回收站")
            assert rows(recycle, 101) == [f"{title} — {body}"]
            restored, restore_ms = opened(process, title, lambda: post(child(recycle, 1), 0xf5, 0, 0))
            assert not is_window(recycle)
            verify_note(restored)
            with closing(sqlite3.connect(data / "deskkit.db")) as db:
                found = db.execute("SELECT content_markdown,image_paths,is_deleted FROM notes WHERE id=?", (target,)).fetchone()
                assert found and found[0] == body and found[2] == 0
                assert json.loads(found[1]) == [f"images/{name}" for name, _ in files]
                assert all((data / "images" / name).read_bytes() == image for name, image in files)
            close(restored)
            command(tray, 2)
            assert process.wait(timeout=8) == 0
            assert mounted.desktop_icon_preference() == preference
            return dict(create_ms=create_ms, search_enter_ms=search_ms, recycle_restore_ms=restore_ms)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--pairs", type=int, default=3)
    parser.add_argument("--peers", type=int, default=12000)
    args = parser.parse_args()
    paths = {"baseline": args.baseline, "candidate": args.candidate}
    with tempfile.TemporaryDirectory(prefix="DeskKit-note-lookup-host-") as directory, args.output.open("x", encoding="utf8") as report:
        for pair in range(1, args.pairs + 1):
            order = tuple(paths) if pair % 2 else tuple(reversed(paths))
            for variant in order:
                measurements = measure(paths[variant], Path(directory) / f"{pair}-{variant}", args.peers)
                line = json.dumps(dict(pair=pair, variant=variant, peers=args.peers, **measurements))
                print(line, file=report, flush=True)
                print(line, flush=True)
    print("PASS native New Note, search Enter and recycle restoration with original images")


if __name__ == "__main__":
    main()
