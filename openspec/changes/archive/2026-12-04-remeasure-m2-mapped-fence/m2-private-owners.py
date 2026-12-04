"""Attribute the largest private allocation bases before a read-only native heap walk."""

import argparse
import ctypes as c
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import time

m2 = import_module("minimal-fence-residency")
attribution = import_module("widget-private-page-attribution")
probe = m2.probe


def measure(app):
    with m2.portable_fixture(app) as (copy, data, cache, files):
        m2.seed(data, files, scan=True)
        log = copy.with_name("heap-owners.txt")
        env = dict(os.environ, DESKKIT_M2_OWNERS=str(log))
        original_icons = m2.installed.icon_state()
        with subprocess.Popen([copy, "--measure-mounted-host"], cwd=copy.parent, env=env) as process:
            guard = None
            try:
                fence = probe.owned(process, "DeskKit.DesktopFence", m2.title, descendants=True)
                probe.wait_for(lambda: probe.visible(fence), "Mapped fence did not become visible")
                tray = probe.owned(process, "DeskKit.Tray")
                guard_pid, = probe.wait_for(lambda: probe.guard_ids(process.pid), "Recovery guard did not start")
                guard = probe.open_process(0x00100410, False, guard_pid)
                assert guard
                time.sleep(5)
                resident = attribution.resident(int(process._handle))
                result = c.c_size_t()
                assert probe.respond(tray, 0x80AF, 0, 0, 2, 8000, c.byref(result))
                assert 0 < result.value <= 128
                managed, native, errors = set(), {}, {}
                default = None
                for line in log.read_text(encoding="utf8").splitlines():
                    kind, base, *values = line.split()
                    base = int(base, 16)
                    if kind.startswith("managed-"):
                        managed.add(base)
                    elif kind == "default":
                        default = base
                    elif kind == "heap":
                        errors[base] = int(values[0])
                    else:
                        native[base] = int(values[0], 16)
                assert default and default in errors and managed
                groups = []
                for base, pages in sorted(resident.items(), key=lambda item: -len(item[1]))[:12]:
                    owner = native.get(base)
                    kind = "default_win32_heap" if owner == default else "other_win32_heap" if owner else \
                        "managed_marker" if base in managed else "unclassified"
                    groups.append(dict(bytes=len(pages) * attribution.PAGE_SIZE, allocation_base=hex(base), owner=kind))
                assert probe.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
                assert probe.wait(guard, 6000) == 0 and m2.installed.icon_state() == original_icons
                return dict(regions=groups, walked_heaps=[dict(base=hex(key), code=value)
                                                       for key,value in errors.items()])
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait()
                if guard:
                    probe.wait(guard, 6000)
                    probe.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    previous_dpi = probe.probe["set_dpi"](m2.w.HANDLE(-4))
    assert previous_dpi
    try:
        with args.output.open("x", encoding="utf8") as output:
            for run in range(1, 4):
                row = dict(run=run, **measure(args.app.resolve()))
                print(json.dumps(row), file=output, flush=True)
                print(run, [(p["bytes"], p["owner"]) for p in row["regions"][:5]], flush=True)
    finally:
        probe.probe["set_dpi"](previous_dpi)


if __name__ == "__main__":
    main()
