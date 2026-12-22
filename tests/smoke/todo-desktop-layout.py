"""Check the normal desktop Todo window with an isolated portable profile."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

from calendar_window import api, child, owned, send, text
from portable_fixture import prepare_empty_layout

get_rect = api("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
get_client = api("GetClientRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
client_to_screen = api("ClientToScreen", w.BOOL, w.HWND, c.POINTER(w.POINT))
get_style = api("GetWindowLongPtrW", c.c_ssize_t, w.HWND, c.c_int)
get_dpi = api("GetDpiForWindow", w.UINT, w.HWND)
set_position = api("SetWindowPos", w.BOOL, w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT)
visible = api("IsWindowVisible", w.BOOL, w.HWND)
post = api("PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)


def bounds(hwnd, origin):
    rect = w.RECT()
    assert get_rect(hwnd, c.byref(rect))
    return (rect.left - origin.x, rect.top - origin.y, rect.right - origin.x, rect.bottom - origin.y)


def check_layout(panel, folded):
    origin = w.POINT()
    client = w.RECT()
    assert client_to_screen(panel, c.byref(origin)) and get_client(panel, c.byref(client))
    scale = get_dpi(panel) / 96
    margin = round(12 * scale)
    gap = round(8 * scale)
    ids = [105, 106, 107, 101, 102, 103, 109, 108, 104] + ([110] if folded else [])
    rectangles = {i: bounds(child(panel, i), origin) for i in ids}
    for i, (left, top, right, bottom) in rectangles.items():
        assert margin - 1 <= left < right <= client.right - margin + 1, (i, rectangles)
        assert top < bottom <= client.bottom - margin + 1, (i, rectangles)
    for i, first in rectangles.items():
        for j, second in rectangles.items():
            if i != j:
                assert (first[2] <= second[0] or second[2] <= first[0] or
                        first[3] <= second[1] or second[3] <= first[1]), (i, j, rectangles)
    for i in (105, 106, 101, 102, 103, 104):
        assert rectangles[i][0] == margin, (i, rectangles)
    combo, create = rectangles[106], rectangles[107]
    if combo[1] == create[1]:
        assert combo[3] == create[3] and create[0] - combo[2] == gap, rectangles
    else:
        assert combo[3] + gap <= create[1], rectangles
    label, edit, move = (rectangles[i] for i in (103, 109, 108))
    assert edit[1] == move[1] and edit[3] == move[3], rectangles
    if label[2] <= edit[0] and label[3] > edit[1]:
        assert abs((label[1] + label[3]) - (edit[1] + edit[3])) <= 1, rectangles
    else:
        assert label[3] <= edit[1], rectangles
    assert edit[3] <= rectangles[104][1]
    print(json.dumps(dict(dpi=get_dpi(panel), width=client.right, folded=folded, controls=rectangles)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package", type=Path, required=True)
    args = parser.parse_args()
    assert api("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)(-4)
    with tempfile.TemporaryDirectory(prefix="DeskKit-todo-layout-") as temporary:
        home = Path(temporary)
        prepare_empty_layout(home)
        (home / "portable.flag").touch()
        for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
            shutil.copy2(args.package / name, home / name)
        (home / "data" / "settings.json").write_text(json.dumps({"widgets": {"todo_auto_collapse": True}}), encoding="utf8")
        proc = subprocess.Popen([home / "DeskKit.exe"], cwd=home)
        try:
            tray = owned(proc, "DeskKit.Tray")
            send(tray, 0x111, 7, 0)
            panel = owned(proc, "#32770", "待办", descendants=True)
            listing, field, combo = (child(panel, i) for i in (104, 102, 106))
            fold = child(panel, 110)
            assert not get_style(listing, -20) & 0x200 and not get_style(listing, -16) & 0x800000
            assert not visible(fold) and send(listing, 0x18B, 0, 0) == 0
            assert import_module("calendar-redraw-accessibility").msaa_names([combo, field, listing]) == ["筛选待办", "新建待办", "待办清单"]
            check_layout(panel, False)

            assert post(panel, 0x111, 107, child(panel, 107))
            prompt = owned(proc, "#32770", "新建清单", descendants=True)
            name = c.create_unicode_buffer("清单名称需要完整保存即使窄空间只显示部分" * 2)
            send(child(prompt, 102), 0xC, 0, c.addressof(name))
            send(prompt, 0x111, 1, 0)
            title = c.create_unicode_buffer("长待办正文需要自动截断但保存完整内容" * 10)
            send(field, 0xC, 0, c.addressof(title))
            send(field, 0x102, 13, 0)
            assert send(listing, 0x18B, 0, 0) == 1
            check_layout(panel, False)
            assert send(listing, 0x186, 0, 0) == 0  # Select the row before pressing Space.
            send(listing, 0x100, 32, 0)
            assert visible(fold) and send(listing, 0x18B, 0, 0) == 0
            assert text(fold) == "展开已完成（1）"
            send(panel, 0x111, 110, fold)  # BN_CLICKED without relying on foreground activation
            assert send(listing, 0x18B, 0, 0) == 1
            check_layout(panel, True)
            rect = w.RECT()
            assert get_rect(panel, c.byref(rect))
            for width in (260, 180):
                assert set_position(panel, None, 0, 0, round(width * get_dpi(panel) / 96), rect.bottom - rect.top, 0x16)
                check_layout(panel, True)
            send(panel, 0x10, 0, 0)
            send(tray, 0x111, 2, 0)
            assert proc.wait(5) == 0
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
    print("PASS desktop Todo layout, native accessible labels, long list and task, and completed group")


if __name__ == "__main__":
    main()
