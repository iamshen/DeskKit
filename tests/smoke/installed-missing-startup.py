"""Observe actual missing-file catches and normal installed startup on fresh profiles."""
import argparse
import csv
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import threading
import time
import traceback
import uuid
import winreg
from calendar_window import process_windows

installed = import_module("installed-desktop-performance")
probe = installed.probe
from working_set_pages import pages

VISIBLE = dict(preference_hidden=False, list_visible=True)
HIDDEN = dict(preference_hidden=True, list_visible=False)


def read_trace(pipe, events):
    for line in pipe:
        if line.startswith("startup_missing|"):
            _, tick, elapsed, site, kind, stack = line.rstrip().split("|", 5)
            events.append((int(tick), int(elapsed), site, kind, stack))


def measure(app, cli, data, cache, diagnostic, forced, list_data_files=True):
    assert not cache.exists(), cache
    installed.icon_list_ready(VISIBLE)
    env = os.environ.copy()
    if diagnostic:
        env["DESKKIT_TRACE_STARTUP_MISSING"] = "1"
    events = []
    start = probe.ticks()
    with subprocess.Popen([app], cwd=app.parent, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                          text=True, encoding="utf-8", env=env) as process:
        reader = threading.Thread(target=read_trace, args=(process.stdout, events), daemon=True)
        reader.start()
        view = guard = None
        try:
            fence = probe.owned(process, "DeskKit.DesktopFence", descendants=True)
            probe.wait_for(lambda: probe.visible(fence), "Default desktop fence did not appear")
            visible = probe.ticks()
            tray = probe.owned(process, "DeskKit.Tray")
            installed.icon_list_ready(HIDDEN)
            guard_pid, = probe.wait_for(lambda: probe.guard_ids(process.pid), "Native icon guard did not appear")
            guard = probe.open_process(0x00100410, False, guard_pid)
            assert guard
            answer = c.c_size_t()
            assert probe.respond(tray, 0, 0, 0, 2, 2000, c.byref(answer))
            ready = probe.ticks()
            time.sleep(5)
            idle = probe.ticks()
            working_set = probe.memory(process, guard)
            page_classes = pages(int(process._handle))
            files = sorted(p.name for p in data.iterdir()) if list_data_files else None
            assert not probe.process_windows(process.pid, "DeskKit.Note")
            assert len(list(cache.glob("icon-recovery-*.bin"))) == 1

            view = probe.Preview(process, fence, read_frames=False)
            label, icon = view.capture()
            assert len(set(label)) > 4 and len(set(icon)) > 4, "Native text or icon pixels missing"
            status = json.loads(subprocess.check_output([cli, "--ping-host"], encoding="utf-8", timeout=5))
            assert status["isWindow"] and status["bottomLayer"]
            stop = probe.ticks()
            if forced:
                process.kill()
                assert process.wait(timeout=5) != 0
            else:
                assert probe.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            code = w.DWORD()
            assert probe.wait(guard, 6000) == 0 and probe.exit_code(guard, c.byref(code)) and code.value == 0
            assert not list(cache.glob("icon-recovery-*.bin"))
            installed.icon_list_ready(VISIBLE)
            recovery = round(probe.milliseconds(stop, probe.ticks()), 2)
        finally:
            if view:
                view.close()
            if process.poll() is None:
                process.kill()
                process.wait()
            reader.join(2)
            if guard:
                probe.wait(guard, 6000)
                probe.close_handle(guard)

    trace = [dict(site=site, type=kind, since_start_ms=round(probe.milliseconds(start, tick), 3),
                  read_to_catch_ms=round(probe.milliseconds(0, elapsed), 3),
                  phase="startup" if tick <= ready else "idle" if tick <= idle else "after_idle",
                  stack=stack)
             for tick, elapsed, site, kind, stack in events]
    assert not diagnostic or any(item["site"] == "portable_marker" for item in trace), "Missing diagnostic records"
    return dict(visible_observed_ms=round(probe.milliseconds(start, visible), 2),
                usable_ms=round(probe.milliseconds(start, ready), 2), working_set=working_set,
                host_pages=page_classes, data_files=files, snapshot_cleared=True,
                recovery_ms=recovery, exit="forced" if forced else "normal",
                icon_sha256=sha256(icon).hexdigest(), label_sha256=sha256(label).hexdigest(), missing=trace)


def install(operation, package, log):
    result = subprocess.run(["msiexec.exe", operation, package, "/qn", "/norestart", "/l*v", log],
                            creationflags=subprocess.CREATE_NO_WINDOW, timeout=45)
    assert result.returncode == 0, f"MSI {operation} returned {result.returncode}"


def persisted_configuration(desktop):
    fence = dict(id="files", title="现有映射格", rect=dict(x=120, y=80, width=320, height=450),
                 tabs=[dict(tab_id="files", target_path=str(desktop), is_mapped_folder=True)])
    layout = dict(version=2, theme=dict(mode="light", global_opacity=1),
                  displays=[dict(device_id="startup", resolution=dict(width=1920, height=1080), fences=[fence])])
    settings = dict(search=dict(index_roots=[str(desktop)]), shortcuts={})
    return {"layout.json": json.dumps(layout).encode(), "settings.json": json.dumps(settings).encode()}


def move_profile(data, cache, workspace, prefix):
    if data.exists():
        data.rename(workspace / f"{prefix}-data")
    if cache.exists():
        cache.rename(workspace / f"{prefix}-cache")


def startup_error(app):
    error_dialogs = import_module("installed-image-note-performance").error_dialogs
    with subprocess.Popen([app], cwd=app.parent) as process:
        try:
            dialogs = probe.wait_for(lambda: error_dialogs(process.pid), "No real startup error dialog")
            assert len(dialogs) == 1 and dialogs[0]["title"] == "DeskKit 无法启动", dialogs
            hwnd, = process_windows(process.pid, "#32770")
            assert probe.post(hwnd, 0x10, 0, 0)
            assert process.wait(timeout=5) == 1
            installed.icon_list_ready(VISIBLE)
            return dialogs[0]
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()


def read_write_race(app, cli, data, cache, contents):
    data.mkdir()
    stop = threading.Event()
    errors = []
    counts = {"published": 0, "removed": 0, "busy": 0}

    def replace_files():
        try:
            while not stop.is_set():
                for name, payload in contents.items():
                    actual = data / name
                    stage = data.parent / f"{name}.{uuid.uuid4().hex}.fixture-stage"
                    stage.write_bytes(payload)
                    try:
                        stage.replace(actual)
                        counts["published"] += 1
                    except PermissionError:
                        counts["busy"] += 1
                    finally:
                        stage.unlink(missing_ok=True)
                if stop.wait(.02):
                    break
                for name in contents:
                    try:
                        (data / name).unlink(missing_ok=True)
                        counts["removed"] += 1
                    except PermissionError:
                        counts["busy"] += 1
                stop.wait(.02)
        except Exception:
            errors.append(traceback.format_exc())

    writer = threading.Thread(target=replace_files)
    writer.start()
    try:
        # Snapshot the filenames after the writer stops so enumeration cannot race removals.
        row = measure(app, cli, data, cache, diagnostic=False, forced=False, list_data_files=False)
    finally:
        stop.set()
        writer.join(3)
    assert not writer.is_alive() and not errors and counts["published"] > 0 and counts["removed"] > 0, (counts, errors)
    return dict(row, data_files=sorted(p.name for p in data.iterdir()), writer=counts)


def check_error_boundaries(app, cli, data, cache, desktop, workspace, name):
    contents = persisted_configuration(desktop)
    sid_output = subprocess.check_output(["whoami.exe", "/user", "/fo", "csv", "/nh"], text=True)
    sid = next(csv.reader([sid_output.strip()]))[1]
    assert sid.startswith("S-1-"), sid
    private_account = "*" + sid

    data.mkdir()
    layout = data / "layout.json"
    layout.write_bytes(contents["layout.json"])
    acl = ["icacls.exe", layout]
    subprocess.run([*acl, "/deny", f"{private_account}:(R)"], check=True, capture_output=True)
    try:
        denied = startup_error(app)
    finally:
        subprocess.run([*acl, "/remove:d", private_account], check=True, capture_output=True)
    assert any("layout.json" in message and "denied" in message.casefold() for message in denied["text"]), denied
    assert layout.read_bytes() == contents["layout.json"]
    move_profile(data, cache, workspace, name + "-denied")

    cache.mkdir()
    snapshot = cache / f"icon-recovery-{sid}.bin"
    snapshot.write_bytes(b"corrupt-icon-snapshot")
    corrupted = startup_error(app)
    assert any("恢复快照格式无效" in message for message in corrupted["text"]), corrupted
    assert snapshot.read_bytes() == b"corrupt-icon-snapshot"
    move_profile(data, cache, workspace, name + "-corrupt")

    race = read_write_race(app, cli, data, cache, contents)
    move_profile(data, cache, workspace, name + "-race")
    return dict(variant=name, denied=denied, corrupt=corrupted, race=race)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", required=True, type=Path)
    parser.add_argument("--candidate", type=Path)
    parser.add_argument("--diagnostic", action="store_true")
    parser.add_argument("--reverse", action="store_true")
    parser.add_argument("--both-profiles", action="store_true")
    parser.add_argument("--boundaries", action="store_true")
    parser.add_argument("--pairs", type=int, default=3)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run only in an isolated Windows Sandbox")
    if args.pairs < 2 and not (args.pairs == 0 and args.boundaries):
        parser.error("Use at least two pairs, or zero pairs for error boundaries only")
    if args.diagnostic and args.candidate is not None:
        parser.error("Use the diagnostic MSI on its own")
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows NT\CurrentVersion") as version:
        build = ".".join(str(winreg.QueryValueEx(version, key)[0]) for key in ("CurrentBuildNumber", "UBR"))
    local, roaming = map(Path, (os.environ["LOCALAPPDATA"], os.environ["APPDATA"]))
    app, data, cache = local / "Programs" / "DeskKit" / "DeskKit.exe", roaming / "DeskKit", local / "DeskKit"
    cli = app.with_name("deskkit-cli.exe")
    workspace = Path.home() / "DeskKitMissingStartup"
    workspace.mkdir()
    desktop = workspace / "RedirectedDesktop"
    installed.redirect_desktop(desktop)
    for number in range(12):
        (desktop / f"a{number:02d}.txt").write_text("DeskKit defaults startup fixture", encoding="utf-8")
    dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    variants = [("diagnostic" if args.diagnostic else "baseline", args.baseline)]
    if args.candidate is not None:
        variants.append(("candidate", args.candidate))
    try:
        contents = persisted_configuration(desktop)
        profiles = ('default', 'present') if args.both_profiles else ('default',)
        with args.output.open("x", encoding="utf-8") as output:
            for pair in range(1, args.pairs + 1):
                original_order = bool(pair % 2) != args.reverse
                for name, package in variants if original_order else reversed(variants):
                    prefix = f"{pair}-{name}"
                    print(f"Starting {prefix}", flush=True)
                    install("/i", package, args.output.parent / f"{prefix}-install.log")
                    try:
                        assert app.is_file() and cli.is_file() and not app.with_name("portable.flag").exists()
                        digest = sha256(app.read_bytes()).hexdigest()
                        for profile in profiles if pair % 2 else reversed(profiles):
                            print(f"  {profile}", flush=True)
                            assert not data.exists()
                            if profile == "present":
                                data.mkdir()
                                for filename, payload in contents.items():
                                    (data / filename).write_bytes(payload)
                            row = measure(app, cli, data, cache, args.diagnostic, forced=pair % 2 == 0)
                            row.update(pair=pair, variant=name, profile=profile, windows_build=build, app_sha256=digest)
                            print(json.dumps(row), file=output, flush=True)
                            move_profile(data, cache, workspace, f"{prefix}-{profile}")
                    finally:
                        install("/x", package, args.output.parent / f"{prefix}-uninstall.log")
        if args.boundaries:
            errors = []
            for name, package in variants:
                print(f"Error boundaries: {name}", flush=True)
                install("/i", package, args.output.parent / f"{name}-boundaries-install.log")
                try:
                    errors.append(check_error_boundaries(app, cli, data, cache, desktop, workspace, name))
                    args.output.with_name("boundaries.json").write_text(
                        json.dumps(errors, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
                finally:
                    install("/x", package, args.output.parent / f"{name}-boundaries-uninstall.log")
    finally:
        probe.probe["set_dpi"](dpi)


if __name__ == "__main__":
    main()
