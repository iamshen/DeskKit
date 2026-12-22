"""Measure a real MSI installation in Windows Sandbox, including Explorer icon recovery."""

import argparse
import ctypes as c
from ctypes import wintypes as w
from datetime import datetime, timedelta
from hashlib import sha256
import json
import os
from pathlib import Path
import runpy
import subprocess
import sys
import time
from types import SimpleNamespace
import uuid

from calendar_window import find, get_class_name, owner, process_windows, text


probe = SimpleNamespace(**runpy.run_path(str(Path(__file__).with_name("mounted-host-performance.py"))))
get_shell_window = probe.api("GetShellWindow", w.HWND)
shell = c.WinDLL("shell32")
change_folder = probe.native(shell, "SHSetKnownFolderPath", c.c_long, c.c_void_p, w.DWORD, w.HANDLE, w.LPCWSTR)
read_folder = probe.native(shell, "SHGetKnownFolderPath", c.c_long, c.c_void_p, w.DWORD, w.HANDLE, c.POINTER(c.c_void_p))
shell_settings = probe.native(shell, "SHGetSetSettings", None, c.c_void_p, w.DWORD, w.BOOL)
free = probe.native(c.WinDLL("ole32"), "CoTaskMemFree", None, c.c_void_p)


def redirect_desktop(directory):
    folder_id = (c.c_byte * 16).from_buffer_copy(uuid.UUID("b4bfcc3a-db2c-424c-b029-7fe99a87c641").bytes_le)
    directory.mkdir()
    assert change_folder(folder_id, 0, None, str(directory)) == 0, "Windows refused Desktop redirection"
    actual = c.c_void_p()
    assert read_folder(folder_id, 0, None, c.byref(actual)) == 0
    try:
        assert Path(c.wstring_at(actual)) == directory
    finally:
        free(actual)


def icon_state():
    explorer = w.DWORD()
    assert owner(get_shell_window(), c.byref(explorer)), "Explorer has no shell window"
    class_name = c.create_unicode_buffer(128)
    top_level = None
    while top_level := find(None, top_level, None, None):
        for candidate in process_windows(explorer.value, "SysListView32", parent=top_level):
            get_class_name(probe.parent_window(candidate), class_name, len(class_name))
            if class_name.value == "SHELLDLL_DefView":
                state = (w.DWORD * 8)()
                shell_settings(state, 0x4000, False)
                return dict(preference_hidden=bool(state[0] & (1 << 12)), list_visible=bool(probe.visible(candidate)))
    return None


def seed(cli, data, desktop, include_note=True, sync_folder=None):
    data.mkdir()
    fence = dict(id="files", title="性能映射格", rect=dict(x=570, y=118, width=320, height=410),
                 tabs=[dict(tab_id="root", target_path=str(desktop), is_mapped_folder=True)])
    layout = dict(version=2, theme=dict(mode="light", global_opacity=1),
                  displays=[dict(device_id="measure", resolution=dict(width=1920, height=1080), fences=[fence])])
    (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
    settings = {"search": {"index_roots": [str(desktop)], "prefer_everything": False}}
    if sync_folder is not None:
        (sync_folder / "DeskKit-Widgets").mkdir(parents=True)
        settings["widgets"] = {"sync_directory": str(sync_folder)}
    (data / "settings.json").write_text(json.dumps(settings), encoding="utf-8")
    if include_note:
        subprocess.run([cli, "--note", data, "add", "测量启动便签", "恢复与搜索测量"],
                       check=True, capture_output=True)
    subprocess.run([cli, "--todo", data, "add", "default", "测量列表待办"], check=True, capture_output=True)
    start = int((datetime.now() + timedelta(days=1)).timestamp())
    subprocess.run([cli, "--event", data, "add", "测量月历日程", str(start), str(start + 3600)],
                   check=True, capture_output=True)


def icon_list_ready(expected):
    return probe.wait_for(lambda: icon_state() == expected, f"Explorer icon state never reached {expected}", 8)


def icon_difference(left, right):
    # Rows are BGRA; compare the composited color, ignoring the unused alpha byte.
    changed = sum(any(abs(left[pixel + channel] - right[pixel + channel]) > 12 for channel in range(3))
                  for pixel in range(0, len(left), 4))
    return changed / (len(left) // 4)


def refresh_pixels(view, desktop, baseline, mounted_item_count=None, observe=False):
    results = []
    file_icon = None

    def worker_present():
        # Search and settings are closed. The host's remaining DeskKit.exe child is the icon worker.
        return bool(probe.child_ids(view.process.pid, "deskkit.exe"))

    for item, path in (("file", desktop / "a-file.txt"), ("folder", desktop / "a-folder")):
        if item == "file":
            def add():
                path.write_text("DeskKit refresh fixture", encoding="utf-8")
            remove = path.unlink
        else:
            add, remove = path.mkdir, path.rmdir

        calibration = {}
        state = "calibration"
        observations = None
        try:
            add()
            view.changed(baseline, lambda current, expected: current[0] != expected[0])
            # Let the worker finish and retire before taking the final painted Shell bitmap.
            time.sleep(.9)
            probe.wait_for(lambda: not worker_present(), f"{item} calibration worker did not retire")
            reference = view.capture()
            colors = {reference[1][offset:offset + 3] for offset in range(0, len(reference[1]), 4)}
            calibration = dict(reference_colors=len(colors),
                               reference_vs_seed=round(icon_difference(reference[1], baseline[1]), 4))
            assert reference[0] != baseline[0] and len(colors) > 8, f"{item} calibration is blank"
            time.sleep(.15)
            assert view.capture() == reference, f"{item} calibration pixels did not stabilize"
            if item == "file":
                file_icon = reference[1]
            else:
                if file_icon is not None:
                    calibration["reference_vs_file"] = round(icon_difference(reference[1], file_icon), 4)
                assert min(calibration[key] for key in calibration if key.startswith("reference_vs_")) > .1, (
                    "The final folder bitmap was not distinct from the TXT icon")

            name_seen = None
            closest_icon = 1.0
            add_samples = None

            def complete_pixels():
                nonlocal name_seen, closest_icon
                sample = None if add_samples is None else {}
                if sample is None:
                    label, icon = view.capture()
                else:
                    add_samples.append(sample)
                    label, icon = view.capture(sample)
                observed = probe.ticks()
                name_matched = label == reference[0]
                difference = None
                if name_matched:
                    if name_seen is None:
                        name_seen = observed
                    difference = icon_difference(icon, reference[1])
                    closest_icon = min(closest_icon, difference)
                matched = difference is not None and difference < .035
                if sample is not None:
                    sample.update(observed_qpc=observed, name_matched=name_matched,
                                  icon_difference=difference, full_match=matched)
                return observed if matched else None

            remove()
            view.changed(baseline, lambda current, expected: current == expected)

            for state, delay in (("cold", 1.3), ("warm", .12)):
                name_seen, closest_icon = None, 1.0
                add_samples = None
                observations = None
                if state == "warm":
                    # Prime a fresh icon request and clear its entry before timing the warm worker.
                    add()
                    probe.wait_for(complete_pixels, f"{item} warm-up pixels did not match")
                    remove()
                    view.changed(baseline, lambda current, expected: current == expected)
                time.sleep(delay)
                add_worker_present = worker_present()
                if observe:
                    add_samples = []
                    observations = dict(qpc_frequency=probe.probe["frequency"].value,
                                        addition=dict(samples=add_samples), removal=dict(samples=[]))
                started = probe.ticks()
                name_seen, closest_icon = None, 1.0
                if observations is not None:
                    observations["addition"].update(start_qpc=started, fs_start_qpc=probe.ticks())
                add()
                if observations is not None:
                    observations["addition"]["fs_end_qpc"] = probe.ticks()
                submissions = {}
                if mounted_item_count is not None:
                    # A remote PrintWindow can block on the previous frame. Start the pixel read after this commit.
                    added = mounted_item_count + 1
                    name_submitted = view.submitted(started, added)
                    icon_submitted = view.submitted(started, added, added)
                    submissions.update(add_submit_ms=round(probe.milliseconds(started, name_submitted), 2),
                                       icon_submit_ms=round(probe.milliseconds(started, icon_submitted), 2))
                complete = probe.wait_for(complete_pixels, f"The {item} did not regain its calibrated Shell pixels")
                time.sleep(delay)
                remove_worker_present = worker_present()
                removed = probe.ticks()
                if observations is not None:
                    observations["removal"].update(start_qpc=removed, fs_start_qpc=probe.ticks())
                remove()
                if observations is not None:
                    observations["removal"]["fs_end_qpc"] = probe.ticks()
                if mounted_item_count is not None:
                    submitted = view.submitted(removed, mounted_item_count, mounted_item_count)
                    submissions["delete_submit_ms"] = round(probe.milliseconds(removed, submitted), 2)
                baseline_matched = lambda current, expected: current == expected
                if observations is None:
                    cleared = view.changed(baseline, baseline_matched)
                else:
                    cleared = view.changed(baseline, baseline_matched, observations["removal"]["samples"])
                name_ms = probe.milliseconds(started, name_seen)
                delete_ms = probe.milliseconds(removed, cleared)
                icon_ms = probe.milliseconds(started, complete)
                expected_worker = state == "warm"
                results.append(dict(item=item, state=state, add_worker_present=add_worker_present,
                                    remove_worker_present=remove_worker_present,
                                    worker_state_verified=add_worker_present == remove_worker_present == expected_worker,
                                    add_pixel_upper_ms=name_ms, delete_pixel_upper_ms=delete_ms,
                                    icon_pixel_upper_ms=icon_ms,
                                    pixel_budget_met=max(name_ms, delete_ms, icon_ms) <= 200,
                                    icon_match_difference=round(closest_icon, 4), **submissions, **calibration))
                if observations is not None:
                    results[-1]["observations"] = observations
        except (AssertionError, OSError) as error:
            failure = dict(item=item, state=state, error=str(error), **calibration)
            if state != "calibration":
                failure.update(name_matched=name_seen is not None, icon_match_difference=round(closest_icon, 4))
            if observations is not None:
                failure["observations"] = observations
            results.append(failure)
            if path.exists():
                remove()
            try:
                view.changed(baseline, lambda current, expected: current == expected)
            except (AssertionError, OSError) as cleanup:
                failure["cleanup_error"] = str(cleanup)
    return results


def measure(app, cli, cache, desktop, terminate, capture_pages=None, capture_window_phases=True, sync_lock=None,
            inspect_restored_note=None, prepare_restored_note=None, idle_series=False):
    original = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    icon_list_ready(original)
    if sync_lock is not None:
        assert not sync_lock.exists(), "Unexpected sync observation before launch"
    start = probe.ticks()
    with subprocess.Popen([app], cwd=app.parent, stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
        view = guard = None
        try:
            fence = probe.owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
            probe.wait_for(lambda: probe.visible(fence), "Mapped fence was not visible")
            tray = probe.owned(process, "DeskKit.Tray")
            note = probe.owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
            probe.wait_for(lambda: probe.visible(note), "The startup note was not restored")
            icon_list_ready(hidden)
            result = c.c_size_t()
            assert probe.respond(tray, 0, 0, 0, 2, 2000, c.byref(result)), "Tray did not respond"
            ready = probe.ticks()
            info = json.loads(subprocess.check_output([cli, "--ping-host"], encoding="utf-8", timeout=5))
            assert info["isWindow"] and info["bottomLayer"] and info["parentClass"] in ("Progman", "WorkerW"), info
            pids = probe.guard_ids(process.pid)
            assert len(pids) == 1, pids
            guard = probe.open_process(0x00100410, False, pids[0])
            if not guard:
                raise c.WinError(c.get_last_error())
            assert len(list(cache.glob("icon-recovery-*.bin"))) == 1

            page_samples = {}

            def take_pages(phase, *, settled=False):
                if not settled:
                    time.sleep(1.35)
                start = probe.ticks()
                working_set = probe.memory(process, guard)
                complete = probe.ticks()
                offsets = {}
                stage = dict(working_set=working_set, working_set_read_ms=probe.milliseconds(start, complete),
                             page_snapshot_after_working_set_ms=offsets)
                for name, handle in (("host", int(process._handle)), ("guard", guard)):
                    try:
                        offsets[name] = probe.milliseconds(complete, probe.ticks())
                        stage[name] = capture_pages(handle, detailed=True)
                    except OSError as error:
                        stage[name] = {"error": str(error)}
                page_samples[phase] = stage
                return working_set

            if sync_lock is not None:
                probe.wait_for(sync_lock.exists, "Installed host did not observe the configured sync directory")
            if prepare_restored_note is not None:
                prepare_restored_note(note)
            time.sleep(5)
            first_idle = (take_pages("first_idle", settled=True) if capture_pages
                          else probe.memory(process, guard))
            observations = {}
            if inspect_restored_note is None:
                probe.close_panel(note)
                if capture_pages and capture_window_phases:
                    take_pages("fence_only")
            else:
                observations["first_idle"] = inspect_restored_note(note)
            phase_sample = take_pages if capture_pages and capture_window_phases else None
            combined = probe.visible_widgets(process, guard, tray, fence, 5, phase_sample,
                                             restored_note=note if inspect_restored_note is not None else None)
            if idle_series:
                reference = time.monotonic()
                for seconds in (5, 10, 20, 30, 60, 90):
                    time.sleep(max(0, reference + seconds - 5 - time.monotonic()))
                    elapsed = round(time.monotonic() - reference + 5, 3)
                    phase = f"idle_{seconds}s"
                    memory_at_phase = take_pages(phase, settled=True)
                    if seconds == 5:
                        combined = memory_at_phase
                    page_samples[phase]["elapsed_seconds"] = elapsed
            if idle_series:
                page_samples["combined_visible"] = page_samples["idle_5s"]
            elif capture_pages:
                combined = take_pages("combined_visible", settled=True)
            if inspect_restored_note is not None:
                observations["combined_visible"] = inspect_restored_note(note)
                if capture_pages:
                    take_pages("after_note_capture", settled=True)
                    take_pages("after_note_capture_idle")
            assert icon_state() == hidden
            if inspect_restored_note is None:
                note = probe.owned(process, "DeskKit.Note", "便签", descendants=True)
            todo = probe.owned(process, "#32770", "待办", descendants=True)
            calendar = probe.owned(process, "#32770", "桌面月历", descendants=True)
            assert not any(probe.process_windows(process.pid, "#32770", name)
                           for name in ("DeskKit 快捷搜索", "设置中心"))
            geometry = {text(win): probe.bounds(win) for win in [fence, note, todo, calendar]}
            area = w.RECT()
            assert probe.system_info(0x30, 0, c.byref(area), 0)
            for left, top, right, bottom in geometry.values():
                assert area.left <= left < right <= area.right and area.top <= top < bottom <= area.bottom
            view = probe.Preview(process, fence)
            label, icon = view.capture()
            assert len(set(label)) > 4 and len(set(icon)) > 4, "Mapped fence did not render a filename and icon"
            dpi = probe.probe["window_dpi"](fence)
            refresh = refresh_pixels(view, desktop, (label, icon))

            stopping = probe.ticks()
            if terminate:
                process.kill()
                assert process.wait(timeout=5) != 0
            else:
                assert probe.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            assert probe.wait(guard, 6000) == 0, "Native watchdog remained after host exit"
            status = w.DWORD()
            assert probe.exit_code(guard, c.byref(status)) and status.value == 0
            assert not list(cache.glob("icon-recovery-*.bin"))
            icon_list_ready(original)
            return dict(exit="forced" if terminate else "normal", exit_code=process.returncode,
                        guard_exit=status.value, parent=info["parentClass"], guard_pid=pids[0],
                        usable_observed_ms=round(probe.milliseconds(start, ready), 2),
                        recovery_observed_ms=round(probe.milliseconds(stopping, probe.ticks()), 2),
                        first_idle=first_idle, combined_visible=combined, bounds=geometry, refresh=refresh,
                        **({"restored_note": observations} if inspect_restored_note is not None else {}),
                        **({'page_samples': page_samples} if capture_pages else {}),
                        work_area=(area.left, area.top, area.right, area.bottom), dpi=dpi,
                        icons_before=original, icons_during=hidden, icons_after=icon_state(),
                        filename_pixels_sha256=sha256(label).hexdigest(), icon_pixels_sha256=sha256(icon).hexdigest())
        finally:
            if view is not None:
                view.close()
            if process.poll() is None:
                process.kill()
                process.wait()
            if guard:
                probe.wait(guard, 6000)
                probe.close_handle(guard)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--rounds", type=int, default=3)
    parser.add_argument("--idle-series", action="store_true", help="Sample natural four-window residency through 90 seconds")
    parser.add_argument("--working-set-pages", action="store_true")
    parser.add_argument("--compare-sync", action="store_true", help="Run four rounds in off/on/on/off order")
    args = parser.parse_args()
    if args.rounds < 2:
        parser.error("Use at least two rounds to cover both exit paths")
    if os.name != "nt" or os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Use a clean Windows Sandbox account to run this test")
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "DeskKit" / "DeskKit.exe"
    cli = app.with_name("deskkit-cli.exe")
    assert app.is_file() and cli.is_file() and not app.with_name("portable.flag").exists()
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
    assert not data.exists() and not cache.exists(), "Expected a clean Sandbox profile after MSI install"
    workspace = Path.home() / "DeskKitPerfFixture"
    workspace.mkdir()
    desktop = workspace / "RedirectedDesktop"
    redirect_desktop(desktop)
    for index in range(12):
        (desktop / f"z{index:02d}.txt").write_text("DeskKit Windows Sandbox fixture", encoding="utf-8")
    previous_dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous_dpi
    capture_pages = None
    if args.working_set_pages or args.idle_series:
        from working_set_pages import pages
        capture_pages = pages
    refresh_passed = True
    try:
        with args.output.open("x", encoding="utf-8") as evidence:
            for round_number in range(1, (4 if args.compare_sync else args.rounds) + 1):
                sync_enabled = args.compare_sync and round_number in (2, 3)
                sync_folder = workspace / f"sync-{round_number}" if sync_enabled else None
                seed(cli, data, desktop, sync_folder=sync_folder)
                terminate = round_number > 2 if args.compare_sync else round_number % 2 == 0
                sync_lock = data / ".widget-sync.lock"
                record = measure(app, cli, cache, desktop, terminate=terminate, capture_pages=capture_pages,
                                 sync_lock=sync_lock if sync_enabled else None, idle_series=args.idle_series,
                                 capture_window_phases=not args.idle_series)
                if args.compare_sync:
                    assert sync_lock.exists() == sync_enabled
                    record["sync_observed"] = sync_enabled
                record.update(round=round_number, desktop_files=12, windows_build=sys.getwindowsversion().build)
                print(json.dumps(record, ensure_ascii=False), file=evidence, flush=True)
                refresh = record["refresh"]
                refresh_passed &= len(refresh) == 4 and all(
                    result.get("worker_state_verified") and result.get("pixel_budget_met") for result in refresh)
                data.rename(workspace / f"round-{round_number}-data")
                cache.rename(workspace / f"round-{round_number}-cache")
    finally:
        probe.probe["set_dpi"](previous_dpi)
    if not refresh_passed:
        raise SystemExit("Installed startup/working set/recovery recorded; refresh assertions did not all pass")


if __name__ == "__main__":
    main()
