"""Verify DeskKit user MSI and runtime shell registration in a disposable Windows Sandbox."""
import argparse
import ctypes as c
import hashlib
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import sys
import winreg
from zipfile import ZipFile

from calendar_window import child, is_window, owned, send
from settings_window import GENERAL, select_page

mouse = import_module("explorer-desktop-menu-sandbox")
probe = mouse.probe
RUN_KEY = r"Software\Microsoft\Windows\CurrentVersion\Run"
NATIVE_FILES = ("DeskKit.exe", "DeskKit.Guard.exe", "deskkit-cli.exe", "e_sqlite3.dll")
ABSENT = {"startup": None, "desktop_group": False, "desktop_commands": {}}


def msi(package, action, log, expected=0, properties=()):
    process = subprocess.run(["msiexec.exe", action, package, "/qn", "/norestart", "/l*v", log, *properties],
                             creationflags=subprocess.CREATE_NO_WINDOW, timeout=90)
    if expected is not None:
        assert process.returncode == expected, (action, package.name, process.returncode)
    return process.returncode


def registrations():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY) as registry:
            startup = winreg.QueryValueEx(registry, "DeskKit")[0]
    except FileNotFoundError:
        startup = None
    group = mouse.REGISTRATION
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, group + r"\ExtendedSubCommandsKey\Shell") as verbs:
            commands = {}
            size = winreg.QueryInfoKey(verbs)[0]
            for index in range(size):
                name = winreg.EnumKey(verbs, index)
                with winreg.OpenKey(verbs, name + r"\command") as command:
                    commands[name] = winreg.QueryValueEx(command, "")[0]
    except FileNotFoundError:
        commands = {}
    return {"startup": startup, "desktop_group": mouse.registration_exists(), "desktop_commands": commands}


def installed_commands(app):
    current = registrations()
    assert current["startup"] == f'"{app}"', current
    assert current["desktop_group"] and mouse.registered_for(app), current
    assert len(current["desktop_commands"]) in (8, 10)
    assert all(command.startswith(f'"{app}" --desktop-menu-action ') for command in current["desktop_commands"].values())
    return current


def set_shell_options(app, enabled):
    with subprocess.Popen([app], cwd=app.parent) as process:
        tray = owned(process, "DeskKit.Tray")
        try:
            assert probe.post(tray, 0x111, 12, 0)
            dialog = owned(process, "#32770", "设置中心")
            select_page(dialog, GENERAL)
            startup, menu, save = (child(dialog, control) for control in (104, 148, 1))
            probe.wait_for(lambda: all(probe.visible(window) for window in (dialog, startup, menu, save)),
                           "Installed Settings controls did not appear")
            for control in (startup, menu):
                if send(control, 0xF0, 0, 0) != int(enabled):
                    mouse.click(control)
                probe.wait_for(lambda: send(control, 0xF0, 0, 0) == int(enabled), "Click did not change the option")
            mouse.click(save)
            probe.wait_for(lambda: not is_window(dialog), "Installed Settings did not save")
            if enabled:
                installed_commands(app)
            else:
                assert registrations() == ABSENT
            assert probe.post(tray, 0x111, 2, 0) and process.wait(7) == 0
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()


def seed_data(data, cli):
    data.mkdir()
    (data / "layout.json").write_text('{"version":2,"displays":[{"device_id":"fixture","resolution":{"width":1920,"height":1080},"fences":[]}]}',
                                    encoding="utf-8")
    (data / "settings.json").write_text('{"search":{"index_roots":[]},"future":17}', encoding="utf-8")
    subprocess.run([cli, "--note", data, "add", "用户数据保留", "MSI uninstall fixture"], check=True, capture_output=True)


def file_hashes(root):
    return {str(file.relative_to(root)): hashlib.sha256(file.read_bytes()).hexdigest()
            for file in sorted(root.rglob("*")) if file.is_file()}


def run_baseline(args, app, data):
    assert not app.exists() and not data.exists()
    msi(args.msi, "/i", args.output.parent / "base-install.log")
    assert all((app.parent / name).is_file() for name in NATIVE_FILES)
    seed_data(data, app.with_name("deskkit-cli.exe"))
    set_shell_options(app, True)
    enabled = installed_commands(app)
    saved = file_hashes(data)
    assert len(saved) >= 3
    msi(args.msi, "/x", args.output.parent / "base-uninstall.log")
    assert not app.exists() and saved == file_hashes(data)
    remaining = registrations()
    return dict(before=enabled, after=remaining, payload_removed=True, app_data_unchanged=True,
                app_data_hashes=saved, old_targets_left=remaining == enabled)


def run_candidate(args, app, data):
    assert not app.exists() and not data.exists()
    assert registrations() == ABSENT
    msi(args.msi, "/i", args.output.parent / "fixed-install.log")
    assert all((app.parent / name).is_file() for name in NATIVE_FILES)
    seed_data(data, app.with_name("deskkit-cli.exe"))
    set_shell_options(app, True)
    enabled = installed_commands(app)
    saved = file_hashes(data)
    assert len(saved) >= 3

    msi(args.upgrade, "/i", args.output.parent / "fixed-upgrade.log")
    assert all((app.parent / name).is_file() for name in NATIVE_FILES)
    upgraded = registrations()
    assert upgraded == enabled and saved == file_hashes(data), upgraded
    msi(args.upgrade, "/x", args.output.parent / "fixed-uninstall.log")
    removed = registrations()
    assert removed == ABSENT, removed
    assert not app.exists() and saved == file_hashes(data)

    msi(args.upgrade, "/i", args.output.parent / "fixed-reinstall.log")
    if mouse.registration_exists():
        set_shell_options(app, False)
    portable = Path.home() / "DeskKit different copy"
    portable.mkdir()
    with ZipFile(args.portable) as package:
        assert set(package.namelist()) == {*NATIVE_FILES, "portable.flag"}
        package.extractall(portable)
    portable_app = portable / "DeskKit.exe"
    portable_data = portable / "data"
    seed_data(portable_data, portable_app.with_name("deskkit-cli.exe"))
    set_shell_options(portable_app, True)
    portable_before = installed_commands(portable_app)
    portable_saved = file_hashes(portable_data)
    group_commands = mouse.REGISTRATION + r"\ExtendedSubCommandsKey\Shell"
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, group_commands + r"\99.installed-fixture\command") as current:
        winreg.SetValueEx(current, "", 0, winreg.REG_SZ, f'"{app}" --desktop-menu-action new-note')
    msi(args.upgrade, "/x", args.output.parent / "fixed-uninstall-other-copy.log")
    portable_after = registrations()
    assert portable_before == portable_after and not app.exists() and portable_app.exists(), portable_after
    assert saved == file_hashes(data) and portable_saved == file_hashes(portable_data)
    set_shell_options(portable_app, False)
    msi(args.upgrade, "/i", args.output.parent / "fixed-missing-file-install.log")
    set_shell_options(app, True)
    app.unlink()  # Exact installed path in the disposable guest.
    msi(args.upgrade, "/x", args.output.parent / "fixed-missing-file-uninstall.log")
    assert registrations() == ABSENT and saved == file_hashes(data)
    assert not any((app.parent / name).exists() for name in NATIVE_FILES)

    rollback = verify_rollback(args, app, data, saved) if args.rollback else None
    return dict(before_upgrade=enabled, after_upgrade=upgraded, after_owned_uninstall=removed,
                portable_before_uninstall=portable_before, portable_after_uninstall=portable_after,
                mixed_owned_action_removed=True, installed_payload_removed=True,
                portable_executable_and_data_unchanged=True, owned_app_data_unchanged=True,
                missing_executable_uninstall_exit=0, missing_executable_after=ABSENT, rollback=rollback,
                app_data_hashes=saved, upgraded_msi_sha256=hashlib.sha256(args.upgrade.read_bytes()).hexdigest())


def verify_rollback(args, app, data, saved):
    msi(args.rollback, "/i", args.output.parent / "rollback-install.log")
    set_shell_options(app, True)
    before = installed_commands(app)
    exit_code = msi(args.rollback, "/x", args.output.parent / "rollback-forced.log", expected=1603,
                    properties=("DESKKITFAILUNINSTALL=1",))
    after = installed_commands(app)
    assert before == after and all((app.parent / name).is_file() for name in NATIVE_FILES)
    assert saved == file_hashes(data)
    msi(args.rollback, "/x", args.output.parent / "rollback-retry.log")
    assert registrations() == ABSENT and not app.exists() and saved == file_hashes(data)
    return dict(failed_uninstall_exit=exit_code, registry_unchanged=before == after,
                payload_restored=True, retry_uninstall_exit=0)


def probe_missing_executable(args, app, data):
    msi(args.msi, "/i", args.output.parent / "missing-install.log")
    seed_data(data, app.with_name("deskkit-cli.exe"))
    set_shell_options(app, True)
    installed_commands(app)
    saved = file_hashes(data)
    app.unlink()
    exit_code = msi(args.msi, "/x", args.output.parent / "missing-uninstall.log", expected=None)
    return dict(uninstall_exit=exit_code, after=registrations(), data_kept=saved == file_hashes(data),
                cli_left=app.with_name("deskkit-cli.exe").exists())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--msi", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--probe-missing", action="store_true")
    parser.add_argument("--rollback", type=Path, help="Test-only MSI with an injectable deferred failure")
    parser.add_argument("--upgrade", type=Path, help="Run the fix verification against this second MSI")
    parser.add_argument("--portable", type=Path, help="Portable ZIP used to test a distinct copy")
    args = parser.parse_args()
    if bool(args.upgrade) != bool(args.portable):
        parser.error("--upgrade and --portable must be supplied together")
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Use an isolated Windows Sandbox profile")
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "DeskKit" / "DeskKit.exe"
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    previous_dpi = probe.probe["set_dpi"](c.c_void_p(-4))
    assert previous_dpi
    try:
        run = probe_missing_executable if args.probe_missing else run_candidate if args.upgrade else run_baseline
        evidence = run(args, app, data)
        with args.output.open("x", encoding="utf-8") as output:
            print(json.dumps(dict(build=sys.getwindowsversion().build, installed=str(app),
                                  msi_sha256=hashlib.sha256(args.msi.read_bytes()).hexdigest(), **evidence),
                             ensure_ascii=False), file=output)
    finally:
        probe.probe["set_dpi"](previous_dpi)


if __name__ == "__main__":
    main()
