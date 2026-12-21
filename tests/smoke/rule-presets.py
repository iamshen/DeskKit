"""Exercise the native preset picker without sending global input."""
import json
from importlib import import_module
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from portable_fixture import prepare_empty_layout
from calendar_window import api, child, send
from ctypes import wintypes as w

editor = import_module("rules-editor")
policy = editor.policy
enabled = api("IsWindowEnabled", w.BOOL, w.HWND)
cli = (policy.exe.with_name("deskkit-cli.exe") if len(sys.argv) > 1 else
       Path(__file__).resolve().parents[2] / "src/DeskKit.Cli/bin/Release/net11.0-windows/win-x64/publish/deskkit-cli.exe")


def exercise(process, tray):
    dialog = policy.open_settings(process, tray)
    for save in (False, True):
        window = editor.open_editor(process, dialog, 132, "新建分类规则")
        picker, add = child(window, 315), child(window, 316)
        assert send(picker, 0x146, 0, 0) == 3
        for mode in (3, 4, 2):
            send(child(window, 305), 0x14e, mode, 0)
            send(window, 0x111, (1 << 16) | 305, child(window, 305))
            assert all(bool(enabled(control)) == (mode == 2) for control in (child(window, 307), picker, add))
        editor.set_text(child(window, 307), "ZIP\r\n.custom")
        send(child(window, 303), 0x14e, 2, 0)
        for index in (0, 1, 2, 0):
            assert send(picker, 0x14e, index, 0) == index
            send(add, 0xf5, 0, 0)
        if not save:
            send(window, 0x111, 2, 0)
            assert not editor.list_text(dialog) and not rules.exists()
        else:
            editor.finish_editor(window)
    policy.close(process, dialog, 1)


with tempfile.TemporaryDirectory(prefix="DeskKit-rule-presets-") as temp:
    folder = Path(temp)
    prepare_empty_layout(folder)
    desktop = folder / "desktop"
    desktop.mkdir()
    rules = folder / "data" / "rules.json"
    for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
        shutil.copyfile(policy.exe.with_name(name), folder / name)
    (folder / "portable.flag").touch()
    with subprocess.Popen([folder / "DeskKit.exe"]) as host:
        try:
            tray = editor.owned(host, "DeskKit.Tray")
            exercise(host, tray)
            assert policy.post(tray, 0x111, 2, 0) and host.wait(timeout=5) == 0
        finally:
            if host.poll() is None:
                host.terminate()
                host.wait(timeout=5)
    rule, = json.loads(rules.read_text("utf8"))["rules"]
    values = rule["conditions"]["extensions"]
    assert values[:2] == [".ZIP", ".custom"] and len(set(map(str.lower, values))) == len(values) == 27
    for name in ("a.7z", "b.FLAC", "c.Mp4", "d.custom", "e.ZIP", "f.unknown"):
        (desktop / name).touch()
    rows = json.loads(subprocess.check_output([cli, "--preview-classification", desktop, "--rules", rules]))
    assert len(rows) == 6
    for row in rows:
        assert row["targetFenceId"] == ("fence-other" if row["name"] == "f.unknown" else "fence-images-02")
    print("PASS native add, cancel, mode, deduplication, saved extensions and CLI classification")
