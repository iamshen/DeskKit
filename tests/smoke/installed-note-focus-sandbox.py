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

from calendar_window import api, child, find, get_class_name, owned, owner, send

installed = import_module("installed-desktop-performance")
input_probe = import_module("note-explorer-drop-sandbox")
foreground = api("GetForegroundWindow", w.HWND)
parent = api("GetParent", w.HWND, w.HWND)
window_long = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)
keyboard_layouts = api("GetKeyboardLayoutList", c.c_int, c.c_int, c.POINTER(w.HANDLE))
keyboard_layout = api("GetKeyboardLayout", w.HANDLE, w.DWORD)
map_virtual_key = api("MapVirtualKeyW", w.UINT, w.UINT, w.UINT)
PRIMARY = "测量启动便签"
SECONDARY = "第二张编辑便签"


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
        input_probe.inject(input_probe.key(0x23, 1), input_probe.key(0x23, 3))
        if marker.isascii():
            input_probe.inject(input_probe.key(ord(marker.upper())), input_probe.key(ord(marker.upper()), 2))
        else:
            def unicode_key(flags):
                return input_probe.Input(1, input_probe.InputData(key=input_probe.Key(scan=ord(marker), flags=flags)))
            input_probe.inject(unicode_key(4), unicode_key(6))
        time.sleep(.25)
    updated = contents(editor)
    return dict(note=describe(note), parent=describe(parent(note)), editor=describe(editor), point=point,
                hit=describe(hit), topmost=bool(window_long(note, -20) & 8), before=before, after=focus,
                keyboard_sent=keyboard_sent, text_before=original, text_after=updated,
                marker_received=updated == original + marker)


def saved_notes(data):
    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        return dict(db.execute("SELECT title, content_markdown FROM notes"))


def set_up_second_note(cli, data):
    subprocess.run([cli, "--note", data, "add", SECONDARY, "另一张原生便签"], capture_output=True, check=True)
    with closing(sqlite3.connect(data / "deskkit.db")) as db, db:
        db.execute("UPDATE notes SET pos_x=64, pos_y=95 WHERE title=?", (PRIMARY,))
        db.execute("UPDATE notes SET pos_x=64, pos_y=445 WHERE title=?", (SECONDARY,))


def click_folder(window):
    left, top, _, _ = input_probe.frame(window)
    point = left + 120, top + 25
    assert input_probe.get_root(input_probe.at(w.POINT(*point)), 2) == window
    input_probe.move(*point)
    input_probe.inject(input_probe.button(2), input_probe.button(4))
    input_probe.wait(lambda: foreground() == window, "Explorer folder did not take foreground on click")
    return describe(window)


def place_folder(window, x, y):
    assert input_probe.set_pos(window, None, x, y, 630, 395, 0x40)
    click_folder(window)


def verify_extended(proc, first, workspace, result):
    second = owned(proc, "DeskKit.Note", SECONDARY, descendants=True)
    input_probe.wait(lambda: input_probe.visible(second) and input_probe.embedded_in_explorer(second),
                     "Second note did not finish attaching to Explorer")
    result["second_note"] = check_click(second, "中")
    assert result["second_note"]["marker_received"]
    assert contents(child(first, 302)) == result["embedded"]["text_after"]
    assert result["second_note"]["after"]["foreground_gui"]["focus"]["hwnd"] == child(second, 302)

    subprocess.Popen([Path(os.environ["WINDIR"]) / "explorer.exe", workspace])
    folder = input_probe.wait(lambda: find(None, None, "CabinetWClass", workspace.name),
                             "Temporary Explorer folder did not open")
    input_probe.show(folder, 9)
    left, top, _, _ = input_probe.frame(first)
    place_folder(folder, left + 680, top)
    outside = snapshot(child(first, 302))
    assert snapshot(child(second, 302))["foreground_gui"] == outside["foreground_gui"]
    assert outside["foreground"]["hwnd"] == folder
    assert outside["foreground_gui"]["focus"]["hwnd"] not in (child(first, 302), child(second, 302))
    result["external_focus"] = outside
    result["return_to_first"] = check_click(first, "文")
    assert result["return_to_first"]["marker_received"]
    return folder


def verify_win_d(folder, note):
    left, top, _, _ = input_probe.frame(note)
    point = input_probe.middle(child(note, 302))
    place_folder(folder, left - 12, top - 28)
    assert input_probe.get_root(input_probe.at(w.POINT(*point)), 2) == folder
    input_probe.show_desktop()
    input_probe.wait(lambda: input_probe.note_at(note, point), "First Win+D did not reveal the embedded note")
    input_probe.show_desktop()
    input_probe.wait(lambda: input_probe.get_root(input_probe.at(w.POINT(*point)), 2) == folder,
                     "Second Win+D did not restore Explorer")
    place_folder(folder, left + 680, top)
    return dict(point=point, embedded_note_revealed=True, explorer_restored=True)


def verify_pinyin(editor, result):
    def press(vk):
        scan = map_virtual_key(vk, 0)
        assert scan
        key = input_probe.Key
        data = input_probe.InputData
        input_probe.inject(input_probe.Input(1, data(key=key(scan=scan, flags=8))))
        time.sleep(.035)
        input_probe.inject(input_probe.Input(1, data(key=key(scan=scan, flags=10))))
        time.sleep(.08)

    info = describe(editor)
    assert gui_state(0)["focus"]["hwnd"] == editor
    original = contents(editor)
    layout = keyboard_layout(info["thread"])
    if layout & 0xffff != 0x0804:
        input_probe.inject(input_probe.key(0x5B), input_probe.key(0x20),
                           input_probe.key(0x20, 2), input_probe.key(0x5B, 2))
        layout = input_probe.wait(
            lambda: candidate if (candidate := keyboard_layout(info["thread"])) & 0xffff == 0x0804 else None,
            "Microsoft Pinyin layout did not become active")
        time.sleep(.65)
    point = input_probe.middle(editor)
    assert input_probe.at(w.POINT(*point)) == editor
    input_probe.move(*point)
    input_probe.inject(input_probe.button(2), input_probe.button(4))
    input_probe.wait(lambda: (focus := gui_state(0)["focus"]) and focus["hwnd"] == editor,
                     "The note lost focus after changing keyboard layout")
    press(0x23)
    imm32 = c.WinDLL("imm32")
    imm_is_ime = imm32.ImmIsIME
    imm_is_ime.argtypes, imm_is_ime.restype = (w.HANDLE,), w.BOOL
    describe_ime = imm32.ImmGetDescriptionW
    describe_ime.argtypes, describe_ime.restype = (w.HANDLE, w.LPWSTR, w.UINT), w.UINT
    ime_window = imm32.ImmGetDefaultIMEWnd
    ime_window.argtypes, ime_window.restype = (w.HWND,), w.HWND
    ime_name = c.create_unicode_buffer(256)
    describe_ime(layout, ime_name, len(ime_name))
    ime = ime_window(editor)
    trials = []
    result.update(layout=layout, imm=bool(imm_is_ime(layout)), name=ime_name.value,
                  ime_window=describe(ime), trials=trials)
    for toggle in (False, True):
        if toggle:
            press(0x10)  # Microsoft Pinyin toggles between Chinese and English with Shift.
        open_status = send(ime, 0x283, 5, 0) if ime else None  # WM_IME_CONTROL / IMC_GETOPENSTATUS.
        for letter in "NIHAO":
            press(ord(letter))
        pending = contents(editor)
        press(0x20)
        time.sleep(.35)
        committed = contents(editor)
        trial = dict(shift_toggled=toggle, open_status=open_status, before_space=pending, after_space=committed)
        trials.append(trial)
        if committed == original:
            press(0x31)
            time.sleep(.35)
            committed = contents(editor)
            trial["after_candidate_number"] = committed
        if committed == original + "你好":
            return "你好"
        if committed == original + "nihao ":
            for _ in "nihao ":
                press(0x08)
        elif committed == original + "1":
            press(0x08)
        elif committed == original:
            press(0x1b)
        assert contents(editor) == original
    return None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--standalone", action="store_true", help="Create the isolated desktop before any other probe")
    parser.add_argument("--require-interaction", action="store_true", help="Require focus across windows, layers and restart")
    parser.add_argument("--require-pinyin", action="store_true", help="Require English/Chinese Microsoft Pinyin mode switching")
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Use the isolated Windows Sandbox account")
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "DeskKit" / "DeskKit.exe"
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    workspace = Path.home() / "DeskKitPerfFixture"
    desktop = workspace / "RedirectedDesktop"
    if args.standalone:
        workspace.mkdir()
        installed.redirect_desktop(desktop)
        for index in range(12):
            (desktop / f"z{index:02d}.txt").write_text("DeskKit focus fixture", encoding="utf-8")
    assert desktop.is_dir() and not data.exists() and app.is_file() and not app.with_name("portable.flag").exists()
    original = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    installed.icon_list_ready(original)
    installed.seed(app.with_name("deskkit-cli.exe"), data, desktop)
    if args.require_interaction:
        set_up_second_note(app.with_name("deskkit-cli.exe"), data)
    dpi = input_probe.api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)
    prior = dpi(-4)
    assert prior
    process = subprocess.Popen([app], cwd=app.parent)
    result = {"case": "installed_no_arguments_restored_note"}
    try:
        tray = owned(process, "DeskKit.Tray")
        note = owned(process, "DeskKit.Note", PRIMARY, descendants=True)
        installed.icon_list_ready(hidden)
        input_probe.wait(lambda: input_probe.visible(note) and input_probe.embedded_in_explorer(note),
                         "The note did not finish attaching to Explorer")
        result["embedded"] = check_click(note, "q")
        if args.require_interaction:
            assert result["embedded"]["marker_received"], "Embedded editor did not receive physical input"
            folder = verify_extended(process, note, workspace, result)
        send(note, 0x112, 0x1140, 0)
        assert not parent(note) and window_long(note, -20) & 8
        result["topmost"] = check_click(note, "z")
        if args.require_interaction:
            assert result["topmost"]["marker_received"]
            send(note, 0x112, 0x1140, 0)
            input_probe.wait(lambda: input_probe.embedded_in_explorer(note), "Could not return to the desktop layer")
            assert not window_long(note, -20) & 8
            click_folder(folder)
            result["embedded_again"] = check_click(note, "m")
            assert result["embedded_again"]["marker_received"]
            result["win_d"] = verify_win_d(folder, note)
        send(tray, 0x111, 2, 0)
        assert process.wait(timeout=6) == 0
        installed.icon_list_ready(original)
        prior_text = saved_notes(data)
        content = prior_text[PRIMARY]
        result.update(exit=process.returncode, persisted_text=content, restored_icons=installed.icon_state())
        if args.require_interaction:
            assert prior_text[PRIMARY] == result["embedded_again"]["text_after"]
            assert prior_text[SECONDARY] == result["second_note"]["text_after"]
            process = subprocess.Popen([app], cwd=app.parent)
            tray = owned(process, "DeskKit.Tray")
            first = owned(process, "DeskKit.Note", PRIMARY, descendants=True)
            second = owned(process, "DeskKit.Note", SECONDARY, descendants=True)
            for window in (first, second):
                input_probe.wait(lambda: input_probe.visible(window) and input_probe.embedded_in_explorer(window),
                                 "A restarted note did not restore its desktop layer")
            counts = keyboard_layouts(0, None)
            layouts = (w.HANDLE * counts)()
            assert keyboard_layouts(counts, layouts) == counts
            result["keyboard_layout_languages"] = [layout & 0xffff for layout in layouts]
            assert contents(child(first, 302)) == prior_text[PRIMARY]
            assert contents(child(second, 302)) == prior_text[SECONDARY]
            result["after_restart"] = check_click(first, "再")
            assert result["after_restart"]["marker_received"]
            ime_text = ""
            if args.require_pinyin:
                result["pinyin"] = {}
                ime_text = verify_pinyin(child(first, 302), result["pinyin"])
                if ime_text is None:
                    send(first, 0x112, 0x1140, 0)
                    input_probe.wait(lambda: not parent(first) and window_long(first, -20) & 8,
                                     "Could not open the detached IME control case")
                    result["pinyin_detached_control"] = {}
                    verify_pinyin(child(first, 302), result["pinyin_detached_control"])
                    raise AssertionError("The guest Microsoft Pinyin keyboard did not commit 你好 in the embedded note")
            send(tray, 0x111, 2, 0)
            assert process.wait(timeout=6) == 0
            installed.icon_list_ready(original)
            final_text = saved_notes(data)
            assert final_text == {PRIMARY: prior_text[PRIMARY] + "再" + ime_text, SECONDARY: prior_text[SECONDARY]}
            result.update(persisted_after_restart=final_text, interaction="PASS")
    finally:
        if process.poll() is None:
            process.kill()
            process.wait()
        dpi(prior)
        args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
