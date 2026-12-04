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


def seed(cli, data, desktop):
    data.mkdir()
    fence = dict(id="files", title="性能映射格", rect=dict(x=570, y=118, width=320, height=410),
                 tabs=[dict(tab_id="root", target_path=str(desktop), is_mapped_folder=True)])
    layout = dict(version=2, theme=dict(mode="light", global_opacity=1),
                  displays=[dict(device_id="measure", resolution=dict(width=1920, height=1080), fences=[fence])])
    (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
    (data / "settings.json").write_text(json.dumps(
        {"search": {"index_roots": [str(desktop)], "prefer_everything": False}}), encoding="utf-8")
    for command in (
        ("--note", data, "add", "测量启动便签", "恢复与搜索测量"),
        ("--todo", data, "add", "default", "测量列表待办"),
    ):
        subprocess.run([cli, *command], check=True, capture_output=True)
    start = int((datetime.now() + timedelta(days=1)).timestamp())
    subprocess.run([cli, "--event", data, "add", "测量月历日程", str(start), str(start + 3600)],
                   check=True, capture_output=True)


def icon_list_ready(expected):
    return probe.wait_for(lambda: icon_state() == expected, f"Explorer icon state never reached {expected}", 8)


def measure(app, cli, cache, terminate):
    original = dict(preference_hidden=False, list_visible=True)
    hidden = dict(preference_hidden=True, list_visible=False)
    icon_list_ready(original)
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

            time.sleep(5)
            first_idle = probe.memory(process, guard)
            probe.close_panel(note)
            combined = probe.visible_widgets(process, guard, tray, fence, 5)
            assert icon_state() == hidden
            note = probe.owned(process, "DeskKit.Note", "便签", descendants=True)
            todo = probe.owned(process, "#32770", "待办", descendants=True)
            calendar = probe.owned(process, "#32770", "桌面月历", descendants=True)
            assert not any(probe.process_windows(process.pid, "#32770", name)
                           for name in ("桌匣快捷搜索", "设置中心"))
            geometry = {text(win): probe.bounds(win) for win in [fence, note, todo, calendar]}
            area = w.RECT()
            assert probe.system_info(0x30, 0, c.byref(area), 0)
            for left, top, right, bottom in geometry.values():
                assert area.left <= left < right <= area.right and area.top <= top < bottom <= area.bottom
            view = probe.Preview(process, fence)
            label, icon = view.capture()
            assert len(set(label)) > 4 and len(set(icon)) > 4, "Mapped fence did not render a filename and icon"
            dpi = probe.probe["window_dpi"](fence)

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
                        first_idle=first_idle, combined_visible=combined, bounds=geometry,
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
    try:
        with args.output.open("x", encoding="utf-8") as evidence:
            for round_number in range(1, args.rounds + 1):
                seed(cli, data, desktop)
                record = measure(app, cli, cache, terminate=round_number % 2 == 0)
                record.update(round=round_number, desktop_files=12, windows_build=sys.getwindowsversion().build)
                print(json.dumps(record, ensure_ascii=False), file=evidence, flush=True)
                data.rename(workspace / f"round-{round_number}-data")
                cache.rename(workspace / f"round-{round_number}-cache")
    finally:
        probe.probe["set_dpi"](previous_dpi)


if __name__ == "__main__":
    main()
