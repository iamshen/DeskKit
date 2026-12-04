"""Configure a disposable normal host without taking over the user's Explorer icons."""
import json

def prepare_empty_layout(folder):
    data = folder / "data"
    data.mkdir()
    layout = {"version": 2, "displays": [{"device_id": "smoke", "resolution": {"width": 1920, "height": 1080},
                                           "fences": []}]}
    (data / "layout.json").write_text(json.dumps(layout), encoding="utf-8")
