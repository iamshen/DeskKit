"""Distinguish picture-decode residency from the host's attachment-write residency."""
import argparse
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess

from working_set_pages import pages


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--sha256", required=True)
    args = parser.parse_args()
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        parser.error("Run in an isolated Windows Sandbox with clipboard redirection disabled")

    images = import_module("installed-image-note-performance")
    installer = images.installed
    native = installer.probe
    roaming, local = (Path(os.environ[key]) for key in ("APPDATA", "LOCALAPPDATA"))
    app, data, cache = local / "Programs/DeskKit/DeskKit.exe", roaming / "DeskKit", local / "DeskKit"
    cli = app.with_name("deskkit-cli.exe")
    digest = sha256(app.read_bytes()).hexdigest()
    assert digest == args.sha256.lower() and not app.with_name("portable.flag").exists()
    workspace = Path.home() / "DeskKitM5AttachmentOrigin"
    workspace.mkdir()
    desktop = workspace / "RedirectedDesktop"
    installer.redirect_desktop(desktop)
    for number in range(12):
        (desktop / f"z{number:02d}.txt").write_text("DeskKit Windows Sandbox fixture", encoding="utf8")
    png = images.fixture_png()
    source = workspace / "fixture.png"
    source.write_bytes(png)
    dpi = native.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    try:
        with args.output.open("x", encoding="utf8") as report:
            for pair in (1, 2):
                for origin in ("preloaded", "pasted") if pair == 1 else ("pasted", "preloaded"):
                    assert not data.exists() and not cache.exists()
                    print(f"Starting owner pair {pair}: {origin}", flush=True)
                    installer.seed(cli, data, desktop)
                    if origin == "preloaded":
                        notes = json.loads(subprocess.check_output([cli, "--note", data, "list"], encoding="utf8"))
                        saved = next(note for note in notes if note["Title"] == "测量启动便签")
                        subprocess.run([cli, "--note", data, "attach", saved["Id"], source], capture_output=True, check=True)
                    prepare = (lambda note: images.paste_picture(note, data, png)) if origin == "pasted" else None
                    record = installer.measure(app, cli, cache, desktop, terminate=pair % 2 == 0,
                                               capture_pages=pages, inspect_restored_note=lambda note: images.observe_note(note, True),
                                               prepare_restored_note=prepare)
                    attachment, = images.stored_images(data)
                    assert attachment.read_bytes() == png
                    assert record["restored_note"]["combined_visible"]["center_hits_note"]
                    row = dict(pair=pair, origin=origin, exe_sha256=digest, origin_sha256=sha256(png).hexdigest(),
                               **record)
                    print(json.dumps(row, ensure_ascii=False), file=report, flush=True)
                    data.rename(workspace / f"{pair}-{origin}-data")
                    cache.rename(workspace / f"{pair}-{origin}-cache")
    finally:
        native.probe["set_dpi"](dpi)


if __name__ == "__main__":
    main()
