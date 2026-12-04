"""Verify actual note system menu commands, selection, undo and SQLite-backed restart."""
import ctypes as c
from ctypes import wintypes as w
import subprocess
import tempfile

from calendar_window import api, child, owned, publish, root, send

def body(editor):
    text = c.create_unicode_buffer(256)
    send(editor, 0xd, len(text), c.addressof(text))
    return text.value

with tempfile.TemporaryDirectory() as folder:
    for first in (True, False):
        p = subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-notes", folder])
        try:
            tray = owned(p, "DeskKit.Tray")
            if first:
                send(tray, 0x111, 9, 0)
            note = owned(p, "DeskKit.Note")
            editor = child(note, 302)
            if first:
                menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)(note, False)
                state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
                for cmd in (0x3000, 0x3010, 0x3020):
                    assert state(menu, cmd, 0) == 0
                original = c.create_unicode_buffer("测试正文")
                send(editor, 0xc2, 1, c.addressof(original))
                for cmd, marker in ((0x3000, "**"), (0x3010, "_"), (0x3020, "~~")):
                    send(editor, 0xb1, 2, 4)
                    send(note, 0x112, cmd, 0)
                    assert body(editor) == "测试" + marker + "正文" + marker
                    assert send(editor, 0xc7, 0, 0)  # EM_UNDO
                    assert body(editor) == "测试正文"
                send(editor, 0xb1, 4, 4)
                send(note, 0x112, 0x3000, 0)
                insertion = c.create_unicode_buffer("重点")
                send(editor, 0xc2, 1, c.addressof(insertion))
                assert body(editor) == "测试正文**重点**"
                sample = c.create_unicode_buffer("  第一项\r\n第二项\r\n不参与")
                send(editor, 0xb1, 0, -1)
                send(editor, 0xc2, 1, c.addressof(sample))
                send(editor, 0xb1, 1, sample.value.index("不"))
                send(note, 0x112, 0x3030, 0)
                assert body(editor) == "  - 第一项\r\n- 第二项\r\n不参与"
                send(note, 0x112, 0x3040, 0)
                assert body(editor) == "  1. 第一项\r\n2. 第二项\r\n不参与"
                send(note, 0x112, 0x3050, 0)
                send(editor, 0xb1, 9, 9)
                send(note, 0x112, 0x3060, 0)
                assert body(editor).startswith("  - [x] 第一项")
                assert send(editor, 0xc7, 0, 0)
                assert body(editor).startswith("  - [ ] 第一项")
                send(editor, 0xb1, 9, 9)
                send(note, 0x112, 0x3060, 0)
            assert body(editor) == "  - [x] 第一项\r\n- [ ] 第二项\r\n不参与"
            send(tray, 0x111, 2, 0)
            assert p.wait(timeout=5) == 0
        finally:
            if p.poll() is None:
                p.kill()
                p.wait()
print("Native Markdown inline and list formatting, checklist toggle, undo and restart passed")
