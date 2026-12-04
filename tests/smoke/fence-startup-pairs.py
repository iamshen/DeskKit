"""Compare complete native fence startup frames through the mounted host fixture."""

import argparse
import ctypes as c
from hashlib import sha256
import json
from pathlib import Path
import runpy
import subprocess
import threading
import time
from types import SimpleNamespace


host = SimpleNamespace(**runpy.run_path(str(Path(__file__).with_name("mounted-host-performance.py"))))


def icon_workers(owner):
    handle = host.snapshot(2, 0)
    if handle == host.w.HANDLE(-1).value:
        raise c.WinError(c.get_last_error())
    try:
        entry = host.ProcessEntry(size=c.sizeof(host.ProcessEntry))
        running = host.first(handle, c.byref(entry))
        result = set()
        while running:
            if entry.parent == owner and entry.executable.casefold() == "deskkit.exe":
                result.add(entry.pid)
            running = host.next_proc(handle, c.byref(entry))
        return result
    finally:
        host.close_handle(handle)


def configure(home, files, mode):
    layout_file = home / "data/layout.json"
    layout = json.loads(layout_file.read_text(encoding="utf-8"))
    fences = layout["displays"][0]["fences"]
    if mode == "empty":
        for sample in files.glob("*.txt"):
            sample.unlink()
    elif mode == "collapsed":
        fences[0]["is_collapsed"] = True
    elif mode == "multi":
        second = files.parent / "other"
        second.mkdir()
        for number in range(5):
            (second / f"y{number:02d}.txt").write_text("Isolated second fence", encoding="utf-8")
        fences.append(dict(id="other", title="第二格", rect=dict(x=980, y=118, width=320, height=410),
                           tabs=[dict(tab_id="other-root", target_path=str(second), is_mapped_folder=True)]))
    layout_file.write_text(json.dumps(layout), encoding="utf-8")


def startup(home, mode):
    expected = (0, 0) if mode == "empty" else (12, 0) if mode == "collapsed" else (12, 12)
    original = host.desktop_icon_preference()
    start = host.ticks()
    with subprocess.Popen([home / "DeskKit.exe", "--measure-mounted-host"], cwd=home,
                          stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
        view = guard = None
        stopping = threading.Event()
        observed_workers = set()

        def watch_workers():
            while not stopping.wait(.005):
                observed_workers.update(icon_workers(process.pid))

        watcher = None
        if mode in ("empty", "collapsed"):
            watcher = threading.Thread(target=watch_workers)
            watcher.start()
        try:
            hwnd = host.owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
            host.wait_for(lambda: host.visible(hwnd), "The first fence never became visible")
            view = host.Preview(process, hwnd)
            frame = view.submitted(start, *expected)
            assert view.records[0] == (frame, *expected), view.records[:5]
            if mode == "multi":
                second = host.owned(process, "DeskKit.DesktopFence", "↗ 第二格", descendants=True)
                host.wait_for(lambda: host.visible(second), "The second fence never became visible")
                second_frame = view.submitted(start, 5, 5)
                assert next(record for record in view.records if record[1] == 5) == (second_frame, 5, 5)

            assert host.wait_for(lambda: view.mounted_tick, "Mount did not finish")
            tray = host.owned(process, "DeskKit.Tray")
            note = host.owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
            host.wait_for(lambda: host.visible(note), "The restored note was never visible")
            reply = c.c_size_t()
            assert host.respond(tray, 0, 0, 0, 2, 2000, c.byref(reply))
            ready = host.ticks()

            icon_started = bool(icon_workers(process.pid))
            guard_pid, = host.guard_ids(process.pid)
            guard = host.open_process(0x00100400, False, guard_pid)
            assert guard
            result = dict(mode=mode, complete_frame_ms=round(host.milliseconds(start, frame), 2),
                          usable_ms=round(host.milliseconds(start, ready), 2), first_frame=list(expected))
            if mode in ("files", "multi"):
                label, icon = view.capture()
                assert len(set(label)) > 4 and len(set(icon)) > 4
                body = view.buffer[round(32 * view.scale) * view.width * 4:]
                result.update(label_sha256=sha256(label).hexdigest(), icon_sha256=sha256(icon).hexdigest(),
                              body_sha256=sha256(body).hexdigest())
                assert icon_started, "A visible file fixture never exposed its short-lived icon reader"
            else:
                assert not icon_started
            if mode == "multi":
                result["second_complete_frame_ms"] = round(host.milliseconds(start, second_frame), 2)

            host.wait_for(lambda: not icon_workers(process.pid), "Icon reader did not exit when idle", 2)
            if watcher:
                time.sleep(.1)
                stopping.set()
                watcher.join()
                assert not observed_workers, observed_workers
            assert host.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            state = host.w.DWORD()
            assert host.wait(guard, 6000) == 0 and host.exit_code(guard, c.byref(state)) and state.value == 0
            assert host.desktop_icon_preference() == original
            return result
        finally:
            stopping.set()
            if watcher:
                watcher.join()
            if view:
                view.close()
            if process.poll() is None:
                process.kill()
                process.wait()
            if guard:
                host.wait(guard, 6000)
                host.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", type=Path, required=True)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    parser.add_argument("--rounds", type=int, default=8)
    args = parser.parse_args()
    if args.rounds < 1:
        parser.error("Use at least one paired round")
    app_paths = (("base", args.base.resolve()), ("candidate", args.candidate.resolve()))
    rounds_by_mode = {"files": args.rounds, "empty": 2, "collapsed": 2, "multi": min(4, args.rounds)}
    previous_dpi = host.probe["set_dpi"](host.w.HANDLE(-4))
    assert previous_dpi
    try:
        for mode, rounds in rounds_by_mode.items():
            for trial in range(1, rounds + 1):
                pixels = {}
                for edition, app in reversed(app_paths) if trial % 2 == 0 else app_paths:
                    with host.fixture(app, args.cli.resolve()) as (home, files):
                        configure(home, files, mode)
                        record = startup(home, mode)
                        pixels[edition] = tuple(record.get(key) for key in ("label_sha256", "icon_sha256", "body_sha256"))
                        print(json.dumps(dict(record, edition=edition, trial=trial)), flush=True)
                assert pixels["base"] == pixels["candidate"], (mode, pixels)
    finally:
        host.probe["set_dpi"](previous_dpi)


if __name__ == "__main__":
    main()
