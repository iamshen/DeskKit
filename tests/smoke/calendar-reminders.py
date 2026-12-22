"""Verify real WM_TIMER delivery with the calendar closed and isolated app data."""
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time

root = Path(__file__).resolve().parents[2] / "src"
publish = Path("bin/Release/net11.0-windows/win-x64/publish")
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
cli = root / "DeskKit.Cli" / publish / "deskkit-cli.exe"
user = c.WinDLL("user32")
find = user.FindWindowExW
find.argtypes = [w.HWND, w.HWND, w.LPCWSTR, w.LPCWSTR]
find.restype = w.HWND
owner = user.GetWindowThreadProcessId
owner.argtypes = [w.HWND, c.POINTER(w.DWORD)]
post = user.PostMessageW
post.argtypes = [w.HWND, w.UINT, c.c_size_t, c.c_ssize_t]

def window(process, kind, title):
    hwnd = None
    while hwnd := find(None, hwnd, kind, title):
        pid = w.DWORD()
        owner(hwnd, c.byref(pid))
        if pid.value == process.pid:
            return hwnd

def wait(check, timeout=15):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        if result := check():
            return result
        time.sleep(.05)
    raise RuntimeError("Timed out waiting for " + str(check))

with tempfile.TemporaryDirectory(prefix="DeskKit-reminders-") as temp:
    data = Path(temp)
    now = int(time.time())
    # Next occurrence of yesterday's daily meeting is due shortly.
    for kind, rule, start in [("dialog", "daily", now + 63 - 86400), ("toast", "-", now + 63)]:
        subprocess.run([cli, "--event", data, "add", kind, str(start), str(start + 60),
                        "1", kind, rule, "meeting"], check=True)
    def receipts():
        with closing(sqlite3.connect(data / "deskkit.db")) as db:
            try:
                return db.execute("SELECT event_id, instance_start FROM calendar_reminder_receipts ORDER BY event_id").fetchall()
            except sqlite3.OperationalError:
                return []

    saved = None
    for attempt in range(2):
        proc = subprocess.Popen([exe, "--preview-calendar", data])
        try:
            tray = wait(lambda: window(proc, "DeskKit.Tray", None))
            if attempt == 0:
                alert = wait(lambda: window(proc, "#32770", "DeskKit · 日程提醒"))
                assert not window(proc, "#32770", "桌面月历")
                ok = wait(lambda: find(alert, None, "Button", None))
                assert post(ok, 0xf5, 0, 0)
                saved = wait(lambda: (rows if len(rows := receipts()) == 2 else None))
                assert all(start == now + 63 for _, start in saved), saved
            else:
                time.sleep(6)
                assert not window(proc, "#32770", "DeskKit · 日程提醒")
                assert receipts() == saved
            assert post(tray, 0x111, 2, 0)
            assert proc.wait(timeout=4) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
print("PASS: closed-calendar timer, daily occurrence and one-minute lead, real dialog, Shell submission, restart dedup")
