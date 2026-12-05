"""Compare normal WIC lifetime and COM idle cleanup on the same native note binary."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import json
import os
from pathlib import Path
import random
import runpy
import struct
import subprocess
import tempfile
import time
import zlib

import calendar_window as win


residency = runpy.run_path(str(Path(win.__file__).with_name("note-residency.py")))
memory = residency["probe"]
warm_delay = 1.45
gdi = c.WinDLL("gdi32", use_last_error=True)
get_dc = win.api("GetDC", w.HDC, w.HWND)
release_dc = win.api("ReleaseDC", c.c_int, w.HWND, w.HDC)
print_window = win.api("PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)
redraw = win.api("RedrawWindow", w.BOOL, w.HWND, c.c_void_p, w.HANDLE, w.UINT)
enumerate_modules = memory.psapi.EnumProcessModulesEx
enumerate_modules.argtypes = [w.HANDLE, c.POINTER(w.HMODULE), w.DWORD, c.POINTER(w.DWORD), w.DWORD]
enumerate_modules.restype = w.BOOL
module_name = memory.psapi.GetModuleBaseNameW
module_name.argtypes = [w.HANDLE, w.HMODULE, w.LPWSTR, w.DWORD]
module_name.restype = w.DWORD


def native(name, result, *args):
    fn = getattr(gdi, name)
    fn.restype, fn.argtypes = result, args
    return fn


create_dc = native("CreateCompatibleDC", w.HDC, w.HDC)
delete_dc = native("DeleteDC", w.BOOL, w.HDC)
create_bitmap = native("CreateCompatibleBitmap", w.HBITMAP, w.HDC, c.c_int, c.c_int)
delete_object = native("DeleteObject", w.BOOL, w.HANDLE)
select_object = native("SelectObject", w.HANDLE, w.HDC, w.HANDLE)
get_pixel = native("GetPixel", w.DWORD, w.HDC, c.c_int, c.c_int)


def png(path, rgb):
    # Keep a deterministic textured outer region and a large known center for pixel verification after downsampling.
    width, height = 1920, 1080
    randomizer = random.Random(331)
    rows = []
    for y in range(height):
        raw = bytearray(randomizer.randbytes(width * 3))
        if height // 3 <= y < height * 2 // 3:
            raw[width:2 * width] = bytes(rgb) * (width // 3)
        rows.append(b"\x00" + raw)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", width, height, 8, 2, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(b"".join(rows), 1)) + chunk(b"IEND", b""))


def mapped(handle):
    modules = (w.HMODULE * 1024)()
    needed = w.DWORD()
    assert enumerate_modules(handle, modules, c.sizeof(modules), c.byref(needed), 3)
    assert needed.value <= c.sizeof(modules)
    name = c.create_unicode_buffer(260)
    for module in modules[:needed.value // c.sizeof(w.HMODULE)]:
        if module_name(handle, module, name, len(name)) and name.value.casefold() == "windowscodecs.dll":
            return True
    return False


def capture_center(note, image):
    window, frame = w.RECT(), w.RECT()
    assert residency["get_frame"](note, c.byref(window)) and residency["get_frame"](image, c.byref(frame))
    x = (frame.left + frame.right) // 2 - window.left
    y = (frame.top + frame.bottom) // 2 - window.top
    assert redraw(image, None, None, 0x101)
    screen = get_dc(note)
    canvas = create_dc(screen)
    bitmap = create_bitmap(screen, window.right - window.left, window.bottom - window.top)
    previous = select_object(canvas, bitmap)
    try:
        assert canvas and bitmap and previous and print_window(note, canvas, 2)
        pixel = get_pixel(canvas, x, y)
        assert pixel != 0xffffffff
        return [pixel & 255, (pixel >> 8) & 255, pixel >> 16]
    finally:
        select_object(canvas, previous)
        delete_object(bitmap)
        delete_dc(canvas)
        release_dc(note, screen)


def detailed(app, profile, path, first, second, candidate, colors):
    path.write_bytes(first)
    process = subprocess.Popen([app, "--preview-notes", profile, path],
                               env=dict(os.environ, DESKKIT_DIAGNOSTIC_NOTE_CODEC_SWEEP=str(int(candidate))))
    results = {}
    handle = memory.open_process(0x410, False, process.pid)
    assert handle
    try:
        tray = win.owned(process, "DeskKit.Tray")
        win.send(tray, 0x111, 9, 0)
        note = win.owned(process, "DeskKit.Note")
        editor, image = win.child(note, 302), win.child(note, 303)
        assert editor and image

        def measure(name, call=None):
            if call:
                start = time.perf_counter_ns()
                call()
                results.setdefault("event_ms", {})[name] = (time.perf_counter_ns() - start) / 1e6
            pages, modules = memory.snapshot(process.pid)
            bytes_resident = sum(n for key, n in modules.items() if key.casefold() == "windowscodecs.dll")
            results[name] = dict(mapped=mapped(handle), windowscodecs_bytes=bytes_resident,
                                 pages=pages, sweeps=win.send(note, 0x80ad, 0, 0) if win.is_window(note) else None)

        def picture(name, expected):
            assert residency["visible"](image)
            actual = capture_center(note, image)
            assert all(abs(a - b) <= 5 for a, b in zip(actual, expected)), (name, actual, expected)
            results[name]["center_rgb"] = actual

        measure("blank")
        measure("first", lambda: win.send(editor, 0x302, 0, 0))
        assert win.text(image) == "查看图片 1/1"
        picture("first", colors[0])
        time.sleep(warm_delay)
        measure("first_idle")
        picture("first_idle", colors[0])
        assert results["first_idle"]["sweeps"] == (2 if candidate else 0), results["first_idle"]

        path.write_bytes(second)
        measure("second", lambda: win.send(editor, 0x302, 0, 0))
        assert win.text(image) == "查看图片 2/2"
        picture("second", colors[1])
        for i in range(4):
            button = win.child(note, 304 if i % 2 == 0 else 305)
            start = time.perf_counter_ns()
            win.send(button, 0xf5, 0, 0)
            results["event_ms"][f"repeat_{i}"] = (time.perf_counter_ns() - start) / 1e6
            assert win.text(image) == ("查看图片 1/2" if i % 2 == 0 else "查看图片 2/2")
        measure("continuous")
        picture("continuous", colors[1])
        assert results["continuous"]["sweeps"] == (7 if candidate else 0), results["continuous"]
        time.sleep(warm_delay)
        measure("second_idle")
        picture("second_idle", colors[1])
        assert results["second_idle"]["sweeps"] == (8 if candidate else 0), results["second_idle"]

        frame = w.RECT()
        assert residency["get_frame"](note, c.byref(frame))
        assert residency["position"](note, None, frame.left, frame.top, frame.right-frame.left+80,
                                      frame.bottom-frame.top+35, 0x14)
        measure("resize", lambda: win.send(note, 0x232, 0, 0))
        picture("resize", colors[1])
        time.sleep(warm_delay)
        measure("resize_idle")
        picture("resize_idle", colors[1])
        win.send(note, 0x10, 0, 0)
        assert not win.is_window(note)
        time.sleep(warm_delay)
        measure("closed")
        win.send(tray, 0x111, 2, 0)
        assert process.wait(timeout=5) == 0
        return results
    finally:
        memory.close_handle(handle)
        if process.poll() is None:
            process.kill()
            process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--pairs", type=int, default=3)
    parser.add_argument("--original-smoke", action="store_true")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-note-codec-fixture-") as directory, args.output.open("x", encoding="utf8") as report:
        fixture = Path(directory)
        image = fixture / "screenshot.png"
        if args.original_smoke:
            residency["png"](image, 1920, 1080)
        else:
            colors = ((201, 69, 131), (38, 166, 179))
            png(image, colors[0])
            first = image.read_bytes()
            png(image, colors[1])
            second = image.read_bytes()
        for pair in range(1, args.pairs + 1):
            for flag in (0, 1) if pair % 2 else (1, 0):
                profile = fixture / f"{pair}-{flag}"
                if args.original_smoke:
                    os.environ["DESKKIT_DIAGNOSTIC_NOTE_CODEC_SWEEP"] = str(flag)
                    data = residency["measure"](args.app, profile, image, 1.4)
                else:
                    data = detailed(args.app, profile, image, first, second, bool(flag), colors)
                print(json.dumps(dict(pair=pair, candidate=bool(flag), **data)), file=report, flush=True)
                print(f"Passed pair {pair}, candidate {flag}", flush=True)


if __name__ == "__main__":
    main()
