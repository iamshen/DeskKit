"""Observe guard exit/restart without taking over the user's native desktop icons."""
from importlib import import_module
from pathlib import Path
import subprocess
import sys
from calendar_window import owned, child, send

probe = import_module("mounted-host-performance")
app = probe.root / "DeskKit.App" / probe.publish / "DeskKit.exe"
cli = Path(sys.argv[1]) if len(sys.argv) == 2 else probe.root / "DeskKit.Cli" / probe.publish / "deskkit-cli.exe"
preference = probe.desktop_icon_preference()
with probe.fixture(app, cli) as (home, files):
    proc = subprocess.Popen([home / "DeskKit.exe", "--measure-mounted-host"], cwd=home, stdout=subprocess.DEVNULL)
    try:
        tray = owned(proc, "DeskKit.Tray")
        fence = owned(proc, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
        prior = probe.wait_for(lambda: probe.guard_ids(proc.pid), "Missing first guard")
        assert probe.post(fence, 0x111, 14, 0)
        dialog = owned(proc, "#32770", "解散格子")
        send(child(dialog, 6), 0xf5, 0, 0)
        probe.wait_for(lambda: not probe.guard_ids(proc.pid), "Original guard did not exit")
        assert (files / "z00.txt").is_file()
        assert probe.post(tray, 0x111, 3, 0)
        owned(proc, "DeskKit.DesktopFence", "新建格子", descendants=True)
        next_guard = probe.wait_for(lambda: probe.guard_ids(proc.pid), "New fence has no guard")
        assert set(prior).isdisjoint(next_guard)
        assert probe.post(tray, 0x111, 2, 0) and proc.wait(6) == 0
        assert preference == probe.desktop_icon_preference()
        print("PASS: dissolve last fence stopped guard; creating a fence started a new guard; icon preference preserved")
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()
