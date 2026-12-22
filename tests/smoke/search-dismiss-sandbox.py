"""Run in a disposable Windows Sandbox: search-dismiss-sandbox.py <portable payload directory>."""
import ctypes as c
from importlib import import_module
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from portable_fixture import prepare_empty_layout

probe = import_module("search-process-residency-sandbox")


def check(payload):
    assert os.environ["USERNAME"] == "WDAGUtilityAccount"
    external, thread = probe.focus_probe()
    try:
        with tempfile.TemporaryDirectory(prefix="DeskKit-focus-") as directory:
            home = Path(directory)
            for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
                shutil.copy2(payload / name, home / name)
            (home / "portable.flag").touch()
            prepare_empty_layout(home)
            files = home / "files"
            files.mkdir()
            (files / "focus-fixture.txt").touch()
            (home / "data/settings.json").write_text(json.dumps({"search": {
                "prefer_everything": False, "index_roots": [str(files)]}}), encoding="utf-8")
            with subprocess.Popen([home / "DeskKit.exe"]) as host:
                try:
                    tray = probe.owned(host, "DeskKit.Tray")
                    # Tray creation precedes hotkey registration. Wait for the message pump.
                    reply = c.c_size_t()
                    assert probe.mounted.respond(tray, 0, 0, 0, 2, 5000, c.byref(reply))
                    for focus_list in (False, True):
                        print(f"Opening search, focus_list={focus_list}", flush=True)
                        probe.hotkey()
                        panel = probe.owned(host, "#32770", "DeskKit 快捷搜索")
                        probe.mounted.wait_for(lambda: probe.actual_focus(panel), "Missing initial edit focus")
                        probe.fixture.lookup(panel, "focus-fixture", ".txt")
                        if focus_list:
                            listing = probe.child(panel, 205)
                            probe.send(panel, 0x28, listing, 1)
                            state = probe.Gui(size=c.sizeof(probe.Gui))
                            assert probe.gui_info(probe.owner(panel, None), c.byref(state)) and state.focus == listing
                        left, top, _, _ = probe.mounted.bounds(external)
                        point = probe.w.POINT(left + 95, top + 18)
                        assert probe.ancestor(probe.hit(point), 2) == external
                        probe.move_cursor(point.x, point.y)
                        probe.mouse_event(2, 0, 0, 0, 0)
                        probe.mouse_event(4, 0, 0, 0, 0)
                        probe.mounted.wait_for(lambda: probe.foreground() == external, "External window never activated")
                        probe.mounted.wait_for(lambda: not probe.is_window(panel), "Search survived focus loss")
                    probe.hotkey()
                    panel = probe.owned(host, "#32770", "DeskKit 快捷搜索")
                    probe.mounted.wait_for(lambda: probe.actual_focus(panel), "Reopened search has no edit focus")
                    probe.key(probe.VK_ESCAPE)
                    probe.mounted.wait_for(lambda: not probe.is_window(panel), "Search survived Escape")
                    assert probe.mounted.post(tray, 0x111, 2, 0) and host.wait(5) == 0
                finally:
                    if host.poll() is None:
                        host.kill()
                        host.wait()
    finally:
        probe.mounted.post(external, 0x10, 0, 0)
        thread.join(3)


if __name__ == "__main__":
    check(Path(sys.argv[1]))
    print("PASS: input and results dismissed on real external click; reopen and Escape")
