"""Measure actual working set in one portable mounted host and a separate isolated search process."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import json
import subprocess
import tempfile
import time
from pathlib import Path
from zipfile import ZipFile
from calendar_window import api, child, is_window, owned, send
from portable_fixture import prepare_empty_layout

class Counters(c.Structure):
    _fields_ = [("size", w.DWORD), ("faults", w.DWORD)] + [
        (name, c.c_size_t) for name in ("peak", "working", "peak_paged", "paged", "peak_nonpaged",
                                       "nonpaged", "pagefile", "peak_pagefile")]

memory = c.WinDLL("psapi", use_last_error=True).GetProcessMemoryInfo
memory.argtypes = [w.HANDLE, c.POINTER(Counters), w.DWORD]
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)

def sample(proc):
    data = Counters(size=c.sizeof(Counters))
    if not memory(int(proc._handle), c.byref(data), data.size):
        raise c.WinError(c.get_last_error())
    return data.working

def measure(target, preview):
    data = target / "data"
    args = [target / "DeskKit.exe"]
    if preview:
        args.extend(["--preview-quick-search", data])
    proc = subprocess.Popen(args, cwd=target.parent)
    try:
        tray = owned(proc, "DeskKit.Tray")
        time.sleep(5)
        print("search preview" if preview else "normal host", "initial", sample(proc), flush=True)
        windows = [(11, "#32770", "DeskKit 快捷搜索")] if preview else [
            (12, "#32770", "设置中心"), (7, "#32770", "待办"),
            (10, "#32770", "桌面月历"), (9, "DeskKit.Note", None)]
        for command, kind, title in windows:
            assert post(tray, 0x111, command, 0)
            panel = owned(proc, kind, title, descendants=kind == "DeskKit.Note" or title in ("待办", "桌面月历"))
            time.sleep(1)
            opened = sample(proc)
            assert post(panel, 0x10, 0, 0)
            deadline = time.monotonic() + 4
            while is_window(panel) and time.monotonic() < deadline:
                time.sleep(.02)
            assert not is_window(panel)
            time.sleep(5)
            print(title or "便签", "open", opened, "closed", sample(proc), flush=True)
        send(tray, 0x111, 2, 0)
        assert proc.wait(timeout=5) == 0
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("archive", type=Path)
args = parser.parse_args()
with tempfile.TemporaryDirectory(prefix="DeskKit-widget-memory-") as temporary:
    target = Path(temporary)
    with ZipFile(args.archive) as bundle:
        assert all(Path(name).name == name for name in bundle.namelist())
        bundle.extractall(target)
    prepare_empty_layout(target)
    data = target / "data"
    documents = data / "files"
    documents.mkdir()
    (documents / "临时文件.txt").write_text("test", encoding="utf8")
    (data / "settings.json").write_text(json.dumps({"search":{"index_roots":[str(documents)],"prefer_everything":False}}))
    subprocess.run([target / "deskkit-cli.exe", "--todo", data, "add", "default", "测量待办"], check=True, capture_output=True)
    measure(target, False)
    measure(target, True)
