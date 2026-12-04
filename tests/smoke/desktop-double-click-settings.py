"""Verify the desktop double-click preference from the native settings on temporary data."""
import argparse
import json
import shutil
import subprocess
import tempfile
from importlib import import_module
from pathlib import Path

from calendar_window import child, owned, publish, root, send
from portable_fixture import prepare_empty_layout
from settings_window import GENERAL, RULES, select_page

policy = import_module("rules-policy")
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
SWITCH = 147


def test_launch(args, profile, default):
    path = profile / "layout.json"
    original = json.loads(path.read_text(encoding="utf-8"))
    proc = subprocess.Popen(args)
    try:
        tray = owned(proc, "DeskKit.Tray")
        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(proc, "#32770", "设置中心")
        select_page(dialog, GENERAL)
        switch = child(dialog, SWITCH)
        assert send(switch, 0xf0, 0, 0) == default
        widgets = child(dialog, 155)
        old_widgets = int(original["theme"].get("double_click_hide_widgets", False))
        assert send(widgets, 0xf0, 0, 0) == old_widgets
        if default:
            send(widgets, 0xf5, 0, 0)  # BM_CLICK
        send(switch, 0xf5, 0, 0)
        if not default:
            send(widgets, 0xf5, 0, 0)
        assert send(widgets, 0xf0, 0, 0) == 1 - old_widgets
        select_page(dialog, RULES)
        select_page(dialog, GENERAL)
        assert send(switch, 0xf0, 0, 0) == 1 - default
        policy.close(proc, dialog, 1)
        assert json.loads(path.read_text(encoding="utf-8")) == {
            **original, "theme": {**original["theme"], "double_click_hide_icons": not default,
                                     "double_click_hide_widgets": not old_widgets}}

        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(proc, "#32770", "设置中心")
        select_page(dialog, GENERAL)
        switch = child(dialog, SWITCH)
        assert send(switch, 0xf0, 0, 0) == 1 - default
        assert send(child(dialog, 155), 0xf0, 0, 0) == 1 - old_widgets
        send(switch, 0xf1, default, 0)
        send(child(dialog, 155), 0xf1, old_widgets, 0)
        after = path.read_bytes()
        policy.close(proc, dialog, 2)
        assert path.read_bytes() == after
        assert policy.post(tray, 0x111, 2, 0)
        assert proc.wait(5) == 0
    finally:
        if proc.poll() is None:
            proc.terminate()
            proc.wait()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mounted", action="store_true")
    mounted = parser.parse_args().mounted
    with tempfile.TemporaryDirectory(prefix="DeskKit-double-click-setting-") as temp:
        folder = Path(temp)
        prepare_empty_layout(folder)
        profile = folder / "data"
        path = profile / "layout.json"
        original = json.loads(path.read_text(encoding="utf-8"))
        path.write_text(json.dumps({**original, "theme": {"global_opacity": 0.55, "future": 7}}), encoding="utf-8")
        (profile / "settings.json").write_text('{"search":{"index_roots":[]}}', encoding="utf-8")
        if mounted:
            (folder / "portable.flag").touch()
            shutil.copyfile(exe, folder / "DeskKit.exe")
            for dll in exe.parent.glob("*.dll"):
                shutil.copyfile(dll, folder / dll.name)
            args = [folder / "DeskKit.exe"]
        else:
            args = [exe, "--preview-fences", profile]
        test_launch(args, profile, 1)
        test_launch(args, profile, 0)
    print(f"native_double_click_setting=True mounted={mounted} save_cancel_restart=True preserved=True")


if __name__ == "__main__":
    main()
