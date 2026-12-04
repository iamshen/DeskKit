"""Month-boundary queries using a fresh Native AOT process for each operation."""
from datetime import datetime
import json
from pathlib import Path
import subprocess
import tempfile

exe = Path(__file__).resolve().parents[2] / "src/DeskKit.Cli/bin/Release/net11.0-windows/win-x64/publish/deskkit-cli.exe"
boundary = int(datetime.fromisoformat("2027-01-01T00:00:00+08:00").timestamp())
with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-") as data:
    def run(*args, check=True):
        return subprocess.run([exe, "--event", data, *map(str, args)], capture_output=True,
                              encoding="utf-8", check=check)

    run("add", "月末", boundary - 7200, boundary)
    event_id = run("add", "跨年会议", boundary - 900, boundary + 1800,
                   30, "dialog", "weekly", "meeting").stdout.strip()
    run("add", "下一时段", boundary + 3600, boundary + 7200)
    events = json.loads(run("list", boundary, boundary + 3600).stdout)
    assert events == [dict(Id=event_id, Title="跨年会议", StartAt=boundary - 900,
                           EndAt=boundary + 1800, RemindBeforeMinutes=30, RemindType="dialog",
                           RepeatRule="weekly", ColorTag="meeting")], events
    assert run("add", "零时长", boundary, boundary, check=False).returncode == 1
    assert run("list", boundary + 1, boundary, check=False).returncode == 1
    assert len(json.loads(run("list", boundary - 7200, boundary + 7200).stdout)) == 3
print("PASS: cross-year overlap, both interval boundaries, reminder settings, rejected invalid ranges")
