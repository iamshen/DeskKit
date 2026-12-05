"""Compare settings in alternating user MSI installs in Windows Sandbox."""
import argparse
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import sys

from calendar_window import owned
from compare_settings_pages import check_geometry, measure, post, wait


installed = import_module("installed-desktop-performance")
change_installation = import_module("paired-installed-desktop").change_installation


def measure_installed(package, app, home, desktop, pair, variant, output, initial_icons):
    prefix = f"{pair}-{variant}"
    change_installation("/i", package, output / f"{prefix}-install.log")
    try:
        assert app.is_file() and not app.with_name("portable.flag").exists()
        assert app.with_name("deskkit-cli.exe").is_file()
        samples = {}
        data = Path(os.environ["APPDATA"]) / "DeskKit"
        cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"

        def prepare(process, tray):
            installed.icon_list_ready({"preference_hidden": True, "list_visible": False})
            owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
            owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
            for command, kind in ((7, "待办"), (10, "桌面月历")):
                assert post(tray, 0x111, command, 0)
                owned(process, "#32770", kind, descendants=True)

        for scenario in ("general", "all"):
            assert not data.exists() and not cache.exists()
            cli = app.with_name("deskkit-cli.exe")
            installed.seed(cli, data, desktop)
            samples[scenario] = measure([app], scenario == "all", prepare)
            installed.icon_list_ready(initial_icons)
            data.rename(home / f"{prefix}-{scenario}-data")
            cache.rename(home / f"{prefix}-{scenario}-cache")
        return dict(samples=samples, exe_sha256=sha256(app.read_bytes()).hexdigest(),
                    msi_sha256=sha256(package.read_bytes()).hexdigest(), recovered_icons=True)
    finally:
        change_installation("/x", package, output / f"{prefix}-uninstall.log")
        assert not app.exists()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run in an isolated Windows Sandbox")

    home = Path.home() / "DeskKitSettingsFixture"
    home.mkdir()
    desktop = home / "Desktop"
    installed.redirect_desktop(desktop)
    for i in range(12):
        (desktop / f"fixture-{i}.txt").write_text("DeskKit settings fixture", encoding="utf8")
    initial_icons = wait(installed.icon_state, "Explorer's native list did not appear")
    assert initial_icons == {"preference_hidden": False, "list_visible": True}, initial_icons
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "DeskKit" / "DeskKit.exe"
    packages = {"baseline": args.baseline, "candidate": args.candidate}
    comparison = []
    print(f"Guest: build {sys.getwindowsversion().build}, Python {sys.version.split()[0]}", flush=True)
    for pair in (1, 2):
        order = tuple(packages) if pair == 1 else tuple(reversed(packages))
        item = {"pair": pair, "windows_build": sys.getwindowsversion().build}
        for variant in order:
            print(f"Running installed pair {pair}, {variant}", flush=True)
            item[variant] = measure_installed(packages[variant], app, home, desktop, pair, variant,
                                              args.output.parent, initial_icons)
        comparison.append(item)
        args.output.write_text(json.dumps(comparison, ensure_ascii=False, indent=2), encoding="utf8")
        for scenario in ("general", "all"):
            check_geometry({name: item[name]["samples"][scenario] for name in packages})
    print("PASS: paired user MSIs, native settings geometry on each page, close and Explorer recovery")


if __name__ == "__main__":
    main()
