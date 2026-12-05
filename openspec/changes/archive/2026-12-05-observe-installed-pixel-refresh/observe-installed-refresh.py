"""Run an existing normal-MSI workflow with refresh observations enabled."""
from functools import partial
from importlib import import_module
from pathlib import Path
import runpy
import sys


def main():
    workflow = Path(sys.argv.pop(1))
    installed = import_module("installed-desktop-performance")
    installed.refresh_pixels = partial(installed.refresh_pixels, observe=True)
    runpy.run_path(str(workflow), run_name="__main__")


if __name__ == "__main__":
    main()
