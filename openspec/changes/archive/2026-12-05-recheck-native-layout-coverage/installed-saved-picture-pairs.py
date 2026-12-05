"""Run the existing paired-install probe with a saved image restored at startup."""
from importlib import import_module
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

paired = import_module("paired-installed-desktop")
image = import_module("installed-image-note-performance")
installed = paired.installed

seed_text = installed.seed
measure_four = installed.measure


def seed(cli, data, desktop):
    seed_text(cli, data, desktop)
    note, = json.loads(subprocess.check_output([cli, "--note", data, "list"], encoding="utf-8"))
    insert = image.fixture_png()
    with TemporaryDirectory(prefix="DeskKit-layout-picture-") as temp:
        source = Path(temp) / "fixture.png"
        source.write_bytes(insert)
        subprocess.run([cli, "--note", data, "attach", note["Id"], source], check=True, capture_output=True)
    saved, = image.stored_images(data)
    assert saved.read_bytes() == insert


def observe(note):
    pixels = image.observe_note(note, True)
    assert pixels["center_hits_note"]
    return pixels


def measure(*args, **options):
    return measure_four(*args, **options, inspect_restored_note=observe)


if __name__ == "__main__":
    installed.seed = seed
    installed.measure = measure
    paired.main()
