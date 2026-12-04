"""Compare text and a pasted 1080p PNG note in the same actual MSI and Windows Sandbox."""
import argparse
from contextlib import contextmanager, closing
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import struct
import subprocess
import time
import winreg
import zlib

from calendar_window import child, enum_child_windows, get_class_name, process_windows, text, window_callback

installed = import_module("installed-desktop-performance")
probe = installed.probe
api = probe.api
native = probe.native
WIDTH, HEIGHT = 1920, 1080
COLORS = ((17, 183, 92), (237, 86, 45))
kernel, gdi = c.WinDLL("kernel32", use_last_error=True), c.WinDLL("gdi32", use_last_error=True)


def fixture_png():
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    rows = []
    for y in range(HEIGHT):
        left = bytes(COLORS[0]) * 320 + bytes((42, 63 + y % 91, 155)) * 640
        right = bytes((153, 150, 90 + y % 85)) * 640 + bytes(COLORS[1]) * 320
        rows.append(b"\0" + left + right)
    return (b"\x89PNG\r\n\x1a\n" +
            chunk(b"IHDR", struct.pack(">2I5B", WIDTH, HEIGHT, 8, 2, 0, 0, 0)) +
            chunk(b"IDAT", zlib.compress(b"".join(rows))) + chunk(b"IEND", b""))


@contextmanager
def clipboard_png(payload):
    create = api("CreateWindowExW", w.HWND, w.DWORD, w.LPCWSTR, w.LPCWSTR, w.DWORD,
                 c.c_int, c.c_int, c.c_int, c.c_int, w.HWND, w.HMENU, w.HINSTANCE, c.c_void_p)
    hwnd = create(0, "STATIC", None, 0, 0, 0, 0, 0, -3, None, None, None)
    assert hwnd, "Clipboard fixture HWND creation failed"
    close = api("CloseClipboard", w.BOOL)
    empty = api("EmptyClipboard", w.BOOL)
    alloc = native(kernel, "GlobalAlloc", w.HGLOBAL, w.UINT, c.c_size_t)
    lock = native(kernel, "GlobalLock", c.c_void_p, w.HGLOBAL)
    unlock = native(kernel, "GlobalUnlock", w.BOOL, w.HGLOBAL)
    free = native(kernel, "GlobalFree", w.HGLOBAL, w.HGLOBAL)
    open_clip = api("OpenClipboard", w.BOOL, w.HWND)
    block = alloc(2, len(payload))
    assert block
    try:
        address = lock(block)
        assert address
        c.memmove(address, payload, len(payload))
        unlock(block)
        fmt = api("RegisterClipboardFormatW", w.UINT, w.LPCWSTR)("PNG")
        assert fmt
        probe.wait_for(lambda: open_clip(hwnd), "Could not acquire guest Clipboard")
        try:
            assert empty()
            assert api("SetClipboardData", w.HANDLE, w.UINT, w.HANDLE)(fmt, block)
            block = None  # Clipboard owns the memory.
        finally:
            assert close()
        yield
    finally:
        if block:
            free(block)
        elif open_clip(hwnd):
            empty()
            close()
        api("DestroyWindow", w.BOOL, w.HWND)(hwnd)


def stored_images(data):
    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        attachments, = db.execute("SELECT image_paths FROM notes WHERE title=?", ("测量启动便签",)).fetchone()
    return [data / path for path in json.loads(attachments or "[]")]


def paste_picture(note, data, png):
    editor = probe.wait_for(lambda: (control := child(note, 302)) and probe.visible(control) and control,
                            "The restored note editor was not yet visible")
    with clipboard_png(png):
        start = probe.ticks()
        assert probe.post(editor, 0x0302, 0, 0)
        probe.wait_for(lambda: text(child(note, 303)) == "查看图片 1/1",
                       "Native PNG paste did not add a picture")
        elapsed = round(probe.milliseconds(start, probe.ticks()), 2)
    attachment, = stored_images(data)
    assert attachment.read_bytes() == png, "Saved bytes differ from the clipboard PNG"
    return elapsed


def error_dialogs(pid):
    dialogs = []
    for popup in process_windows(pid, "#32770"):
        lines = []
        @window_callback
        def read(hwnd, unused):
            kind = c.create_unicode_buffer(64)
            assert get_class_name(hwnd, kind, len(kind))
            if kind.value == "Static":
                buffer, reply = c.create_unicode_buffer(768), c.c_size_t()
                if probe.respond(hwnd, 0x000D, len(buffer), c.addressof(buffer), 2, 250, c.byref(reply)) and buffer.value:
                    lines.append(buffer.value)
            return True

        enum_child_windows(popup, read, 0)
        dialogs.append(dict(title=text(popup), text=lines))
    return dialogs


def reopen_picture(app, cache):
    original = dict(preference_hidden=False, list_visible=True)
    installed.icon_list_ready(original)
    time.sleep(1)
    start = probe.ticks()
    timing = {}
    state = {"dialogs": [], "timed_out": False}
    with subprocess.Popen([app], cwd=app.parent) as process:
        try:
            deadline = time.monotonic() + 12
            while process.poll() is None and time.monotonic() < deadline:
                for key, style, title in (("fence", "DeskKit.DesktopFence", "↗ 性能映射格"),
                                          ("tray", "DeskKit.Tray", None),
                                          ("note", "DeskKit.Note", "测量启动便签")):
                    windows = process_windows(process.pid, style, title)
                    if windows and key not in timing:
                        timing[key] = round(probe.milliseconds(start, probe.ticks()), 2)

                tray = process_windows(process.pid, "DeskKit.Tray")
                notes = process_windows(process.pid, "DeskKit.Note", "测量启动便签")
                if tray and notes and probe.visible(notes[0]) and text(child(notes[0], 303)) == "查看图片 1/1":
                    result = c.c_size_t()
                    if probe.respond(tray[0], 0, 0, 0, 2, 1000, c.byref(result)):
                        timing["usable"] = round(probe.milliseconds(start, probe.ticks()), 2)
                        state["note"] = observe_note(notes[0], True)
                        assert probe.post(tray[0], 0x111, 2, 0) and process.wait(timeout=5) == 0
                        break
                state["dialogs"] = error_dialogs(process.pid)
                if state["dialogs"]:
                    break
                time.sleep(0.03)
            else:
                state["timed_out"] = process.poll() is None
            state["exit_before_cleanup"] = process.poll()
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
    installed.icon_list_ready(original)
    probe.wait_for(lambda: not list(cache.glob("icon-recovery-*.bin")), "Reopen recovery marker remained")
    return dict(**state, milestones_ms=timing, icons_restored=installed.icon_state())


def require_reopened_picture(result):
    if result["dialogs"] or result["timed_out"] or result["exit_before_cleanup"] != 0:
        raise AssertionError("Image note did not reopen and exit normally; see image-reopen.json")
    note = result.get("note", {})
    if ("usable" not in result["milestones_ms"] or not note.get("picture_visible") or
            not note.get("center_hits_note") or not note.get("picture_rect")):
        raise AssertionError("Restored image note was not usable on screen; see image-reopen.json")
    if result["icons_restored"] != dict(preference_hidden=False, list_visible=True):
        raise AssertionError("Explorer icons were not restored after image note exit; see image-reopen.json")


def picture_pixels(note):
    left, top, right, bottom = probe.bounds(note)
    width, height = right - left, bottom - top
    get_dc = api("GetDC", w.HDC, w.HWND)
    dc = get_dc(note)
    memory = native(gdi, "CreateCompatibleDC", w.HDC, w.HDC)(dc)
    dib = native(gdi, "CreateDIBSection", w.HBITMAP, w.HDC, c.c_void_p, w.UINT,
                 c.POINTER(c.c_void_p), w.HANDLE, w.DWORD)
    header = c.create_string_buffer(struct.pack("<IiiHHIIiiII", 40, width, -height, 1, 32, 0, 0, 0, 0, 0, 0))
    pixels = c.c_void_p()
    bitmap = dib(dc, header, 0, c.byref(pixels), None, 0)
    select = native(gdi, "SelectObject", w.HANDLE, w.HDC, w.HANDLE)
    previous = select(memory, bitmap)
    try:
        assert pixels.value and api("PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)(note, memory, 0)
        raw = c.string_at(pixels, width * height * 4)
    finally:
        select(memory, previous)
        native(gdi, "DeleteObject", w.BOOL, w.HANDLE)(bitmap)
        native(gdi, "DeleteDC", w.BOOL, w.HDC)(memory)
        api("ReleaseDC", c.c_int, w.HWND, w.HDC)(note, dc)
    matches = [[] for _ in COLORS]
    for index in range(0, len(raw), 4):
        pixel = tuple(raw[index + offset] for offset in (2, 1, 0))
        if pixel in COLORS:
            x, y = (index // 4) % width, index // (4 * width)
            matches[COLORS.index(pixel)].append((left + x, top + y))
    if not all(matches):
        return None, [len(pixels) for pixels in matches]
    coords = matches[0] + matches[1]
    return (min(x for x, _ in coords), min(y for _, y in coords),
            max(x for x, _ in coords) + 1, max(y for _, y in coords) + 1), [len(pixels) for pixels in matches]


def observe_note(note, image):
    picture = child(note, 303)
    editor = child(note, 302)
    assert probe.visible(note) and probe.visible(editor) and probe.send(editor, 0xE, 0, 0) > 0
    rect, counts = picture_pixels(note)
    center_hits_note = None
    if image:
        assert picture and probe.visible(picture) and text(picture) == "查看图片 1/1"
        assert rect and min(counts) >= 64, (rect, counts)
        left, top, right, bottom = probe.bounds(picture)
        assert left <= rect[0] < rect[2] <= right and top <= rect[1] < rect[3] <= bottom
        assert abs((rect[2] - rect[0]) / (rect[3] - rect[1]) - WIDTH / HEIGHT) < 0.2, rect
        center = w.POINT((rect[0] + rect[2]) // 2, (rect[1] + rect[3]) // 2)
        hit = api("WindowFromPoint", w.HWND, w.POINT)(center)
        center_hits_note = hit == note or bool(api("IsChild", w.BOOL, w.HWND, w.HWND)(note, hit))
    else:
        assert rect is None and not any(counts)
    return dict(picture_visible=image, note_rect=probe.bounds(note), picture_rect=rect,
                picture_control_rect=probe.bounds(picture) if image else None,
                fixture_color_pixels=counts, center_hits_note=center_hits_note)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--sha256", required=True)
    parser.add_argument("--pairs", type=int, default=3)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run in an isolated Windows Sandbox")
    assert args.pairs >= 2
    roaming, local = (Path(os.environ[key]) for key in ("APPDATA", "LOCALAPPDATA"))
    app, data, cache = local / "Programs" / "DeskKit" / "DeskKit.exe", roaming / "DeskKit", local / "DeskKit"
    assert app.is_file() and not app.with_name("portable.flag").exists()
    digest = sha256(app.read_bytes()).hexdigest()
    assert digest == args.sha256.lower(), (digest, args.sha256)
    cli = app.with_name("deskkit-cli.exe")
    workspace = Path.home() / "DeskKitInstalledPictures"
    workspace.mkdir()
    desktop = workspace / "RedirectedDesktop"
    installed.redirect_desktop(desktop)
    for number in range(12):
        (desktop / f"z{number:02d}.txt").write_text("DeskKit Windows Sandbox fixture", encoding="utf-8")
    png = fixture_png()
    (workspace / "fixture.png").write_bytes(png)
    origin = dict(width=WIDTH, height=HEIGHT, bytes=len(png), sha256=sha256(png).hexdigest())
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows NT\CurrentVersion") as version:
        guest = ".".join(str(winreg.QueryValueEx(version, key)[0]) for key in ("CurrentBuildNumber", "UBR"))
    dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    try:
        with args.output.open("x", encoding="utf-8") as out:
            for pair in range(1, args.pairs + 1):
                for image in (False, True) if pair % 2 else (True, False):
                    label = "picture" if image else "text"
                    print(f"Starting pair {pair}: {label}", flush=True)
                    assert not data.exists() and not cache.exists()
                    installed.seed(cli, data, desktop)
                    pasted = []
                    prepare = (lambda note: pasted.append(paste_picture(note, data, png))) if image else None
                    row = installed.measure(app, cli, cache, desktop, terminate=pair % 2 == 0,
                                            inspect_restored_note=lambda note: observe_note(note, image),
                                            prepare_restored_note=prepare)
                    if image:
                        attachment, = stored_images(data)
                        assert attachment.read_bytes() == png
                    else:
                        assert not stored_images(data)
                    record = dict(pair=pair, variant=label, exe_sha256=digest, windows_build=guest,
                                  origin_png=origin if image else None, paste_to_caption_ms=pasted[0] if pasted else None,
                                  **row)
                    print(json.dumps(record, ensure_ascii=False), file=out, flush=True)
                    if pair == args.pairs and image:
                        reopen = reopen_picture(app, cache)
                        args.output.with_name("image-reopen.json").write_text(
                            json.dumps(reopen, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
                        require_reopened_picture(reopen)
                    data.rename(workspace / f"{pair}-{label}-data")
                    cache.rename(workspace / f"{pair}-{label}-cache")
    finally:
        probe.probe["set_dpi"](dpi)


if __name__ == "__main__":
    main()
