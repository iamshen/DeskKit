"""Check selection bounds in a disposable multi-column fence preview."""
from importlib import import_module
import json
from pathlib import Path
import tempfile
import time

from calendar_window import send

rules = import_module("rules-policy")
header = import_module("fence-header-actions")


def inspect(process, tray):
    hwnd = rules.wait_for(lambda: rules.windows(process.pid).get(("DeskKit.DesktopFence", "↗ grid")))
    scale = header.get_dpi(hwnd) / 96
    point = round(145 * scale) << 16 | round(122 * scale)
    send(hwnd, 0x200, 0, point)
    time.sleep(.8)
    w, h, before = header.pixels(hwnd)
    send(hwnd, 0x201, 1, point)
    send(hwnd, 0x202, 0, point)
    time.sleep(.2)
    _, _, after = header.pixels(hwnd)

    def changes(left, top, right, bottom):
        x1, y1, x2, y2 = (round(v * scale) for v in (left, top, right, bottom))
        return sum(before[i:i+4] != after[i:i+4] for y in range(y1, y2)
                   for i in range((y*w+x1)*4, (y*w+x2)*4, 4))

    outside = changes(8, 124, 83, 260) + changes(161, 124, width-8, 260)
    inside = changes(85, 124, 159, 208)
    expanded = changes(85, 209, 159, 260)
    print(width, scale, inside, outside, expanded)
    assert inside and not outside
    assert bool(expanded) == long_name


for width, long_name in ((280, False), (1080, True)):
    with tempfile.TemporaryDirectory() as tmp:
        profile = Path(tmp)
        files = profile / "files"
        files.mkdir()
        columns = (width - 16) // 76
        for index in range(columns + 3):
            suffix = "选中文件名称" * 5 if long_name and index == columns + 1 else ""
            (files / f"{index:02}{suffix}").mkdir()
        fence = dict(id="test", title="grid", rect=dict(x=20, y=50, width=width, height=320),
                     tabs=[dict(tab_id="root", target_path=str(files), is_mapped_folder=True)])
        layout = dict(version=2, displays=[dict(device_id="fixture", resolution=dict(width=1920, height=1080),
                                               fences=[fence])])
        (profile / "layout.json").write_text(json.dumps(layout), encoding="utf8")
        rules.run(profile, files, inspect)
