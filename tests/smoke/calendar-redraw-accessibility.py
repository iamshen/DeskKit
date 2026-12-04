"""Check that month navigation preserves date HWNDs, focus, and real MSAA names."""

import argparse
import ctypes as c
from ctypes import wintypes as w
import json
import os
from pathlib import Path
import subprocess
import tempfile

from calendar_window import api, child, owned, owner, send, text


class GuiThread(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD)] + [
        (field, w.HWND) for field in ("active", "focus", "capture", "menu", "move", "caret")
    ] + [("rect", w.RECT)]


gui = api("GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(GuiThread))
dpi_context = api("GetWindowDpiAwarenessContext", w.HANDLE, w.HWND)
is_context = api("AreDpiAwarenessContextsEqual", w.BOOL, w.HANDLE, w.HANDLE)


def msaa_names(handles):
    command = r"""
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Add-Type -ReferencedAssemblies Accessibility @'
using System;
using Accessibility;
using System.Runtime.InteropServices;
public static class DateAccessibility {
    [DllImport("oleacc.dll")]
    static extern int AccessibleObjectFromWindow(IntPtr window, uint objectId, ref Guid id, [MarshalAs(UnmanagedType.Interface)] out IAccessible value);
    public static string Name(long window) {
        Guid id = typeof(IAccessible).GUID;
        IAccessible value;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(new IntPtr(window), unchecked((uint)-4), ref id, out value));
        try { return value.get_accName(0); }
        finally { Marshal.ReleaseComObject(value); }
    }
}
'@
@($env:DeskKitCalendarCellHandles.Split(',') | ForEach-Object { [DateAccessibility]::Name([long]$_) }) | ConvertTo-Json -Compress
"""
    env = dict(os.environ, DeskKitCalendarCellHandles=",".join(map(str, handles)))
    return json.loads(subprocess.check_output(["powershell.exe", "-NoProfile", "-Command", command],
                                              encoding="utf-8", env=env, timeout=20))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-keyboard-accessibility-") as data:
        proc = subprocess.Popen([args.app, "--preview-calendar", data])
        try:
            tray = owned(proc, "DeskKit.Tray")
            send(tray, 0x111, 10, 0)
            panel = owned(proc, "#32770", "桌面月历")
            handles = [child(panel, index) for index in range(100, 142)]
            original = [text(button) for button in handles]
            index, = [i for i, label in enumerate(original) if "今天 已选择" in label]
            adjacent = index + (1 if int(original[index][8:10]) < 25 else -1)
            direction = 0x27 if adjacent > index else 0x25
            assert is_context(dpi_context(handles[index]), -4)
            send(handles[index], 0x100, direction, 0)
            info = GuiThread(size=c.sizeof(GuiThread))
            assert gui(owner(panel, None), c.byref(info)) and info.focus == handles[adjacent]
            assert handles == [child(panel, index) for index in range(100, 142)]
            current = [text(button) for button in handles]
            assert [i for i, label in enumerate(current) if original[i] != label] == sorted((index, adjacent))
            assert "已选择" not in current[index] and "已选择" in current[adjacent]
            assert msaa_names([handles[index], handles[adjacent]]) == [current[index], current[adjacent]]
            send(panel, 0x10, 0, 0)
            send(tray, 0x111, 2, 0)
            assert proc.wait(5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
    print("PASS 42 retained native buttons, actual keyboard focus, MSAA names and PMv2 context")


if __name__ == "__main__":
    main()
