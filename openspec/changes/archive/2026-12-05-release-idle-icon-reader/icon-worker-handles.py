"""Track the actual child Process handle and parent pipe handles of an isolated fence."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import struct
import subprocess
from tempfile import TemporaryDirectory
import time
import uuid

host = import_module("mounted-host-performance")
fence = import_module("fence-refresh")
kernel = fence.kernel
ntdll = c.WinDLL("ntdll")
query = fence.native(ntdll, "NtQueryInformationProcess", c.c_long, w.HANDLE, w.ULONG,
                     c.c_void_p, w.ULONG, c.POINTER(w.ULONG))
duplicate = fence.native(kernel, "DuplicateHandle", w.BOOL, w.HANDLE, w.HANDLE,
                         w.HANDLE, c.POINTER(w.HANDLE), w.DWORD, w.BOOL, w.DWORD)
current = fence.native(kernel, "GetCurrentProcess", w.HANDLE)()
file_type = fence.native(kernel, "GetFileType", w.DWORD, w.HANDLE)
process_id = fence.native(kernel, "GetProcessId", w.DWORD, w.HANDLE)
close = fence.native(kernel, "CloseHandle", w.BOOL, w.HANDLE)


def handles(handle, worker_id):
    size = 32768
    used = w.ULONG()
    while True:
        buffer = c.create_string_buffer(size)
        status = query(handle, 51, buffer, size, c.byref(used)) & 0xFFFFFFFF
        if status not in (0xC0000004, 0xC0000023):
            assert status == 0, hex(status)
            break
        size = max(size * 2, used.value)
    # PROCESS_HANDLE_SNAPSHOT_INFORMATION and PROCESS_HANDLE_TABLE_ENTRY_INFO on win-x64.
    count, = struct.unpack_from("<Q", buffer)
    related, pipes = [], []
    for index in range(count):
        value, = struct.unpack_from("<Q", buffer, 16 + index * 40)
        copy = w.HANDLE()
        if not duplicate(handle, value, current, c.byref(copy), 0, False, 2):
            continue
        try:
            if worker_id and process_id(copy) == worker_id:
                related.append(value)
            if file_type(copy) == 3:
                pipes.append(value)
        finally:
            close(copy)
    return dict(total=count, child=sorted(related), pipes=sorted(pipes))


def measure(app, rounds, expiry_delay=0):
    with TemporaryDirectory(prefix="DeskKit-reader-lifetime-") as tmp:
        root = Path(tmp)
        folder = root / "files"
        folder.mkdir()
        title = f"reader-{uuid.uuid4().hex}"
        layout = dict(version=2, displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080),
                      fences=[dict(id="probe", title=title, rect=dict(x=120, y=120, width=320, height=240),
                      tabs=[dict(tab_id="mapped", target_path=str(folder), is_mapped_folder=True)])])])
        (root / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
        with subprocess.Popen([app, "--preview-fences", root, "--trace-frames"],
                              stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
            view = None
            try:
                window = host.wait_for(lambda: fence.find_window("DeskKit.DesktopFence", "↗ " + title),
                                       "Mapped preview did not open")
                view = fence.Preview(process, window)
                initial = handles(int(process._handle), None)
                seen = set()
                for cycle in range(1, rounds + 1):
                    start = fence.ticks()
                    first = folder / f"a-{cycle}.txt"
                    first.touch()
                    cold_ms = fence.milliseconds(start, view.submitted(start, 1, 1))
                    child, = host.child_ids(process.pid, "deskkit.exe")
                    assert child not in seen
                    seen.add(child)
                    first_child = child
                    if expiry_delay:
                        time.sleep(expiry_delay)

                    start = fence.ticks()
                    second = folder / f"z-{cycle}.txt"
                    second.touch()
                    warm = view.submitted(start, 2, 2)
                    child, = host.child_ids(process.pid, "deskkit.exe")
                    if not expiry_delay:
                        assert child == first_child
                    hot = handles(int(process._handle), child)
                    new_pipes = sorted(set(hot["pipes"]) - set(initial["pipes"]))
                    assert hot["child"] and len(hot["pipes"]) >= 2, hot
                    host.wait_for(lambda: not host.child_ids(process.pid, "deskkit.exe"),
                                  "The idle icon reader did not exit")
                    time.sleep(0.15)  # Leave the exit callback time to run, with no Wake/request.
                    idle = handles(int(process._handle), child)
                    yield dict(cycle=cycle, worker_pid=child, first_worker_pid=first_child, expiry_delay=expiry_delay,
                               cold_ms=round(cold_ms, 3),
                               warm_ms=round(fence.milliseconds(start, warm), 3), initial=initial["total"], hot=hot["total"],
                               idle=idle["total"], hot_child=hot["child"], idle_child=idle["child"],
                               new_pipes=new_pipes, hot_pipes=hot["pipes"], idle_pipes=idle["pipes"],
                               released_pipes=sorted(set(hot["pipes"]) - set(idle["pipes"])))
                    start = fence.ticks()
                    first.unlink()
                    second.unlink()
                    view.submitted(start, 0, 0)
                assert fence.post(window, 0x0010, 0, 0) and process.wait(timeout=3) == 0
            finally:
                if view is not None:
                    view.close()
                if process.poll() is None:
                    process.kill()
                    process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--expiry-races", action="store_true")
    args = parser.parse_args()
    previous_dpi = fence.set_dpi(w.HANDLE(-4))
    assert previous_dpi
    try:
        if args.expiry_races:
            for delay in (0.58, 0.62, 0.66, 0.70):
                for row in measure(args.candidate.resolve(), 3, delay):
                    print(json.dumps(row), flush=True)
                    assert not row["idle_child"] and len(row["released_pipes"]) == 2, row
            return
        for variant, app in (("baseline", args.baseline), ("candidate", args.candidate),
                             ("candidate", args.candidate), ("baseline", args.baseline)):
            for row in measure(app.resolve(), 3):
                print(json.dumps(dict(variant=variant, **row)), flush=True)
                if variant == "baseline":
                    assert row["idle_child"] and not row["released_pipes"], row
                else:
                    assert not row["idle_child"] and len(row["released_pipes"]) == 2, row
    finally:
        fence.set_dpi(previous_dpi)


if __name__ == "__main__":
    main()
