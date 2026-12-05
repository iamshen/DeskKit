from contextlib import closing
from importlib import import_module
from pathlib import Path
import runpy
import sqlite3
import sys
import tempfile

from calendar_window import child, send
from hashlib import sha256

fixture = runpy.run_path('openspec/changes/archive/2026-12-05-merge-calendar-upcoming/upcoming-window-probe.py')
pixels = import_module('fence-material').pixels
app, cli = map(Path, sys.argv[1:])
with tempfile.TemporaryDirectory(prefix='DeskKit-upcoming-pixels-') as temp:
    data = Path(temp)
    labels, tomorrow, due, extra = fixture['seed'](data, cli, 3)
    with fixture['opened'](app, data, data/'unused') as hwnd:
        toggle, rows = child(hwnd, 8), child(hwnd, 10)
        send(toggle, 0xf5, 0, 0)
        before = pixels(rows)
        with closing(sqlite3.connect(data/'deskkit.db')) as db, db:
            db.execute("UPDATE calendar_events SET title='WWWWWWWW' WHERE id='00000'")
        send(hwnd, 0x111, 3, 0)
        assert fixture['visible'](rows)
        updated = [label.replace('日程-00000','WWWWWWWW') for label in labels]
        assert updated != labels
        fixture['assert_labels'](rows, updated)
        after = pixels(rows)
        assert before[:2] == after[:2] and before[2] != after[2]
        print('ListBox pixel hashes:', sha256(before[2]).hexdigest(), sha256(after[2]).hexdigest())
