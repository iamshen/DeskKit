"""Alternating native probes. The test never moves the pointer or installs a shell extension."""
import argparse
import ctypes as c
from ctypes import wintypes as w
import json
from pathlib import Path
import struct
import subprocess
import time

from calendar_window import api
from working_set_pages import pages

PAGE_SIZE = 4096
WIDTH, HEIGHT = 320, 450
gdi = c.WinDLL("gdi32", use_last_error=True)
dwm = c.WinDLL("dwmapi")
psapi = c.WinDLL("psapi")
client_to_screen = api("ClientToScreen", w.BOOL, w.HWND, c.POINTER(w.POINT))
window_at = api("WindowFromPoint", w.HWND, w.POINT)
send = api("SendMessageW", c.c_ssize_t, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
get_dc = api("GetDC", w.HDC, w.HWND)
release_dc = api("ReleaseDC", c.c_int, w.HWND, w.HDC)
set_dpi = api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)
position_window = api("SetWindowPos", w.BOOL, w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT)
get_window_dpi = api("GetDpiForWindow", w.UINT, w.HWND)
get_name = api("GetWindowTextW", c.c_int, w.HWND, w.LPWSTR, c.c_int)
flush = dwm.DwmFlush
flush.restype = c.c_long
flush.argtypes = []


def bind(library, name, result, *args):
    fn = getattr(library, name)
    fn.argtypes, fn.restype = args, result
    return fn


create_dc = bind(gdi, "CreateCompatibleDC", w.HDC, w.HDC)
delete_dc = bind(gdi, "DeleteDC", w.BOOL, w.HDC)
delete_object = bind(gdi, "DeleteObject", w.BOOL, w.HANDLE)
create_dib = bind(gdi, "CreateDIBSection", w.HBITMAP, w.HDC, c.c_void_p, w.UINT, c.POINTER(c.c_void_p), w.HANDLE, w.DWORD)
select_object = bind(gdi, "SelectObject", w.HANDLE, w.HDC, w.HANDLE)
blit = bind(gdi, "BitBlt", w.BOOL, w.HDC, c.c_int, c.c_int, c.c_int, c.c_int, w.HDC, c.c_int, c.c_int, w.DWORD)


class Counters(c.Structure):
    _fields_ = [("size", w.DWORD), ("faults", w.DWORD)] + [
        (name, c.c_size_t) for name in ("peak", "working", "peak_pool", "pool", "peak_nonpaged", "nonpaged", "pagefile", "peak_pagefile")]


memory_info = bind(psapi, "GetProcessMemoryInfo", w.BOOL, w.HANDLE, c.POINTER(Counters), w.DWORD)


def origin(hwnd):
    point = w.POINT()
    assert client_to_screen(hwnd, c.byref(point)), c.get_last_error()
    return point


def hit(hwnd, frame, x, y):
    point = origin(frame)
    return window_at(w.POINT(point.x + x, point.y + y)) == hwnd


def capture(frame):
    assert flush() == 0
    point = origin(frame)
    screen = get_dc(None)
    canvas = create_dc(screen)
    raw_info = c.create_string_buffer(struct.pack("<IiiHHIIiiII", 40, WIDTH, -HEIGHT, 1, 32, 0, 0, 0, 0, 0, 0))
    data = c.c_void_p()
    bitmap = create_dib(canvas, raw_info, 0, c.byref(data), None, 0)
    prior = select_object(canvas, bitmap)
    try:
        assert data.value and prior
        assert blit(canvas, 0, 0, WIDTH, HEIGHT, screen, point.x, point.y, 0x40cc0020), c.get_last_error()
        return c.string_at(data, WIDTH * HEIGHT * 4)
    finally:
        select_object(canvas, prior)
        delete_object(bitmap)
        delete_dc(canvas)
        release_dc(None, screen)


def pixel(image, x, y):
    i = (y * WIDTH + x) * 4
    return tuple(image[i:i+3])


def measured(process):
    assert process.poll() is None
    handle = int(process._handle)
    counters = Counters(size=c.sizeof(Counters))
    assert memory_info(handle, c.byref(counters), counters.size)
    return dict(total=counters.working, **pages(handle, detailed=True))


def exercise(binary, mode, driver, skip_screen=False, position=None):
    proc = subprocess.Popen([binary, mode, driver], stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True,
                            creationflags=subprocess.CREATE_NO_WINDOW)
    try:
        line=proc.stdout.readline().split()
        assert line[:1] == ["ready"], proc.communicate(timeout=2)
        host, frame, button = (int(x) for x in line[1:])
        assert get_window_dpi(frame) == 96, "The physical fixture is intentionally 320x450 at 96 DPI"
        if position is not None:
            # Change the fixture's position without activating it or changing its size or z-order.
            assert position_window(host, None, *position, 0, 0, 0x15), c.get_last_error()
        initial_state = send(host, 0x8003, 0, 0)
        time.sleep(5)
        initial = measured(proc)
        initial_image = None if skip_screen else capture(frame)
        assert hit(frame, frame, 40, 104) and hit(button, frame, 280, 20), "Opaque body or native Button was occluded"
        assert hit(host, frame, 300, 425), "Transparent corner did not pass through"
        if initial_image is not None:
            assert pixel(initial_image, 300, 425) == (103,58,26), pixel(initial_image,300,425)
        assert initial_state & 5 == 5, initial_state
        label = c.create_unicode_buffer(50)
        assert get_name(button, label, len(label)) and label.value == "格子设置", label.value

        assert send(host, 0x8001, 0, 0) == 1
        time.sleep(.8)
        updated_image = None if skip_screen else capture(frame)
        if updated_image is not None:
            assert pixel(updated_image, 30, 100) != pixel(initial_image, 30, 100)
            assert pixel(updated_image, 190, 100) == pixel(initial_image, 190, 100)
        time.sleep(2)
        updated = measured(proc)

        assert send(host, 0x8002, 0, 0) == 1
        time.sleep(1.2)
        hidden = measured(proc)
        assert hit(host, frame, 40, 104)
        assert send(host, 0x8002, 1, 0) == 1
        time.sleep(.24)
        restored = None if skip_screen else capture(frame)
        if restored is not None:
            assert pixel(restored, 30, 100) == pixel(updated_image, 30, 100)
        assert hit(button, frame, 280, 20) and hit(host, frame, 300, 425)
        without_mask_hit, released, visible_without_device = None, None, None
        if mode == "dcomp":
            assert send(host, 0x8004, 0, 0) == 1
            time.sleep(.08)
            without_mask_hit = hit(host, frame, 300, 425)
            assert send(host, 0x8004, 1, 0) == 1
            assert send(host, 0x8005, 0, 0) == 1
            time.sleep(.65)
            released = measured(proc)
            if not skip_screen:
                visible_without_device = pixel(capture(frame), 30, 100) == pixel(restored, 30, 100)
        assert post(host, 0x10, 0, 0) and proc.wait(6) == 0
        return dict(mode=mode, driver="WARP" if initial_state & 2 else ("hardware" if mode=="dcomp" else "none"),
                    initial=initial, updated=updated, hidden=hidden, ole=True, hit_verified=True,
                    transparent_without_mask=without_mask_hit, released=released,
                    visible_without_device=visible_without_device), (initial_image, updated_image)
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()


def compare(baseline, candidate):
    result=[]
    for left,right in zip(baseline,candidate):
        differences=[abs(left[i]-right[i]) for i in range(len(left)) if i%4!=3]
        result.append(dict(changed=sum(x>0 for x in differences), beyond_three=sum(x>3 for x in differences), maximum=max(differences)))
    return result


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--exe",type=Path,required=True)
    parser.add_argument("--output",type=Path,required=True)
    parser.add_argument("--pairs",type=int,default=3)
    parser.add_argument("--driver",choices=("auto","hardware","warp"),default="auto")
    parser.add_argument("--skip-screen",action="store_true")
    parser.add_argument("--position", nargs=2, type=int, metavar=("X", "Y"))
    opts=parser.parse_args()
    previous=set_dpi(w.HANDLE(-4))
    assert previous
    try:
        with opts.output.open("x",encoding="utf-8") as output:
            for pair in range(1,opts.pairs+1):
                order=("ulw","dcomp") if pair%2 else ("dcomp","ulw")
                members,images={},{}
                for mode in order:
                    print(f"starting {pair} {mode}",flush=True)
                    members[mode],images[mode]=exercise(opts.exe, mode, opts.driver, opts.skip_screen, opts.position)
                diff=None if opts.skip_screen else compare(images["ulw"],images["dcomp"])
                print(json.dumps(dict(pair=pair, arms=members, pixel_difference=diff)),file=output,flush=True)
                print(f"completed {pair}, pixel differences {diff}",flush=True)
    finally:
        set_dpi(previous)


if __name__ == "__main__":
    main()
