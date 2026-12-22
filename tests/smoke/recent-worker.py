"""Enforce the Recent worker's cancellation and fallback with a suspended disposable child."""
import argparse
import ctypes as c
import json
import os
import runpy
import shutil
import subprocess
import tempfile
from ctypes import wintypes as w
from pathlib import Path

from calendar_window import api, child, is_window, owned, publish, root, send

probe = runpy.run_path(str(Path(__file__).with_name("mounted-host-performance.py")))
snapshot, first, next_process, ProcessEntry, close = (
    probe[key] for key in ("snapshot", "first", "next_proc", "ProcessEntry", "close_handle"))
open_process, wait, wait_for = (probe[key] for key in ("open_process", "wait", "wait_for"))
kernel, native = probe["kernel"], probe["native"]
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)


class ThreadEntry(c.Structure):
    _fields_ = [("size", w.DWORD), ("usage", w.DWORD), ("thread", w.DWORD),
                ("owner", w.DWORD), ("base_priority", w.LONG), ("delta_priority", w.LONG), ("flags", w.DWORD)]


first_thread = native(kernel, "Thread32First", w.BOOL, w.HANDLE, c.POINTER(ThreadEntry))
next_thread = native(kernel, "Thread32Next", w.BOOL, w.HANDLE, c.POINTER(ThreadEntry))
open_thread = native(kernel, "OpenThread", w.HANDLE, w.DWORD, w.BOOL, w.DWORD)
suspend = native(kernel, "SuspendThread", w.DWORD, w.HANDLE)
terminate = native(kernel, "TerminateProcess", w.BOOL, w.HANDLE, w.UINT)
invalid = w.HANDLE(-1).value


def worker_child(pid):
    handle = snapshot(2, 0)
    if handle == invalid:
        raise c.WinError(c.get_last_error())
    try:
        process = ProcessEntry(size=c.sizeof(ProcessEntry))
        found = first(handle, c.byref(process))
        while found:
            if process.parent == pid and process.executable.casefold() == "deskkit.exe":
                return process.pid
            found = next_process(handle, c.byref(process))
    finally:
        close(handle)
    return None


def pause_child(pid):
    handle = snapshot(4, 0)
    if handle == invalid:
        raise c.WinError(c.get_last_error())
    count = 0
    try:
        thread = ThreadEntry(size=c.sizeof(ThreadEntry))
        found = first_thread(handle, c.byref(thread))
        while found:
            if thread.owner == pid and (window_thread := open_thread(2, False, thread.thread)):
                try:
                    if suspend(window_thread) != 0xffffffff:
                        count += 1
                finally:
                    close(window_thread)
            found = next_thread(handle, c.byref(thread))
    finally:
        close(handle)
    return count


def create_fixture(data):
    recent = data / "Recent"
    recent.mkdir()
    system = data / "临时系统文档.txt"
    local = data / "保留的示例文档.txt"
    system.touch()
    local.touch()
    cache = data / "cache"
    cache.mkdir()
    (cache / "recent-search.json").write_text(json.dumps(
        [{"Path": str(local), "UnixMilliseconds": 1}]), encoding="utf8")
    (data / "settings.json").write_text('{"search":{"index_roots":[],"prefer_everything":false}}', encoding="utf8")
    shortcut = recent / "000.lnk"
    command = ("$shell=New-Object -ComObject WScript.Shell;"
               "$link=$shell.CreateShortcut($env:DeskKitProbeLink);"
               "$link.TargetPath=$env:DeskKitProbeTarget;$link.Save()")
    subprocess.run(["powershell.exe", "-NoProfile", "-Command", command], check=True,
                   env=dict(os.environ, DeskKitProbeLink=str(shortcut), DeskKitProbeTarget=str(system)))
    for index in range(1, 128):
        shutil.copyfile(shortcut, recent / f"{index:03}.lnk")
    return recent, system, local


def exercise(app, data, local, operation):
    process = subprocess.Popen([app, "--preview-quick-search", data])
    held = None
    try:
        tray = owned(process, "DeskKit.Tray")
        assert post(tray, 0x111, 11, 0)
        worker = wait_for(lambda: worker_child(process.pid), "Recent worker did not start")
        held = open_process(0x00100001, False, worker)  # SYNCHRONIZE | PROCESS_TERMINATE
        assert held and pause_child(worker) > 0, "Could not suspend the test-owned Recent worker"
        assert wait(held, 80) == 258, "The test worker was not held"
        dialog = owned(process, "#32770", "DeskKit 快捷搜索")
        if operation == "cancel":
            assert post(dialog, 0x10, 0, 0)
            wait_for(lambda: not is_window(dialog), "Search did not close")
            assert wait(held, 1000) == 0, "Closing search left a blocked worker"
        else:
            query = c.create_unicode_buffer(local.stem)
            assert send(child(dialog, 202), 0x0c, 0, c.addressof(query))
            assert wait(held, 4500) == 0, "Timed-out worker remained alive"
            listing = child(dialog, 205)
            wait_for(lambda: send(listing, 0x18b, 0, 0) == 1, "All results lost the local history after timeout")
            result = c.create_unicode_buffer(512)
            assert send(listing, 0x189, 0, c.addressof(result)) >= 0 and local.name in result.value
            assert post(dialog, 0x10, 0, 0)
        assert post(tray, 0x111, 2, 0) and process.wait(5) == 0
    finally:
        if held:
            if wait(held, 0) == 258:
                terminate(held, 99)
                wait(held, 2000)
            close(held)
        if process.poll() is None:
            process.terminate()
            process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, default=root / "DeskKit.App" / publish / "DeskKit.exe")
    app = parser.parse_args().app
    with tempfile.TemporaryDirectory(prefix="DeskKit-Recent-worker-") as temporary:
        data = Path(temporary)
        recent, system, local = create_fixture(data)
        command = subprocess.run([app, "--read-system-recent"], input=str(recent) + "\n", encoding="utf8",
                                 capture_output=True, check=True, timeout=5)
        assert len(results := json.loads(command.stdout)) == 128
        assert all(Path(item["Path"]) == system and item["UnixMilliseconds"] > 0 for item in results)
        exercise(app, data, local, "cancel")
        exercise(app, data, local, "timeout")
        with subprocess.Popen([app, "--read-system-recent"], stdin=subprocess.PIPE) as idle_worker:
            try:
                assert idle_worker.wait(timeout=5) == 1
            finally:
                if idle_worker.poll() is None:
                    idle_worker.kill()
                    idle_worker.wait()
    print("worker_one_request=True native_shell_paths=True blocked_worker_cancelled=True "
          "timeout_found_local_history=True child_deadline=True")


if __name__ == "__main__":
    main()
