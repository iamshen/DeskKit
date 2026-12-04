"""Measure one mapped fence and the real recovery guard without widget data."""

import argparse
from collections import Counter
from contextlib import contextmanager
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
import json
import mmap
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import tempfile
import time
from types import SimpleNamespace


installed = SimpleNamespace(**runpy.run_path(str(Path(__file__).with_name("installed-desktop-performance.py"))))
probe = installed.probe
title = "↗ M2 正式映射格"


class Region(c.Structure):
    _fields_ = [("base", c.c_void_p), ("allocation", c.c_void_p), ("allocation_protection", w.DWORD),
                ("partition", w.WORD), ("size", c.c_size_t), ("state", w.DWORD),
                ("protection", w.DWORD), ("kind", w.DWORD)]


query_ws = probe.native(probe.psapi, "QueryWorkingSet", w.BOOL, w.HANDLE, c.c_void_p, w.DWORD)
query_region = probe.native(probe.kernel, "VirtualQueryEx", c.c_size_t, w.HANDLE, c.c_void_p,
                            c.POINTER(Region), c.c_size_t)
mapped_name = probe.native(probe.psapi, "GetMappedFileNameW", w.DWORD, w.HANDLE, c.c_void_p, w.LPWSTR, w.DWORD)


def pages(handle):
    items = (c.c_size_t * 65536)()
    if not query_ws(handle, items, c.sizeof(items)):
        raise c.WinError(c.get_last_error())
    current = Region()
    totals = Counter()
    images = Counter()
    names = {}
    for address in sorted((value >> 12) * mmap.PAGESIZE for value in items[1:items[0] + 1]):
        if not current.base or not (current.base <= address < current.base + current.size):
            if not query_region(handle, address, c.byref(current), c.sizeof(current)):
                continue
        kind = {0x1000000: "image", 0x40000: "mapped", 0x20000: "private"}.get(current.kind, "other")
        totals[kind] += mmap.PAGESIZE
        if kind == "image":
            if current.allocation not in names:
                value = c.create_unicode_buffer(1024)
                mapped_name(handle, current.allocation, value, len(value))
                names[current.allocation] = Path(value.value).name or "unknown"
            images[names[current.allocation].casefold()] += mmap.PAGESIZE
    return dict(totals=totals, images=images)


def seed(data, files, scan):
    data.mkdir()
    fence = dict(id="files", title="M2 正式映射格", rect=dict(x=120, y=80, width=320, height=450),
                 tabs=[dict(tab_id="files", target_path=str(files), is_mapped_folder=True)])
    layout = dict(version=2, theme=dict(mode="light", global_opacity=1),
                  displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080), fences=[fence])])
    (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
    if not scan:
        (data / "settings.json").write_text(json.dumps({"desktop": {"detect_conflicts": False}}), encoding="utf-8")


def fill(files):
    for number in range(12):
        (files / f"z{number:02d}.txt").write_text("Isolated M2 fixture", encoding="utf-8")


@contextmanager
def portable_fixture(app):
    with tempfile.TemporaryDirectory(prefix="DeskKit-minimal-mounted-") as root:
        home = Path(root)
        for source in (app, app.with_name("DeskKit.Guard.exe"), *app.parent.glob("*.dll")):
            shutil.copyfile(source, home / source.name)
        (home / "portable.flag").touch()
        files = home / "files"
        files.mkdir()
        fill(files)
        yield home / app.name, home / "data", home / "cache", files


def measure(app, cli, data, cache, real, terminate):
    visible = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    original = probe.desktop_icon_preference()
    if real:
        installed.icon_list_ready(visible)
    command = [app] if real else [app, "--measure-mounted-host"]
    start = probe.ticks()
    with subprocess.Popen(command, cwd=app.parent, stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
        guard = view = None
        try:
            fence = probe.owned(process, "DeskKit.DesktopFence", title, descendants=True)
            probe.wait_for(lambda: probe.visible(fence), "Mapped fence did not become visible")
            tray = probe.owned(process, "DeskKit.Tray")
            if real:
                installed.icon_list_ready(hidden)
            guard_pid, = probe.wait_for(lambda: probe.guard_ids(process.pid), "Recovery guard did not start")
            guard = probe.open_process(0x00100410, False, guard_pid)
            if not guard:
                raise c.WinError(c.get_last_error())
            reply = c.c_size_t()
            assert probe.respond(tray, 0, 0, 0, 2, 2000, c.byref(reply))
            ready = probe.ticks()
            assert bool(list(cache.glob("icon-recovery-*.bin"))) == real

            time.sleep(5)
            idle = probe.memory(process, guard)
            attribution = dict(host=pages(int(process._handle)), guard=pages(guard))
            assert not (data / "deskkit.db").exists(), "This deployment contains light-office data"
            assert not probe.process_windows(process.pid, "DeskKit.Note")
            dpi = probe.probe["window_dpi"](fence)
            left, top, right, bottom = probe.bounds(fence)
            assert (right - left, bottom - top) == (round(320 * dpi / 96), round(450 * dpi / 96))
            view = probe.Preview(process, fence)
            if not real:
                frame = view.submitted(start, 12, 12)
                assert view.records[0] == (frame, 12, 12)
            label, icon = view.capture()
            assert len(set(label)) > 4 and len(set(icon)) > 4, "Expected original file label and Shell icon"
            info = json.loads(subprocess.check_output([cli, "--ping-host"], encoding="utf-8", timeout=5))
            assert info["isWindow"] and info["bottomLayer"] and info["parentClass"] in ("Progman", "WorkerW"), info

            stopping = probe.ticks()
            if terminate:
                process.kill()
                assert process.wait(timeout=5) != 0
            else:
                assert probe.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            status = w.DWORD()
            assert probe.wait(guard, 6000) == 0 and probe.exit_code(guard, c.byref(status)) and status.value == 0
            assert not list(cache.glob("icon-recovery-*.bin"))
            if real:
                installed.icon_list_ready(visible)
            else:
                assert probe.desktop_icon_preference() == original
            return dict(working_set=idle, pages=attribution, dpi=dpi, host_parent=info["parentClass"],
                        usable_ms=round(probe.milliseconds(start, ready), 2), exit="forced" if terminate else "normal",
                        recovery_ms=round(probe.milliseconds(stopping, probe.ticks()), 2),
                        label_sha256=sha256(label).hexdigest(), icon_sha256=sha256(icon).hexdigest())
        finally:
            if view:
                view.close()
            if process.poll() is None:
                process.kill()
                process.wait()
            if guard:
                probe.wait(guard, 6000)
                probe.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--scope", choices=("host", "installed"), required=True)
    parser.add_argument("--app", type=Path)
    parser.add_argument("--cli", type=Path)
    parser.add_argument("--rounds", type=int, default=3)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.rounds < 2:
        parser.error("Use at least two rounds to cover both exit paths")
    real = args.scope == "installed"
    if real:
        if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount" or args.app or args.cli:
            parser.error("The installed mode runs only in a clean Windows Sandbox with the DeskKit MSI installed")
        app = Path(os.environ["LOCALAPPDATA"]) / "Programs/DeskKit/DeskKit.exe"
        cli = app.with_name("deskkit-cli.exe")
        data = Path(os.environ["APPDATA"]) / "DeskKit"
        cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
        assert app.is_file() and cli.is_file() and not app.with_name("portable.flag").exists()
        assert not data.exists() and not cache.exists()
        workspace = Path.home() / "M2-Fence-Residency"
        workspace.mkdir()
        files = workspace / "RedirectedDesktop"
        installed.redirect_desktop(files)
        fill(files)
    elif args.app and args.cli:
        app, cli = args.app.resolve(), args.cli.resolve()
    else:
        parser.error("Host mode requires the native App and CLI paths")

    previous_dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous_dpi
    try:
        with args.output.open("x", encoding="utf-8") as output:
            for trial in range(1, args.rounds + 1):
                modes = (True, False) if trial % 2 else (False, True)
                for scan in modes:
                    if real:
                        seed(data, files, scan)
                        record = measure(app, cli, data, cache, real, trial % 2 == 0)
                        data.rename(workspace / f"data-{trial}-{scan}")
                        cache.rename(workspace / f"cache-{trial}-{scan}")
                    else:
                        with portable_fixture(app) as (copy, data, cache, files):
                            seed(data, files, scan)
                            record = measure(copy, cli, data, cache, real, trial % 2 == 0)
                    record.update(trial=trial, conflict_scan=scan, scope=args.scope,
                                  windows_build=sys.getwindowsversion().build)
                    print(json.dumps(record), file=output, flush=True)
                    print(trial, scan, record["working_set"]["total"], file=sys.stderr, flush=True)
    finally:
        probe.probe["set_dpi"](previous_dpi)


if __name__ == "__main__":
    main()
