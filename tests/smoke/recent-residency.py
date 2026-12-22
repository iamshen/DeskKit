"""Compare the same search-window lifecycle with missing, empty and populated Recent folders."""
import argparse
import ctypes as c
import json
import ntpath
import os
import subprocess
import tempfile
import time
from collections import Counter
from ctypes import wintypes as w
from pathlib import Path

from calendar_window import api, child, is_window, owned, publish, root, text

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
kernel = c.WinDLL("kernel32", use_last_error=True)
psapi = c.WinDLL("psapi", use_last_error=True)
open_process = kernel.OpenProcess
open_process.argtypes = [w.DWORD, w.BOOL, w.DWORD]
open_process.restype = w.HANDLE
close_handle = kernel.CloseHandle
close_handle.argtypes = [w.HANDLE]


class Region(c.Structure):
    _fields_ = [("base", c.c_void_p), ("allocation", c.c_void_p), ("allocation_protection", w.DWORD),
                ("partition", w.WORD), ("size", c.c_size_t), ("state", w.DWORD), ("protection", w.DWORD), ("kind", w.DWORD)]


query_pages = psapi.QueryWorkingSet
query_pages.argtypes = [w.HANDLE, c.c_void_p, w.DWORD]
query_region = kernel.VirtualQueryEx
query_region.argtypes = [w.HANDLE, c.c_void_p, c.POINTER(Region), c.c_size_t]
query_region.restype = c.c_size_t
name_mapping = psapi.GetMappedFileNameW
name_mapping.argtypes = [w.HANDLE, c.c_void_p, w.LPWSTR, w.DWORD]


def snapshot(pid):
    handle = open_process(0x0410, False, pid)
    if not handle:
        raise c.WinError(c.get_last_error())
    try:
        addresses = (c.c_size_t * 262144)()
        if not query_pages(handle, addresses, c.sizeof(addresses)):
            raise c.WinError(c.get_last_error())
        region, totals, modules, allocations = Region(), Counter(), Counter(), {}
        for page in sorted((entry >> 12) << 12 for entry in addresses[1:addresses[0] + 1]):
            if region.base is None or not region.base <= page < region.base + region.size:
                if not query_region(handle, page, c.byref(region), c.sizeof(region)):
                    continue
            kind = {0x1000000: "image", 0x40000: "mapped", 0x20000: "private"}.get(region.kind, "other")
            totals[kind] += 4096
            if kind == "image":
                if region.allocation not in allocations:
                    name = c.create_unicode_buffer(512)
                    name_mapping(handle, region.allocation, name, len(name))
                    allocations[region.allocation] = ntpath.basename(name.value)
                modules[allocations[region.allocation]] += 4096
        return totals, modules
    finally:
        close_handle(handle)


def wait(check):
    until = time.monotonic() + 5
    while time.monotonic() < until:
        if check():
            return
        time.sleep(.025)
    raise TimeoutError("Search preview state was not reached")


def measure(app, mode):
    with tempfile.TemporaryDirectory(prefix="DeskKit-Recent-Attribution-") as temporary:
        data = Path(temporary)
        (data / "settings.json").write_text('{"search":{"index_roots":[],"prefer_everything":false}}', encoding="utf8")
        recent = data / "Recent"
        if mode != "absent":
            recent.mkdir()
        if mode == "link":
            target = data / "fixture.txt"
            target.write_text("isolated document", encoding="utf8")
            command = ("$shell=New-Object -ComObject WScript.Shell;"
                       "$link=$shell.CreateShortcut($env:DeskKitProbeLink);"
                       "$link.TargetPath=$env:DeskKitProbeTarget;$link.Save()")
            subprocess.run(["powershell.exe", "-NoProfile", "-Command", command], check=True,
                           env=dict(os.environ, DeskKitProbeLink=str(recent / "fixture.lnk"), DeskKitProbeTarget=str(target)))
        process = subprocess.Popen([app, "--preview-quick-search", data])
        try:
            tray = owned(process, "DeskKit.Tray")
            time.sleep(.5)
            baseline, baseline_modules = snapshot(process.pid)
            assert post(tray, 0x111, 11, 0)
            dialog = owned(process, "#32770", "DeskKit 快捷搜索")
            wait(lambda: child(dialog, 204) and text(child(dialog, 204)) != "正在加载…")
            time.sleep(.4)
            assert post(dialog, 0x10, 0, 0)
            wait(lambda: not is_window(dialog))
            time.sleep(2.5)
            closed, closed_modules = snapshot(process.pid)
            assert post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            closed.subtract(baseline)
            closed_modules.subtract(baseline_modules)
            return dict(delta=dict(closed), image_modules=dict(closed_modules.most_common(12)))
        finally:
            if process.poll() is None:
                process.terminate()
                process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, default=root / "DeskKit.App" / publish / "DeskKit.exe")
    parser.add_argument("--rounds", type=int, default=2)
    args = parser.parse_args()
    for trial in range(args.rounds):
        conditions = ("absent", "empty", "link") if trial % 2 == 0 else ("link", "empty", "absent")
        for mode in conditions:
            print(json.dumps(dict(mode=mode, repeat=trial + 1, **measure(args.app.resolve(), mode))), flush=True)


if __name__ == "__main__":
    main()
