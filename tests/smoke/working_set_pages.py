"""Read an external x64 Windows resident-page snapshot without suspending the target."""

from collections import Counter
import ctypes as c
from ctypes import wintypes as w
import mmap
from pathlib import PureWindowsPath


kernel = c.WinDLL("kernel32", use_last_error=True)
psapi = c.WinDLL("psapi", use_last_error=True)


def bind(library, symbol, result, *args):
    method = getattr(library, symbol)
    method.restype = result
    method.argtypes = args
    return method


class Region(c.Structure):
    _fields_ = [("base", c.c_void_p), ("allocation", c.c_void_p), ("allocation_protection", w.DWORD),
                ("partition", w.WORD), ("size", c.c_size_t), ("state", w.DWORD),
                ("protection", w.DWORD), ("kind", w.DWORD)]


query_ws = bind(psapi, "QueryWorkingSet", w.BOOL, w.HANDLE, c.c_void_p, w.DWORD)
query_region = bind(kernel, "VirtualQueryEx", c.c_size_t, w.HANDLE, c.c_void_p, c.POINTER(Region), c.c_size_t)
mapped_name = bind(psapi, "GetMappedFileNameW", w.DWORD, w.HANDLE, c.c_void_p, w.LPWSTR, w.DWORD)
PAGE_GUARD = 0x100
PAGE_SIZE = mmap.PAGESIZE


def guarded_allocation(handle, allocation):
    region = Region()
    cursor = allocation
    while query_region(handle, cursor, c.byref(region), c.sizeof(region)) and region.allocation == allocation:
        if region.protection & PAGE_GUARD:
            return True
        cursor = region.base + region.size
    return False


def pages(handle, detailed=False):
    items = (c.c_size_t * 65536)()
    if not query_ws(handle, items, c.sizeof(items)):
        raise c.WinError(c.get_last_error())
    current = Region()
    totals, images = Counter(), Counter()
    image_classes, mapped, private_allocations = Counter(), Counter(), Counter()
    names = {}
    unnamed_allocations = Counter()
    for address in sorted((value >> 12) * PAGE_SIZE for value in items[1:items[0] + 1]):
        if not current.base or not (current.base <= address < current.base + current.size):
            if not query_region(handle, address, c.byref(current), c.sizeof(current)):
                totals["other"] += PAGE_SIZE
                continue
        kind = {0x1000000: "image", 0x40000: "mapped", 0x20000: "private"}.get(current.kind, "other")
        totals[kind] += PAGE_SIZE
        if kind == "image" or detailed and kind == "mapped":
            if current.allocation not in names:
                value = c.create_unicode_buffer(1024)
                mapped_name(handle, address, value, len(value))
                names[current.allocation] = value.value.casefold()
            source = names[current.allocation]
            name = PureWindowsPath(source).name or "unnamed"
            if kind == "image":
                images[name] += PAGE_SIZE
                if detailed:
                    if name in ("deskkit.exe", "deskkit.guard.exe"):
                        image_classes["deskkit_image"] += PAGE_SIZE
                    elif name == "e_sqlite3.dll":
                        image_classes["sqlite"] += PAGE_SIZE
                    elif "\\windows\\" in source:
                        image_classes["windows_images"] += PAGE_SIZE
                    else:
                        image_classes["other_images"] += PAGE_SIZE
            elif detailed:
                mapped[name] += PAGE_SIZE
                if name == "unnamed":
                    unnamed_allocations[current.allocation] += PAGE_SIZE
        elif detailed and kind == "private" and current.allocation:
            private_allocations[current.allocation] += PAGE_SIZE

    result = dict(totals=totals, images=images)
    if detailed:
        guarded, unclassified = [], []
        for allocation, size in private_allocations.items():
            bucket = guarded if guarded_allocation(handle, allocation) else unclassified
            bucket.append(size)
        result.update(page_count=items[0], image_classes=image_classes, mapped=mapped,
                      largest_unnamed_bytes=sorted(unnamed_allocations.values(), reverse=True)[:12],
                      private_guarded_bytes=sum(guarded), private_guarded_allocations=len(guarded),
                      private_unclassified_bytes=sum(unclassified), largest_private_bytes=sorted(unclassified, reverse=True)[:12])
        assert sum(totals.values()) == items[0] * PAGE_SIZE
    return result
