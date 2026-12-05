"""Compare eager and long-query FTS5 builds using native DeskKit windows."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import random
import sqlite3
import subprocess
import tempfile
import time
from zipfile import ZipFile

from calendar_window import api, child, find, is_window, owned, owner, send, text
from working_set_pages import PAGE_SIZE, query_ws


post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
WM_KEYDOWN, WM_COMMAND = 0x100, 0x111
TITLE = "桌匣快捷搜索"
PHRASE = "星桥排程"
SCENARIOS = ("short", "recent", "long", "transition", "cancel")


def wait(check, description, seconds=10):
    end = time.perf_counter() + seconds
    while time.perf_counter() < end:
        if value := check():
            return value
        time.sleep(.001)
    raise AssertionError(description)


def working_set(process):
    items = (c.c_size_t * 65536)()
    assert query_ws(int(process._handle), items, c.sizeof(items)), c.get_last_error()
    total = items[0]
    private = sum(not bool(block & 0x100) for block in items[1:total + 1])
    return {"total": total * PAGE_SIZE, "private": private * PAGE_SIZE}


def rows(window):
    listing = child(window, 205)
    result = []
    for index in range(send(listing, 0x18b, 0, 0)):
        label = c.create_unicode_buffer(2048)
        send(listing, 0x189, index, c.addressof(label))
        result.append(label.value)
    return result


def panel(process):
    hwnd = None
    pid = w.DWORD()
    while hwnd := find(None, hwnd, "#32770", TITLE):
        owner(hwnd, c.byref(pid))
        if pid.value == process.pid and visible(hwnd):
            return hwnd
    return None


def set_query(window, query):
    text = c.create_unicode_buffer(query)
    assert send(child(window, 202), 0x0c, 0, c.addressof(text))


def find_rows(window, expected):
    found = rows(window)
    return found if any(item.startswith(expected) for item in found) else []


def wait_rows(window, expected, start):
    matches = wait(lambda: find_rows(window, expected), f"Missing {expected!r}: {rows(window)!r}")
    return {"ms": (time.perf_counter() - start) * 1000, "results": matches}


def seed(cli, data, cache, large):
    data.mkdir(exist_ok=True)
    cache.mkdir(exist_ok=True)
    (data / "settings.json").write_text('{"search":{"index_roots":[],"prefer_everything":false},"desktop":{"detect_conflicts":false}}',
                                       encoding="utf8")
    for command in (("--note", data, "测试资料", "用于面板性能对照"),
                    ("--todo", data, "add", "default", "普通待办")):
        args = (command[0], command[1], "add", *command[2:]) if command[0] == "--note" else command
        subprocess.run([cli, *args], check=True, capture_output=True, timeout=10)
    randomizer = random.Random(707)
    words = ["工程", "预算", "检查", "维修", "供应", "更新", "监理", "物料", "进场", "日报", "采购", "会计"]
    count = 12000 if large else 70
    body = [
        (f"indexed-{i:05d}", f"事项{i:05d} " + "".join(randomizer.choices(words, k=150 if large else 12)) +
         f" {randomizer.getrandbits(48):012x}", i)
        for i in range(count)
    ]
    with closing(sqlite3.connect(data / "deskkit.db")) as database:
        database.executemany("INSERT INTO todos(id,list_name,content,created_at) VALUES(?,'default',?,?)", body)
        database.executemany("INSERT INTO todos(id,list_name,content,created_at) VALUES(?,'default',?,?)",
                             [("match-body", f"前缀 {PHRASE} 核对 {PHRASE}", count + 1),
                              ("match-leading", PHRASE, count + 2),
                              ("match-repeated", f"{PHRASE} {PHRASE} 完成", count + 3),
                              ("match-supplementary", "𠮷 字", count + 4)])
        database.commit()
    recent = []
    for i in range(2):
        path = data / f"近期样本-{i}.txt"
        path.write_text("native search fixture", encoding="utf8")
        recent.append({"Path": str(path), "UnixMilliseconds": i + 10})
    (cache / "recent-search.json").write_text(json.dumps(recent), encoding="utf8")


def measure(command, scenario, physical=None, prepare=lambda *_: None, recover=lambda *_: None):
    with subprocess.Popen(command) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            prepare(process)
            time.sleep(.4)
            before = working_set(process)

            def open_panel():
                start = time.perf_counter()
                if physical:
                    physical.hotkey()
                else:
                    assert post(tray, WM_COMMAND, 11, 0)
                hwnd = wait(lambda: panel(process), "Search panel never appeared")
                return hwnd, start

            def close_panel(hwnd):
                start = time.perf_counter()
                if physical:
                    physical.key(0x1b)
                else:
                    assert post(child(hwnd, 202), WM_KEYDOWN, 0x1b, 0)
                wait(lambda: not is_window(hwnd), "Escape did not close the search panel")
                return (time.perf_counter() - start) * 1000

            window, opened = open_panel()
            if physical:
                wait(lambda: physical.actual_focus(window), "Native EDIT did not acquire focus")
            observation = {"before": before, "opened_ms": (time.perf_counter() - opened) * 1000}
            if scenario == "recent":
                for _ in range(5):
                    send(child(window, 202), WM_KEYDOWN, 9, 0)
                assert text(child(window, 203)) == "最近文档"
                observation["first"] = wait_rows(window, "最近 · 近期样本-1.txt", opened)
                names = [item.rsplit(" · ", 1)[0] for item in observation["first"]["results"] if "近期样本-" in item]
                assert names == ["最近 · 近期样本-1.txt", "最近 · 近期样本-0.txt"]
                observation["first"]["results"] = names
            elif scenario == "cancel":
                set_query(window, PHRASE)
                observation["cancel_ms"] = close_panel(window)
                window, opened = open_panel()
                set_query(window, "星桥")
                observation["first"] = wait_rows(window, "待办 · 星桥排程", opened)
            else:
                term = "星桥" if scenario in ("short", "transition") else PHRASE
                issued = time.perf_counter()
                set_query(window, term)
                observation["first_edit_ms"] = (time.perf_counter() - issued) * 1000
                observation["first"] = wait_rows(window, "待办 · 星桥排程", opened)
                if scenario == "transition":
                    time.sleep(.15)
                    observation["before_transition"] = working_set(process)
                    issued = time.perf_counter()
                    set_query(window, PHRASE)
                    observation["transition_edit_ms"] = (time.perf_counter() - issued) * 1000
                    observation["transition"] = wait_rows(window, "待办 · 星桥排程", issued)
                if scenario == "short":
                    issued = time.perf_counter()
                    set_query(window, "𠮷")
                    observation["supplementary"] = wait_rows(window, "待办 · 𠮷 字", issued)
                listing = child(window, 205)
                send(child(window, 202), WM_KEYDOWN, 0x28, 0)
                assert send(listing, 0x188, 0, 0) == min(1, len(rows(window)) - 1)
            time.sleep(.25)
            observation["open"] = working_set(process)
            observation["close_ms"] = close_panel(window)
            time.sleep(.35)
            observation["closed"] = working_set(process)
            assert post(tray, WM_COMMAND, 2, 0) and process.wait(timeout=10) == 0
            recover(process)
            return observation
        finally:
            if process.poll() is None:
                process.kill()
                process.wait(timeout=5)


def one_preview(app, scenario, large):
    with tempfile.TemporaryDirectory(prefix="DeskKit-lazy-search-data-") as temp:
        data = Path(temp)
        seed(app.with_name("deskkit-cli.exe"), data, data / "cache", large)
        return measure([app, "--preview-quick-search", data], scenario)


def compare(baseline, candidate):
    # A result can arrive before subsequent query work. Compare the final observed lists for each request.
    for field in ("first", "transition", "supplementary"):
        if field in baseline:
            assert baseline[field]["results"] == candidate[field]["results"], (baseline[field], candidate[field])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--pairs", default=2, type=int)
    args = parser.parse_args()
    records = []
    with tempfile.TemporaryDirectory(prefix="DeskKit-lazy-search-binaries-") as temp:
        paths = {}
        for variant in ("baseline", "candidate"):
            path = Path(temp) / variant
            with ZipFile(getattr(args, variant)) as zip_file:
                for file in ("DeskKit.exe", "deskkit-cli.exe", "e_sqlite3.dll"):
                    zip_file.extract(file, path)
            paths[variant] = path / "DeskKit.exe"
        for pair in range(args.pairs):
            variants = tuple(paths) if pair % 2 == 0 else tuple(reversed(paths))
            for large in (False, True):
                for scenario in SCENARIOS if large else SCENARIOS[:-1]:
                    result = {"pair": pair + 1, "scenario": scenario, "large": large}
                    for variant in variants:
                        result[variant] = one_preview(paths[variant], scenario, large)
                    records.append(result)
                    args.output.write_text(json.dumps(records, ensure_ascii=False, indent=2), encoding="utf8")
                    compare(result["baseline"], result["candidate"])
                    print(f"PASS {pair + 1} {large} {scenario}", flush=True)


if __name__ == "__main__":
    main()
