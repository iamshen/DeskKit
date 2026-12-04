"""Measure background reminder polling in a normally installed Windows Sandbox guest."""

import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import sys
import time

from calendar_window import owner
from working_set_pages import bind, kernel

mounted = import_module("mounted-host-performance")


class IoCounters(c.Structure):
    _fields_ = [(name, c.c_uint64) for name in ("read_operations", "write_operations", "other_operations",
                                                "read_bytes", "write_bytes", "other_bytes")]


process_io = bind(kernel, "GetProcessIoCounters", w.BOOL, w.HANDLE, c.POINTER(IoCounters))
process_times = bind(kernel, "GetProcessTimes", w.BOOL, w.HANDLE, *(c.POINTER(w.FILETIME),) * 4)


def filetime(value):
    return (value.dwHighDateTime << 32) | value.dwLowDateTime


def snapshot(process):
    handle = int(process._handle)
    counters = IoCounters()
    created, exited, kernel_time, user = (w.FILETIME() for _ in range(4))
    if not process_io(handle, c.byref(counters)):
        raise c.WinError(c.get_last_error())
    if not process_times(handle, c.byref(created), c.byref(exited), c.byref(kernel_time), c.byref(user)):
        raise c.WinError(c.get_last_error())
    return dict(**{name: getattr(counters, name) for name, _ in counters._fields_},
                kernel_100ns=filetime(kernel_time), user_100ns=filetime(user),
                working_set=mounted.working_set(handle))


def db_state(path):
    if not path.is_file():
        return None
    stat = path.stat()
    with closing(sqlite3.connect(path.as_uri() + "?mode=ro", uri=True)) as reading:
        tables = [row[0] for row in reading.execute(
            "SELECT name FROM sqlite_schema WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name")]
        journal = reading.execute("PRAGMA journal_mode").fetchone()[0]
    return dict(bytes=stat.st_size, tables=tables, mtime_ns=stat.st_mtime_ns, journal=journal)


def arm(app, cli, data, kind, seconds, trace=False):
    data.mkdir()
    layout = {"version": 2, "displays": [{"device_id": "reminder-smoke",
              "resolution": {"width": 1920, "height": 1080}, "fences": []}]}
    (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
    database = data / "deskkit.db"
    if kind == "note_only":
        subprocess.run([cli, "--note", data, "add", "提醒空轮询夹具", "数据中只有这张便签"],
                       check=True, capture_output=True)
    before = db_state(database)
    initial = time.perf_counter()
    stdout = subprocess.PIPE if trace else subprocess.DEVNULL
    with subprocess.Popen([app], cwd=app.parent, stdout=stdout, text=True, encoding="utf-8") as process:
        try:
            tray = mounted.owned(process, "DeskKit.Tray")
            assert owner(tray, None)
            if kind == "note_only":
                note = mounted.owned(process, "DeskKit.Note", "提醒空轮询夹具", descendants=True)
                mounted.close_panel(note)
            origin = time.perf_counter()
            samples = []
            while True:
                elapsed = time.perf_counter() - origin
                samples.append(dict(elapsed_ms=round(elapsed * 1000, 2), **snapshot(process)))
                if elapsed >= seconds:
                    break
                time.sleep(.2)
            assert mounted.post(tray, 0x111, 2, 0) and process.wait(5) == 0
            allocations = [line.strip() for line in process.stdout if line.startswith("reminder_poll ")] if trace else []
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
    result = dict(scenario=kind, seconds=seconds, tray_observed_ms=round((origin - initial) * 1000, 2),
                  db_before=before, db_after=db_state(database), samples=samples,
                  windows_build=sys.getwindowsversion().build, exit_code=process.returncode)
    if trace:
        result["allocation_trace"] = allocations
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--seconds", type=float, default=32)
    parser.add_argument("--trace-app", type=Path, help="Same-source diagnostic Native AOT with allocation output")
    parser.add_argument("--cli", type=Path, help="Native CLI paired with --trace-app")
    args = parser.parse_args()
    if args.seconds < 20:
        parser.error("At least four actual timer intervals are needed")
    if args.trace_app is not None:
        if args.cli is None:
            parser.error("The allocation diagnostic requires --cli")
        import shutil
        import tempfile

        with tempfile.TemporaryDirectory(prefix="DeskKit-reminder-allocation-") as directory:
            home = Path(directory)
            for binary in (args.trace_app, *args.trace_app.parent.glob("*.dll")):
                shutil.copyfile(binary, home / binary.name)
            (home / "portable.flag").touch()
            result = arm(home / args.trace_app.name, args.cli.resolve(), home / "data", "note_only", args.seconds, True)
            assert len(result["allocation_trace"]) >= int(args.seconds // 5) - 1
            with args.output.open("x", encoding="utf-8") as output:
                print(json.dumps(result), file=output)
        return
    if args.cli is not None:
        parser.error("--cli is only valid for the allocation diagnostic")
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run only inside the isolated Windows Sandbox")
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs/DeskKit/DeskKit.exe"
    cli = app.with_name("deskkit-cli.exe")
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
    assert app.is_file() and cli.is_file() and not data.exists() and not cache.exists()
    assert not app.with_name("portable.flag").exists()
    with args.output.open("x", encoding="utf-8") as output:
        for kind in ("missing", "note_only"):
            print(json.dumps(arm(app, cli, data, kind, args.seconds)), file=output, flush=True)
            data.rename(data.with_name("DeskKit-evidence-" + kind))
            if cache.exists():
                cache.rename(cache.with_name("DeskKit-evidence-" + kind))


if __name__ == "__main__":
    main()
