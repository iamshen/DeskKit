"""Verify the collapsed calendar preview through the Native AOT product window."""
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from datetime import date, datetime, time, timedelta
from pathlib import Path
import sqlite3
import subprocess
import tempfile

from calendar_window import api, child, owned, owner, publish, root, send, text

app = root / "DeskKit.App" / publish / "DeskKit.exe"
cli = root / "DeskKit.Cli" / publish / "deskkit-cli.exe"
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))


class GuiThread(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD)] + [
        (name, w.HWND) for name in ["active", "focus", "capture", "menu", "move", "caret"]
    ] + [("caret_rect", w.RECT)]


gui_thread = api("GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(GuiThread))


def focused(hwnd):
    pid = w.DWORD()
    thread = owner(hwnd, c.byref(pid))
    state = GuiThread(size=c.sizeof(GuiThread))
    assert gui_thread(thread, c.byref(state))
    return state.focus


def height(hwnd):
    bounds = w.RECT()
    assert rect(hwnd, c.byref(bounds))
    return bounds.bottom - bounds.top


def entries(control):
    result = []
    for row in range(send(control, 0x18B, 0, 0)):
        buffer = c.create_unicode_buffer(send(control, 0x18A, row, 0) + 1)
        send(control, 0x189, row, c.addressof(buffer))
        result.append(buffer.value)
    return result


def run(*args):
    return subprocess.check_output([cli, *args], encoding="utf-8").strip()


with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-upcoming-") as temporary:
    data = Path(temporary)
    today = datetime.combine(date.today(), time(12))
    epoch = lambda day: int((today + timedelta(days=day)).timestamp())
    visible_event = epoch(1)
    next_repeat = epoch(3)
    run("--event", data, "add", "明日日程", str(visible_event), str(visible_event + 3600))
    run("--event", data, "add", "每周例会", str(next_repeat - 7 * 86400), str(next_repeat - 7 * 86400 + 3600),
        "15", "toast", "weekly", "work")
    run("--event", data, "add", "过远日程", str(epoch(10)), str(epoch(10) + 3600))
    task = run("--todo", data, "add", "default", "最近待办")
    done = run("--todo", data, "add", "default", "已完成任务")
    with closing(sqlite3.connect(data / "deskkit.db")) as db, db:
        db.execute("UPDATE todos SET due_date=? WHERE id=?", (epoch(2), task))
        db.execute("UPDATE todos SET due_date=?,is_completed=1 WHERE id=?", (epoch(2), done))

    with subprocess.Popen([app, "--preview-calendar", data]) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            assert post(tray, 0x111, 10, 0)
            window = owned(process, "#32770", "桌面月历")
            toggle = child(window, 8)
            preview = child(window, 10)
            reduced = height(window)
            assert not visible(preview)
            assert text(toggle) == "展开近期日程和待办"

            send(toggle, 0xf5, 0, 0)
            assert visible(preview) and height(window) > reduced + 50
            assert text(toggle) == "收起近期日程和待办"
            observed = entries(preview)
            assert len(observed) == 3, observed
            assert [entry.split()[-1] for entry in observed] == ["明日日程", "最近待办", "每周例会"], observed

            tomorrow = (date.today() + timedelta(days=1)).isoformat()
            selected = next(day for day in range(100, 142) if text(child(window, day)).startswith(tomorrow))
            send(window, 0x111, selected, 0)
            assert any("明日日程" in entry for entry in entries(child(window, 6)))
            assert entries(preview) == observed

            send(child(window, selected), 0x100, 9, 0)
            assert focused(window) == child(window, 7)
            send(child(window, 7), 0x100, 9, 0)
            assert focused(window) == child(window, 6)
            send(child(window, 6), 0x100, 9, 0)
            assert focused(window) == toggle
            send(toggle, 0x100, 9, 0)
            assert focused(window) == child(window, 11)
            send(child(window, 11), 0x100, 9, 0)
            assert focused(window) == preview

            send(toggle, 0xf5, 0, 0)
            assert not visible(preview) and height(window) == reduced
            assert entries(preview) == []
            run("--event", data, "add", "收起期间新增", str(epoch(4)), str(epoch(4) + 3600))
            send(toggle, 0xf5, 0, 0)
            reopened = entries(preview)
            assert reopened[:-1] == observed and reopened[-1].endswith("收起期间新增"), reopened
            assert post(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()

print("PASS: collapsed native geometry, upcoming events and tasks, recurrence, chronology, date independence and keyboard focus")
