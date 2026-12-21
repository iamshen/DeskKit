"""Seven desktop palettes and zero opacity from the actual Direct2D preview buffer."""
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path
import subprocess
import sys
import tempfile

native = import_module("fence-refresh")
windows = import_module("fence-organization").windows
wait_for = import_module("fence-organization").wait_for

exe = Path(sys.argv[1])
palettes = {"DesktopGray": (0, 0, 0), "DesktopRed": (247, 120, 122),
            "DesktopOrange": (255, 178, 96), "DesktopGreen": (126, 230, 96),
            "DesktopCyan": (100, 215, 227), "DesktopBlue": (126, 157, 238),
            "DesktopPurple": (205, 109, 227)}

def pixel(frame, width, dpi, x, y):
    offset = 122 + (round(y * dpi / 96) * width + round(x * dpi / 96)) * 4
    b, g, r, alpha = frame[offset:offset+4]
    return r, g, b, alpha

def check(actual, expected, tolerance=4):
    assert all(abs(a - b) <= tolerance for a, b in zip(actual, expected)), (actual, expected)

with tempfile.TemporaryDirectory(prefix="DeskKit-desktop-palette-") as root:
    source = Path(root) / "桌面样式"
    source.mkdir()
    (source / "A文件夹").mkdir()
    for palette, rgb in [*palettes.items(), ("DesktopGray", (0, 0, 0))]:
        transparent = palette == "DesktopGray" and (Path(root) / "DesktopGray.bmp").exists()
        path = Path(root) / ("transparent.bmp" if transparent else f"{palette}.bmp")
        opacity = ["0"] if transparent else []
        proc = subprocess.Popen([exe, "--preview-folder", source, "Desktop", *opacity,
                                 f"--palette={palette}", f"--frame={path}"])
        try:
            hwnd = wait_for(lambda: windows(proc.pid).get(("DeskKit.DesktopFence", source.name)))
            wait_for(lambda: path.exists() and path.stat().st_size > 122)
            scale = native.window_dpi(hwnd)
            bounds = w.RECT()
            assert native.window_rect(hwnd, c.byref(bounds))
            width, height = bounds.right - bounds.left, bounds.bottom - bounds.top
            frame = wait_for(lambda: path.read_bytes() if path.stat().st_size == 122+width*height*4 else None)
            if transparent:
                check(pixel(frame, width, scale, 370, 260), (0, 0, 0, 0), 0)
                check(pixel(frame, width, scale, 370, 16), (0, 0, 0, 0), 0)
            else:
                check(pixel(frame, width, scale, 370, 260), (*rgb, 48))
                check(pixel(frame, width, scale, 370, 16), (*(round(v * .56) for v in rgb), 76))
            for left, top, right, bottom in [(10, 5, 100, 28), (8, 85, 84, 115)]:
                white = sum(1 for y in range(top, bottom) for x in range(left, right)
                            if min(pixel(frame, width, scale, x, y)[:3]) > 230 and
                            pixel(frame, width, scale, x, y)[3] > 230)
                assert white > 8, (palette, transparent, (left, top), white)
            if palette == "DesktopGray" and not transparent:
                screen = native.screen_dc(None)
                memory = native.create_dc(screen)
                bitmap = native.create_bitmap(screen, width, height)
                old = native.select_object(memory, bitmap)
                buf = c.create_string_buffer(width * height * 4)
                def sample():
                    assert native.print_window(hwnd, memory, 2)
                    assert native.bitmap_bytes(bitmap, len(buf), buf) == len(buf)
                    offset = (round(44 * scale / 96) * width + round(20 * scale / 96)) * 4
                    return tuple(buf.raw[offset:offset+3])
                try:
                    before = sample()
                    click = round(44 * scale / 96) << 16 | round(20 * scale / 96)
                    assert native.post(hwnd, 0x201, 1, click)
                    selected = wait_for(lambda: (value if (value := sample()) != before else None))
                    assert selected[0] > selected[2], (before, selected)
                    print("DesktopGray selection BGR:", before, selected)
                    assert native.post(hwnd, 0x202, 0, click)
                finally:
                    native.select_object(memory, old)
                    native.delete_object(bitmap)
                    native.delete_dc(memory)
                    native.release_dc(None, screen)
            print(f"{palette} opacity={'0' if transparent else '19'} dpi={scale}: header/body/title/item pixels passed")
            assert native.post(hwnd, 0x10, 0, 0)
            assert proc.wait(5) == 0
        finally:
            if proc.poll() is None:
                proc.terminate()
                proc.wait()
