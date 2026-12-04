"""Build the per-user win-x64 DeskKit MSI with WiX 4 and MSVC x64."""
import argparse
from pathlib import Path
from shutil import copyfile
import subprocess
import sys
import tempfile
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
PAYLOAD = {"DeskKit.exe", "DeskKit.Guard.exe", "deskkit-cli.exe", "e_sqlite3.dll"}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", required=True, help="MSI product version, e.g. 1.0.0")
    parser.add_argument("--portable", type=Path, help="Use an existing portable ZIP instead of publishing")
    parser.add_argument("--wix", default="wix", help="WiX 4 executable")
    parser.add_argument("--output", type=Path, default=ROOT / "publish/DeskKit-win-x64.msi")
    args = parser.parse_args()
    target = args.output.resolve()
    target.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=target.parent) as tmp:
        directory = Path(tmp)
        archive = args.portable
        if archive is None:
            archive = directory / "portable.zip"
            subprocess.run([sys.executable, ROOT / "scripts/package-portable.py", "--output", archive], check=True)
        with ZipFile(archive) as bundle:
            if sorted(bundle.namelist()) != sorted(PAYLOAD | {"portable.flag"}):
                raise ValueError("Unexpected portable payload; check installer file list")
            for name in PAYLOAD:
                bundle.extract(name, directory)
        cleanup = directory / "DeskKit.InstallerCleanup.dll"
        for source in ("build-installer-cleanup.cmd", "InstallerShellCleanup.c"):
            copyfile(ROOT / "scripts" / source, directory / source)
        subprocess.run(["cmd.exe", "/d", "/c", "build-installer-cleanup.cmd"], cwd=directory, check=True)
        msi = directory / "DeskKit.msi"
        subprocess.run([args.wix, "build", ROOT / "scripts/DeskKit.wxs", "-arch", "x64", "-d",
                        f"ProductVersion={args.version}", "-d", f"Payload={directory}", "-d", f"ShellCleanup={cleanup}",
                        "-intermediateFolder", directory / "obj", "-o", msi], check=True)
        msi.replace(target)
    print(target)


if __name__ == "__main__":
    main()
