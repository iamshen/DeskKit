"""Verify fixed-shell menu operations on a production four-window install."""

import ctypes as c
from ctypes import wintypes as w


class MenuBar(c.Structure):
    _fields_ = [("size", w.DWORD), ("bounds", w.RECT), ("menu", w.HMENU),
                ("focus_window", w.HWND), ("flags", w.DWORD)]


def exercise(probe, process, fence, note, dpi):
    get_menu = probe.api("GetMenuBarInfo", w.BOOL, w.HWND, c.c_int, c.c_int, c.POINTER(MenuBar))
    item_count = probe.api("GetMenuItemCount", c.c_int, w.HMENU)
    label = probe.api("GetMenuStringW", c.c_int, w.HMENU, w.UINT, w.LPWSTR, c.c_int, w.UINT)
    get_property = probe.api("GetPropW", w.HANDLE, w.HWND, w.LPCWSTR)
    left, top, _, _ = probe.bounds(fence)
    x = left + round(28 * dpi / 96)
    y = top + round(54 * dpi / 96)
    assert probe.post(fence, 0x007B, fence, (x & 0xffff) | ((y & 0xffff) << 16))
    try:
        def popup_menu():
            for popup in probe.process_windows(process.pid, "#32768"):
                menu = MenuBar(size=c.sizeof(MenuBar))
                if probe.visible(popup) and get_menu(popup, -4, 0, c.byref(menu)) and menu.menu:
                    return menu.menu
        menu = probe.wait_for(popup_menu, "The installed native file context menu did not open")
        labels = []
        for index in range(item_count(menu)):
            buffer = c.create_unicode_buffer(512)
            if label(menu, index, buffer, len(buffer), 0x0400):
                labels.append(buffer.value.replace("&", ""))
        assert any(text.startswith(("Properties", "\u5c5e\u6027", "\u5167\u5bb9")) for text in labels), labels
        assert any(text.startswith(("Send to", "\u53d1\u9001\u5230", "\u50b3\u9001\u5230")) for text in labels), labels
        ole_note = bool(get_property(note, "OleDropTargetInterface"))
        assert ole_note
        return dict(labels=labels, note_registered_as_ole_target=ole_note)
    finally:
        assert probe.post(fence, 0x001F, 0, 0) # WM_CANCELMODE
        probe.wait_for(lambda: not any(probe.visible(w) for w in probe.process_windows(process.pid, "#32768")),
                       "The installed native file popup did not close")
