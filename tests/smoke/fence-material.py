"""Measure the DeskKit native fence's actual background blur without changing Windows wallpaper."""
import argparse
import ctypes as c
import json
import shutil
import struct
import subprocess
import tempfile
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path

from calendar_window import child, owned, publish, root, send
from settings_window import APPEARANCE, select_page

capture = import_module("fence-refresh")
policy = import_module("rules-policy")
exe = root / "DeskKit.App" / publish / "DeskKit.exe"


def bitmap(path, width, height, pixels):
    header = struct.pack("<2sIHHI", b"BM", 54 + len(pixels), 0, 0, 54)
    header += struct.pack("<IiiHHIIiiII", 40, width, -height, 1, 32, 0, len(pixels), 0, 0, 0, 0)
    path.write_bytes(header + pixels)


def colors(path):
    content = path.read_bytes()
    start = struct.unpack_from("<I", content, 10)[0]
    width, height = struct.unpack_from("<ii", content, 18)
    assert height < 0

    def px(x, y):
        offset = start + (round(-height * y) * width + round(width * x)) * 4
        return tuple(content[offset:offset + 4])

    return px


def preview(case, folder, backdrop, acrylic, opacity, output):
    options = ["--acrylic"] if acrylic else []
    if backdrop is not None:
        options.append(f"--wallpaper={backdrop}")
    process = subprocess.Popen([exe, "--preview-folder", folder, "Dark", str(opacity), f"--frame={output}", *options])
    try:
        window = owned(process, "DeskKit.DesktopFence", folder.name)
        policy.wait_for(lambda: output.is_file() and output.stat().st_size > 122)
        assert policy.post(window, 0x10, 0, 0)
        assert process.wait(5) == 0
        assert output.stat().st_size == struct.unpack_from("<I", output.read_bytes(), 2)[0], case
    finally:
        if process.poll() is None:
            process.terminate()
            process.wait()


def pixels(window):
    rect = w.RECT()
    assert capture.window_rect(window, c.byref(rect))
    width, height = rect.right - rect.left, rect.bottom - rect.top
    screen = capture.screen_dc(None)
    dc = capture.create_dc(screen)
    bmp = capture.create_bitmap(screen, width, height)
    previous = capture.select_object(dc, bmp)
    try:
        assert capture.print_window(window, dc, 2)
        output = c.create_string_buffer(width * height * 4)
        assert capture.bitmap_bytes(bmp, len(output), output) == len(output)
        return width, height, output.raw
    finally:
        capture.select_object(dc, previous)
        capture.delete_object(bmp)
        capture.delete_dc(dc)
        capture.release_dc(None, screen)


def sample_red(frame, x, y):
    width, height, bgra = frame
    return bgra[(round(y * height) * width + round(x * width)) * 4 + 2]


def live_settings(directory, backdrop):
    layout = {
        "version": 2,
        "theme": {"mode": "dark", "global_opacity": .45, "future": 17},
        "displays": [{"device_id": "fixture", "resolution": {"width": 1280, "height": 720},
                      "fences": [{"id": "fixture", "title": "材质实测", "rect": {"x": 90, "y": 140, "width": 392, "height": 312}}]}]}
    path = directory / "layout.json"
    path.write_text(json.dumps(layout), encoding="utf-8")
    process = subprocess.Popen([exe, "--preview-fences", directory, f"--wallpaper={backdrop}"])
    try:
        window = owned(process, "DeskKit.DesktopFence", "材质实测")
        tray = owned(process, "DeskKit.Tray")
        before = pixels(window)
        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(process, "#32770", "设置中心")
        select_page(dialog, APPEARANCE)
        picker = child(dialog, 258)
        assert send(picker, 0x147, 0, 0) == 0
        send(picker, 0x14e, 1, 0)
        policy.close(process, dialog, 2)
        assert json.loads(path.read_text(encoding="utf-8")) == layout

        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(process, "#32770", "设置中心")
        select_page(dialog, APPEARANCE)
        picker = child(dialog, 258)
        send(picker, 0x14e, 1, 0)
        policy.close(process, dialog, 1)
        desired = {**layout, "theme": {**layout["theme"], "material": "acrylic"}}
        assert json.loads(path.read_text(encoding="utf-8")) == desired
        after = pixels(window)
        assert window == owned(process, "DeskKit.DesktopFence", "材质实测")
        assert sample_red(before, .2, .7) == sample_red(before, .8, .7)
        assert sample_red(after, .2, .7) - sample_red(after, .8, .7) > 50
        assert policy.post(tray, 0x111, 2, 0)
        assert process.wait(5) == 0

        process = subprocess.Popen([exe, "--preview-fences", directory, f"--wallpaper={backdrop}"])
        window = owned(process, "DeskKit.DesktopFence", "材质实测")
        tray = owned(process, "DeskKit.Tray")
        restarted = pixels(window)
        assert sample_red(restarted, .2, .7) - sample_red(restarted, .8, .7) > 50
        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(process, "#32770", "设置中心")
        select_page(dialog, APPEARANCE)
        picker = child(dialog, 258)
        assert send(picker, 0x147, 0, 0) == 1
        send(picker, 0x14e, 0, 0)
        policy.close(process, dialog, 1)
        reverted = pixels(window)
        assert sample_red(reverted, .2, .7) == sample_red(reverted, .8, .7)
        assert json.loads(path.read_text(encoding="utf-8"))["theme"]["material"] == "solid"
        assert policy.post(tray, 0x111, 2, 0)
        assert process.wait(5) == 0
    finally:
        if process.poll() is None:
            process.terminate()
            process.wait()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--evidence", type=Path)
    parser.add_argument("--verify-system-wallpaper", action="store_true")
    args = parser.parse_args()
    evidence = args.evidence
    capture.set_dpi(-4)
    with tempfile.TemporaryDirectory(prefix="DeskKit-material-") as temp:
        directory = Path(temp)
        folder = directory / "空格子"
        folder.mkdir()
        wallpaper = directory / "edge.bmp"
        width, height = 392, 312
        row = bytes((28, 36, 250, 255)) * (width // 2) + bytes((245, 84, 18, 255)) * (width // 2)
        bitmap(wallpaper, width, height, row * height)
        for key, material, opacity in (("solid", False, .45), ("acrylic", True, .45),
                                       ("transparent", True, 0), ("opaque", True, 1)):
            preview(key, folder, wallpaper, material, opacity, directory / f"{key}.bmp")
        solid = colors(directory / "solid.bmp")
        acrylic = colors(directory / "acrylic.bmp")
        left, edge_left, center, edge_right, right = [acrylic(x, .70) for x in (.20, .47, .50, .53, .80)]
        assert solid(.20, .70) == solid(.80, .70) and 110 <= solid(.20, .70)[3] <= 117
        assert left[2] > edge_left[2] > center[2] > edge_right[2] > right[2], (left, edge_left, center, edge_right, right)
        assert left[0] < edge_left[0] < center[0] < edge_right[0] < right[0]
        assert all(pixel[3] == 255 for pixel in (left, edge_left, center, edge_right, right))
        assert colors(directory / "transparent.bmp")(.50, .70)[3] == 0
        opaque = colors(directory / "opaque.bmp")
        assert opaque(.20, .70) == opaque(.80, .70) == (31, 26, 24, 255)
        assert acrylic(0, 0)[3] == 0

        preview("fallback", folder, directory / "absent.bmp", True, .45, directory / "fallback.bmp")
        assert colors(directory / "fallback.bmp")(.20, .70) == solid(.20, .70)
        if args.verify_system_wallpaper:
            system_output = directory / "system.bmp"
            preview("system", folder, None, True, .45, system_output)
            system = colors(system_output)
            assert system(.60, .70)[3] == 255
            print("system_wallpaper_read_and_composed=True")
        live_settings(directory, wallpaper)
        if evidence is not None:
            evidence.mkdir(exist_ok=True, parents=True)
            for name in ("edge", "solid", "acrylic", "transparent", "opaque"):
                destination = evidence / f"{name}.bmp"
                with (directory / f"{name}.bmp").open("rb") as source, destination.open("xb") as target:
                    shutil.copyfileobj(source, target)
        print(f"native_fence=True real_blur_edge={left[2]},{edge_left[2]},{center[2]},{edge_right[2]},{right[2]} "
              "solid_alpha=True zero_opaque=True live_settings=True restart=True cancel_preserves_layout=True")


if __name__ == "__main__":
    main()
