"""Capture and verify the normal product's actual grouped tray popup in Windows Sandbox."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

from calendar_window import api, owned
from portable_fixture import prepare_empty_layout

menus = import_module("explorer-desktop-menu-sandbox")
probe = menus.probe
get_menu_state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
get_menu_id = api("GetMenuItemID", w.UINT, w.HMENU, c.c_int)


def check(exe, screenshot):
    with tempfile.TemporaryDirectory(prefix="DeskKit-tray-layout-") as directory:
        folder = Path(directory)
        prepare_empty_layout(folder)
        for source in (exe, exe.with_name("DeskKit.Guard.exe"), *exe.parent.glob("*.dll")):
            shutil.copyfile(source, folder / source.name)
        (folder / "portable.flag").touch()
        process = subprocess.Popen([folder / exe.name], cwd=folder)
        try:
            tray = owned(process, "DeskKit.Tray")
            assert menus.set_cursor(200, 100)
            assert probe.post(tray, 0x8001, 1, 0x205)
            popup, handle, labels = probe.wait_for(
                lambda: next(menus.menus(process.pid), None), "DeskKit tray popup missing", 5)
            try:
                order = [None if get_menu_state(handle, i, 0x400) & 0x800 else get_menu_id(handle, i)
                         for i in range(menus.get_menu_count(handle))]
                expected = [6, 60, 3, 4, 5, None, 10, 7, 9, 13, 11, None, 12, 8, None, 1]
                if 61 in order:
                    expected.append(61)  # Update command is present in eligible beta builds.
                expected.append(2)
                assert order == expected, (order, labels)
                assert len(set(command for command in order if command is not None)) == len(order) - 3
                assert get_menu_state(handle, 60, 0) & 3, "Undo must be disabled on a new profile"
                menus.capture(popup, popup, screenshot.resolve())
                print(f"PASS: grouped tray order={order}, labels={labels}, screenshot={screenshot}")
            finally:
                assert probe.post(tray, 0x1f, 0, 0)
                probe.wait_for(lambda: not probe.visible(popup), "Tray popup remained open", 5)
            assert probe.post(tray, 0x111, 2, 0) and process.wait(timeout=8) == 0
        finally:
            if process.poll() is None:
                process.terminate()
                process.wait(timeout=5)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--screenshot", type=Path, required=True)
    args = parser.parse_args()
    if os.name != "nt" or os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Windows Sandbox guest required")
    check(args.app.resolve(strict=True), args.screenshot)
