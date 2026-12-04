"""Exercise clock changes and day rollover on the native calendar without changing the machine clock."""
import argparse
import ctypes as c
from datetime import datetime, timedelta
from pathlib import Path
import shutil
import subprocess
import tempfile

from calendar_window import child, owned, send, text

from portable_fixture import prepare_empty_layout

parser = argparse.ArgumentParser()
parser.add_argument("--app", type=Path, required=True)
parser.add_argument("--cli", type=Path, required=True)
parser.add_argument("--mounted", action="store_true")
args = parser.parse_args()
with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-day-") as directory:
    data = Path(directory)
    if args.mounted:
        prepare_empty_layout(data)
        (data / "portable.flag").touch()
        for source in [args.app, args.app.with_name("DeskKit.Guard.exe"), *args.app.parent.glob("*.dll")]:
            shutil.copy2(source, data / source.name)
        command = [data / args.app.name]
        data = data / "data"
    else:
        command = [args.app, "--preview-calendar", data]
    with subprocess.Popen(command) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            send(tray, 0x111, 10, 0)
            window = owned(process, "#32770", "桌面月历", descendants=True)
            cells = [child(window, number) for number in range(100, 142)]
            today = next(cell for cell in cells if "今天" in text(cell))
            other = next(cell for cell in cells if cell != today and text(cell)[:7] == text(today)[:7])
            send(window, 0x111, 100 + cells.index(other), other)
            expected = text(today)
            selected = text(other)
            assert "已选择" in selected
            # Model yesterday's stale accessible name. Only a real product refresh should replace it.
            stale = c.create_unicode_buffer("旧的日期名称")
            send(today, 0xC, 0, c.addressof(stale))
            assert text(today) == stale.value
            send(tray if args.mounted else window, 0x1E, 0, 0)
            assert text(today) == expected and text(other) == selected, "clock change left stale date labels"
            send(window, 0x111, 8, child(window, 8))
            listing = child(window, 10)
            count = send(listing, 0x18B, 0, 0)
            start = int((datetime.now() + timedelta(days=1)).timestamp())
            subprocess.run([args.cli, "--event", data, "add", "跨日复验", str(start), str(start + 3600)], check=True)
            send(window, 0x113, 0xD401, 0)
            assert send(listing, 0x18B, 0, 0) == count + 1
            assert text(other) == selected
            send(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()
print("PASS: clock and midnight notifications refresh native dates and expanded upcoming events")
