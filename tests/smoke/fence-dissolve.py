"""Dissolve ordinary, category and mapped fences using isolated source directories."""
from importlib import import_module
import json
from pathlib import Path
import tempfile
from calendar_window import child, send

rules = import_module("rules-policy")
with tempfile.TemporaryDirectory() as tmp:
    profile = Path(tmp)
    desktop = profile / "desktop"
    mapped = profile / "mapped"
    for folder in (desktop, mapped):
        folder.mkdir()
        (folder / "保留.txt").write_text(folder.name, encoding="utf8")
    fences = []
    for index, (title, source, is_map) in enumerate([("分类", "desktop://category/fence-docs-01", False), ("磁盘", str(mapped), True)]):
        fences.append(dict(id=str(index), title=title, rect=dict(x=80+260*index, y=80, width=240, height=220),
                           tabs=[dict(tab_id="root", target_path=source, is_mapped_folder=is_map)]))
    path = profile / "layout.json"
    path.write_text(json.dumps(dict(version=2, displays=[dict(device_id="fixture", resolution=dict(width=1920,height=1080), fences=fences)])), encoding="utf8")

    def exercise(proc, tray):
        def window(title):
            return rules.wait_for(lambda: rules.windows(proc.pid).get(("DeskKit.DesktopFence", title)))
        def dissolve(title, confirm):
            assert rules.post(window(title), 0x111, 14, 0)
            key = ("#32770", "解散格子")
            dialog = rules.wait_for(lambda: rules.windows(proc.pid).get(key))
            send(child(dialog, 6 if confirm else 7), 0xf5, 0, 0)
            rules.wait_for(lambda: key not in rules.windows(proc.pid))
            if confirm:
                rules.wait_for(lambda: ("DeskKit.DesktopFence", title) not in rules.windows(proc.pid))
        previous = path.read_bytes()
        dissolve("分类", False)
        assert previous == path.read_bytes()
        dissolve("分类", True)
        window("桌面")
        window("↗ 磁盘")
        dissolve("↗ 磁盘", True)
        window("桌面")
        dissolve("桌面", True)
        assert not any(record["fences"] for record in json.loads(path.read_text(encoding="utf8"))["displays"])
    rules.run(profile, desktop, exercise)
    for folder in (desktop, mapped):
        assert (folder / "保留.txt").read_text(encoding="utf8") == folder.name
    print("PASS: cancel, category fallback, mapped and ordinary dissolution; both original files intact")
