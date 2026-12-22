"""Exercise the calendar settings against the released native windows and isolated settings."""
from datetime import date
from pathlib import Path
import json
import subprocess
import tempfile
import time
import ctypes as c
from ctypes import wintypes as w

from calendar_window import api, child, is_window, owned, publish, root, send, text
from settings_window import WIDGETS, select_page

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
exe = root / "DeskKit.App" / publish / "DeskKit.exe"

def close(dialog, command):
    send(child(dialog, command), 0xf5, 0, 0)
    until = time.monotonic() + 2
    while is_window(dialog) and time.monotonic() < until:
        time.sleep(.01)
    assert not is_window(dialog)

with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-settings-") as temp:
    path = Path(temp) / "settings.json"
    path.write_text('{"search":{"index_roots":[]},"calendar":{"future":"keep"}}', encoding="utf-8")
    for attempt in range(2):
        proc = subprocess.Popen([exe, "--preview-calendar", temp])
        try:
            tray = owned(proc, "DeskKit.Tray")
            send(tray, 0x111, 10, 0)
            panel = owned(proc, "#32770", "桌面月历")
            months = (date.today().year - 2026) * 12 + date.today().month - 10
            for _ in range(abs(months)):
                send(child(panel, 1 if months > 0 else 2), 0xf5, 0, 0)
            button = next(child(panel, i) for i in range(100, 142) if text(child(panel, i)).startswith("2026-10-01"))
            term_button = next(child(panel, i) for i in range(100, 142) if text(child(panel, i)).startswith("2026-10-08"))
            def settings():
                assert post(tray, 0x111, 12, 0)
                dialog = owned(proc, "#32770", "设置中心")
                select_page(dialog, WIDGETS)
                return dialog
            original = text(button)
            if attempt == 0:
                assert "寒露" in text(term_button)
                assert "放假休息" in original
                dialog = settings()
                assert text(child(dialog, 104)) == "登录 Windows 时启动 DeskKit"
                assert text(child(dialog, 101)) == "显示农历与节气"
                assert text(child(dialog, 102)) == "显示节假日和调休上班标记"
                send(child(dialog, 101), 0xf5, 0, 0)
                close(dialog, 1)
                assert text(button).split() == ["2026-10-01", "放假休息"]
                dialog = settings()
                send(child(dialog, 102), 0xf5, 0, 0)
                close(dialog, 2)
                assert "放假休息" in text(button)
                dialog = settings()
                send(child(dialog, 102), 0xf5, 0, 0)
                close(dialog, 1)
            assert text(button).strip() == "2026-10-01"
            assert "寒露" not in text(term_button)
            doc = json.loads(path.read_text(encoding="utf-8"))
            assert doc == {"search":{"index_roots":[]}, "calendar":{"future":"keep","show_lunar":False,"show_holidays":False}}, doc
            send(tray, 0x111, 2, 0)
            assert proc.wait(timeout=5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
print("PASS: two independent settings, cancel, live calendar refresh, destroyed dialog, preserved JSON, process restart")
