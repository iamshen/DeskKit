"""Check instrumented settings reads for two openings of one tray session."""
import argparse
import json
import os
import subprocess
import tempfile
import time
from importlib import import_module
from pathlib import Path

from calendar_window import child, is_window, owned, send, text
from settings_window import SEARCH, WIDGETS, select_page

post = import_module("rules-policy").post
parser = argparse.ArgumentParser()
parser.add_argument("app", type=Path)
parser.add_argument("reads", type=int)
args = parser.parse_args()

with tempfile.TemporaryDirectory() as temp:
    data = Path(temp)
    trace = data / "reads.txt"
    settings = data / "settings.json"
    settings.write_text("{}")
    env = dict(os.environ, DESKKIT_SETTINGS_READ_TRACE=str(trace))
    process = subprocess.Popen([args.app, "--preview-quick-search", data], env=env)
    try:
        tray = owned(process, "DeskKit.Tray")
        for enabled in (False, True):
            values = dict(search=dict(index_roots=[str(data)] if enabled else [], prefer_everything=enabled),
                          desktop=dict(detect_conflicts=enabled), widgets=dict(todo_auto_collapse=enabled))
            original = json.dumps(values).encode()
            settings.write_bytes(original)
            before = len(trace.read_text().splitlines()) if trace.exists() else 0
            assert post(tray, 0x111, 12, 0)
            dialog = owned(process, "#32770", "设置中心")
            assert send(child(dialog, 150), 0xF0, 0, 0) == enabled
            select_page(dialog, WIDGETS)
            assert send(child(dialog, 205), 0xF0, 0, 0) == enabled
            select_page(dialog, SEARCH)
            assert send(child(dialog, 109), 0xF0, 0, 0) == enabled
            assert text(child(dialog, 108)) == (str(data) if enabled else "")
            count = len(trace.read_text().splitlines()) - before
            assert count == args.reads, count
            print(f"read calls={count}, persisted flags={enabled}")
            assert post(dialog, 0x111, 2, 0)
            until = time.monotonic() + 5
            while is_window(dialog) and time.monotonic() < until:
                time.sleep(.02)
            assert not is_window(dialog) and settings.read_bytes() == original
        assert post(tray, 0x111, 2, 0) and process.wait(6) == 0
    finally:
        if process.poll() is None:
            process.kill()
            process.wait()
