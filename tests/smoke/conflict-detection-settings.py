"""Verify the conflict preference with a temporary portable host and synthetic conflict."""
import ctypes as c
import json
import os
import shutil
import subprocess
import tempfile
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path

from calendar_window import child, owned, publish, root, send
from portable_fixture import prepare_empty_layout
from settings_window import GENERAL, select_page

policy = import_module("rules-policy")
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
SWITCH = 150
CONFLICT = ("#32770", "DeskKit · 桌面工具冲突")


def start_fixture(folder):
    source = folder / "ConflictFixture.cs"
    source.write_text(
        'using System.Reflection;\n[assembly: AssemblyProduct("Coodesker")]\n'
        'internal static class Fixture { public static void Main() { System.Threading.Thread.Sleep(30000); } }\n',
        encoding="utf-8-sig")
    output = folder / "coodesker-x64.exe"
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    subprocess.run([csc, "/nologo", "/target:winexe", f"/out:{output}", source], check=True)
    return subprocess.Popen([output])


def stop(proc):
    if proc.poll() is None:
        proc.terminate()
        proc.wait()


def set_preference(app, settings, initial, next_value):
    process = subprocess.Popen([app])
    try:
        tray = owned(process, "DeskKit.Tray")
        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(process, "#32770", "设置中心")
        select_page(dialog, GENERAL)
        switch = child(dialog, SWITCH)
        assert send(switch, 0xf0, 0, 0) == initial
        original = settings.read_bytes()
        send(switch, 0xf1, next_value, 0)
        policy.close(process, dialog, 2)
        assert settings.read_bytes() == original

        assert policy.post(tray, 0x111, 12, 0)
        dialog = owned(process, "#32770", "设置中心")
        select_page(dialog, GENERAL)
        switch = child(dialog, SWITCH)
        assert send(switch, 0xf0, 0, 0) == initial
        send(switch, 0xf1, next_value, 0)
        policy.close(process, dialog, 1)
        assert json.loads(settings.read_text(encoding="utf-8")) == {
            "search": {"index_roots": []}, "desktop": {"future": 7, "detect_conflicts": bool(next_value)}}
        assert policy.post(tray, 0x111, 2, 0)
        assert process.wait(5) == 0
    finally:
        stop(process)


with tempfile.TemporaryDirectory(prefix="DeskKit-conflict-settings-") as temp:
    folder = Path(temp)
    prepare_empty_layout(folder)
    (folder / "portable.flag").touch()
    app = folder / "DeskKit.exe"
    shutil.copyfile(exe, app)
    for dll in exe.parent.glob("*.dll"):
        shutil.copyfile(dll, folder / dll.name)
    settings = folder / "data" / "settings.json"
    settings.write_text('{"search":{"index_roots":[]},"desktop":{"future":7}}', encoding="utf-8")

    set_preference(app, settings, 1, 0)
    fixture = start_fixture(folder)
    try:
        # Leave the same conflict running for both startup paths.
        set_preference(app, settings, 0, 1)
        process = subprocess.Popen([app])
        try:
            dialog = policy.wait_for(lambda: policy.windows(process.pid).get(CONFLICT))
            assert policy.post(dialog, 0x10, 0, 0)
            assert process.wait(5) == 10
        finally:
            stop(process)
        assert fixture.poll() is None
    finally:
        stop(fixture)
print("native_conflict_setting=True defaults_enabled=True cancel=True disabled_mount=True reenabled_blocks=True synthetic_process_preserved=True")
