"""Verify the five native settings pages, keyboard order, MSAA names, and window lifecycle."""
import ctypes as c
from ctypes import wintypes as w
import json
import os
from pathlib import Path
import subprocess
import tempfile
import time

from calendar_window import api, child, is_window, owned, owner, publish, root, send, text
from settings_window import APPEARANCE, GENERAL, RULES, SEARCH, WIDGETS, navigation, select_page


post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
next_tab = api("GetNextDlgTabItem", w.HWND, w.HWND, w.HWND, w.BOOL)
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
titles = ["常规设置", "外观与格子", "整理规则", "轻办公组件", "快捷键与搜索"]
first_tab = [104, 242, 119, 101, 106]


class GuiThreadInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD), ("active", w.HWND), ("focus", w.HWND),
                ("capture", w.HWND), ("menu_owner", w.HWND), ("move_window", w.HWND), ("caret", w.HWND), ("rect", w.RECT)]


gui = api("GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(GuiThreadInfo))


def wait(check, description):
    until = time.monotonic() + 5
    while time.monotonic() < until:
        if value := check():
            return value
        time.sleep(.025)
    raise AssertionError(description)


def focus_of(window):
    pid = w.DWORD()
    thread_id = owner(window, c.byref(pid))
    info = GuiThreadInfo(size=c.sizeof(GuiThreadInfo))
    return info.focus if gui(thread_id, c.byref(info)) else None


def msaa_names(window):
    command = r"""
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName Accessibility
Add-Type -ReferencedAssemblies Accessibility @'
using System;
using Accessibility;
using System.Runtime.InteropServices;
public static class DeskKitSettingsAccessibility {
  [DllImport("oleacc.dll")]
  private static extern int AccessibleObjectFromWindow(IntPtr window, uint obj,
    ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IAccessible accessible);
  public static string[] Names(IntPtr window) {
    Guid iid = typeof(IAccessible).GUID;
    IAccessible accessible;
    Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(window, unchecked((uint)-4), ref iid, out accessible));
    try {
      var names = new string[accessible.accChildCount + 1];
      for (int i = 0; i < names.Length; i++) names[i] = accessible.get_accName(i);
      return names;
    } finally { Marshal.ReleaseComObject(accessible); }
  }
}
'@
[DeskKitSettingsAccessibility]::Names([IntPtr][Int64]$env:DeskKitSettingsProbe) | ConvertTo-Json -Compress
"""
    probe = dict(os.environ, DeskKitSettingsProbe=str(window))
    with subprocess.Popen(["powershell.exe", "-NoProfile", "-Command", command], env=probe,
                          stdout=subprocess.PIPE, encoding="utf-8") as process:
        output, _ = process.communicate(timeout=10)
        assert process.returncode == 0
        return json.loads(output)


def set_text(control, value):
    buffer = c.create_unicode_buffer(value)
    assert send(control, 0x0c, 0, c.addressof(buffer))


def settings(process, tray):
    assert post(tray, 0x111, 12, 0)
    dialog = owned(process, "#32770", "设置中心")
    nav = navigation(dialog)
    wait(lambda: text(child(dialog, 114)) == titles[GENERAL], "Settings did not start at General")
    assert send(nav, 0x188, 0, 0) == GENERAL
    return dialog, nav


def close(dialog, command):
    assert post(child(dialog, command), 0xf5, 0, 0)
    wait(lambda: not is_window(dialog), "Settings did not destroy its dialog")


with tempfile.TemporaryDirectory(prefix="DeskKit-settings-pages-") as directory:
    data = Path(directory)
    scope = data / "测试索引范围"
    scope.mkdir()
    settings_path = data / "settings.json"
    original = {"calendar": {"future": 17, "show_holidays": False}, "search": {"index_roots": []}}
    settings_path.write_text(json.dumps(original), encoding="utf8")
    (data / "layout.json").write_text('{"version":2,"theme":{"mode":"dark","icon_size":48},"displays":[]}', encoding="utf8")
    (data / "rules.json").write_text('{"version":2,"auto_organize_new_files":false,"rules":[]}', encoding="utf8")
    process = subprocess.Popen([exe, "--preview-quick-search", data])
    try:
        tray = owned(process, "DeskKit.Tray")
        dialog, nav = settings(process, tray)
        assert all(not child(dialog, control) for control in first_tab[1:])
        before_save = settings_path.read_bytes()
        close(dialog, 1)
        assert settings_path.read_bytes() == before_save

        dialog, nav = settings(process, tray)
        assert msaa_names(nav) == ["设置类别", *titles]
        assert visible(child(dialog, 104)) and all(not child(dialog, control) for control in first_tab[1:])
        send(dialog, 0x28, nav, 1)  # WM_NEXTDLGCTL: explicitly set keyboard focus.
        wait(lambda: focus_of(dialog) == nav, "The category list did not receive focus")
        send(dialog, 0x28, 0, 0)  # Next tab stop in the native dialog.
        wait(lambda: focus_of(dialog) == child(dialog, 104), "Tab did not move to the visible setting")
        send(dialog, 0x28, nav, 1)

        for index in (APPEARANCE, RULES, WIDGETS, SEARCH):
            assert post(nav, 0x100, 0x28, 0)  # Down Arrow delivered to the native LISTBOX.
            wait(lambda: text(child(dialog, 114)) == titles[index] and visible(child(dialog, first_tab[index])),
                 f"Keyboard navigation failed for {titles[index]}")
            assert focus_of(dialog) == nav
            assert next_tab(dialog, nav, False) == child(dialog, first_tab[index])
            assert all(not child(dialog, control) for control in first_tab[index + 1:])
            if index == APPEARANCE:
                assert text(child(dialog, 116)) == "格子主题" and send(child(dialog, 242), 0x147, 0, 0) == 2 and text(child(dialog, 117)) == "全局图标大小" and send(child(dialog, 243), 0x147, 0, 0) == 2
            if index == RULES:
                assert visible(child(dialog, 119)) and send(child(dialog, 119), 0xf0, 0, 0) == 0
            if index == WIDGETS:
                assert msaa_names(child(dialog, 208))[0] == "默认便签配色"
                assert msaa_names(child(dialog, 210))[0] == "默认便签字号"
            assert not visible(child(dialog, 104))
        assert visible(child(dialog, 108)) and not visible(child(dialog, 101))
        set_text(child(dialog, 108), str(scope))
        select_page(dialog, WIDGETS)
        lunar = child(dialog, 101)
        assert visible(lunar) and not visible(child(dialog, 108))
        assert send(child(dialog, 102), 0xf0, 0, 0) == 0
        assert post(lunar, 0xf5, 0, 0)
        wait(lambda: send(lunar, 0xf0, 0, 0) == 0, "Calendar draft did not toggle")
        select_page(dialog, SEARCH)
        draft = c.create_unicode_buffer(1024)
        send(child(dialog, 108), 0x0d, len(draft), c.addressof(draft))
        assert draft.value == str(scope)
        close(dialog, 1)
        assert not is_window(nav) and not is_window(lunar)
        assert json.loads(settings_path.read_text(encoding="utf8")) == {
            "calendar": {"future": 17, "show_lunar": False, "show_holidays": False},
            "search": {"index_roots": [str(scope)]},
        }

        reopened, nav = settings(process, tray)
        assert all(not child(reopened, control) for control in first_tab[1:])
        select_page(reopened, WIDGETS)
        assert send(child(reopened, 101), 0xf0, 0, 0) == 0
        assert post(child(reopened, 101), 0xf5, 0, 0)
        close(reopened, 2)
        assert not is_window(nav) and json.loads(settings_path.read_text(encoding="utf8"))["calendar"]["show_lunar"] is False
        assert post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
    finally:
        if process.poll() is None:
            process.kill()
            process.wait(timeout=5)

print("PASS: lazy native pages, MSAA names, keyboard order, cross-page drafts, unopened settings, Save/Cancel and window destruction")
