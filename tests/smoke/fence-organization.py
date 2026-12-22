"""Exercise the published tray command and file activation against two isolated desktop fixtures."""
import ctypes
from ctypes import wintypes
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import time

user32 = ctypes.windll.user32
exe = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / "src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe"


def windows(pid):
    result = {}

    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def visit(hwnd, _):
        owner = wintypes.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if owner.value == pid:
            title = ctypes.create_unicode_buffer(512)
            kind = ctypes.create_unicode_buffer(128)
            user32.GetClassNameW(hwnd, kind, len(kind))
            user32.GetWindowTextW(hwnd, title, len(title))
            result[kind.value, title.value] = hwnd
        return True

    user32.EnumWindows(visit, 0)
    return result


def wait_for(check):
    deadline = time.monotonic() + 5
    while time.monotonic() < deadline:
        if value := check():
            return value
        time.sleep(0.02)
    raise RuntimeError("Timed out waiting for the native preview")


def activate(hwnd, row=0):
    dpi = user32.GetDpiForWindow(hwnd)
    x, y = 32 * dpi // 96, (60 + 84 * row) * dpi // 96
    user32.SendMessageW(hwnd, 0x0203, 1, y << 16 | x)


def exercise(automatic):
    with tempfile.TemporaryDirectory(prefix="DeskKit-organize-") as temp:
        root = Path(temp)
        desktop, profile = root / "desktop", root / "profile"
        desktop.mkdir()
        profile.mkdir()
        rules = {"version": 2, "auto_organize_new_files": automatic, "excluded_patterns": ["ignore*"],
                 "rules": [{"id": "commands", "target_fence_id": "custom", "priority": 1,
                            "conditions": {"match_type": "extension", "extensions": [".cmd"]}}]}
        (profile / "rules.json").write_text(json.dumps(rules), encoding="utf-8")
        excluded = desktop / "ignore.cmd"
        excluded.write_bytes(b"@echo excluded>\x22%~dp0..\\excluded.marker\x22\r\n")
        process = subprocess.Popen([exe, "--preview-fences", profile, desktop])
        try:
            tray = wait_for(lambda: windows(process.pid).get(("DeskKit.Tray", "DeskKit")))
            def organize():
                user32.SendMessageW(tray, 0x111, 6, 0)
                return json.loads((profile / "layout.json").read_text(encoding="utf-8-sig"))["displays"][0]["fences"]

            initial = organize()
            assert len(initial) == 6
            created = desktop / "run.cmd"
            created.write_bytes(b"@echo matched>\x22%~dp0..\\matched.marker\x22\r\n")
            digest = hashlib.sha256(created.read_bytes()).digest()
            time.sleep(0.55)
            handles = windows(process.pid)
            activate(handles["DeskKit.DesktopFence", "软件与应用"])
            time.sleep(0.2)
            marker = root / "matched.marker"
            assert not marker.exists()
            activate(handles["DeskKit.DesktopFence", "custom"])
            if automatic:
                wait_for(marker.exists)
            else:
                time.sleep(0.3)
                assert not marker.exists()
            loose = handles["DeskKit.DesktopFence", "格外桌面图标"]
            excluded_marker = root / "excluded.marker"
            assert not excluded_marker.exists()
            activate(loose)
            wait_for(excluded_marker.exists)
            excluded_marker.unlink()
            if not automatic:
                activate(loose, 1)
                wait_for(marker.exists)
                marker.unlink()
            repeated = organize()
            assert initial == repeated
            activate(windows(process.pid)["DeskKit.DesktopFence", "custom"])
            wait_for(marker.exists)
            assert not (root / "excluded.marker").exists()
            assert hashlib.sha256(created.read_bytes()).digest() == digest
            created.unlink()
            marker.unlink()
            time.sleep(0.55)
            activate(windows(process.pid)["DeskKit.DesktopFence", "custom"])
            time.sleep(0.2)
            assert not marker.exists() and not (root / "excluded.marker").exists()
            user32.SendMessageW(tray, 0x111, 2, 0)
            assert process.wait(5) == 0
            print(f"automatic={automatic} native_fences=6 exclusion=True refreshed=True repeat_stable=True")
        finally:
            if process.poll() is None:
                process.terminate()
                process.wait()


if __name__ == "__main__":
    exercise(True)
    exercise(False)
