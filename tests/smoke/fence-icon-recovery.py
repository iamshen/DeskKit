"""Verify automatic recovery of actual Shell pixels through an isolated native fence."""

import argparse
import ctypes as c
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import tempfile
import time
import uuid

fence = import_module("fence-refresh")
startup = import_module("fence-startup-pairs")


def digest(pixels):
    return sha256(pixels).hexdigest()


def sample(exe, mode=None, refresh=False, wait_after_first=2):
    with tempfile.TemporaryDirectory(prefix="deskkit-icon-recovery-") as temp:
        root = Path(temp)
        folder = root / "files"
        folder.mkdir()
        item = folder / "sample.txt"
        if not refresh:
            item.write_text("Shell icon fixture", encoding="utf-8")
        title = "icon-recovery-" + uuid.uuid4().hex
        placement = dict(id="probe", title=title, rect=dict(x=120, y=120, width=320, height=240),
                         tabs=[dict(tab_id="mapped", target_path=str(folder), is_mapped_folder=True)])
        layout = dict(version=2, theme=dict(mode="light", global_opacity=1),
                      displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080), fences=[placement])])
        (root / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
        env = os.environ.copy()
        if mode is not None:
            env.update(DESKKIT_ICON_TEST_MODE=mode, DESKKIT_ICON_TEST_MARKER=str(root / "first-request"))
        log = root / "worker.log"
        with log.open("wb") as errors:
            start = fence.ticks()
            process = subprocess.Popen([exe.resolve(), "--preview-fences", root, "--trace-frames"], env=env,
                                       stdout=subprocess.PIPE, stderr=errors, text=True, encoding="utf-8")
            view = None
            try:
                hwnd = startup.host.wait_for(lambda: fence.find_window("DeskKit.DesktopFence", "↗ " + title),
                                             "Fence did not open")
                startup.host.wait_for(lambda: startup.host.visible(hwnd), "Fence was never shown")
                view = fence.Preview(process, hwnd)
                view.submitted(start, int(not refresh))
                if refresh:
                    staged = root / item.name
                    staged.write_text("Shell icon fixture", encoding="utf-8")
                    time.sleep(0.25)  # Let the directory watcher settle before an atomic arrival.
                    start = fence.ticks()
                    staged.rename(item)
                view.submitted(start, 1)
                time.sleep(wait_after_first)
                label, icon = view.capture()
                with view.ready:
                    frames = [(round(fence.milliseconds(start, tick), 2), icons)
                              for tick, items, icons in view.records if tick >= start and items == 1]
                assert not startup.icon_workers(process.pid), "An icon worker remained after idle"
                result = dict(mode=mode or "healthy", refresh=refresh, frames=frames,
                              label=digest(label), icon=digest(icon),
                              working_set=startup.host.working_set(int(process._handle)))
                assert fence.post(hwnd, 0x0010, 0, 0) and process.wait(timeout=3) == 0
            finally:
                if view is not None:
                    view.close()
                if process.poll() is None:
                    process.terminate()
                    process.wait()
        lines = log.read_text(encoding="utf-8").splitlines()
        result["requests"] = [line.split()[-1] for line in lines if line.startswith("icon_probe ")]
        result["accepted_prefetch"] = lines.count("icon_probe_accepted_prefetch")
        return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--candidate", type=Path)
    parser.add_argument("--healthy-pairs", type=int, default=2)
    args = parser.parse_args()

    previous_dpi = fence.set_dpi(fence.w.HANDLE(-4))
    assert previous_dpi
    try:
        def record(binary, exe, *options, **timing):
            row = sample(exe, *options, **timing)
            print(json.dumps(dict(binary=binary, **row)), flush=True)
            return row

        baseline = record("baseline", args.baseline)
        broken = record("baseline", args.baseline, "first", wait_after_first=3.5)
        assert baseline["frames"][0][1] == 1
        assert broken["requests"] == ["delay"] and all(icons == 0 for _, icons in broken["frames"]), broken
        assert broken["label"] == baseline["label"] and broken["icon"] != baseline["icon"]
        if args.candidate is None:
            return
        for trial in range(args.healthy_pairs):
            pair = [("baseline", args.baseline), ("candidate", args.candidate)]
            for binary, exe in pair if trial % 2 else reversed(pair):
                healthy = record(binary, exe)
                assert healthy["frames"][0][1] == 1 and healthy["icon"] == baseline["icon"], healthy
        for refresh in (False, True):
            recovered = record("candidate", args.candidate, "first", refresh, wait_after_first=3.6)
            assert recovered["requests"] == ["delay", "first"], recovered
            assert recovered["frames"][0][1] == 0 and recovered["frames"][-1][1] == 1, recovered
            assert recovered["icon"] == baseline["icon"] and recovered["label"] == baseline["label"], recovered
        for mode, expected in (("missing", ["missing"]), ("always", ["delay", "delay"])):
            permanent = record("candidate", args.candidate, mode, wait_after_first=4)
            assert permanent["requests"] == expected, permanent
            assert all(icons == 0 for _, icons in permanent["frames"]), permanent
            assert permanent["icon"] == broken["icon"] and permanent["label"] == baseline["label"], permanent
        prefetched = record("candidate", args.candidate, "always", refresh=True, wait_after_first=6.5)
        assert prefetched["accepted_prefetch"] == 1 and prefetched["requests"] == ["delay", "delay"], prefetched
        assert all(icons == 0 for _, icons in prefetched["frames"]), prefetched
        assert prefetched["icon"] == broken["icon"] and prefetched["label"] == baseline["label"], prefetched
    finally:
        fence.set_dpi(previous_dpi)


if __name__ == "__main__":
    main()
