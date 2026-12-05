"""Measure real mapped-fence submissions and pixels on Windows (Python standard library)."""

import argparse
import ctypes as c
import ctypes.wintypes as w
import json
from pathlib import Path
import re
import subprocess
import tempfile
import threading
import time
import uuid

user = c.WinDLL("user32", use_last_error=True)
gdi = c.WinDLL("gdi32", use_last_error=True)
kernel = c.WinDLL("kernel32", use_last_error=True)


def native(dll, name, result, *args):
    method = getattr(dll, name)
    method.restype = result
    method.argtypes = args
    return method


find_window = native(user, "FindWindowW", w.HWND, w.LPCWSTR, w.LPCWSTR)
window_rect = native(user, "GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
window_dpi = native(user, "GetDpiForWindow", w.UINT, w.HWND)
set_position = native(user, "SetWindowPos", w.BOOL, w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT)
set_dpi = native(user, "SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)
screen_dc = native(user, "GetDC", w.HDC, w.HWND)
release_dc = native(user, "ReleaseDC", c.c_int, w.HWND, w.HDC)
print_window = native(user, "PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)
post = native(user, "PostMessageW", w.BOOL, w.HWND, w.UINT, w.WPARAM, w.LPARAM)
create_dc = native(gdi, "CreateCompatibleDC", w.HDC, w.HDC)
create_bitmap = native(gdi, "CreateCompatibleBitmap", w.HBITMAP, w.HDC, c.c_int, c.c_int)
select_object = native(gdi, "SelectObject", w.HANDLE, w.HDC, w.HANDLE)
delete_object = native(gdi, "DeleteObject", w.BOOL, w.HANDLE)
delete_dc = native(gdi, "DeleteDC", w.BOOL, w.HDC)
bitmap_bytes = native(gdi, "GetBitmapBits", w.LONG, w.HBITMAP, w.LONG, c.c_void_p)
qpc = native(kernel, "QueryPerformanceCounter", w.BOOL, c.POINTER(c.c_int64))
qpf = native(kernel, "QueryPerformanceFrequency", w.BOOL, c.POINTER(c.c_int64))
frequency = c.c_int64()
assert qpf(c.byref(frequency))
frame_line = re.compile(r"frame tick=(\d+) items=(\d+) icons=(\d+)")


def ticks():
    result = c.c_int64()
    assert qpc(c.byref(result))
    return result.value


def milliseconds(start, end):
    return (end - start) * 1000 / frequency.value


class Preview:
    def __init__(self, process, window, read_frames=True):
        self.process = process
        self.window = window
        self.records = []
        self.mounted_tick = None
        self.ready = threading.Condition()
        rect = w.RECT()
        assert window_rect(window, c.byref(rect))
        self.width, self.height = rect.right - rect.left, rect.bottom - rect.top
        self.scale = window_dpi(window) / 96
        self.screen = screen_dc(None)
        self.memory = create_dc(self.screen)
        self.bitmap = create_bitmap(self.screen, self.width, self.height)
        self.previous = select_object(self.memory, self.bitmap)
        self.buffer = c.create_string_buffer(self.width * self.height * 4)
        if read_frames:
            threading.Thread(target=self.read_frames, daemon=True).start()

    def close(self):
        select_object(self.memory, self.previous)
        delete_object(self.bitmap)
        delete_dc(self.memory)
        release_dc(None, self.screen)

    def read_frames(self):
        for line in self.process.stdout:
            if match := frame_line.fullmatch(line.strip()):
                with self.ready:
                    self.records.append(tuple(map(int, match.groups())))
                    self.ready.notify_all()
            elif line.startswith("mounted tick="):
                with self.ready:
                    self.mounted_tick = int(line.strip().removeprefix("mounted tick="))
                    self.ready.notify_all()

    def submitted(self, since, items, icons=None):
        deadline = time.monotonic() + 2
        with self.ready:
            while time.monotonic() < deadline:
                for tick, item_count, icon_count in self.records:
                    if tick >= since and item_count == items and (icons is None or icon_count == icons):
                        return tick
                self.ready.wait(timeout=0.02)
        raise TimeoutError(f"no frame items={items} icons={icons} after file operation")

    def capture(self, sample=None):
        if sample is not None:
            sample["print_start_qpc"] = ticks()
        printed = print_window(self.window, self.memory, 2)
        if sample is not None:
            sample["print_end_qpc"] = ticks()
            sample["printed"] = bool(printed)
        assert printed
        if sample is not None:
            sample["copy_start_qpc"] = ticks()
        copied = bitmap_bytes(self.bitmap, len(self.buffer), self.buffer)
        if sample is not None:
            sample["copy_end_qpc"] = ticks()
        assert copied == len(self.buffer)
        # Isolate exactly the first visible item's icon and filename from the rest of the window.
        def region(left, top, right, bottom):
            x1, y1, x2, y2 = (round(value * self.scale) for value in (left, top, right, bottom))
            return b"".join(self.buffer[(self.width * y + x1) * 4:(self.width * y + x2) * 4]
                            for y in range(y1, y2))
        return region(7, 84, 84, 114), region(30, 48, 64, 81)

    def changed(self, prior, compare, samples=None):
        until = time.monotonic() + 2
        while time.monotonic() < until:
            sample = None if samples is None else {}
            if sample is None:
                pixels = self.capture()
            else:
                samples.append(sample)
                pixels = self.capture(sample)
            matched = compare(pixels, prior)
            observed = ticks() if matched or sample is not None else None
            if sample is not None:
                sample.update(observed_qpc=observed, baseline_matched=bool(matched))
            if matched:
                return observed
        raise TimeoutError(f"expected composed pixels did not appear; frames={self.records}")


def additions(preview, blank):
    first = [None, None]
    deadline = time.monotonic() + 2
    while time.monotonic() < deadline:
        regions = preview.capture()
        observed = ticks()
        for index in range(len(first)):
            if first[index] is None and regions[index] != blank[index]:
                first[index] = observed
        if all(first):
            return first
    raise TimeoutError(f"file name or icon pixels did not appear: found={first}")


def verify(preview, folder, cold_rounds, warm_rounds, require_icon_budget):
    file = folder / "sample.txt"
    blank = preview.capture()
    over = []
    over_icons = []
    rounds = [("cold", 1.3)] * cold_rounds + [("warm", 0.12)] * warm_rounds
    for index, (kind, wait) in enumerate(rounds, start=1):
        time.sleep(wait)
        start = ticks()
        file.write_text("DeskKit preview", encoding="utf-8")
        name = preview.submitted(start, 1)
        seen_name, seen_icon = additions(preview, blank)
        icon = preview.submitted(start, 1, 1)
        file_add = milliseconds(start, name)
        visible_add = milliseconds(start, seen_name)
        visible_icon = milliseconds(start, seen_icon)
        if visible_icon > 200:
            over_icons.append(index)
        print(f"{kind} {index} add_name_frame={file_add:.1f}ms "
              f"pixel_upper={visible_add:.1f}ms "
              f"icon_frame={milliseconds(start, icon):.1f}ms icon_pixel_upper={visible_icon:.1f}ms",
              flush=True)

        time.sleep(wait)
        start = ticks()
        file.unlink()
        clear = preview.submitted(start, 0, 0)
        seen_clear = preview.changed(blank, lambda pixels, previous: pixels == previous)
        file_delete = milliseconds(start, clear)
        visible_delete = milliseconds(start, seen_clear)
        print(f"{kind} {index} delete_frame={file_delete:.1f}ms pixel_upper={visible_delete:.1f}ms",
              flush=True)
        if max(file_add, file_delete, visible_add, visible_delete) > 200:
            over.append(index)
    start = ticks()
    file.write_text("transient fixture", encoding="utf-8")
    file.unlink()
    settled = preview.submitted(start, 0, 0)
    assert preview.capture() == blank
    assert all(tick < start or items == 0 for tick, items, _ in preview.records)
    print(f"burst coalesced: empty_frame={milliseconds(start, settled):.1f}ms", flush=True)
    if over:
        raise AssertionError(f"file name or deletion exceeded the 200ms frame or pixel upper bound in rounds {over}")
    if require_icon_budget and over_icons:
        raise AssertionError(f"full Shell icon exceeded the 200ms pixel upper bound in rounds {over_icons}")



def verify_continuous_changes(preview, folder):
    blank = preview.capture()
    background = folder / "z-background.txt"
    foreground = folder / "a-target.txt"
    start = ticks()
    background.touch()
    preview.submitted(start, 1, 1)
    background_frame = preview.capture()
    start = ticks()
    foreground.touch()
    preview.submitted(start, 2, 2)
    target_frame = preview.capture()
    assert target_frame[0] != background_frame[0]
    foreground.unlink()
    preview.changed(background_frame, lambda actual, expected: actual == expected)

    writes = []
    stop = threading.Event()

    def write_continuously():
        with background.open("ab", buffering=0) as stream:
            while not stop.is_set():
                stream.write(b"x")
                writes.append(ticks())
                stop.wait(.02)

    worker = threading.Thread(target=write_continuously)
    worker.start()
    try:
        time.sleep(.15)
        for trial in range(1, 4):
            for action, change, expected, count in (("add", foreground.touch, target_frame, 2),
                                             ("delete", foreground.unlink, background_frame, 1)):
                start = ticks()
                change()
                preview.submitted(start, count)
                observed = preview.changed(expected, lambda current, reference: current[0] == reference[0])
                upper = milliseconds(start, observed)
                overlapping = sum(start <= timestamp <= observed for timestamp in writes)
                print(f"continuous {trial} {action} label_upper={upper:.2f}ms concurrent_writes={overlapping}", flush=True)
                assert upper <= 200 and overlapping > 0
    finally:
        stop.set()
        worker.join()
    background.unlink()
    preview.changed(blank, lambda current, reference: current == reference)


def verify_replaced_icon(preview, folder):
    item = folder / "replacement.txt"
    blank = preview.capture()
    start = ticks()
    item.write_text("file", encoding="utf-8")
    additions(preview, blank)
    preview.submitted(start, 1, 1)
    original = preview.capture()[1]

    # No intermediate empty snapshot: the file and folder use exactly the same path.
    start = ticks()
    item.unlink()
    item.mkdir()
    preview.submitted(start, 1, 1)
    deadline = time.monotonic() + 2
    while time.monotonic() < deadline:
        replaced = preview.capture()[1]
        if replaced not in (original, blank[1]):
            break
    else:
        raise AssertionError("The replacement kept its old file icon")

    start = ticks()
    item.rmdir()
    preview.submitted(start, 0)
    preview.changed(blank, lambda actual, empty: actual == empty)
    start = ticks()
    item.mkdir()
    additions(preview, blank)
    preview.submitted(start, 1, 1)
    assert preview.capture()[1] == replaced, "Replacement differs from a freshly loaded folder icon"
    start = ticks()
    item.rmdir()
    preview.submitted(start, 0, 0)
    preview.changed(blank, lambda actual, empty: actual == empty)
    print("Same-path replacement matches freshly loaded Shell folder pixels")


def verify_retained_selection(preview, folder):
    from calendar_window import send

    def click(x, y):
        point = round(x * preview.scale) | (round(y * preview.scale) << 16)
        send(preview.window, 0x201, 1, point)
        send(preview.window, 0x202, 0, point)

    def cell_colors():
        preview.capture()
        # Sample the highlight beside each icon, above the filename.
        y = round(52 * preview.scale)
        offsets = [(preview.width * y + round(x * preview.scale)) * 4 for x in (20, 96)]
        return tuple(preview.buffer[i:i + 3] for i in offsets)

    original = folder / "z-original.txt"
    neighbor = folder / "a-neighbor.txt"
    start = ticks()
    original.touch()
    preview.submitted(start, 1, 1)
    click(35, 54)
    selected, plain = cell_colors()
    assert selected != plain, "File selection was not visible"

    start = ticks()
    neighbor.touch()
    preview.submitted(start, 2, 2)
    assert cell_colors() == (plain, selected), "Selection did not follow the original path"
    start = ticks()
    original.unlink()
    preview.submitted(start, 1, 1)
    assert cell_colors() == (plain, plain), "Removing the selected path selected another file"
    start = ticks()
    neighbor.unlink()
    preview.submitted(start, 0)
    print("Selection followed the original file after sorting and cleared on removal")


def verify_renamed_icon(preview, folder, require_icon_budget):
    initial = folder / "source.txt"
    renamed = folder / "target.cmd"
    blank = preview.capture()
    start = ticks()
    initial.touch()
    additions(preview, blank)
    preview.submitted(start, 1, 1)
    previous = preview.capture()

    time.sleep(1.3)
    start = ticks()
    initial.rename(renamed)
    preview.submitted(start, 1, 1)
    observed = preview.changed(previous, lambda frame, before: all(actual != old and actual != empty
                               for actual, old, empty in zip(frame, before, blank)))
    rename_upper = milliseconds(start, observed)
    renamed_frame = preview.capture()
    start = ticks()
    renamed.unlink()
    preview.submitted(start, 0, 0)
    preview.changed(blank, lambda actual, empty: actual == empty)
    start = ticks()
    renamed.touch()
    additions(preview, blank)
    preview.submitted(start, 1, 1)
    assert preview.capture() == renamed_frame, "Renamed item differs from a freshly loaded item"
    print(f"Rename matches fresh Shell pixels: pixel_upper={rename_upper:.1f}ms")
    if require_icon_budget:
        assert rename_upper <= 200, "Renamed item exceeded the complete pixel budget"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("exe", nargs="?", type=Path, default=Path(__file__).resolve().parents[2] /
                        "src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")
    parser.add_argument("--cold-rounds", type=int, default=2)
    parser.add_argument("--warm-rounds", type=int, default=3)
    parser.add_argument("--require-icon-budget", action="store_true")
    parser.add_argument("--continuous", action="store_true", help="Also test while another file receives sustained writes")
    args = parser.parse_args()

    previous_dpi = set_dpi(w.HANDLE(-4))
    assert previous_dpi
    try:
        with tempfile.TemporaryDirectory(prefix="deskkit-refresh-") as temp:
            root = Path(temp)
            folder = root / "files"
            folder.mkdir()
            title = "refresh-" + uuid.uuid4().hex
            fence = dict(id="probe", title=title, rect=dict(x=120, y=120, width=320, height=240),
                         tabs=[dict(tab_id="mapped", target_path=str(folder), is_mapped_folder=True)])
            layout = dict(version=2, theme=dict(mode="light", global_opacity=1),
                          displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080), fences=[fence])])
            (root / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
            process = subprocess.Popen([str(args.exe.resolve()), "--preview-fences", temp, "--trace-frames"],
                                       stdout=subprocess.PIPE, text=True, encoding="utf-8")
            try:
                hwnd = None
                deadline = time.monotonic() + 5
                while not hwnd and time.monotonic() < deadline and process.poll() is None:
                    hwnd = find_window("DeskKit.DesktopFence", "↗ " + title)
                    if not hwnd:
                        time.sleep(0.01)
                assert hwnd, "mapped preview did not open"
                assert set_position(hwnd, w.HWND(-1), 120, 120, 0, 0, 0x11)
                preview = Preview(process, hwnd)
                try:
                    time.sleep(0.25)  # Initial mapped snapshot and listener are ready before measuring.
                    verify(preview, folder, args.cold_rounds, args.warm_rounds, args.require_icon_budget)
                    if args.continuous:
                        verify_continuous_changes(preview, folder)
                    verify_retained_selection(preview, folder)
                    verify_replaced_icon(preview, folder)
                    verify_renamed_icon(preview, folder, args.require_icon_budget)
                finally:
                    preview.close()
                assert post(hwnd, 0x0010, 0, 0) and process.wait(timeout=3) == 0
            finally:
                if process.poll() is None:
                    process.terminate()
                    process.wait()
    finally:
        set_dpi(previous_dpi)


if __name__ == "__main__":
    main()
