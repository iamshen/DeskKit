"""Observe resident pages and OS objects through a native note's visible lifecycle."""
import argparse
import ctypes as c
import json
from pathlib import Path
import random
import runpy
import struct
import subprocess
import tempfile
import time
import zlib
from collections import Counter
from ctypes import wintypes as w
from types import SimpleNamespace

from calendar_window import (api, child, enum_child_windows, get_class_name, is_window, owned,
                             publish, root, send, text, window_callback)
probe = SimpleNamespace(**runpy.run_path(str(Path(__file__).with_name("recent-residency.py"))))

get_gui = api("GetGuiResources", w.DWORD, w.HANDLE, w.DWORD)
get_dpi = api("GetDpiForWindow", w.UINT, w.HWND)
get_frame = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
position = api("SetWindowPos", w.BOOL, w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
get_handles = probe.kernel.GetProcessHandleCount
get_handles.argtypes = (w.HANDLE, c.POINTER(w.DWORD))
get_handles.restype = w.BOOL


def png(path, width, height):
    randomizer = random.Random(331)
    filtered = b"".join(b"\x00" + randomizer.randbytes(width * 3) for _ in range(height))
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", width, height, 8, 2, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(filtered, 1)) + chunk(b"IEND", b""))


def measure(app, directory, image, delay):
    process = subprocess.Popen([app, "--preview-notes", directory, image])
    handle = probe.open_process(0x0410, False, process.pid)
    if not handle:
        process.kill()
        process.wait()
        raise c.WinError(c.get_last_error())
    samples = {}
    note = None

    def sample(stage):
        time.sleep(delay)
        pages, image_modules = probe.snapshot(process.pid)
        handle_count = w.DWORD()
        assert get_handles(handle, c.byref(handle_count))
        controls = Counter()
        if note and is_window(note):
            class_name = c.create_unicode_buffer(64)

            @window_callback
            def count(hwnd, _):
                assert get_class_name(hwnd, class_name, len(class_name))
                controls[f"{class_name.value}:{'visible' if visible(hwnd) else 'hidden'}"] += 1
                return True

            enum_child_windows(note, count, 0)
        samples[stage] = dict(pages=pages, gdi=get_gui(handle, 0), user=get_gui(handle, 1),
                              handles=handle_count.value, controls=controls, images={
                                  name: size for name, size in image_modules.items()
                                  if name.lower() in {"windowscodecs.dll", "d2d1.dll", "dwrite.dll", "ole32.dll",
                                                     "msftedit.dll", "oleaut32.dll", "uxtheme.dll", "comctl32.dll"}
                              })

    def timed(stage, call):
        start = time.perf_counter()
        call()
        samples.setdefault("event_ms", {})[stage] = round(1000 * (time.perf_counter() - start), 2)

    try:
        tray = owned(process, "DeskKit.Tray")
        sample("tray_only")
        send(tray, 0x111, 9, 0)
        note = owned(process, "DeskKit.Note")
        editor, image_button = child(note, 302), child(note, 303)
        assert editor and image_button and visible(note)
        samples["dpi"] = get_dpi(note)
        sample("blank")
        content = c.create_unicode_buffer("# DeskKit\r\n正文与截图驻留核对")
        send(editor, 0xC2, 1, c.addressof(content))
        assert send(editor, 0xE, 0, 0) == len(content.value)
        sample("body")
        timed("initial_attach", lambda: send(editor, 0x302, 0, 0))
        deadline = time.monotonic() + 5
        while text(image_button) == "正在读取图片…" and time.monotonic() < deadline:
            time.sleep(.01)
        assert text(image_button) == "查看图片 1/1", text(image_button)
        sample("thumbnail")
        for attempt in range(4):
            timed(f"same_bounds_{attempt}", lambda: send(note, 0x232, 0, 0))
        sample("thumbnail_after_same_bounds")
        frame = w.RECT()
        assert get_frame(note, c.byref(frame))
        assert position(note, None, frame.left, frame.top, frame.right - frame.left + 80, frame.bottom - frame.top + 35, 0x14)
        timed("resize", lambda: send(note, 0x232, 0, 0))
        send(image_button, 0xF5, 0, 0)
        assert text(image_button) == "返回正文", text(image_button)
        sample("picture_expanded")
        send(note, 0x112, 0x1120, 0)
        assert not visible(image_button)
        sample("rolled_up")
        timed("unroll", lambda: send(note, 0x112, 0x1120, 0))
        assert visible(image_button)
        sample("unrolled")
        send(note, 0x10, 0, 0)
        assert not is_window(note)
        sample("closed")
        send(tray, 0x111, 2, 0)
        assert process.wait(timeout=5) == 0
        return samples
    finally:
        probe.close_handle(handle)
        if process.poll() is None:
            process.kill()
            process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, default=root / "DeskKit.App" / publish / "DeskKit.exe")
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--rounds", type=int, default=3)
    parser.add_argument("--delay", type=float, default=1.25)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-note-residency-") as temp:
        directory = Path(temp)
        image = directory / "screenshot.png"
        png(image, 1920, 1080)
        products = [("candidate", args.app)]
        if args.baseline is not None:
            products.insert(0, ("baseline", args.baseline))
        for index in range(args.rounds):
            for variant, app in products if index % 2 == 0 else reversed(products):
                samples = measure(app, directory / f"{index}-{variant}", image, args.delay)
                print(json.dumps(dict(round=index + 1, variant=variant, **samples)), flush=True)


if __name__ == "__main__":
    main()
