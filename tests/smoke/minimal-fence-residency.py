"""Measure one mapped fence and the real recovery guard without widget data."""

import argparse
from contextlib import contextmanager
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import tempfile
import time
from types import SimpleNamespace

from working_set_pages import pages


installed = SimpleNamespace(**runpy.run_path(str(Path(__file__).with_name("installed-desktop-performance.py"))))
probe = installed.probe
title = "↗ M2 正式映射格"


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
    temporary = tempfile.TemporaryDirectory(prefix="DeskKit-minimal-mounted-")
    try:
        home = Path(temporary.name)
        for source in (app, app.with_name("DeskKit.Guard.exe"), *app.parent.glob("*.dll")):
            shutil.copyfile(source, home / source.name)
        (home / "portable.flag").touch()
        files = home / "files"
        files.mkdir()
        fill(files)
        yield home / app.name, home / "data", home / "cache", files
    finally:
        # An icon worker can still be releasing the executable after the host and guard exit.
        deadline = time.monotonic() + 3
        while True:
            try:
                temporary.cleanup()
                break
            except PermissionError:
                if time.monotonic() >= deadline:
                    raise
                time.sleep(.1)


def measure(app, cli, data, cache, real, terminate, files=None, observe=False):
    visible = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    original = probe.desktop_icon_preference()
    icons_before = installed.icon_state()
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
            attribution = dict(host=pages(int(process._handle), detailed=True), guard=pages(guard, detailed=True))
            assert not (data / "deskkit.db").exists(), "This deployment contains light-office data"
            assert not probe.process_windows(process.pid, "DeskKit.Note")
            for caption in ("待办", "桌面月历", "DeskKit 快捷搜索", "设置中心"):
                assert not probe.process_windows(process.pid, "#32770", caption)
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

            refresh = None
            if files is not None:
                originals = {path.name: path.read_bytes() for path in files.iterdir()}
                assert len(originals) == 12
                refresh = installed.refresh_pixels(view, files, (label, icon),
                                                   mounted_item_count=None if real else len(originals), observe=observe)
                assert originals == {path.name: path.read_bytes() for path in files.iterdir()}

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
            icons_after = installed.icon_state()
            assert icons_after == icons_before
            return dict(working_set=idle, pages=attribution, dpi=dpi, host_parent=info["parentClass"],
                        usable_ms=round(probe.milliseconds(start, ready), 2), exit="forced" if terminate else "normal",
                        recovery_ms=round(probe.milliseconds(stopping, probe.ticks()), 2),
                        label_sha256=sha256(label).hexdigest(), icon_sha256=sha256(icon).hexdigest(),
                        icons_before=icons_before, icons_after=icons_after, guard_exit=status.value,
                        exit_code=process.returncode, **({"refresh": refresh} if refresh is not None else {}))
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
    parser.add_argument("--default-only", action="store_true")
    parser.add_argument("--measure-refresh", action="store_true")
    parser.add_argument("--observe-pixels", action="store_true", help="Include pixel readback timings during refresh")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.observe_pixels and not args.measure_refresh:
        parser.error("--observe-pixels requires --measure-refresh")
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
    payload = {artifact.name: sha256(artifact.read_bytes()).hexdigest()
               for artifact in (app, cli, app.with_name("DeskKit.Guard.exe"), app.with_name("e_sqlite3.dll"))}
    failures = []
    try:
        with args.output.open("x", encoding="utf-8") as output:
            for trial in range(1, args.rounds + 1):
                modes = (True,) if args.default_only else (True, False) if trial % 2 else (False, True)
                for scan in modes:
                    if real:
                        seed(data, files, scan)
                        record = measure(app, cli, data, cache, real, trial % 2 == 0,
                                         files if args.measure_refresh else None, observe=args.observe_pixels)
                        data.rename(workspace / f"data-{trial}-{scan}")
                        cache.rename(workspace / f"cache-{trial}-{scan}")
                    else:
                        with portable_fixture(app) as (copy, data, cache, files):
                            seed(data, files, scan)
                            record = measure(copy, cli, data, cache, real, trial % 2 == 0,
                                             files if args.measure_refresh else None, observe=args.observe_pixels)
                    record.update(trial=trial, conflict_scan=scan, scope=args.scope,
                                  windows_build=sys.getwindowsversion().build, payload=payload)
                    if scan and args.measure_refresh:
                        total = record["working_set"]["total"]
                        record["optimization_target_delta_bytes"] = total - 20_000_000
                        record["memory_budget_met"] = total <= 23_000_000
                        if not record["memory_budget_met"]:
                            failures.append((trial, scan, "memory"))
                    print(json.dumps(record), file=output, flush=True)
                    print(trial, scan, record["working_set"]["total"], file=sys.stderr, flush=True)
                    if args.measure_refresh:
                        refresh = record["refresh"]
                        if len(refresh) != 4 or not all(item.get("worker_state_verified") and
                                                       item.get("pixel_budget_met") for item in refresh):
                            failures.append((trial, scan, "pixels"))
    finally:
        probe.probe["set_dpi"](previous_dpi)
    if failures:
        raise SystemExit(f"Mapped fence acceptance failed in {failures}")


if __name__ == "__main__":
    main()
