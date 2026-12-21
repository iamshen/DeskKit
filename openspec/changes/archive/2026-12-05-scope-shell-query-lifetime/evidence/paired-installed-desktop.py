"""Install alternating DeskKit MSI variants and measure actual Windows desktop takeover."""
import argparse
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess
import sys
import winreg

from working_set_pages import pages

installed = import_module("installed-desktop-performance")


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def change_installation(operation, package, log):
    result = subprocess.run(["msiexec.exe", operation, package, "/qn", "/norestart", "/l*v", log],
                            creationflags=subprocess.CREATE_NO_WINDOW, timeout=45)
    assert result.returncode == 0, f"MSI {operation} returned {result.returncode}; see {log.name}"


menu_group = r"Software\Classes\DesktopBackground\Shell\DeskKit.DesktopMenu"
menu_submenu = menu_group + r"\ExtendedSubCommandsKey\Shell"

def seed_stale_menu(app):
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, menu_group) as group:
        winreg.SetValueEx(group, "DeskKitRegistration", 0, winreg.REG_DWORD, 1)
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, menu_submenu + r"\01.organize\command") as anchor:
        winreg.SetValueEx(anchor, "", 0, winreg.REG_SZ, f'"{app}" --desktop-menu-action organize')

def read_updated_menu():
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, menu_submenu) as group:
        return sorted(winreg.EnumKey(group,index) for index in range(winreg.QueryInfoKey(group)[0]))

def measure_variant(variant, pair, packages, metadata, app, data, cache, desktop, workspace, report_parent):
    package = packages[variant]
    prefix = f"{pair}-{variant}"
    assert not app.exists() and not data.exists() and not cache.exists()
    change_installation("/i", package, report_parent / f"{prefix}-install.log")
    try:
        cli = app.with_name("deskkit-cli.exe")
        assert app.is_file() and cli.is_file() and not app.with_name("portable.flag").exists()
        app_digest = digest(app)
        package_digest = digest(package)
        assert app_digest == metadata[variant]["exe_sha256"]
        assert package_digest == metadata[variant]["msi_sha256"]
        sqlite_digest = digest(app.with_name("e_sqlite3.dll"))
        assert sqlite_digest == metadata[variant]["sqlite_sha256"]
        assert digest(cli) == metadata[variant]["cli_sha256"]
        assert digest(app.with_name("DeskKit.Guard.exe")) == metadata[variant]["guard_sha256"]
        installed.seed(cli, data, desktop)
        (data / "settings.json").write_text('{"search":{"prefer_everything":false}}', encoding="utf-8")
        if pair % 2 == 0:
            seed_stale_menu(app)
        row = installed.measure(app, cli, cache, desktop, terminate=pair % 2 == 0,
                                capture_pages=pages, capture_window_phases=False, verify_shell_menu=True)
        for stage in ("first_idle", "combined_visible"):
            attributed = row["page_samples"][stage]
            assert attributed["host"]["image_classes"]["deskkit_image"] > 0
            assert attributed["guard"]["image_classes"]["deskkit_image"] > 0
        if pair % 2 == 0:
            row["updated_desktop_menu"] = read_updated_menu()
            assert len(row["updated_desktop_menu"]) == 8, row["updated_desktop_menu"]
        data.rename(workspace / f"{prefix}-data")
        cache.rename(workspace / f"{prefix}-cache")
        return dict(pair=pair, variant=variant, windows_build=sys.getwindowsversion().build,
                    exe_sha256=app_digest, msi_sha256=package_digest, sqlite_sha256=sqlite_digest, **row)
    finally:
        change_installation("/x", package, report_parent / f"{prefix}-uninstall.log")
        assert not app.exists()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("baseline", "candidate", "metadata", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--pairs", type=int, default=3)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run in an isolated Windows Sandbox")
    assert args.pairs >= 2
    packages = {name: getattr(args, name) for name in ("baseline", "candidate")}
    metadata = json.loads(args.metadata.read_text(encoding="utf-8-sig"))
    roaming, local = (Path(os.environ[key]) for key in ("APPDATA", "LOCALAPPDATA"))
    data, cache = roaming / "DeskKit", local / "DeskKit"
    app = local / "Programs" / "DeskKit" / "DeskKit.exe"
    workspace = Path.home() / "DeskKitNativeLayoutPairFixture"
    workspace.mkdir()
    desktop = workspace / "RedirectedDesktop"
    installed.redirect_desktop(desktop)
    for number in range(12):
        (desktop / f"z{number:02d}.txt").write_text("DeskKit Windows Sandbox fixture", encoding="utf-8")
    previous_dpi = installed.probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous_dpi
    failures = []
    try:
        with args.output.open("x", encoding="utf-8") as report:
            for pair in range(1, args.pairs + 1):
                order = ("baseline", "candidate") if pair % 2 else ("candidate", "baseline")
                for variant in order:
                    print(f"Running pair {pair}, {variant}", file=sys.stderr, flush=True)
                    row = measure_variant(variant, pair, packages, metadata, app, data, cache, desktop,
                                          workspace, args.output.parent)
                    encoded = json.dumps(row, ensure_ascii=False)
                    print(encoded, file=report, flush=True)
                    print(encoded, flush=True)
                    if row["usable_observed_ms"] >= 500 or len(row["refresh"]) != 4 or not all(
                        update.get("worker_state_verified") and update.get("pixel_budget_met")
                        for update in row["refresh"]
                    ):
                        failures.append((pair, variant))
    finally:
        installed.probe.probe["set_dpi"](previous_dpi)
    assert not failures, f"Startup/refresh thresholds exceeded: {failures}"
    print("PASS: paired MSI installs, normal/forced recovery, four visible windows and pixel refresh")


if __name__ == "__main__":
    main()
