"""Verify editor, real mouse reordering, and categorized fence refresh in a temporary profile."""
import ctypes as c
import json
import os
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path
import tempfile
import time

from calendar_window import api, child, owned, send

policy = import_module("rules-policy")
post = policy.post
LIST = 131


def set_text(hwnd, value):
    buffer = c.create_unicode_buffer(value)
    assert send(hwnd, 0x0c, 0, c.addressof(buffer))


def list_text(dialog):
    control = child(dialog, LIST)
    output = []
    for index in range(send(control, 0x18b, 0, 0)):
        count = send(control, 0x18a, index, 0)
        buffer = c.create_unicode_buffer(count + 1)
        assert send(control, 0x189, index, c.addressof(buffer)) == count
        output.append(buffer.value)
    return output


def select_rule(dialog, index):
    control = child(dialog, LIST)
    assert send(control, 0x186, index, 0) == index
    send(dialog, 0x111, (1 << 16) | LIST, control)


def open_editor(process, dialog, command, title):
    assert post(dialog, 0x111, command, 0)
    editor = owned(process, "#32770", title)
    policy.wait_for(lambda: child(editor, 2))
    bounds = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
    directory, ok, cancel = w.RECT(), w.RECT(), w.RECT()
    for control, rect in ((313, directory), (1, ok), (2, cancel)):
        assert bounds(child(editor, control), c.byref(rect))
    assert directory.bottom < ok.top == cancel.top and ok.right < cancel.left
    print(f"rule editor footer gap={ok.top - directory.bottom}px")
    return editor


def finish_editor(editor):
    closed = api("IsWindow", w.BOOL, w.HWND)
    assert post(editor, 0x111, 1, 0)
    policy.wait_for(lambda: not closed(editor))


def drag_second_to_first(dialog):
    position = api("GetCursorPos", w.BOOL, c.POINTER(w.POINT))
    move = api("SetCursorPos", w.BOOL, c.c_int, c.c_int)
    bounds = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
    at = api("WindowFromPoint", w.HWND, w.POINT)
    foreground = api("GetForegroundWindow", w.HWND)
    activate = api("SetForegroundWindow", w.BOOL, w.HWND)
    mouse = api("mouse_event", None, w.DWORD, w.DWORD, w.DWORD, w.DWORD, c.c_size_t)
    control = child(dialog, LIST)
    rect, saved = w.RECT(), w.POINT()
    assert bounds(control, c.byref(rect)), ("GetWindowRect", c.get_last_error(), control, dialog)
    assert position(c.byref(saved)), ("GetCursorPos", c.get_last_error())
    height = send(control, 0x1a1, 0, 0)  # LB_GETITEMHEIGHT
    x, first = rect.left + 20, rect.top + 2 + height // 2
    second = first + height
    activate(dialog)
    if foreground() != dialog and os.environ.get("USERNAME") == "WDAGUtilityAccount":
        # In a shared guest another test may own foreground activation. Click only the verified list.
        assert move(x, second) and at(w.POINT(x, second)) == control
        mouse(2, 0, 0, 0, 0)
        mouse(4, 0, 0, 0, 0)
        time.sleep(.55)
    policy.wait_for(lambda: foreground() == dialog)
    assert at(w.POINT(x, second)) == at(w.POINT(x, first)) == control
    down = False
    try:
        assert move(x, second)
        assert at(w.POINT(x, second)) == control and foreground() == dialog
        mouse(0x0002, 0, 0, 0, 0)  # MOUSEEVENTF_LEFTDOWN
        down = True
        time.sleep(.10)
        assert move(x, first)
        time.sleep(.22)
        mouse(0x0004, 0, 0, 0, 0)
        down = False
    finally:
        if down:
            mouse(0x0004, 0, 0, 0, 0)
        move(saved.x, saved.y)


def main():
    physical_mouse = os.environ.get("DESKKIT_RULE_SMOKE_KEYBOARD_ONLY") != "1"
    api("SetProcessDpiAwarenessContext", w.BOOL, w.HANDLE)(-4)
    with tempfile.TemporaryDirectory(prefix="DeskKit-rule-editor-") as temp:
        root = Path(temp)
        profile, desktop = root / "profile", root / "desktop"
        profile.mkdir()
        desktop.mkdir()
        path = profile / "rules.json"
        original = {"id": "first", "name": "原规则", "target_fence_id": "fence-docs-01", "priority": 10,
                    "conditions": {"match_type": "extension", "extensions": [".cmd"]}, "future": {"value": 42}}
        path.write_text(json.dumps({"version": 2, "rules": [original], "future": True}), encoding="utf-8")
        source = desktop / "sample.cmd"
        contents = b'@echo opened>"%~dp0..\\opened.marker"\r\n'
        source.write_bytes(contents)
        marker = root / "opened.marker"

        def exercise(process, tray):
            send(tray, 0x111, 6, 0)
            layout = (profile / "layout.json").read_bytes()
            docs = owned(process, "DeskKit.DesktopFence", "文档")
            images = owned(process, "DeskKit.DesktopFence", "图片")
            policy.activate(docs)
            policy.wait_for(marker.exists)
            marker.unlink()

            dialog = policy.open_settings(process, tray)
            assert list_text(dialog) == ["原规则 → 文档"]
            editor = open_editor(process, dialog, 132, "新建分类规则")
            set_text(child(editor, 301), "新的分类")
            send(child(editor, 303), 0x14e, 2, 0)  # 图片
            send(child(editor, 305), 0x14e, 1, 0)  # 满足全部条件
            send(editor, 0x111, (1 << 16) | 305, child(editor, 305))
            set_text(child(editor, 307), "cmd")
            set_text(child(editor, 309), "*amp*")
            set_text(child(editor, 311), "sample")
            send(child(editor, 313), 0x14e, 2, 0)  # 仅文件
            finish_editor(editor)
            assert list_text(dialog) == ["原规则 → 文档", "新的分类 → 图片"]
            assert json.loads(path.read_text(encoding="utf-8"))["rules"] == [original]

            if physical_mouse:
                drag_second_to_first(dialog)
            else:
                select_rule(dialog, 1)
                send(dialog, 0x111, 135, 0)
            policy.wait_for(lambda: list_text(dialog) == ["新的分类 → 图片", "原规则 → 文档"])
            policy.close(process, dialog, 1)
            persisted = json.loads(path.read_text(encoding="utf-8"))
            first, second = persisted["rules"]
            assert first["name"] == "新的分类" and first["target_fence_id"] == "fence-images-02" and first["priority"] == 1
            assert first["conditions"] == {"match_type": "all", "extensions": [".cmd"],
                                           "name_patterns": ["*amp*"], "keywords": ["sample"], "is_directory": False}
            assert second == {**original, "priority": 2} and persisted["future"] is True
            time.sleep(.3)
            policy.activate(docs)
            time.sleep(.25)
            assert not marker.exists()
            policy.activate(images)
            policy.wait_for(marker.exists)

            dialog = policy.open_settings(process, tray)
            select_rule(dialog, 0)
            send(dialog, 0x111, 136, 0)  # 下移
            assert list_text(dialog) == ["原规则 → 文档", "新的分类 → 图片"]
            send(dialog, 0x111, 135, 0)  # 上移
            assert list_text(dialog) == ["新的分类 → 图片", "原规则 → 文档"]
            editor = open_editor(process, dialog, 133, "编辑分类规则")
            set_text(child(editor, 301), "更新分类")
            finish_editor(editor)
            assert list_text(dialog)[0] == "更新分类 → 图片"
            select_rule(dialog, 1)
            send(dialog, 0x111, 134, 0)
            assert list_text(dialog) == ["更新分类 → 图片"]
            policy.close(process, dialog, 2)
            assert json.loads(path.read_text(encoding="utf-8")) == persisted

            dialog = policy.open_settings(process, tray)
            select_rule(dialog, 0)
            editor = open_editor(process, dialog, 133, "编辑分类规则")
            set_text(child(editor, 301), "更新分类")
            finish_editor(editor)
            select_rule(dialog, 1)
            send(dialog, 0x111, 134, 0)
            policy.close(process, dialog, 1)
            final = json.loads(path.read_text(encoding="utf-8"))
            assert final["rules"] == [{**first, "name": "更新分类"}]
            dialog = policy.open_settings(process, tray)
            assert list_text(dialog) == ["更新分类 → 图片"]
            policy.close(process, dialog, 2)
            assert (profile / "layout.json").read_bytes() == layout and source.read_bytes() == contents

        policy.run(profile, desktop, exercise)
    print(f"native_create_edit_delete=True mouse_drag={physical_mouse} keyboard_commands=True "
          "four_conditions=True live_reclassification=True cancel=True preserved=True")


if __name__ == "__main__":
    main()
