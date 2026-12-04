"""Exercise the native calendar milestone editor, list and persistence."""
from contextlib import contextmanager
import ctypes as c
from ctypes import wintypes as w
from datetime import date, datetime, time, timedelta
import json
from pathlib import Path
import subprocess
import tempfile
import time as clock

from calendar_window import api, child, owned, publish, root, send, text

app = root / "DeskKit.App" / publish / "DeskKit.exe"
cli = root / "DeskKit.Cli" / publish / "deskkit-cli.exe"
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)


def wait_for(check):
    deadline = clock.monotonic() + 5
    while clock.monotonic() < deadline:
        if value := check():
            return value
        clock.sleep(.025)
    raise AssertionError("Calendar window or control did not reach the expected state")


@contextmanager
def show(data):
    with subprocess.Popen([app, "--preview-calendar", data]) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            assert post(tray, 0x111, 10, 0)
            window = owned(process, "#32770", "桌面月历")
            wait_for(lambda: visible(child(window, 11)))
            yield process, window
            assert post(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()


def editor(process, window):
    button = child(window, 11)
    assert text(button) == "倒数日或纪念日…"
    assert post(button, 0xF5, 0, 0)
    dialog = owned(process, "#32770", "倒数日或纪念日")
    wait_for(lambda: visible(child(dialog, 201)))
    return dialog


def input_text(dialog, identifier, value):
    buffer = c.create_unicode_buffer(value)
    assert send(child(dialog, identifier), 0xC, 0, c.addressof(buffer))


def command(dialog, identifier):
    assert post(child(dialog, identifier), 0xF5, 0, 0)
    wait_for(lambda: not visible(dialog))


def entry(listbox, index):
    buffer = c.create_unicode_buffer(128)
    send(listbox, 0x189, index, c.addressof(buffer))
    return buffer.value


with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-milestone-") as temporary:
    data = Path(temporary)
    settings = data / "settings.json"
    settings.write_text('{"calendar":{"show_lunar":false}}', encoding="utf-8")
    today = date.today()
    tomorrow = datetime.combine(today + timedelta(days=1), time(12))
    event_start = int(tomorrow.timestamp())
    subprocess.run([cli, "--event", data, "add", "原有日程", str(event_start), str(event_start + 3600)],
                   check=True, capture_output=True)
    with show(data) as (process, window):
        dialog = editor(process, window)
        input_text(dialog, 201, "发布")
        input_text(dialog, 202, "invalid")
        assert post(child(dialog, 1), 0xF5, 0, 0)
        wait_for(lambda: "有效日期" in text(child(dialog, 204)))

        future = today + timedelta(days=3)
        input_text(dialog, 202, future.isoformat())
        command(dialog, 1)
        overview = child(window, 10)
        assert visible(overview)
        assert entry(overview, 0) == f"倒数日  发布  {future.isoformat()}  还有 3 天"
        assert "原有日程" in entry(overview, 1)
        send(window, 0x113, 0xD401, 0)  # WM_TIMER: exercise the day rollover refresh path.
        assert entry(overview, 0) == f"倒数日  发布  {future.isoformat()}  还有 3 天"

        dialog = editor(process, window)
        input_text(dialog, 201, "取消修改")
        command(dialog, 2)
        assert "发布" in entry(overview, 0)

        dialog = editor(process, window)
        input_text(dialog, 201, "周年")
        anniversary = today + timedelta(days=12)
        input_text(dialog, 202, date(2024, anniversary.month, anniversary.day).isoformat())
        send(child(dialog, 203), 0xF1, 1, 0)
        command(dialog, 1)
        assert entry(overview, 0) == f"纪念日  周年  {anniversary.isoformat()}  还有 12 天"

    with show(data) as (process, window):
        send(child(window, 8), 0xF5, 0, 0)
        overview = child(window, 10)
        assert entry(overview, 0) == f"纪念日  周年  {anniversary.isoformat()}  还有 12 天"
        command(editor(process, window), 3)
        assert send(overview, 0x18B, 0, 0) == 1 and "原有日程" in entry(overview, 0)
    assert json.loads(settings.read_text(encoding="utf-8")) == {"calendar": {"show_lunar": False}}

print("PASS: native milestone validation, countdown, anniversary, cancel, concurrent event, restart and clear")
