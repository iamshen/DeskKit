"""Exercise native fence title actions against disposable layout data."""
import argparse
import ctypes as c
import json
import os
import shutil
import subprocess
import tempfile
import time
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path

from calendar_window import api, child, owned, owner, publish, root

post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
window_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
get_dpi = api("GetDpiForWindow", w.UINT, w.HWND)
set_dpi = api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
foreground = api("SetForegroundWindow", w.BOOL, w.HWND)
menu_count = api("GetMenuItemCount", c.c_int, w.HMENU)
menu_string = api("GetMenuStringW", c.c_int, w.HMENU, w.UINT, w.LPWSTR, c.c_int, w.UINT)

CAPTION = "DeskKit title action smoke"
COLLAPSE, SETTINGS, LOCK, VIEW, SEARCH = 310, 311, 312, 313, 314
pixels = import_module("fence-material").pixels


class GuiThreadInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD)] + [(key, w.HWND) for key in
        ("active", "focus", "capture", "menu", "move_size", "caret")] + [("caret_rect", w.RECT)]


class MenuBarInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("rect", w.RECT), ("menu", w.HMENU),
                ("menu_window", w.HWND), ("flags", w.DWORD)]


gui = api("GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(GuiThreadInfo))
menu_info = api("GetMenuBarInfo", w.BOOL, w.HWND, c.c_long, c.c_long, c.POINTER(MenuBarInfo))


def focus_of(window):
    pid = w.DWORD()
    thread = owner(window, c.byref(pid))
    state = GuiThreadInfo(size=c.sizeof(GuiThreadInfo))
    return state.focus if gui(thread, c.byref(state)) else None


def menu_labels(window):
    state = MenuBarInfo(size=c.sizeof(MenuBarInfo))
    if not menu_info(window, -4, 0, c.byref(state)):
        return None
    label = c.create_unicode_buffer(128)
    return [label.value for i in range(menu_count(state.menu))
            if menu_string(state.menu, i, label, len(label), 0x400)]


def wait(check, failure):
    until = time.monotonic() + 5
    while time.monotonic() < until:
        if result := check():
            return result
        time.sleep(.015)
    raise AssertionError(failure)


def bounds(window):
    rect = w.RECT()
    assert window_rect(window, c.byref(rect))
    return rect


def accessible_buttons(*windows):
    command = """
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName Accessibility
Add-Type -ReferencedAssemblies Accessibility @'
using System;
using Accessibility;
using System.Runtime.InteropServices;
public static class FenceHeaderAccessible {
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr window, uint id, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IAccessible control);
    public static string[] Read(IntPtr window) {
        Guid iid = typeof(IAccessible).GUID;
        IAccessible control;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(window, unchecked((uint)-4), ref iid, out control));
        try {
            return new[] {control.get_accName(0), control.get_accRole(0).ToString(), control.get_accDefaultAction(0)};
        } finally { Marshal.ReleaseComObject(control); }
    }
}
CSHARP_END
$rows = foreach ($id in $env:DeskKitHeaderActions.Split(',')) {
    $value = [FenceHeaderAccessible]::Read([IntPtr][Int64]$id)
    @{ name = $value[0]; role = $value[1]; action = $value[2] }
}
ConvertTo-Json -InputObject @($rows) -Compress
""".replace("CSHARP_END", "'" + "@")
    probe = dict(os.environ, DeskKitHeaderActions=",".join(map(str, windows)))
    result = subprocess.run(["powershell.exe", "-NoProfile", "-Command", command],
                            env=probe, capture_output=True, encoding="utf-8", timeout=10)
    assert result.returncode == 0, result.stderr
    rows = json.loads(result.stdout)
    assert all(row["role"] == "43" and row["action"] for row in rows), rows  # ROLE_SYSTEM_PUSHBUTTON
    return [row["name"] for row in rows]


def icon_brightness(frame, fence, button):
    width, _, data = frame
    area, origin = bounds(button), bounds(fence)
    x = (area.left + area.right) // 2 - origin.left
    y = (area.top + area.bottom) // 2 - origin.top
    delta = round(6 * get_dpi(fence) / 96)
    return max(data[(row * width + col) * 4 + 2]
               for row in range(y - delta, y + delta + 1) for col in range(x - delta, x + delta + 1))


def exercise(exe, home, mounted, width):
    folder = home / "files"
    folder.mkdir()
    (folder / "isolated.txt").write_text("Fence header fixture", encoding="utf-8")
    profile = home / "data" if mounted else home
    profile.mkdir(exist_ok=True)
    layout = profile / "layout.json"
    layout.write_text(json.dumps({"version": 2, "theme": {"mode": "dark", "global_opacity": 1}, "displays": [{
        "device_id": "fixture", "resolution": {"width": 1920, "height": 1080}, "fences": [{
            "id": "header", "title": CAPTION, "rect": {"x": 570, "y": 118, "width": width, "height": 410},
            "tabs": [{"tab_id": "folder", "target_path": str(folder), "is_mapped_folder": True}]}]}]}), encoding="utf-8")
    if mounted:
        for source in (exe, exe.with_name("DeskKit.Guard.exe"), *exe.parent.glob("*.dll")):
            shutil.copyfile(source, home / source.name)
        (home / "portable.flag").touch()
    launch = [home / exe.name] if mounted else [exe, "--preview-fences", profile]

    def current_fence(process, old=None):
        fence = owned(process, "DeskKit.DesktopFence", "↗ " + CAPTION, descendants=mounted)
        if fence != old and visible(fence) and visible(child(fence, SETTINGS)):
            return fence
        return None

    def height_of(fence):
        rect = bounds(fence)
        return rect.bottom - rect.top

    def is_collapsed():
        model = json.loads(layout.read_text(encoding="utf-8"))
        return model["displays"][0]["fences"][0].get("is_collapsed", False)

    def exit_host(process):
        tray = owned(process, "DeskKit.Tray")
        assert post(tray, 0x111, 2, 0) and process.wait(timeout=8) == 0

    if os.environ.get("USERNAME") == "WDAGUtilityAccount":
        # The guest cursor can start inside this fixture. Establish a real non-hover state.
        assert c.windll.user32.SetCursorPos(5, 5)
    process = subprocess.Popen(launch)
    try:
        fence = wait(lambda: current_fence(process), "fence/actions did not render")
        collapse, settings = child(fence, COLLAPSE), child(fence, SETTINGS)
        buttons = (collapse, child(fence, SEARCH), child(fence, LOCK), child(fence, VIEW), settings)
        assert accessible_buttons(collapse, child(fence, SEARCH), child(fence, LOCK), child(fence, VIEW), settings) == [
            "收起格子", "格内搜索", "锁定格子", "切换到列表视图", "格子设置"]
        scale = get_dpi(fence) / 96
        height = height_of(fence)
        origin = bounds(fence)
        assert abs(origin.right - origin.left - round(width * scale)) <= 1
        assert origin.right - bounds(settings).right == round(10 * scale)
        title_width = bounds(collapse).left - origin.left - round(10 * scale)
        assert title_width >= round(32 * scale) - 1, title_width
        for left, right in zip(buttons, buttons[1:]):
            assert bounds(left).right == bounds(right).left, "header button bounds overlap or have a gap"
        for button in buttons:
            area = bounds(button)
            assert round(12 * scale) - 1 <= area.right - area.left <= round(24 * scale) + 1
            assert area.top - origin.top == round(4 * scale)

        def brightness():
            frame = pixels(fence)
            return [icon_brightness(frame, fence, button) for button in buttons]

        # The subclass receives native hover messages. PrintWindow reads the composed fence pixels.
        wait(lambda: max(brightness()) < 80, "title icons did not start hidden")
        frame_width, _, frame_data = pixels(fence)
        # A visible title has bright pixels inside the space before the first button.
        assert max(frame_data[(row * frame_width + col) * 4 + 2]
                   for row in range(round(5 * scale), round(27 * scale))
                   for col in range(round(10 * scale), bounds(collapse).left - origin.left)) > 150
        assert post(settings, 0x200, 0, 5 | (5 << 16))
        wait(lambda: min(brightness()) > 150, "title icons did not fade into view")
        assert post(settings, 0x2A3, 0, 0)
        wait(lambda: max(brightness()) < 80, "title icons did not fade out")

        if mounted:
            assert post(settings, 0xF5, 0, 0)
        else:
            foreground(fence)
            assert post(fence, 0x100, 9, 0)
            wait(lambda: focus_of(fence) == collapse, "Tab did not reach Collapse")
            wait(lambda: min(brightness()) > 150, "keyboard focus did not reveal all title tools")
            # Moving focus back to the fence restores the static header, then Tab can reenter.
            assert post(collapse, 0x100, 9, 0)
            wait(lambda: focus_of(fence) == buttons[1], "Tab did not reach Search")
            for button in buttons[1:]:
                wait(lambda: focus_of(fence) == button, "Tab did not reach the next tool")
                assert post(button, 0x100, 9, 0)
            wait(lambda: focus_of(fence) == fence, "Tab did not return to the fence")
            wait(lambda: max(brightness()) < 80, "title tools remained visible after losing focus")
            assert post(fence, 0x100, 9, 0)
            wait(lambda: focus_of(fence) == collapse, "Tab did not reenter the header")
            handle = collapse
            for button in (child(fence, SEARCH), child(fence, LOCK), child(fence, VIEW), settings):
                assert post(handle, 0x100, 9, 0)
                wait(lambda: focus_of(fence) == button, "Tab did not reach the next named title action")
                handle = button
            assert post(settings, 0x100, 13, 0)
        popup = owned(process, "#32768")
        labels = wait(lambda: menu_labels(popup), "Settings did not use the native title menu")
        assert {"重命名格子…", "视图", "折叠与贴边", "锁定位置与大小"} <= set(labels), labels
        assert post(fence, 0x1F, 0, 0)  # WM_CANCELMODE dismisses the owning popup.
        wait(lambda: not visible(popup), "native title menu remained open")

        assert post(collapse, 0xF5, 0, 0)  # BM_CLICK exercises native button notification.
        fence = wait(lambda: current_fence(process, fence), "Collapse did not replace the rendered fence")
        assert is_collapsed() and height_of(fence) == round(32 * scale)
        exit_host(process)
        process = subprocess.Popen(launch)
        fence = wait(lambda: current_fence(process), "collapsed fence did not restore on restart")
        expand = child(fence, COLLAPSE)
        assert accessible_buttons(expand) == ["展开格子"]
        if mounted:
            assert post(expand, 0xF5, 0, 0)
        else:
            assert post(fence, 0x100, 9, 0)
            wait(lambda: focus_of(fence) == expand, "Tab did not reach Expand")
            assert post(expand, 0x100, 13, 0)
        fence = wait(lambda: current_fence(process, fence), "Expand did not replace the rendered fence")
        assert not is_collapsed() and height_of(fence) == height
        if not mounted:
            wait(lambda: focus_of(fence) == child(fence, COLLAPSE), "keyboard focus was lost after expansion")
        exit_host(process)
    finally:
        if process.poll() is None:
            try:
                exit_host(process)
            finally:
                if process.poll() is None:
                    process.terminate()
                    process.wait(timeout=5)
    print(f"mounted={mounted} DPI={round(scale * 96)} width={width} title_width_px={title_width} header_glyph_fade=True MSAA_named_pushbuttons=True "
          f"native_settings_menu=True collapse_restart_expand=True keyboard_focus_verified={not mounted}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, default=root / "DeskKit.App" / publish / "DeskKit.exe")
    parser.add_argument("--mounted", action="store_true", help="Use the real desktop host with an isolated mapped fence")
    parser.add_argument("--width", type=int, default=320, choices=(140, 320))
    args = parser.parse_args()
    previous_dpi = set_dpi(w.HANDLE(-4))
    assert previous_dpi
    try:
        temp = tempfile.TemporaryDirectory(prefix="DeskKit-header-smoke-")
        try:
            exercise(args.app, Path(temp.name), args.mounted, args.width)
        finally:
            for attempt in range(30):
                try:
                    temp.cleanup()
                    break
                except PermissionError:
                    if attempt == 29:
                        raise
                    time.sleep(.1)
    finally:
        set_dpi(previous_dpi)


if __name__ == "__main__":
    main()
