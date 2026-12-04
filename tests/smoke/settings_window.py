"""Shared access to the native settings navigation used by the settings smoke checks."""
import time

from calendar_window import child, send


GENERAL, APPEARANCE, RULES, WIDGETS, SEARCH = range(5)
NAVIGATION = 112


def navigation(dialog):
    until = time.monotonic() + 3
    while time.monotonic() < until:
        control = child(dialog, NAVIGATION)
        if control and send(control, 0x18b, 0, 0) == 5:
            return control
        time.sleep(.01)
    raise AssertionError("Settings navigation was not initialized")


def select_page(dialog, page):
    nav = navigation(dialog)
    assert send(nav, 0x186, page, 0) == page
    # LB_SETCURSEL is programmatic; dispatch the same notification a keyboard or mouse selection sends.
    send(dialog, 0x111, (1 << 16) | NAVIGATION, nav)
