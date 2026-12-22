"""Verify native editor line height and the persisted font menu selection on separate notes."""
import ctypes as c
from ctypes import wintypes as w
import subprocess
import tempfile
import time
from calendar_window import api, child, find, owner, owned, publish, root, send

system_menu = api("GetSystemMenu", w.HMENU, w.HWND, w.BOOL)
state = api("GetMenuState", w.UINT, w.HMENU, w.UINT, w.UINT)
def all_notes(proc):
    found = []
    hwnd = None
    while hwnd := find(None, hwnd, "DeskKit.Note", None):
        pid = w.DWORD()
        owner(hwnd, c.byref(pid))
        if pid.value == proc.pid:
            found.append(hwnd)
    return found

def selected(note, size):
    flags = state(system_menu(note, False), 0x3200 + (size - 12) * 16, 0)
    return flags != 0xffffffff and bool(flags & 8)

def height(editor):
    first = send(editor, 0xd6, 0, 0)
    second = send(editor, 0xd6, 3, 0)
    return (second >> 16) - (first >> 16)

with tempfile.TemporaryDirectory() as folder:
    for restart in (False, True):
        p = subprocess.Popen([root / "DeskKit.App" / publish / "DeskKit.exe", "--preview-notes", folder])
        try:
            tray = owned(p, "DeskKit.Tray")
            if not restart:
                send(tray, 0x111, 9, 0)
                first = owned(p, "DeskKit.Note")
                send(tray, 0x111, 9, 0)
                other = next(n for n in all_notes(p) if n != first)
                editor = child(first, 302)
                payload = c.create_unicode_buffer("甲\r\n乙")
                send(editor, 0xc2, 1, c.addressof(payload))
                assert selected(first, 14) and selected(other, 14)
                heights = {}
                for size in range(12, 21):
                    send(first, 0x112, 0x3200 + (size - 12) * 16, 0)
                    assert selected(first, size) and selected(other, 14)
                    heights[size] = height(editor)
                assert 0 < heights[12] < heights[14] < heights[20], heights
                print("native line heights", heights)
            else:
                end = time.monotonic() + 5
                while time.monotonic() < end:
                    notes = all_notes(p)
                    if len(notes) == 2 and any(selected(n, 20) for n in notes) and any(selected(n, 14) for n in notes):
                        break
                    time.sleep(.03)
                else:
                    raise AssertionError("Missing restored 14 and 20 DIP notes")
            send(tray, 0x111, 2, 0)
            assert p.wait(timeout=5) == 0
        finally:
            if p.poll() is None:
                p.kill()
                p.wait()
print("Native size menu, 12-20 DIP, independent notes and restart passed")
