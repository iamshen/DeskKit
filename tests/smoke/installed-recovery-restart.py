"""Exercise snapshot publication and real Explorer recovery in the same installed cache."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import struct
import subprocess
import time
import uuid

from calendar_window import child, process_windows, text

picture = import_module("installed-image-note-performance")
installed, probe = picture.installed, picture.probe

ORIGINAL = dict(preference_hidden=False, list_visible=True)
HIDDEN = dict(preference_hidden=True, list_visible=False)
TITLE = "测量启动便签"
SNAPSHOT = struct.Struct("<i16siq?")


def start_ready(process):
    timing = {}
    start = probe.ticks()
    while process.poll() is None:
        for key, style, title in (("fence", "DeskKit.DesktopFence", "↗ 性能映射格"),
                                  ("tray", "DeskKit.Tray", None), ("note", "DeskKit.Note", TITLE)):
            found = process_windows(process.pid, style, title)
            if found and key not in timing:
                timing[key] = round(probe.milliseconds(start, probe.ticks()), 2)
        dialogs = picture.error_dialogs(process.pid)
        if dialogs:
            return None, None, timing, dialogs
        tray = process_windows(process.pid, "DeskKit.Tray")
        note = process_windows(process.pid, "DeskKit.Note", TITLE)
        if tray and note and probe.visible(note[0]) and installed.icon_state() == HIDDEN:
            ready = c.c_size_t()
            if probe.respond(tray[0], 0, 0, 0, 2, 250, c.byref(ready)):
                return tray[0], note[0], timing, []
        if probe.milliseconds(start, probe.ticks()) > 10000:
            break
        time.sleep(0.015)
    return None, None, timing, picture.error_dialogs(process.pid)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--sha256", required=True)
    parser.add_argument("--diagnostic", action="store_true")
    parser.add_argument("--staging-boundaries", action="store_true")
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run in an isolated Windows Sandbox")
    local, roaming = map(Path, (os.environ["LOCALAPPDATA"], os.environ["APPDATA"]))
    app = local / "Programs" / "DeskKit" / "DeskKit.exe"
    data, cache = roaming / "DeskKit", local / "DeskKit"
    assert app.is_file() and not app.with_name("portable.flag").exists()
    assert sha256(app.read_bytes()).hexdigest() == args.sha256.lower()
    workspace = Path.home() / "DeskKitRecoveryRestartFixture"
    workspace.mkdir()
    desktop = workspace / "RedirectedDesktop"
    installed.redirect_desktop(desktop)
    for number in range(12):
        (desktop / f"z{number:02d}.txt").write_text("DeskKit recovery fixture", encoding="utf-8")
    installed.seed(app.with_name("deskkit-cli.exe"), data, desktop)
    installed.icon_list_ready(ORIGINAL)
    png = picture.fixture_png()
    dpi = probe.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    previous_guard = None
    previous_snapshot = None
    legacy = abandoned = unrelated = None
    legacy_lock = None
    failure = False
    try:
        with args.output.open("x", encoding="utf-8") as out:
            for round, mode in enumerate(("normal", "normal", "forced", "normal", "forced-clean", "normal"), 1):
                row = dict(trial=round, mode=mode)
                if args.staging_boundaries and round == 2:
                    legacy, abandoned, unrelated = (Path(str(previous_snapshot) + suffix)
                                                    for suffix in (".tmp", f".{uuid.uuid4().hex}.tmp", ".unrelated.tmp"))
                    for staging in (legacy, abandoned, unrelated):
                        staging.write_bytes(b"unpublished staging fixture")
                    create_file = probe.native(c.WinDLL("kernel32", use_last_error=True), "CreateFileW", w.HANDLE,
                                               w.LPCWSTR, w.DWORD, w.DWORD, c.c_void_p, w.DWORD, w.DWORD, w.HANDLE)
                    legacy_lock = create_file(str(legacy), 0x80000000, 0, None, 3, 0x80, None)
                    assert legacy_lock != w.HANDLE(-1).value, c.get_last_error()
                with subprocess.Popen([app], cwd=app.parent) as process:
                    guard = None
                    try:
                        tray, note, timing, dialogs = start_ready(process)
                        row.update(pid=process.pid, milestones_ms=timing, dialogs=dialogs)
                        if not tray:
                            failure = True
                            row["diagnostic"] = sorted(path.read_text(encoding="utf-8")
                                                       for path in cache.glob("startup-error-*.txt"))
                            break
                        if previous_guard:
                            assert probe.wait(previous_guard, 6000) == 0
                            old_code = w.DWORD()
                            assert probe.exit_code(previous_guard, c.byref(old_code)) and old_code.value == 0
                            row["previous_guard_exit"] = old_code.value
                            probe.close_handle(previous_guard)
                            previous_guard = None
                        guard_pid, = probe.guard_ids(process.pid)
                        guard = probe.open_process(0x00100400, False, guard_pid)
                        assert guard, guard_pid
                        found, = cache.glob("icon-recovery-*.bin")
                        version, token, owner, created, hidden = SNAPSHOT.unpack(found.read_bytes())
                        assert version == 1 and owner == process.pid and created > 0 and not hidden
                        previous_snapshot = found
                        remaining = set(cache.glob("icon-recovery-*.tmp"))
                        if args.staging_boundaries and round >= 2:
                            assert unrelated in remaining and abandoned not in remaining
                            remaining.remove(unrelated)
                            if round == 2:
                                assert remaining == {legacy}
                                probe.close_handle(legacy_lock)
                                legacy_lock = None
                                assert legacy.read_bytes() == b"unpublished staging fixture"
                                remaining.remove(legacy)
                                row["locked_legacy_bypassed"] = True
                            else:
                                assert legacy not in remaining
                            row["abandoned_token_staging_removed"] = True
                            row["unrelated_staging_preserved"] = True
                        assert not remaining, remaining
                        row.update(guard=guard_pid, snapshot_owner=owner, snapshot_token=token.hex(),
                                   icons_during=installed.icon_state())
                        if round == 1:
                            row["paste_ms"] = picture.paste_picture(note, data, png)
                        else:
                            assert text(child(note, 303)) == "查看图片 1/1"
                        row["picture"] = picture.observe_note(note, True)
                        if mode.startswith("forced"):
                            process.kill()
                            assert process.wait(timeout=5) != 0
                        else:
                            assert probe.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
                        row["exit_code"] = process.returncode
                        if mode == "forced":
                            previous_guard, guard = guard, None
                        else:
                            assert probe.wait(guard, 6000) == 0
                            code = w.DWORD()
                            assert probe.exit_code(guard, c.byref(code)) and code.value == 0
                            installed.icon_list_ready(ORIGINAL)
                            assert not list(cache.glob("icon-recovery-*.bin"))
                            row.update(guard_exit=code.value, icons_after=installed.icon_state())
                    finally:
                        if process.poll() is None:
                            process.kill()
                            process.wait()
                        if guard:
                            probe.wait(guard, 6000)
                            probe.close_handle(guard)
                        if failure:
                            installed.icon_list_ready(ORIGINAL)
                            row["icons_after_cleanup"] = installed.icon_state()
                        print(json.dumps(row, ensure_ascii=False), file=out, flush=True)
    finally:
        if legacy_lock:
            probe.close_handle(legacy_lock)
        if previous_guard:
            probe.wait(previous_guard, 6000)
            probe.close_handle(previous_guard)
        probe.probe["set_dpi"](dpi)
    assert args.diagnostic or not failure, "Installed recovery restart failed; see raw startup diagnostic"


if __name__ == "__main__":
    main()
