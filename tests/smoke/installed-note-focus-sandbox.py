"""Check whether a physical click can focus, edit and persist an installed desktop note."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from contextlib import closing
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import time

from calendar_window import api, child, get_class_name, owned, owner, send

installed = import_module("installed-desktop-performance")
input_probe = import_module("note-explorer-drop-sandbox")
foreground = api("GetForegroundWindow", w.HWND)
parent = api("GetParent", w.HWND, w.HWND)
window_long = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)


class GuiThreadInfo(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD), ("active", w.HWND), ("focus", w.HWND),
                ("capture", w.HWND), ("menu", w.HWND), ("move", w.HWND), ("caret", w.HWND), ("bounds", w.RECT)]


gui_thread = api("GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(GuiThreadInfo))


def describe(hwnd):
    if not hwnd:
        return None
    role = c.create_unicode_buffer(80)
    get_class_name(hwnd, role, len(role))
    process = w.DWORD()
    thread = owner(hwnd, c.byref(process))
    return dict(hwnd=hwnd, pid=process.value, thread=thread, role=role.value)


def gui_state(thread):
    state = GuiThreadInfo(size=c.sizeof(GuiThreadInfo))
    assert gui_thread(thread, c.byref(state)), c.get_last_error()
    return dict(active=describe(state.active), focus=describe(state.focus), caret=describe(state.caret),
                capture=describe(state.capture), flags=state.flags)


def snapshot(editor):
    role = describe(editor)
    return dict(foreground=describe(foreground()), foreground_gui=gui_state(0), editor_gui=gui_state(role["thread"]))


def contents(editor):
    value = c.create_unicode_buffer(320)
    send(editor, 13, len(value), c.addressof(value))
    return value.value


def check_click(note, marker):
    editor = child(note, 302)
    assert editor and input_probe.visible(editor)
    point = input_probe.middle(editor)
    input_probe.move(*point)
    hit = input_probe.at(w.POINT(*point))
    assert hit == editor, (describe(editor), describe(hit))
    before, original = snapshot(editor), contents(editor)
    input_probe.inject(input_probe.button(2))
    time.sleep(.08)
    input_probe.inject(input_probe.button(4))
    until = time.monotonic() + 3
    focus = None
    while time.monotonic() < until:
        focus = snapshot(editor)
        if any(state["focus"] and state["focus"]["hwnd"] == editor
               for state in (focus["foreground_gui"], focus["editor_gui"])):
            break
        time.sleep(.04)

    keyboard_sent = any(state["focus"] and state["focus"]["hwnd"] == editor
                        for state in (focus["foreground_gui"], focus["editor_gui"]))
    if keyboard_sent:
        input_probe.inject(input_probe.key(0x23, 1), input_probe.key(0x23, 3),
                           input_probe.key(ord(marker.upper())), input_probe.key(ord(marker.upper()), 2))
        time.sleep(.25)
    updated = contents(editor)
    return dict(note=describe(note), parent=describe(parent(note)), editor=describe(editor), point=point,
                hit=describe(hit), topmost=bool(window_long(note, -20) & 8), before=before, after=focus,
                keyboard_sent=keyboard_sent, text_before=original, text_after=updated,
                marker_received=updated == original + marker)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Use the isolated Windows Sandbox account")
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "DeskKit" / "DeskKit.exe"
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    workspace = Path.home() / "DeskKitPerfFixture"
    desktop = workspace / "RedirectedDesktop"
    assert desktop.is_dir() and not data.exists() and app.is_file() and not app.with_name("portable.flag").exists()
    original = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    installed.icon_list_ready(original)
    installed.seed(app.with_name("deskkit-cli.exe"), data, desktop)
    dpi = input_probe.api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)
    prior = dpi(-4)
    assert prior
    process = subprocess.Popen([app], cwd=app.parent)
    result = {"case": "installed_no_arguments_restored_note"}
    try:
        tray = owned(process, "DeskKit.Tray")
        note = owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
        installed.icon_list_ready(hidden)
        assert input_probe.embedded_in_explorer(note)
        result["embedded"] = check_click(note, "q")
        send(note, 0x112, 0x1140, 0)
        assert not parent(note) and window_long(note, -20) & 8
        result["topmost"] = check_click(note, "z")
        send(tray, 0x111, 2, 0)
        assert process.wait(timeout=6) == 0
        installed.icon_list_ready(original)
        with closing(sqlite3.connect(data / "deskkit.db")) as db:
            content, = db.execute("SELECT content_markdown FROM notes WHERE title=?", ("测量启动便签",)).fetchone()
        result.update(exit=process.returncode, persisted_text=content, restored_icons=installed.icon_state())
    finally:
        if process.poll() is None:
            process.kill()
            process.wait()
        dpi(prior)
        args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
