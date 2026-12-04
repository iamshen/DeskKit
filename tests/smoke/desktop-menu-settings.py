"""Use real settings and tray commands against a private Windows application hive."""
import ctypes as c
import subprocess
import tempfile
import winreg
from contextlib import contextmanager
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path

from calendar_window import child, owned, publish, root, send
from settings_window import GENERAL, select_page

policy = import_module("rules-policy")
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
load_hive = c.windll.advapi32.RegLoadAppKeyW
load_hive.argtypes = [w.LPCWSTR, c.POINTER(w.HANDLE), w.DWORD, w.DWORD, w.DWORD]
load_hive.restype = w.LONG
SHELL = r"DesktopBackground\Shell"
GROUP = SHELL + r"\DeskKit.DesktopMenu"
SWITCH = 148


@contextmanager
def open_hive(path):
    handle = w.HANDLE()
    assert load_hive(str(path), c.byref(handle), 0x2001F, 1, 0) == 0
    try:
        yield handle.value
    finally:
        winreg.CloseKey(handle.value)


def enabled(hive):
    try:
        with winreg.OpenKey(hive, GROUP) as group:
            return winreg.QueryValueEx(group, "DeskKitRegistration")[0] == 1
    except FileNotFoundError:
        return False


def open_settings(proc, tray, expected):
    assert policy.post(tray, 0x111, 12, 0)
    dialog = owned(proc, "#32770", "设置中心")
    select_page(dialog, GENERAL)
    button = child(dialog, SWITCH)
    assert button and send(button, 0xf0, 0, 0) == expected
    return dialog, button


def exercise(data, hive, wanted):
    proc = subprocess.Popen([exe, "--preview-desktop-menu-settings", data, hive])
    try:
        tray = owned(proc, "DeskKit.Tray")
        if wanted:
            dialog, button = open_settings(proc, tray, 0)
            send(button, 0xf1, 1, 0)
            policy.close(proc, dialog, 2)
            dialog, button = open_settings(proc, tray, 0)
            send(button, 0xf1, 1, 0)
            policy.close(proc, dialog, 1)
            dialog, _ = open_settings(proc, tray, 1)
        else:
            dialog, _ = open_settings(proc, tray, 1)
            policy.close(proc, dialog, 2)
            send(tray, 0x111, 8, 0)
            dialog, _ = open_settings(proc, tray, 0)
        policy.close(proc, dialog, 2)
        assert policy.post(tray, 0x111, 2, 0)
        assert proc.wait(5) == 0
    finally:
        if proc.poll() is None:
            proc.terminate()
            proc.wait()


with tempfile.TemporaryDirectory(prefix="DeskKit-menu-settings-") as temp:
    folder = Path(temp)
    data, hive = folder / "data", folder / "private hive.hiv"
    data.mkdir()
    (data / "settings.json").write_text('{"search":{"index_roots":[]}}', encoding="utf-8")
    with open_hive(hive) as classes:
        assert not enabled(classes)
        with winreg.CreateKey(classes, SHELL + r"\Unrelated") as sibling:
            winreg.SetValueEx(sibling, "MUIVerb", 0, winreg.REG_SZ, "preserved")
    exercise(data, hive, True)
    with open_hive(hive) as classes:
        assert enabled(classes)
        with winreg.OpenKey(classes, GROUP + r"\ExtendedSubCommandsKey\Shell\01.organize\command") as command:
            assert winreg.QueryValueEx(command, "")[0] == f'"{exe}" --desktop-menu-action organize'
    exercise(data, hive, False)
    with open_hive(hive) as classes:
        assert not enabled(classes)
        with winreg.OpenKey(classes, SHELL + r"\Unrelated") as sibling:
            assert winreg.QueryValueEx(sibling, "MUIVerb")[0] == "preserved"
print("native_settings=True private_hive=True cancel=True registration=True tray_shared=True restart=True sibling_preserved=True")
