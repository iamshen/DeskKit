"""Compare isolated native settings previews using one Windows session."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import subprocess
import tempfile
import time

from calendar_window import api, child, enum_child_windows, find, is_window, owned, owner, send, text, window_callback
from working_set_pages import PAGE_SIZE, query_ws


post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
control_id = api("GetDlgCtrlID", c.c_int, w.HWND)
parent = api("GetParent", w.HWND, w.HWND)
window_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
titles = ["常规设置", "外观与格子", "整理规则", "轻办公组件", "快捷键与搜索"]
sentinels = [104, 242, 119, 101, 106]


def working_set(process):
    items = (c.c_size_t * 65536)()
    if not query_ws(int(process._handle), items, c.sizeof(items)):
        raise c.WinError(c.get_last_error())
    total = items[0]
    private = sum(not bool(block & 0x100) for block in items[1:total + 1])
    return {"private_bytes": private * PAGE_SIZE, "total_bytes": total * PAGE_SIZE}


def wait(check, description):
    until = time.perf_counter() + 5
    while time.perf_counter() < until:
        result = check()
        if result:
            return result
        time.sleep(.001)
    raise AssertionError(description)


def dialog_for(process):
    pid = w.DWORD()
    hwnd = None
    while hwnd := find(None, hwnd, "#32770", "设置中心"):
        owner(hwnd, c.byref(pid))
        if pid.value == process.pid and visible(child(hwnd, 104)):
            return hwnd
    return None


def snapshot(dialog):
    controls = []
    rect = w.RECT()
    assert window_rect(dialog, c.byref(rect))
    origin_x, origin_y = rect.left, rect.top

    @window_callback
    def collect(hwnd, _):
        controls.append(hwnd)
        return True

    assert enum_child_windows(dialog, collect, 0)
    seen = []
    for hwnd in controls:
        if visible(hwnd) and parent(hwnd) == dialog:
            assert window_rect(hwnd, c.byref(rect))
            seen.append([control_id(hwnd), rect.left - origin_x, rect.top - origin_y,
                         rect.right - rect.left, rect.bottom - rect.top])
    return len(controls), seen


def run(executable, all_pages):
    with tempfile.TemporaryDirectory(prefix="DeskKit-settings-pair-") as temporary:
        data = Path(temporary)
        (data / "settings.json").write_text('{"calendar":{"show_lunar":false}}', encoding="utf8")
        (data / "layout.json").write_text('{"version":2,"theme":{"mode":"dark"},"displays":[]}', encoding="utf8")
        (data / "rules.json").write_text('{"version":2,"auto_organize_new_files":false,"rules":[]}', encoding="utf8")
        return measure([executable, "--preview-quick-search", data], all_pages)


def measure(command, all_pages, prepare=lambda *_: None):
    with subprocess.Popen(command) as process:
        try:
            tray = owned(process, "DeskKit.Tray")
            prepare(process, tray)
            time.sleep(.35)
            result = {"before": working_set(process), "pages": []}
            start = time.perf_counter()
            assert post(tray, 0x111, 12, 0)
            dialog = wait(lambda: dialog_for(process), "General page did not appear")
            send(dialog, 0, 0, 0)  # Wait until the UI thread can serve the next window message.
            general_ms = (time.perf_counter() - start) * 1000
            nav = child(dialog, 112)
            for page in range(len(titles) if all_pages else 1):
                if page:
                    start = time.perf_counter()
                    send(nav, 0x100, 0x28, 0)  # Down Arrow delivered to the native LISTBOX.
                    assert text(child(dialog, 114)) == titles[page] and visible(child(dialog, sentinels[page]))
                    elapsed = (time.perf_counter() - start) * 1000
                else:
                    elapsed = general_ms
                time.sleep(.25)
                sample = working_set(process)
                count, geometry = snapshot(dialog)
                result["pages"].append(dict(sample, hwnds=count, visible_controls=geometry, response_ms=elapsed))

            assert post(child(dialog, 2), 0xf5, 0, 0)
            wait(lambda: not is_window(dialog), "Settings dialog did not close")
            time.sleep(.55)
            result["after"] = working_set(process)
            assert post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            return result
        finally:
            if process.poll() is None:
                process.kill()

def check_geometry(item):
    assert all(a["visible_controls"] == b["visible_controls"]
               for a, b in zip(item["baseline"]["pages"], item["candidate"]["pages"])), item


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--pairs", type=int, default=6)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    comparison = []
    for pair in range(args.pairs):
        variants = [("baseline", args.baseline), ("candidate", args.candidate)]
        if pair % 2:
            variants.reverse()
        for all_pages in (False, True) if pair % 2 == 0 else (True, False):
            item = {"pair": pair + 1, "scenario": "all" if all_pages else "general"}
            for name, executable in variants:
                item[name] = run(executable, all_pages)
            comparison.append(item)
            args.output.write_text(json.dumps(comparison, ensure_ascii=False, indent=2), encoding="utf8")
            check_geometry(item)
            print(f"pair {pair + 1} {item['scenario']}: "
                  f"{[p['hwnds'] for p in item['baseline']['pages']]} -> {[p['hwnds'] for p in item['candidate']['pages']]}",
                  flush=True)


if __name__ == "__main__":
    main()
