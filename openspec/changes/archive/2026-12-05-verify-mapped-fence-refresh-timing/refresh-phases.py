import argparse
import json
from pathlib import Path
import runpy
from collections import defaultdict
import time

p = argparse.ArgumentParser()
p.add_argument("--current", required=True, type=Path)
p.add_argument("--old", required=True, type=Path)
p.add_argument("--output", required=True, type=Path)
p.add_argument("--repeats", default=2, type=int)
p.add_argument("--strategy", choices=("original", "paced", "submitted"))
opts = p.parse_args()
root = Path(__file__).resolve().parents[4] / "tests/smoke"
mod = runpy.run_path(str(root / "minimal-fence-residency.py"))
installed = mod["installed"]
probe = mod["probe"]
raw_refresh = installed.refresh_pixels
capture_globals = probe.Preview.capture.__globals__
original_print = capture_globals["print_window"]
original_copy = capture_globals["bitmap_bytes"]

def refresh(view, desktop, baseline, mounted_item_count=None):
    operations = []
    active_capture = None
    original_capture = view.capture

    def wrapped_print(*args):
        active_capture["print_start"] = probe.ticks()
        try:
            return original_print(*args)
        finally:
            active_capture["print_end"] = probe.ticks()

    def wrapped_copy(*args):
        active_capture["copy_start"] = probe.ticks()
        try:
            return original_copy(*args)
        finally:
            active_capture["copy_end"] = probe.ticks()

    def capture():
        nonlocal active_capture
        if mode == "paced" and operations and operations[-1]["captures"]:
            time.sleep(.005)
        if mode == "submitted" and operations and not operations[-1]["captures"]:
            operation = operations[-1]
            items = 13 if operation["action"] == "add" else 12
            view.submitted(operation["start"], items, items)
        active_capture = dict(start=probe.ticks())
        result = original_capture()
        active_capture["end"] = probe.ticks()
        if operations:
            operations[-1]["captures"].append(active_capture)
        return result

    def intercept(method, action):
        def measured(path, *args, **kwargs):
            if path.parent != desktop or path.name not in ("a-file.txt", "a-folder"):
                return method(path, *args, **kwargs)
            operation = dict(name=path.name, action=action, start=probe.ticks(), captures=[])
            operations.append(operation)
            try:
                return method(path, *args, **kwargs)
            finally:
                operation["end"] = probe.ticks()
        return measured

    view.capture = capture
    capture_globals["print_window"] = wrapped_print
    capture_globals["bitmap_bytes"] = wrapped_copy
    methods = {name: getattr(Path, name) for name in ("write_text", "unlink", "mkdir", "rmdir")}
    for name, method in methods.items():
        setattr(Path, name, intercept(method, "add" if name in ("write_text", "mkdir") else "remove"))
    try:
        results = raw_refresh(view, desktop, baseline)
    finally:
        for name, method in methods.items():
            setattr(Path, name, method)
        view.capture = original_capture
        capture_globals["print_window"] = original_print
        capture_globals["bitmap_bytes"] = original_copy

    by_event = defaultdict(list)
    for idx, op in enumerate(operations):
        key = ("file" if op["name"] == "a-file.txt" else "folder", op["action"])
        by_event[key].append(op)
        op["next"] = operations[idx + 1]["start"] if idx + 1 < len(operations) else probe.ticks()

    ms = probe.milliseconds
    for result in results:
        for action in ("add", "remove"):
            row = by_event[result["item"], action][1 if result["state"] == "cold" else 3]
            frames = [(round(ms(row["start"], tick), 3), n, icons)
                      for tick, n, icons in view.records if row["start"] <= tick < row["next"]]
            captures = row["captures"]
            prints = [ms(cap["print_start"], cap["print_end"]) for cap in captures]
            copies = [ms(cap["copy_start"], cap["copy_end"]) for cap in captures]
            overhead = [ms(cap["copy_end"], cap["end"]) for cap in captures]
            result[action + "_phases"] = dict(
                fs_ms=round(ms(row["start"], row["end"]), 3), frames=frames, samples=len(captures),
                max_print_ms=round(max(prints, default=0), 3), last_print_ms=round(prints[-1], 3),
                max_copy_ms=round(max(copies, default=0), 3), max_crop_ms=round(max(overhead, default=0), 3),
                last_capture_start_ms=round(ms(row["start"], captures[-1]["start"]), 3),
                last_capture_end_ms=round(ms(row["start"], captures[-1]["end"]), 3))
    return results

installed.refresh_pixels = refresh
previous_dpi = probe.probe["set_dpi"](probe.w.HANDLE(-4))
assert previous_dpi
arms = [("old", opts.old), ("current", opts.current)]
try:
    with opts.output.open("x", encoding="utf-8") as stream:
        for pair in range(opts.repeats):
            mode = opts.strategy or ("original" if pair < 2 else "paced")
            order = arms if pair % 2 == 0 else reversed(arms)
            for name, directory in order:
                print("running", pair + 1, name, mode, flush=True)
                with mod["portable_fixture"](directory / "DeskKit.exe") as (app, data, cache, files):
                    mod["seed"](data, files, True)
                    record = mod["measure"](app, directory / "deskkit-cli.exe", data, cache, False, pair % 2 == 1, files)
                record.update(pair=pair + 1, revision=name, mode=mode)
                print(json.dumps(record, ensure_ascii=False), file=stream, flush=True)
                print([(entry["item"], entry["state"], entry.get("add_pixel_upper_ms"), entry.get("delete_pixel_upper_ms"))
                       for entry in record["refresh"]], flush=True)
finally:
    probe.probe["set_dpi"](previous_dpi)
