"""Independent Native AOT search preview sensitivity to reopen timing."""
import argparse
from collections import defaultdict
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import shutil
from statistics import median
import subprocess
import sys
import tempfile
import time

p = argparse.ArgumentParser()
p.add_argument("tests", type=Path)
p.add_argument("baseline", type=Path)
p.add_argument("candidate", type=Path)
p.add_argument("cli", type=Path)
p.add_argument("--pairs", default=3, type=int)
p.add_argument("--files", action="store_true")
args = p.parse_args()
sys.path.insert(0, str(args.tests.resolve()))

from calendar_window import api, child, find, is_window, owned, owner
from working_set_pages import pages
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
respond = api("SendMessageTimeoutW", w.LPARAM, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t,
              w.UINT, w.UINT, c.POINTER(c.c_size_t))
visible = api("IsWindowVisible", w.BOOL, w.HWND)


def request(hwnd, msg, wp=0, lp=0):
    result = c.c_size_t()
    assert respond(hwnd, msg, wp, lp, 2, 1000, c.byref(result)), (hwnd, msg)
    return c.c_ssize_t(result.value).value


def wait(get, label):
    deadline = time.perf_counter() + 6
    while time.perf_counter() < deadline:
        if value := get():
            return value
        time.sleep(.001)
    raise AssertionError(label)


def search(pid):
    hwnd = None
    while hwnd := find(None, hwnd, "#32770", "桌匣快捷搜索"):
        actual = w.DWORD()
        owner(hwnd, c.byref(actual))
        if actual.value == pid and visible(hwnd) and child(hwnd, 202) and child(hwnd, 205):
            return hwnd


def open_search(process, tray):
    start = time.perf_counter()
    assert post(tray, 0x111, 11, 0)
    hwnd = wait(lambda: search(process.pid), "Search window not visible")
    shown = time.perf_counter()
    query = c.create_unicode_buffer("测量")
    assert request(child(hwnd, 202), 0xC, 0, c.addressof(query))
    wait(lambda: request(child(hwnd, 205), 0x18B) > 0, "Search query did not return fixture data")
    ready = time.perf_counter()
    return hwnd, dict(visible_ms=round(1000 * (shown - start), 2),
                      results_ms=round(1000 * (ready - start), 2))


def memory(process):
    return {key: int(val) for key, val in pages(int(process._handle))["totals"].items()}


def measure(app, data, order):
    proc = subprocess.Popen([app, "--preview-quick-search", data])
    try:
        tray = owned(proc, "DeskKit.Tray")
        time.sleep(.35)
        before = memory(proc)
        hwnd, cold = open_search(proc, tray)
        reports = {}
        for mode, gap in order:
            start = time.perf_counter()
            if mode == "async":
                assert post(hwnd, 0x10, 0, 0)
                wait(lambda: not is_window(hwnd), "Search window not destroyed")
            else:
                request(hwnd, 0x10)
                assert not is_window(hwnd)
            closed = time.perf_counter()
            if gap:
                time.sleep(gap)
            hwnd, durations = open_search(proc, tray)
            reports[f"{mode}-{gap}"] = dict(**durations, close_ms=round(1000 * (closed-start), 2))
        request(hwnd, 0x10)
        time.sleep(1.5)
        after = memory(proc)
        assert not search(proc.pid)
        assert post(tray, 0x111, 2, 0) and proc.wait(timeout=6) == 0
        return dict(cold=cold, reopen=reports, before=before, after=after)
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()


with tempfile.TemporaryDirectory(prefix="DeskKit-isolated-search-close-") as tmp:
    root = Path(tmp)
    seed = root / "seed"
    seed.mkdir()
    scopes = []
    if args.files:
        files = root / "isolated-files"
        files.mkdir()
        for index in range(12):
            (files / f"测量文档{index:02d}.txt").write_text("DeskKit isolated search source", encoding="utf8")
        scopes.append(str(files))
    (seed / "settings.json").write_text(json.dumps({"search": {"index_roots": scopes, "prefer_everything": False}}),
                                        encoding="utf8")
    (seed / "layout.json").write_text('{"version":2,"theme":{"search_hotkey":"Ctrl+Alt+Shift+F22"},"displays":[]}', encoding="utf8")
    for command in (("--note", seed, "add", "测量正文", "验证搜索关闭"), ("--todo", seed, "add", "default", "测量下一项")):
        subprocess.run([args.cli, *command], check=True, capture_output=True)
    stages = [("sync", 0), ("sync", .25), ("sync", 1.2), ("async", 0)]
    for index in range(1, args.pairs + 1):
        variants = [("baseline", args.baseline), ("candidate", args.candidate)]
        if index % 2 == 0:
            variants.reverse()
        ordered = stages[index-1:] + stages[:index-1]
        for name, app in variants:
            fixture = root / f"{index}-{name}"
            shutil.copytree(seed, fixture)
            print(json.dumps(dict(pair=index, variant=name, **measure(app, fixture, ordered))), flush=True)
