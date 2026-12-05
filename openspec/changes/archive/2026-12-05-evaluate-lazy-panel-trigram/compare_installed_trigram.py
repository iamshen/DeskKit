"""Measure the native search window with actual Alt+X in a disposable MSI session."""
import argparse
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import sys

from compare_lazy_trigram import SCENARIOS, compare, measure, seed, wait


installed = import_module("installed-desktop-performance")
physical = import_module("search-process-residency-sandbox")
change_installation = import_module("paired-installed-desktop").change_installation
original = {"preference_hidden": False, "list_visible": True}
hidden = {"preference_hidden": True, "list_visible": False}


def measure_variant(package, app, home, desktop, package_log, prefix):
    change_installation("/i", package, package_log / (prefix + "-install.log"))
    try:
        assert app.is_file() and not app.with_name("portable.flag").exists()
        data = Path(os.environ["APPDATA"]) / "DeskKit"
        cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
        layout = {"version": 2, "displays": [{"device_id": "measure", "resolution": {"width": 1920, "height": 1080},
                  "fences": [{"id": "files", "title": "搜索夹具", "rect": {"x": 570, "y": 118, "width": 320, "height": 410},
                              "tabs": [{"tab_id": "root", "target_path": str(desktop), "is_mapped_folder": True}]}]}]}

        def prepare(process):
            installed.icon_list_ready(hidden)
            wait(lambda: installed.probe.guard_ids(process.pid), "Missing recovery guard")

        def recover(_process):
            installed.icon_list_ready(original)
            assert not list(cache.glob("icon-recovery-*.bin"))

        observations = {}
        for large in (False, True):
            for scenario in SCENARIOS if large else SCENARIOS[:-1]:
                name = ("large" if large else "normal") + "-" + scenario
                assert not data.exists() and not cache.exists()
                seed(app.with_name("deskkit-cli.exe"), data, cache, large)
                (data / "layout.json").write_text(json.dumps(layout), encoding="utf8")
                observations[name] = measure([app], scenario, physical=physical, prepare=prepare, recover=recover)
                print(f"{prefix} {name}", flush=True)
                data.rename(home / f"{prefix}-{name}-data")
                cache.rename(home / f"{prefix}-{name}-cache")
        return {"samples": observations, "exe_sha256": sha256(app.read_bytes()).hexdigest(),
                "msi_sha256": sha256(package.read_bytes()).hexdigest()}
    finally:
        change_installation("/x", package, package_log / (prefix + "-uninstall.log"))
        assert not app.exists()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run in an isolated Windows Sandbox")
    assert sys.platform == "win32"
    home = Path.home() / "DeskKitLazyTrigramFixture"
    home.mkdir()
    desktop = home / "Desktop"
    installed.redirect_desktop(desktop)
    (desktop / "fixture.txt").write_text("DeskKit empty file-search scope", encoding="utf8")
    assert installed.icon_list_ready(original)
    app = Path(os.environ["LOCALAPPDATA"]) / "Programs" / "DeskKit" / "DeskKit.exe"
    packages = {"baseline": args.baseline, "candidate": args.candidate}
    report = []
    print(f"Guest {sys.getwindowsversion().build}, Python {sys.version.split()[0]}", flush=True)
    for pair in (1, 2):
        variants = tuple(packages) if pair == 1 else tuple(reversed(packages))
        record = {"pair": pair, "windows_build": sys.getwindowsversion().build}
        for variant in variants:
            record[variant] = measure_variant(packages[variant], app, home, desktop, args.output.parent, f"{pair}-{variant}")
        report.append(record)
        args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf8")
        for scenario, baseline in record["baseline"]["samples"].items():
            compare(baseline, record["candidate"]["samples"][scenario])
    print("PASS paired MSI native Alt+X, result order, focus, Escape and Explorer recovery", flush=True)


if __name__ == "__main__":
    main()
