"""Month-boundary queries using a fresh Native AOT process for each operation."""
from datetime import datetime, timedelta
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

with tempfile.TemporaryDirectory(prefix="DeskKit-recurrence-") as data:
    def local(date):
        return int(datetime.fromisoformat(date).timestamp())

    def add(name, start, end, rule):
        return run("add", name, local(start), local(end), 25, "dialog", rule, "work").stdout.strip()

    def titles_on(day):
        start = datetime.fromisoformat(day)
        return [item["Title"] for item in json.loads(run("list", int(start.timestamp()),
                                                       int((start + timedelta(days=1)).timestamp())).stdout)]

    add("月末", "2024-01-31T16:00", "2024-01-31T17:00", "monthly")
    add("闰日", "2024-02-29T09:00", "2024-02-29T10:00", "yearly")
    add("周会", "2024-03-01T23:30", "2024-03-02T00:30", "weekly")
    add("日会", "2024-03-01T12:00", "2024-03-01T13:00", "daily")
    assert titles_on("2024-02-29") == ["闰日"]
    assert titles_on("2024-03-09") == ["周会", "日会"]
    assert titles_on("2024-03-31") == ["日会", "月末"]
    assert "闰日" not in titles_on("2025-02-28")
    assert "闰日" in titles_on("2028-02-29")
    assert titles_on("2023-01-31") == []
    add("跨两日", "2024-05-01T00:00", "2024-05-03T01:00", "daily")
    assert titles_on("2024-05-05").count("跨两日") == 3
print("PASS: daily, weekly overnight, month-end, leap year and overlapping instances")
