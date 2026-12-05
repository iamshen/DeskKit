import ctypes as c
import json
from pathlib import Path
import runpy, sys

root = Path(__file__).resolve().parents[4] / "tests/smoke"
mod = runpy.run_path(str(root / "minimal-fence-residency.py"))
installed, probe = mod["installed"], mod["probe"]
Native = probe.Preview.capture.__globals__
orig = Native["print_window"]
user, gdi, native, w = (Native[k] for k in ("user", "gdi", "native", "w"))
client_rect = native(user, "ClientToScreen", w.BOOL, w.HWND, c.POINTER(w.POINT))
window_at = native(user, "WindowFromPoint", w.HWND, w.POINT)
blit = native(gdi, "BitBlt", w.BOOL, w.HDC,c.c_int,c.c_int,c.c_int,c.c_int,w.HDC,c.c_int,c.c_int,w.DWORD)

def survey(view, desktop, baseline, mounted_item_count=None):
    test = desktop / "a-folder"
    test.mkdir()
    view.submitted(0,13,13)
    reference = view.capture()
    assert reference[0] != baseline[0] and installed.icon_difference(reference[1],baseline[1]) > .1

    def from_screen(hwnd, dc, _):
        for x, y in ((7,48), (84,48), (7,114), (84,114), (45,80)):
            corner = w.POINT(x,y)
            assert client_rect(hwnd,c.byref(corner))
            target = window_at(corner)
            if target != hwnd:
                raise RuntimeError(f"pixel not owned by expected HWND: {target} != {hwnd}")
        pt = w.POINT(0,0)
        assert client_rect(hwnd,c.byref(pt))
        return blit(dc,0,0,view.width,view.height,view.screen,pt.x,pt.y,0x40cc0020)

    def from_window(hwnd, dc, _):
        display = Native["screen_dc"](hwnd)
        try:
            return display and blit(dc,0,0,view.width,view.height,display,0,0,0x00cc0020)
        finally:
            if display:
                Native["release_dc"](hwnd,display)

    try:
        for label, capture in [(str(flag), (lambda h,d,ignored, f=flag: orig(h,d,f))) for flag in (2,3,0,1)] + [
            ("screen",from_screen),("window",from_window)]:
            Native["print_window"] = capture
            for _ in range(2):
                start = probe.ticks()
                try:
                    read = view.capture()
                    assert read == reference, (label, c.get_last_error(), installed.icon_difference(read[1],reference[1]))
                    print(label, round(probe.milliseconds(start, probe.ticks()),2), True, flush=True)
                except (AssertionError, RuntimeError) as error:
                    print(label, round(probe.milliseconds(start, probe.ticks()),2), False, c.get_last_error(), repr(error), flush=True)
    finally:
        Native["print_window"] = orig
        test.rmdir()
        view.changed(baseline, lambda current, expected: current == expected)
    return []

installed.refresh_pixels = survey
group = Path(sys.argv[1])
prev = probe.probe["set_dpi"](w.HANDLE(-4))
try:
    with mod["portable_fixture"](group / "DeskKit.exe") as (app, data, cache, files):
        mod["seed"](data, files, True)
        mod["measure"](app, group / "deskkit-cli.exe", data, cache, False, False, files)
finally:
    probe.probe["set_dpi"](prev)
