"""Capture the actual QPC of the first mounted fence and the icons it contains."""

import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
import os
from pathlib import Path
import re
import subprocess
import threading

mounted = import_module("mounted-host-performance")
frame_line = re.compile(r"frame tick=(\d+) items=(\d+) icons=(\d+)")
mounted_line = re.compile(r"mounted tick=(\d+)")
phase_line = re.compile(r"startup_phase (\S+) tick=(\d+)")


def sample(home, cli, sync, diagnostic=False, delay_icons=False):
    preference = mounted.desktop_icon_preference()
    sync_lock = home / "data" / ".widget-sync.lock"
    assert not sync_lock.exists()
    env = dict(os.environ)
    if diagnostic or delay_icons:
        env["DESKKIT_DIAG_STARTUP"] = "1"
    if delay_icons:
        env["DESKKIT_DIAG_DELAY_ICONS"] = "2300"
    start = mounted.ticks()
    records, phases = [], {}
    marks = {}
    guard = None
    ready = {}
    with subprocess.Popen([home / "DeskKit.exe", "--measure-mounted-host"], cwd=home,
                          stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", env=env) as process:
        spawn = mounted.ticks()

        def read():
            for line in process.stdout:
                line = line.strip()
                if match := frame_line.fullmatch(line):
                    records.append(tuple(map(int, match.groups())))
                elif match := mounted_line.fullmatch(line):
                    marks["mounted"] = int(match[1])
                elif match := phase_line.fullmatch(line):
                    phases.setdefault(match[1], []).append(int(match[2]))

        reader = threading.Thread(target=read, daemon=True)
        reader.start()
        try:
            fence = mounted.owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
            mounted.wait_for(lambda: mounted.visible(fence), "Initial fence was not visible")
            visible = mounted.ticks()
            initial = mounted.wait_for(lambda: next((record for record in records if record[1] == 12), None),
                                       "Initial native submission was not reported")
            attached = mounted.wait_for(lambda: marks.get("mounted"), "The mounted callback did not finish")
            tray = mounted.owned(process, "DeskKit.Tray")
            note = mounted.owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
            mounted.wait_for(lambda: mounted.visible(note), "The startup note did not appear")
            answer = c.c_size_t()
            assert mounted.respond(tray, 0, 0, 0, 2, 2000, c.byref(answer)), "The tray did not answer"
            usable = mounted.ticks()
            guard_pid, = mounted.wait_for(lambda: mounted.guard_ids(process.pid), "Icon recovery guard not started")
            guard = mounted.open_process(0x00100410, False, guard_pid)
            assert guard
            raw = json.loads(subprocess.check_output([cli, "--ping-host"], encoding="utf-8", timeout=5))
            assert raw["isWindow"] and raw["bottomLayer"], raw
            if sync:
                mounted.wait_for(sync_lock.exists, "The sync watcher did not observe the empty folder")
            else:
                assert not sync_lock.exists()
            sync_seen = mounted.ticks() if sync else None

            stopping = mounted.ticks()
            assert mounted.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            status = w.DWORD()
            assert mounted.wait(guard, 6000) == 0 and mounted.exit_code(guard, c.byref(status)) and status.value == 0
            assert not list((home / "cache").glob("icon-recovery-*.bin"))
            assert preference == mounted.desktop_icon_preference()
            duration = lambda value: round(mounted.milliseconds(start, value), 2)
            ready = dict(popen_ms=duration(spawn), frame_ms=duration(initial[0]), initial_icons=initial[2],
                         visible_observed_ms=duration(visible), mounted_ms=duration(attached), usable_observed_ms=duration(usable),
                         sync_seen_by_ms=duration(sync_seen) if sync_seen else None,
                         guard_exit=status.value, recovery_ms=round(mounted.milliseconds(stopping, mounted.ticks()), 2),
                         shell_parent=raw["parentClass"], sync=sync, diagnostic=diagnostic, delayed_icons=delay_icons)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
            reader.join(2)
            if guard:
                mounted.wait(guard, 6000)
                mounted.close_handle(guard)
    ready["frames"] = [dict(ms=duration(tick), items=items, icons=icons) for tick, items, icons in records]
    ready["phase_ms"] = {name: [duration(tick) for tick in ticks] for name, ticks in phases.items()}
    if diagnostic:
        assert "before_fences" in phases and "after_wait_on_icons" in phases, "Expected an instrumented binary"
    if delay_icons:
        assert "icon_exchange_timeout" in phases and initial[2] < 12, "The fixture did not produce an icon timeout"
    return ready


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--pairs", type=int, default=8)
    parser.add_argument("--diagnostic", action="store_true")
    parser.add_argument("--delay-icons", action="store_true")
    args = parser.parse_args()
    assert args.pairs > 0 and (not args.delay_icons or args.diagnostic)
    prior_dpi = mounted.probe["set_dpi"](w.HANDLE(-4))
    assert prior_dpi
    try:
        with args.output.open("x", encoding="utf-8") as output:
            for trial in range(1, args.pairs + 1):
                for sync in (False, True) if trial % 2 else (True, False):
                    with mounted.fixture(args.app, args.cli, sync) as (home, _):
                        record = sample(home, args.cli, sync, args.diagnostic, args.delay_icons)
                    record["trial"] = trial
                    print(json.dumps(record), file=output, flush=True)
    finally:
        mounted.probe["set_dpi"](prior_dpi)


if __name__ == "__main__":
    main()
