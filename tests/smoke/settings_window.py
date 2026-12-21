"""Shared access to the native settings navigation used by the settings smoke checks."""
import time

from calendar_window import child, send


GENERAL, APPEARANCE, RULES, WIDGETS, SEARCH, ABOUT = range(6)
NAVIGATION = 112


def navigation(dialog):
    until = time.monotonic() + 3
    while time.monotonic() < until:
        control = child(dialog, NAVIGATION)
        if control and send(control, 0x18b, 0, 0) in (4, 5):
            return control
        time.sleep(.01)
    raise AssertionError("Settings navigation was not initialized")


def select_page(dialog, page):
    nav = navigation(dialog)
    if send(nav, 0x18b, 0, 0) == 4:
        if page in (APPEARANCE, WIDGETS):
            select_page(dialog, GENERAL)
            button = child(dialog, 391 if page == APPEARANCE else 392)
            assert button
            send(button, 0xf5, 0, 0)
            return
        page = (GENERAL, RULES, SEARCH, ABOUT).index(page)
    assert send(nav, 0x186, page, 0) == page
    # LB_SETCURSEL is programmatic; dispatch the same notification a keyboard or mouse selection sends.
    send(dialog, 0x111, (1 << 16) | NAVIGATION, nav)
