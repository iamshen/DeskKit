"""Exercise restore via the same normal mounted host lifecycle used by the tray exit."""
import json
import shutil
import subprocess
import tempfile
import winreg
from importlib import import_module
from pathlib import Path

from calendar_window import child, is_window, owned, publish, root, send, text
from portable_fixture import prepare_empty_layout
from settings_window import GENERAL, select_page

policy = import_module("rules-policy")
exe = root / "DeskKit.App" / publish / "DeskKit.exe"


def original_icon_preference():
    try:
        key = r"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, key) as explorer:
            return winreg.QueryValueEx(explorer, "HideIcons")
    except FileNotFoundError:
        return None


with tempfile.TemporaryDirectory(prefix="DeskKit-restore-settings-") as temp:
    folder = Path(temp)
    prepare_empty_layout(folder)
    (folder / "portable.flag").touch()
    shutil.copyfile(exe, folder / "DeskKit.exe")
    for dll in exe.parent.glob("*.dll"):
        shutil.copyfile(dll, folder / dll.name)
    profile = folder / "data"
    layout, rules, settings = (profile / name for name in ("layout.json", "rules.json", "settings.json"))
    rules.write_text(json.dumps({"version": 2, "rules": [], "future": "keep"}), encoding="utf-8")
    settings.write_text('{"search":{"index_roots":[]}}', encoding="utf-8")
    before = {path: path.read_bytes() for path in (layout, rules, settings)}
    icon_preference = original_icon_preference()
    proc = subprocess.Popen([folder / "DeskKit.exe"])
    try:
        tray = owned(proc, "DeskKit.Tray")
        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(proc, "#32770", "设置中心")
        select_page(dialog, GENERAL)
        restore = child(dialog, 149)
        assert text(restore) == "退出并恢复原生桌面"
        login = child(dialog, 104)
        send(login, 0xf1, 1 - send(login, 0xf0, 0, 0), 0)  # Draft must not be saved on exit.
        assert policy.post(restore, 0xf5, 0, 0)
        assert proc.wait(5) == 0 and not is_window(dialog) and not is_window(tray)
    finally:
        if proc.poll() is None:
            proc.terminate()
            proc.wait()
    assert before == {path: path.read_bytes() for path in before}
    assert icon_preference == original_icon_preference()
print("restore_entry=True normal_exit=True native_icon_preference_preserved=True profile_preserved=True")
