"""Compare genuine Microsoft Pinyin in the same topmost and ordinary native note window."""
import argparse
import base64
from contextlib import closing
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import time

from calendar_window import child, find, owned, send

probe = import_module("installed-note-focus-sandbox")
installed, native = probe.installed, probe.input_probe


def fields(data):
    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        return db.execute("SELECT is_topmost, content_markdown FROM notes WHERE title=?", (probe.PRIMARY,)).fetchone()


def click(note, editor, topmost):
    point = native.middle(editor)
    native.move(*point)
    assert native.at(native.w.POINT(*point)) == editor
    native.inject(native.button(2))
    time.sleep(.08)
    native.inject(native.button(4))
    native.wait(lambda: probe.foreground() == note and not probe.parent(note)
                and bool(probe.window_long(note, -20) & 8) == topmost
                and (focus := probe.gui_state(0)["focus"]) and focus["hwnd"] == editor,
                "The expected whole native window did not take foreground")
    assert child(note, 302) == editor


def set_guest_clipboard(powershell):
    script = base64.b64encode(powershell.encode("utf-16-le")).decode("ascii")
    subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-STA", "-EncodedCommand", script],
                   check=True, timeout=12, creationflags=subprocess.CREATE_NO_WINDOW)


def chord(letter):
    key = ord(letter)
    native.inject(native.key(0x11), native.key(key), native.key(key, 2), native.key(0x11, 2))
    time.sleep(.24)


def check_selection_and_paste(note, editor, data, result):
    original = probe.contents(editor)
    native.inject(native.key(0x23, 1), native.key(0x23, 3))
    native.inject(native.key(0x10), native.key(0x24, 1), native.key(0x24, 3), native.key(0x10, 2))
    time.sleep(.15)
    selection = send(editor, 0xB0, 0, 0)
    assert selection & 0xffff == 0 and selection >> 16 == len(original), (selection, original)
    set_guest_clipboard("$ErrorActionPreference='Stop'; Set-Clipboard -Value 'undo-fixture'")
    chord("V")
    assert probe.contents(editor) == "undo-fixture"
    chord("Z")
    assert probe.contents(editor) == original
    result["selection_undo"] = dict(selection=[0, selection >> 16], restored_text=original)

    set_guest_clipboard(r"""
    $ErrorActionPreference = 'Stop'
    Add-Type -AssemblyName System.Windows.Forms,System.Drawing
    $bitmap = New-Object Drawing.Bitmap 64,48
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
      $graphics.Clear([Drawing.Color]::FromArgb(17,183,92))
      [Windows.Forms.Clipboard]::SetImage($bitmap)
    } finally {
      $graphics.Dispose()
      $bitmap.Dispose()
    }
    """)
    chord("V")
    pixel = native.verify_picture(note)
    with closing(sqlite3.connect(data / "deskkit.db")) as db:
        images, = db.execute("SELECT image_paths FROM notes WHERE title=?", (probe.PRIMARY,)).fetchone()
    image, = json.loads(images)
    assert (data / image).is_file() and probe.contents(editor) == original
    result["pasted_image"] = dict(path=image, pixel=pixel)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--require-interaction", action="store_true")
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Use the isolated Windows Sandbox account")
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "DeskKit" / "DeskKit.exe"
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    assert app.is_file() and not data.exists() and not app.with_name("portable.flag").exists()
    workspace = Path.home() / "DeskKitImeWindow"
    workspace.mkdir()
    desktop = workspace / "RedirectedDesktop"
    installed.redirect_desktop(desktop)
    for index in range(12):
        (desktop / f"z{index:02d}.txt").write_text("DeskKit IME fixture", encoding="utf8")
    cli = app.with_name("deskkit-cli.exe")
    installed.seed(cli, data, desktop)
    if args.require_interaction:
        probe.set_up_second_note(cli, data)
    assert native.api("SetThreadDpiAwarenessContext", native.w.HANDLE, native.w.HANDLE)(-4)
    process = subprocess.Popen([app], cwd=app.parent)
    result = {}
    try:
        tray = owned(process, "DeskKit.Tray")
        note = owned(process, "DeskKit.Note", probe.PRIMARY, descendants=True)
        installed.icon_list_ready(dict(preference_hidden=True, list_visible=False))
        native.wait(lambda: native.visible(note) and native.embedded_in_explorer(note), "Desktop note not ready")
        editor = child(note, 302)
        before = fields(data)
        bounds = native.frame(note)
        body_bounds = native.frame(editor)
        assert before[0] == 0
        result["before"] = dict(saved_topmost=before[0], note=probe.describe(note), edit=probe.describe(editor), bounds=bounds)
        send(note, 0x112, 0x1140, 0)
        click(note, editor, topmost=True)
        result["topmost_control"] = dict(note=probe.describe(note), edit=probe.describe(editor),
                                         saved_topmost=fields(data)[0], pinyin=[])
        for _ in range(3):
            trial = {}
            result["topmost_control"]["pinyin"].append(trial)
            if probe.verify_pinyin(editor, trial) == "你好":
                break
        else:
            raise AssertionError("The positive control failed to commit genuine Microsoft Pinyin")
        topmost_text = probe.contents(editor)

        send(note, 0x112, 0x1140, 0)
        native.wait(lambda: native.embedded_in_explorer(note), "Did not restore the original embedded layer")
        assert fields(data)[0] == 0 and native.frame(note) == bounds
        click(note, editor, topmost=False)
        result["ordinary_top_level"] = dict(note=probe.describe(note), edit=probe.describe(editor),
                                            foreground=probe.describe(probe.foreground()), saved_topmost=fields(data)[0],
                                            native_topmost=bool(probe.window_long(note, -20) & 8),
                                            bounds=native.frame(note), body_bounds=native.frame(editor), pinyin={})
        assert fields(data)[0] == 0
        assert native.frame(note) == bounds and native.frame(editor) == body_bounds
        assert probe.verify_pinyin(editor, result["ordinary_top_level"]["pinyin"]) == "你好"
        assert probe.contents(editor) == topmost_text + "你好"
        if args.require_interaction:
            check_selection_and_paste(note, editor, data, result)
            native.inject(native.key(9), native.key(9, 2))
            native.wait(lambda: (focus := probe.gui_state(0)["focus"]) and focus["hwnd"] == child(note, 303),
                        "Tab did not move to the photo button in the same note")
            result["tab"] = dict(next_control=303)
            click(note, editor, topmost=False)
            # Win+D while editing must leave the actual note in the desktop tree at its original coordinates.
            native.show_desktop()
            try:
                native.wait(lambda: native.visible(note) and native.embedded_in_explorer(note),
                            "Win+D did not return the active note to the desktop layer")
            except AssertionError:
                result["win_d_failure"] = dict(visible=bool(native.visible(note)), bounds=native.frame(note),
                                                parent=probe.describe(probe.parent(note)),
                                                foreground=probe.describe(probe.foreground()))
                raise
            assert native.frame(note) == bounds and fields(data)[0] == 0, native.frame(note)
            assert native.note_at(note, native.middle(editor))
            native.show_desktop()
            native.wait(lambda: native.visible(note) and native.embedded_in_explorer(note),
                        "Second Win+D did not keep the note in the desktop layer")
            result["win_d"] = dict(saved_topmost=fields(data)[0], bounds=native.frame(note),
                                   editor=probe.describe(editor))
            click(note, editor, topmost=False)

        subprocess.Popen([Path(os.environ["WINDIR"]) / "explorer.exe", workspace])
        folder = native.wait(lambda: find(None, None, "CabinetWClass", workspace.name), "Explorer folder not ready")
        focus_probe_left, focus_probe_top, _, _ = bounds
        probe.place_folder(folder, focus_probe_left + 680, focus_probe_top)
        native.wait(lambda: native.embedded_in_explorer(note), "External focus did not restore the embedded note")
        assert child(note, 302) == editor and native.frame(note) == bounds
        if not args.require_interaction:
            assert native.frame(editor) == body_bounds
        assert fields(data) == (0, topmost_text + "你好")
        result["blur"] = dict(external=probe.describe(probe.foreground()), parent=probe.describe(probe.parent(note)),
                              persisted=fields(data), bounds=native.frame(note))
        if args.require_interaction:
            second = owned(process, "DeskKit.Note", probe.SECONDARY, descendants=True)
            second_editor = child(second, 302)
            assert second_editor and native.embedded_in_explorer(second)
            second_bounds = native.frame(second)
            click(second, second_editor, topmost=False)
            assert native.embedded_in_explorer(note)
            second_pinyin = {}
            assert probe.verify_pinyin(second_editor, second_pinyin) == "你好"
            assert probe.contents(second_editor) == "另一张原生便签你好"
            probe.click_folder(folder)
            native.wait(lambda: native.embedded_in_explorer(second), "Second note did not restore its parent")
            assert native.frame(second) == second_bounds
            with closing(sqlite3.connect(data / "deskkit.db")) as db:
                preferences = dict(db.execute("SELECT title, is_topmost FROM notes"))
            assert preferences == {probe.PRIMARY: 0, probe.SECONDARY: 0} and fields(data)[1] == topmost_text + "你好"
            result["second_note"] = dict(editor=probe.describe(second_editor), pinyin=second_pinyin, preferences=preferences)
        send(tray, 0x111, 2, 0)
        assert process.wait(timeout=6) == 0
        installed.icon_list_ready(dict(preference_hidden=False, list_visible=True))
        if args.require_interaction:
            process = subprocess.Popen([app], cwd=app.parent)
            tray = owned(process, "DeskKit.Tray")
            first_after = owned(process, "DeskKit.Note", probe.PRIMARY, descendants=True)
            second_after = owned(process, "DeskKit.Note", probe.SECONDARY, descendants=True)
            for window in (first_after, second_after):
                native.wait(lambda: native.visible(window) and native.embedded_in_explorer(window),
                            "A restarted note did not restore its original layer")
            assert native.frame(first_after) == bounds and native.frame(second_after) == second_bounds
            assert probe.contents(child(first_after, 302)) == topmost_text + "你好"
            assert probe.contents(child(second_after, 302)) == "另一张原生便签你好"
            result["restart"] = dict(primary=native.frame(first_after), second=native.frame(second_after),
                                     displayed_picture=native.verify_picture(first_after))
            send(tray, 0x111, 2, 0)
            assert process.wait(timeout=6) == 0
            installed.icon_list_ready(dict(preference_hidden=False, list_visible=True))
        result["exit"] = dict(status=0, result="PASS")
    finally:
        if process.poll() is None:
            process.kill()
            process.wait()
        args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
