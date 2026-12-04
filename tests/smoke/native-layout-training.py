"""Exercise the mounted product under an external, static native coverage collector."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
from pathlib import Path
import shutil
import subprocess
import time

from calendar_window import owned

mounted = import_module("mounted-host-performance")
processes = import_module("search-process-residency-sandbox")


def train(app, cli, full, reachability_output):
    original = mounted.desktop_icon_preference()
    with mounted.fixture(app, cli) as (home, _):
        with subprocess.Popen([home / "DeskKit.exe", "--measure-mounted-host"], cwd=home,
                              stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
            view = guard = None
            try:
                fence = owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
                tray = owned(process, "DeskKit.Tray")
                note = owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
                guard_pid, = mounted.wait_for(lambda: mounted.guard_ids(process.pid), "Recovery guard did not start")
                guard = mounted.open_process(0x00100410, False, guard_pid)
                assert guard
                view = mounted.Preview(process, fence)
                mounted.wait_for(lambda: mounted.visible(fence) and mounted.visible(note), "Startup windows are hidden")
                mounted.wait_for(lambda: view.mounted_tick, "Desktop mount did not finish")
                view.submitted(0, 12, 12)
                label, icon = view.capture()
                assert len(set(label)) > 4 and len(set(icon)) > 4
                if full:
                    mounted.close_panel(note)
                    mounted.visible_widgets(process, guard, tray, fence, 1.35)
                else:
                    time.sleep(.35)

                if reachability_output:
                    def coverage_workers_stopped():
                        return all(pid == process.pid or name.casefold() != "deskkit.exe"
                                   for pid, name in processes.process_tree(process.pid).items())

                    mounted.wait_for(coverage_workers_stopped, "Coverage worker remained active at host shutdown")
                assert mounted.post(tray, 0x111, 2, 0) and process.wait(5) == 0
                if reachability_output:
                    assert not reachability_output.exists()
                    shutil.copyfile(home / "reach.mprof", reachability_output)
                status = w.DWORD()
                assert mounted.wait(guard, 6000) == 0 and mounted.exit_code(guard, c.byref(status))
                assert status.value == 0
                assert mounted.desktop_icon_preference() == original
            finally:
                if view:
                    view.close()
                if process.poll() is None:
                    process.kill()
                    process.wait()
                if guard:
                    mounted.wait(guard, 6000)
                    mounted.close_handle(guard)
    print("PASS startup and four windows" if full else "PASS startup")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--cli", type=Path, required=True)
    parser.add_argument("--full", action="store_true")
    parser.add_argument("--reachability-output", type=Path)
    args = parser.parse_args()
    prior = mounted.probe["set_dpi"](w.HANDLE(-4))
    assert prior
    try:
        train(args.app.resolve(), args.cli.resolve(), args.full, args.reachability_output)
    finally:
        mounted.probe["set_dpi"](prior)


if __name__ == "__main__":
    main()
