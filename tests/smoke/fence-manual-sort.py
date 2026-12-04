"""Verify native fence reordering and OLE handoff using disposable mapped directories."""
from contextlib import contextmanager
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import subprocess
import tempfile
import threading
import time

from calendar_window import api, is_window, owned, publish, root, send, text

app = root / "DeskKit.App" / publish / "DeskKit.exe"
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
dpi_for = api("GetDpiForWindow", w.UINT, w.HWND)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
ready_message = api("SendMessageTimeoutW", c.c_ssize_t, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t,
                    w.UINT, w.UINT, c.POINTER(c.c_size_t))


def wait_for(check, message):
    deadline = time.monotonic() + 6
    while time.monotonic() < deadline:
        if result := check():
            return result
        time.sleep(.025)
    raise AssertionError(message)


def scaled_mouse(hwnd, message, x, y):
    dpi = dpi_for(hwnd)
    x, y = round(x * dpi / 96), round(y * dpi / 96)
    point = (x & 0xffff) | ((y & 0xffff) << 16)
    keys = 0 if message == 0x202 else 1
    result = c.c_size_t()
    assert ready_message(hwnd, message, keys, point, 2, 3000, c.byref(result)), f"mouse message {message:#x}"


def drag(hwnd, source, target, cancel=False):
    scaled_mouse(hwnd, 0x201, *source)
    scaled_mouse(hwnd, 0x200, *target)
    if cancel:
        send(hwnd, 0x100, 27, 0)
    scaled_mouse(hwnd, 0x202, *target)


def open_item(hwnd, point, suffix):
    scaled_mouse(hwnd, 0x203, *point)
    wait_for(lambda: text(hwnd).endswith(suffix), f"Displayed item did not open {suffix}: {text(hwnd)}")


def read_order(data):
    layout = json.loads((data / "layout.json").read_text(encoding="utf-8"))
    rows = (item for display in layout["displays"] for item in display["fences"])
    fence = next(item for item in rows if item["id"] == "fixture")
    return fence["tabs"][0].get("manual_order", [])


def expect_order(data, expected):
    expected = [str(path) for path in expected]
    wait_for(lambda: read_order(data) == expected, f"Expected persisted order {expected}")


@contextmanager
def preview(data):
    with subprocess.Popen([app, "--preview-fences", data, "--trace-frames"],
                          stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
        trace = []

        def read_trace():
            for line in process.stdout:
                trace.append(line.strip())

        threading.Thread(target=read_trace, daemon=True).start()
        try:
            tray = owned(process, "DeskKit.Tray")
            window = owned(process, "DeskKit.DesktopFence", "↗ 排序样本")
            wait_for(lambda: visible(window), "Fence did not become visible")
            yield process, window, trace
            assert post(tray, 0x111, 2, 0)
            assert process.wait(timeout=5) == 0
        finally:
            if process.poll() is None:
                process.kill()


with tempfile.TemporaryDirectory(prefix="DeskKit-manual-sort-") as temp:
    data = Path(temp)
    mapped = data / "mapped"
    a, b, c_folder, new = (mapped / name for name in ("A", "B", "C", "AA-new"))
    first_child, second_child = a / "One", a / "Two"
    for directory in (first_child, second_child, b, c_folder):
        directory.mkdir(parents=True)
    external_file = b / "Drag me.txt"
    external_file.write_text("Disposable CF_HDROP source", encoding="utf-8")
    fixture = {"version": 2, "theme": {"mode": "light", "global_opacity": 1, "icon_size": 32},
               "displays": [{"device_id": "fixture", "resolution": {"width": 1920, "height": 1080}, "fences": [
                   {"id": "fixture", "title": "排序样本", "rect": {"x": 105, "y": 105, "width": 360, "height": 350},
                    "tabs": [{"tab_id": "mapped", "name": "文件", "target_path": str(mapped), "is_mapped_folder": True}]}
               ]}]}
    layout = data / "layout.json"
    layout.write_text(json.dumps(fixture), encoding="utf-8")
    grid = [(40, 64), (116, 64), (192, 64), (268, 64)]
    row = [(54, 58), (54, 98), (54, 138)]

    with preview(data) as (process, window, trace):
        assert post(window, 0x111, 150, 0)  # Select the native title menu's manual sort command.
        wait_for(lambda: not is_window(window), "Manual view was not applied")
        window = owned(process, "DeskKit.DesktopFence", "↗ 排序样本")
        drag(window, grid[0], grid[2])
        expect_order(data, [b, c_folder, a])
        before = layout.read_bytes()
        drag(window, grid[2], grid[0], cancel=True)
        assert layout.read_bytes() == before

        open_item(window, grid[0], " · B")
        scaled_mouse(window, 0x201, *grid[0])
        assert post(window, 0x200, 1, ((-24) & 0xffff) | (round(64 * dpi_for(window) / 96) << 16))
        wait_for(lambda: "ole file drag started" in trace, "Native OLE handoff missing")
        assert post(window, 0x202, 0, 0)
        assert post(window, 0x100, 27, 0)
        wait_for(lambda: "ole file drag dropped=False" in trace, f"Native OLE did not cancel: {trace[-8:]}")
        assert layout.read_bytes() == before
        send(window, 0x111, 1, 0)
        wait_for(lambda: text(window) == "↗ 排序样本", "Mapping root did not open")

        new.mkdir()
        wait_for(lambda: any("items=4 " in line for line in trace), "Directory refresh did not present the new folder")
        open_item(window, grid[3], " · AA-new")
        send(window, 0x111, 1, 0)  # Return to the mapping root.
        wait_for(lambda: text(window) == "↗ 排序样本", "Mapping root did not open")
        open_item(window, grid[2], " · A")
        drag(window, grid[0], grid[1])
        expect_order(data, [b, c_folder, a, second_child, first_child])
        assert post(window, 0x111, 101, 0)  # Switch to compact list.
        wait_for(lambda: not is_window(window), "List mode was not applied")

    with preview(data) as (_, window, trace):
        wait_for(lambda: any("items=4 " in line for line in trace), "Restored fence did not present files")
        drag(window, row[2], row[0])
        expect_order(data, [second_child, first_child, a, b, c_folder, new])
        open_item(window, row[0], " · A")
        open_item(window, row[0], " · Two")
        send(window, 0x111, 1, 0)
        wait_for(lambda: text(window).endswith(" · A"), "Parent folder did not open")
        send(window, 0x111, 1, 0)
        wait_for(lambda: text(window) == "↗ 排序样本", "Mapping root did not open before overflow")
        overflow = [mapped / f"Z{index:02}" for index in range(13)]
        for folder in overflow:
            folder.mkdir()
        wait_for(lambda: any("items=17 " in line for line in trace), "Overflow files did not appear")
        scaled_mouse(window, 0x201, *row[0])
        scaled_mouse(window, 0x200, *row[1])
        send(window, 0x20a, ((-2400) & 0xffff) << 16 | 1, 0)
        time.sleep(.32)  # Allow the native scroll animation to finish.
        scaled_mouse(window, 0x202, 54, 320)
        expect_order(data, [second_child, first_child, b, c_folder, new, *overflow, a])
    assert {item.name for item in mapped.iterdir()} == {"A", "B", "C", "AA-new", *(item.name for item in overflow)}
    assert {item.name for item in a.iterdir()} == {"One", "Two"}
    assert external_file.read_text(encoding="utf-8") == "Disposable CF_HDROP source"

print("PASS: native manual grid/list order, scroll, Escape, OLE handoff, refresh, per-directory order, restart and unchanged source folders")
