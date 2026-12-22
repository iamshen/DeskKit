"""Check that selection preserves list date groups while long names expand."""
from datetime import datetime
from importlib import import_module
import json
import os
from pathlib import Path
import tempfile
import time

from calendar_window import send

rules = import_module("rules-policy")
header = import_module("fence-header-actions")


def inspect(process, tray):
    hwnd = rules.wait_for(lambda: rules.windows(process.pid).get(("DeskKit.DesktopFence", "↗ list")))
    scale = header.get_dpi(hwnd) / 96

    def point(x, y):
        return round(y * scale) << 16 | round(x * scale)

    def metadata(frame, top, bottom, bright=False):
        width, _, data = frame
        left, right = round(243 * scale), round(309 * scale)
        rows = range(round(top * scale), round(bottom * scale))
        if bright:
            return sum(data[(row * width + col) * 4 + 2] >= 185
                       for row in rows for col in range(left, right))
        return b"".join(data[(row * width + left) * 4:(row * width + right) * 4] for row in rows)

    def click(row):
        target = point(80, 60 + 40 * row)
        send(hwnd, 0x201, 1, target)
        send(hwnd, 0x202, 0, target)
        time.sleep(.2)

    send(hwnd, 0x200, 0, point(80, 60))
    time.sleep(.6)
    before = header.pixels(hwnd)
    for row in (0, 1):
        # Group date and time have their own halves of the item row.
        assert metadata(before, 40 + 40 * row, 60 + 40 * row, True) > 10
        assert metadata(before, 60 + 40 * row, 80 + 40 * row, True) > 10

    click(0)
    short = header.pixels(hwnd)
    for top, bottom in ((40, 60), (60, 80)):
        assert metadata(short, top, bottom, True) >= .75 * metadata(before, top, bottom, True)
    assert metadata(short, 80, 160) == metadata(before, 80, 160)

    send(hwnd, 0x200, 0, point(80, 100))
    time.sleep(.2)
    before_long = header.pixels(hwnd)
    click(1)
    long = header.pixels(hwnd)
    for top, bottom in ((80, 100), (100, 120)):
        assert metadata(long, top, bottom, True) >= .75 * metadata(before_long, top, bottom, True)
    assert metadata(long, 120, 160) == metadata(before_long, 120, 160)

    def expanded_name(frame):
        width, _, data = frame
        return b"".join(data[(y * width + round(50 * scale)) * 4:
                             (y * width + round(240 * scale)) * 4]
                        for y in range(round(124 * scale), round(156 * scale)))

    assert expanded_name(long) != expanded_name(before_long), "long selection did not expand into the next name row"
    print(f"DPI={round(96 * scale)} short_group_metadata=True long_group_metadata=True "
          f"next_row_metadata_unchanged=True long_name_expanded=True")


with tempfile.TemporaryDirectory(prefix="DeskKit-list-metadata-") as temp:
    profile = Path(temp)
    files = profile / "files"
    files.mkdir()
    for name, date in (("00.txt", datetime(2025, 3, 1, 9, 42)),
                       ("01" + "很长的文件名称" * 15 + ".txt", datetime(2025, 3, 2, 10, 31)),
                       ("02.txt", datetime(2025, 3, 2, 15, 12))):
        path = files / name
        path.touch()
        os.utime(path, (date.timestamp(), date.timestamp()))
    layout = dict(version=2, theme=dict(mode="dark", global_opacity=1),
                  displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080),
                                 fences=[dict(id="test", title="list", view_mode="list",
                                              rect=dict(x=20, y=50, width=320, height=320),
                                              tabs=[dict(tab_id="root", target_path=str(files),
                                                         is_mapped_folder=True)])])])
    (profile / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
    rules.run(profile, files, inspect)
