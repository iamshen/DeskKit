"""Enable the standard resident-page sampler in the installed text/image workflow."""
from functools import partial
from importlib import import_module
from working_set_pages import pages


if __name__ == "__main__":
    image_probe = import_module("installed-image-note-performance")
    image_probe.installed.measure = partial(image_probe.installed.measure, capture_pages=pages)
    image_probe.main()
