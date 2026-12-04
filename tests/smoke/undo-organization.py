"""Undo organization in an actual AOT tray across restart, preserving independent edits."""
from importlib import import_module
import json
from pathlib import Path
import tempfile
from calendar_window import send

rules = import_module("rules-policy")
with tempfile.TemporaryDirectory() as tmp:
    profile = Path(tmp)
    desktop = profile / "desktop"
    desktop.mkdir()
    source = desktop / "文件.txt"
    source.write_text("原文件", encoding="utf8")
    path = profile / "layout.json"
    fence = dict(id="original", title="原格子", rect=dict(x=50,y=100,width=230,height=200), tabs=[])
    original = dict(version=2,displays=[dict(device_id="fixture",resolution=dict(width=1920,height=1080),fences=[fence])])
    path.write_text(json.dumps(original), encoding="utf8")
    def organize(proc, tray):
        send(tray, 0x111, 6, 0)
        rules.wait_for(lambda: ("DeskKit.DesktopFence", "文档") in rules.windows(proc.pid))
        first = path.read_bytes()
        send(tray, 0x111, 6, 0)
        assert path.read_bytes() == first
    rules.run(profile, desktop, organize)
    saved = json.loads(path.read_text(encoding="utf8"))
    saved["theme"] = {"mode":"dark"}
    path.write_text(json.dumps(saved), encoding="utf8")
    def undo(proc, tray):
        send(tray, 0x111, 60, 0)
        wins = rules.windows(proc.pid)
        assert ("DeskKit.DesktopFence", "文档") not in wins and ("DeskKit.DesktopFence", "原格子") in wins
        assert json.loads(path.read_text(encoding="utf8")) == dict(original, theme={"mode":"dark"})
    rules.run(profile, desktop, undo)
    def later_edit(proc, tray):
        organize(proc, tray)
        send(tray, 0x111, 3, 0)
        before = path.read_bytes()
        assert ("DeskKit.DesktopFence", "新建格子") in rules.windows(proc.pid)
        send(tray, 0x111, 60, 0)
        assert before == path.read_bytes()
    rules.run(profile, desktop, later_edit)
    assert source.read_text(encoding="utf8") == "原文件"
    print("PASS: tray undo across restart; repeat, prior layout, theme, later fence and source file preserved")
