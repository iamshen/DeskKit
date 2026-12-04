"""Pair the regular four-window fixture with timed search close and immediate reopen."""
import argparse
import importlib.util
import json
from pathlib import Path
import sys
from time import perf_counter, sleep

smoke = Path(__file__).resolve().parents
root = next(parent for parent in smoke if (parent / "tests/smoke").is_dir())
sys.path.insert(0, str(root / "tests/smoke"))
spec = importlib.util.spec_from_file_location("mounted", root / "tests/smoke/mounted-host-performance.py")
mounted = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mounted)


def reopen_with_query(process, tray):
    result = mounted.c.c_size_t()
    assert mounted.respond(tray, 0x111, 11, 0, 2, 5000, mounted.c.byref(result))
    panel = mounted.owned(process, "#32770", "桌匣快捷搜索")
    assert mounted.visible(panel)
    query = mounted.c.create_unicode_buffer("测量列表待办")
    assert mounted.send(mounted.child(panel, 202), 0x0C, 0, mounted.c.addressof(query))
    rows = mounted.child(panel, 205)
    until = perf_counter() + 5
    while perf_counter() < until:
        for i in range(mounted.send(rows, 0x18B, 0, 0)):
            length = mounted.send(rows, 0x18A, i, 0)
            if length < 0:
                continue
            label = mounted.c.create_unicode_buffer(length + 1)
            mounted.send(rows, 0x189, i, mounted.c.addressof(label))
            if query.value in label.value:
                return panel
        sleep(.001)
    raise AssertionError("The fixture todo did not appear on reopen")


def measure(app, cli, terminate, sync_open):
    observed = []
    original = mounted.visible_widgets

    def with_reopen(process, guard, tray, fence, settle):
        def on_phase(phase):
            if phase != "search_closed":
                return
            start = perf_counter()
            if sync_open:
                panel = reopen_with_query(process, tray)
            else:
                panel = mounted.show_panel(process, tray, 11, "桌匣快捷搜索")
                mounted.show_search_results(panel)
            ready = perf_counter()
            # Synchronous WM_CLOSE includes all disposal work on the UI thread.
            value = mounted.c.c_size_t()
            assert mounted.respond(panel, 0x10, 0, 0, 2, 5000, mounted.c.byref(value))
            end = perf_counter()
            assert not mounted.is_window(panel)
            observed.append(dict(reopen_ms=round((ready-start)*1000, 2),
                                 close_ms=round((end-ready)*1000, 2)))
        return original(process, guard, tray, fence, settle, on_phase)
    mounted.visible_widgets = with_reopen
    try:
        with mounted.fixture(app, cli) as (home, files):
            row = mounted.measure(home, files, cli, 3, terminate)
        assert len(observed) == 1
        return dict(**row, **observed[0])
    finally:
        mounted.visible_widgets = original


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("baseline", "candidate", "cli"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--sync-open", action="store_true")
    args = parser.parse_args()
    dpi = mounted.probe["set_dpi"](mounted.w.HANDLE(-4))
    assert dpi
    try:
        for pair, order in enumerate((("baseline", "candidate"), ("candidate", "baseline")), 1):
            for variant in order:
                report = measure(getattr(args, variant), args.cli, pair == 2, args.sync_open)
                print(json.dumps(dict(pair=pair, variant=variant, **report), ensure_ascii=False), flush=True)
    finally:
        mounted.probe["set_dpi"](dpi)
