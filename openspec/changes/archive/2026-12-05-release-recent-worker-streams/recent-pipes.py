"""Count durable pipes after repeated use of the real AOT Recent reader."""
import argparse
import ctypes as c
from importlib import import_module
from importlib.util import module_from_spec, spec_from_file_location
import json
from pathlib import Path
import subprocess
import tempfile
from time import sleep

from calendar_window import child, is_window, owned, send

worker = import_module("recent-worker")


def pipe_probe():
    archive = Path(__file__).resolve().parents[1]
    if archive.name != "archive":
        archive /= "archive"
    path = archive / "2026-12-05-release-idle-icon-reader" / "icon-worker-handles.py"
    spec = spec_from_file_location("icon_worker_handles", path)
    result = module_from_spec(spec)
    spec.loader.exec_module(result)
    return result.handles


def query_and_close(process, tray, document):
    send(tray, 0x111, 11, 0)
    panel = owned(process, "#32770", "桌匣快捷搜索")
    listing = child(panel, 205)
    body = c.create_unicode_buffer(document.stem)
    assert send(child(panel, 202), 0x0C, 0, c.addressof(body))
    worker.wait_for(lambda: send(listing, 0x18B, 0, 0) == 1, "Recent query returned no result")
    text = c.create_unicode_buffer(512)
    send(listing, 0x189, 0, c.addressof(text))
    assert document.name in text.value, text.value
    assert worker.post(panel, 0x10, 0, 0)
    worker.wait_for(lambda: not is_window(panel), "Search did not close")
    worker.wait_for(lambda: worker.worker_child(process.pid) is None, "Recent worker still alive")


def exercise(app, recent, system, local, rounds, snapshot):
    data = recent.parent
    with subprocess.Popen([app, "--preview-quick-search", data]) as process:
        handle = int(process._handle)
        try:
            tray = owned(process, "DeskKit.Tray")
            # Initialize the panel and its normal IPC while the Recent worker is bypassed.
            unused = recent.rename(data / "held-Recent")
            try:
                query_and_close(process, tray, local)
                sleep(.2)
            finally:
                unused.rename(recent)
            before_recent = snapshot(handle, None)
            query_and_close(process, tray, system)
            sleep(.2)
            initial = snapshot(handle, None)
            yield dict(cycle=0, pipes=initial["pipes"], handles=initial["total"],
                       before_first_worker=before_recent["pipes"])
            for cycle in range(1, rounds + 1):
                query_and_close(process, tray, system)
                sleep(.2)
                current = snapshot(handle, None)
                yield dict(cycle=cycle, handles=current["total"], pipes=current["pipes"],
                           retained=sorted(set(current["pipes"]) - set(initial["pipes"])))
            assert worker.post(tray, 0x111, 2, 0) and process.wait(5) == 0
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("baseline", "candidate", "out"):
        parser.add_argument(f"--{arg}", required=True, type=Path)
    parser.add_argument("--rounds", type=int, default=8)
    args = parser.parse_args()
    snapshot = pipe_probe()
    with tempfile.TemporaryDirectory(prefix="DeskKit-Recent-pipes-") as folder, args.out.open("x", encoding="utf-8") as stream:
        data = Path(folder)
        recent, system, local = worker.create_fixture(data)
        for index, name in enumerate(("baseline", "candidate", "candidate", "baseline"), start=1):
            records = list(exercise(getattr(args, name), recent, system, local, args.rounds, snapshot))
            for record in records:
                print(json.dumps(dict(arm=index, variant=name, **record)), file=stream, flush=True)
            actual = [len(record["retained"]) for record in records[1:]]
            expected = list(range(1, args.rounds + 1)) if name == "baseline" else [0] * args.rounds
            assert actual == expected, (index, name, actual, expected)
            print(index, name, actual, flush=True)


if __name__ == "__main__":
    main()
