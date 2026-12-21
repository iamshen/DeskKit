"""Publish the win-x64 native products and assemble a portable release ZIP."""
import argparse
import hashlib
from pathlib import Path
import subprocess
import sys
import tempfile
from zipfile import ZIP_DEFLATED, ZipFile


def package(output: Path) -> None:
    root = Path(__file__).resolve().parents[1]
    output.parent.mkdir(parents=True, exist_ok=True)
    # Staging next to the destination keeps the final replace on one volume.
    with tempfile.TemporaryDirectory(prefix=".deskkit-package-", dir=output.parent) as directory:
        staging = Path(directory)
        payload = {}
        for project in ("DeskKit.App", "DeskKit.Cli"):
            published = staging / project
            subprocess.run(["dotnet", "publish", str(root / "src" / project), "-c", "Release",
                            "-r", "win-x64", "-o", str(published)], cwd=root, check=True)
            for file in published.iterdir():
                if file.suffix.lower() == ".pdb":
                    continue
                if not file.is_file():
                    raise ValueError(f"Unexpected publish entry: {file.name}")
                if file.name in payload and payload[file.name].read_bytes() != file.read_bytes():
                    raise ValueError(f"Conflicting publish outputs: {file.name}")
                payload[file.name] = file
        required = {"DeskKit.exe", "DeskKit.Guard.exe", "deskkit-cli.exe", "e_sqlite3.dll"}
        missing = required.difference(payload)
        if missing:
            raise ValueError(f"Missing release files: {sorted(missing)}")
        # Rebuild only after both AOT publishes agree on the native dependency.
        sqlite = staging / "sqlite"
        subprocess.run([root / "scripts/sqlite/build.cmd", sys.executable, payload["e_sqlite3.dll"], sqlite],
                       cwd=root, check=True)
        payload["e_sqlite3.dll"] = sqlite / "e_sqlite3.dll"
        archive = staging / "release.zip"
        with ZipFile(archive, "w", ZIP_DEFLATED, compresslevel=9) as bundle:
            for name, file in sorted(payload.items()):
                bundle.write(file, name)
            bundle.writestr("portable.flag", b"")
        with ZipFile(archive) as bundle:
            if bundle.testzip() is not None:
                raise ValueError("Release archive failed CRC verification")
        archive.replace(output)
    print(f"{output} ({output.stat().st_size:,} bytes, SHA256 {hashlib.sha256(output.read_bytes()).hexdigest()})")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path,
                        default=Path(__file__).resolve().parents[1] / "publish/DeskKit-win-x64-portable.zip")
    package(parser.parse_args().output.resolve())
