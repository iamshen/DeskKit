"""Correlate exact delayed Native AOT search previews with Windows runtime GC events."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time

p = argparse.ArgumentParser()
p.add_argument("tests", type=Path)
p.add_argument("baseline", type=Path)
p.add_argument("candidate", type=Path)
p.add_argument("immediate", type=Path)
p.add_argument("cli", type=Path)
p.add_argument("--pairs", type=int, default=3)
p.add_argument("--only-control", action="store_true")
p.add_argument("--skip-control", action="store_true")
p.add_argument("--candidate-only", action="store_true")
p.add_argument("--observe", action="store_true")
p.add_argument("--repeats", type=int, default=1)
p.add_argument("--delays", type=int, nargs="+", default=[1400, 1500, 1600, 2500])
args = p.parse_args()
sys.path.insert(0, str(args.tests.resolve()))

from calendar_window import api, child, find, is_window, owned, owner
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
    event = {"open_ns": time.time_ns()}
    assert post(tray, 0x111, 11, 0)
    hwnd = wait(lambda: search(process.pid), "Search window not visible")
    event["visible_ns"] = time.time_ns()
    query = c.create_unicode_buffer("测量")
    assert request(child(hwnd, 202), 0xC, 0, c.addressof(query))
    wait(lambda: request(child(hwnd, 205), 0x18B) > 0, "Search query did not return fixture data")
    event["results_ns"] = time.time_ns()
    return hwnd, event


def close_search(hwnd):
    start = time.time_ns()
    request(hwnd, 0x10)
    end = time.time_ns()
    assert not is_window(hwnd)
    return dict(close_start_ns=start, close_return_ns=end)


def measure(app, data, delay):
    proc = subprocess.Popen([app, "--preview-quick-search", data])
    path = data / "gc-diagnostic.txt"
    try:
        tray = owned(proc, "DeskKit.Tray")
        time.sleep(.25)
        hwnd, cold = open_search(proc, tray)
        cycles = []
        for _ in range(args.repeats):
            time.sleep(.1)
            closed = close_search(hwnd)
            time.sleep(delay / 1000)
            hwnd, reopened = open_search(proc, tray)
            cycles.append(dict(reopened=reopened, **closed))
        # Leave the reopened panel on screen past the old timer's scheduled time.
        tail = max(.35, 2.80 - delay / 1000) if args.observe else .08
        time.sleep(tail)
        assert search(proc.pid) == hwnd
        quit_ns = time.time_ns()
        assert post(tray, 0x111, 2, 0) and proc.wait(timeout=6) == 0
        trace = path.read_text(encoding="utf8").splitlines() if path.exists() else []
        return dict(pid=proc.pid, delay=delay, cold=cold, reopened=reopened, quit_ns=quit_ns,
                    diagnostic=trace, **closed, **({"cycles": cycles} if args.repeats > 1 else {}))
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()


with tempfile.TemporaryDirectory(prefix="DeskKit-isolated-search-delay-") as tmp:
    root = Path(tmp)
    seed = root / "seed"
    seed.mkdir()
    (seed / "settings.json").write_text('{"search":{"index_roots":[],"prefer_everything":false}}', encoding="utf8")
    (seed / "layout.json").write_text('{"version":2,"theme":{"search_hotkey":"Ctrl+Alt+Shift+F22"},"displays":[]}', encoding="utf8")
    for command in (("--note", seed, "add", "测量正文", "验证搜索关闭"), ("--todo", seed, "add", "default", "测量下一项")):
        subprocess.run([args.cli, *command], check=True, capture_output=True)
    if not args.skip_control:
        shutil.copytree(seed, root / "control")
        print(json.dumps(dict(pair=0, variant="immediate-control", **measure(args.immediate, root / "control", 5))),
              flush=True)
    if args.only_control:
        sys.exit(0)
    delays = args.delays
    for index in range(args.pairs):
        variants = [("baseline", args.baseline), ("candidate", args.candidate)]
        if args.candidate_only:
            variants.pop(0)
        if index % 2:
            variants.reverse()
        for delay in delays[index:] + delays[:index]:
            for name, app in variants:
                fixture = root / f"{index}-{name}-{delay}"
                shutil.copytree(seed, fixture)
                print(json.dumps(dict(pair=index + 1, variant=name, **measure(app, fixture, delay))), flush=True)
