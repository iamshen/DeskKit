"""Alternate two default-enabled DeskKit binaries against the exact same M2 fixture."""

import argparse
from ctypes import wintypes as w
import json
import os
from pathlib import Path
import runpy
import subprocess
import sys
from types import SimpleNamespace


def msi(option, package, log):
    subprocess.run(["msiexec.exe", option, package, "/qn", "/norestart", "/l*v", log], check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--scope", choices=("host", "installed"), required=True)
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--harness", type=Path, default=Path(__file__).with_name("minimal-fence-residency.py"))
    parser.add_argument("--cli", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    sys.path.insert(0, str(args.harness.parent))
    fixture = SimpleNamespace(**runpy.run_path(str(args.harness)))
    real = args.scope == "installed"
    if real:
        if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount" or args.cli:
            parser.error("The installed mode accepts two MSI packages, only in Windows Sandbox")
        app = Path(os.environ["LOCALAPPDATA"]) / "Programs/DeskKit/DeskKit.exe"
        cli = app.with_name("deskkit-cli.exe")
        data = Path(os.environ["APPDATA"]) / "DeskKit"
        cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
        assert not any(path.exists() for path in (app, data, cache))
        workspace = Path.home() / "M2-Conflict-Residency"
        workspace.mkdir()
        files = workspace / "RedirectedDesktop"
        fixture.installed.redirect_desktop(files)
        fixture.fill(files)
    else:
        cli = args.cli or args.baseline.with_name("deskkit-cli.exe")
        assert cli.is_file()

    programs = (("baseline", args.baseline), ("candidate", args.candidate))
    previous_dpi = fixture.probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous_dpi
    try:
        with args.output.open("x", encoding="utf-8") as output:
            for trial in range(1, 4):
                for mode, binary in (programs if trial % 2 else programs[::-1]):
                    if real:
                        assert not app.exists()
                        msi("/i", binary, args.output.with_name(f"{trial}-{mode}-install.log"))
                        assert app.is_file() and not app.with_name("portable.flag").exists()
                        fixture.seed(data, files, True)
                        record = fixture.measure(app, cli, data, cache, True, trial % 2 == 0)
                        data.rename(workspace / f"data-{trial}-{mode}")
                        cache.rename(workspace / f"cache-{trial}-{mode}")
                    else:
                        with fixture.portable_fixture(binary) as (copy, data, cache, files):
                            fixture.seed(data, files, True)
                            record = fixture.measure(copy, cli, data, cache, False, trial % 2 == 0)
                    record.update(trial=trial, revision=mode, conflict_scan=True, scope=args.scope,
                                  windows_build=sys.getwindowsversion().build)
                    print(json.dumps(record), file=output, flush=True)
                    print(trial, mode, record["working_set"]["total"], file=sys.stderr, flush=True)
                    if real and (trial, mode) != (3, "candidate"):
                        msi("/x", binary, args.output.with_name(f"{trial}-{mode}-remove.log"))
    finally:
        fixture.probe.probe["set_dpi"](previous_dpi)


if __name__ == "__main__":
    main()
