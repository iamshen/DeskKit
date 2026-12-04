"""Open the real portable host data folder using the native settings button."""
import ctypes as c
import os
import shutil
import subprocess
import tempfile
from pathlib import Path
from ctypes import wintypes as w
from importlib import import_module

from calendar_window import api, child, find, owned, publish, root, send, text
from portable_fixture import prepare_empty_layout
from settings_window import GENERAL, select_page

policy = import_module("rules-policy")
exe = root / "DeskKit.App" / publish / "DeskKit.exe"

def explorer_windows():
    following, windows = None, set()
    while following := find(None, following, "CabinetWClass", None):
        windows.add(following)
    return windows


def opened_folder(path):
    command = r"""
        $shell=New-Object -ComObject Shell.Application
        foreach($window in @($shell.Windows())) {
            try {
                if ($window.Document.Folder.Self.Path -eq $env:DeskKitSmokeDirectory) { $window.HWND; break }
            } catch {}
        }
        """
    return subprocess.check_output(["powershell.exe", "-NoProfile", "-Command", command],
                                   env=dict(os.environ, DeskKitSmokeDirectory=str(path)),
                                   text=True, timeout=5).strip()


with tempfile.TemporaryDirectory(prefix="DeskKit-data-path-") as temp:
    portable = Path(temp) / "DeskKit 中文 #1"
    portable.mkdir()
    prepare_empty_layout(portable)
    (portable / "portable.flag").touch()
    shutil.copyfile(exe, portable / "DeskKit.exe")
    for dll in exe.parent.glob("*.dll"):
        shutil.copyfile(dll, portable / dll.name)
    data = portable / "data"
    before = explorer_windows()
    process = subprocess.Popen([portable / "DeskKit.exe"], cwd=temp)
    folder = None
    try:
        tray = owned(process, "DeskKit.Tray")
        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(process, "#32770", "设置中心")
        select_page(dialog, GENERAL)
        assert text(child(dialog, 143)) == "便携模式已启用"
        edit = child(dialog, 145)
        target = c.create_unicode_buffer(2048)
        assert send(edit, 0x0d, len(target), c.addressof(target))
        assert Path(target.value) == data
        get_style = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)
        assert get_style(edit, -16) & 0x800  # ES_READONLY
        assert policy.post(child(dialog, 146), 0xf5, 0, 0)
        folder = int(policy.wait_for(lambda: opened_folder(data)))
        policy.close(process, dialog, 2)
        assert policy.post(tray, 0x111, 2, 0)
        assert process.wait(5) == 0
    finally:
        if folder and folder not in before:
            policy.post(folder, 0x10, 0, 0)
        if process.poll() is None:
            process.terminate()
            process.wait()
        if folder and folder not in before:
            policy.wait_for(lambda: not api("IsWindow", w.BOOL, w.HWND)(folder))
print("portable_mode=True absolute_readonly_path=True shell_opened_current_data_folder=True")
