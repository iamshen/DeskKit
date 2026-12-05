"""Record real coverage or native .text residency on the isolated mounted product."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
from pathlib import Path
import shutil
import subprocess
import time

from calendar_window import owned
from working_set_pages import query_ws

mounted = import_module("mounted-host-performance")
image = import_module("installed-image-note-performance")
layout = import_module("aot-image-layout")
processes = import_module("search-process-residency-sandbox")


def seed_picture(home, cli):
    data = home / "data"
    note, = json.loads(subprocess.check_output([cli, "--note", data, "list"], encoding="utf-8"))
    png = home / "saved.png"
    png.write_bytes(image.fixture_png())
    subprocess.run([cli, "--note", data, "attach", note["Id"], png], check=True, capture_output=True)
    attachment, = image.stored_images(data)
    assert attachment.read_bytes() == png.read_bytes()
    return sha256(png.read_bytes()).hexdigest()


def image_pages(process, app):
    sections = layout.sections(app)
    start, end = sections[".text"]
    base = layout.module_base(process)
    assert base
    raw = (c.c_size_t * 65536)()
    if not query_ws(int(process._handle), raw, c.sizeof(raw)):
        raise c.WinError(c.get_last_error())
    addresses = [(value & ~4095) - base for value in raw[1:raw[0] + 1]]
    return dict(text_pages=sorted(rva for rva in addresses if start <= rva < end),
                app_image_bytes=4096 * sum(rva == 0 or any(first <= rva < last for first, last in sections.values())
                                           for rva in addresses))


def exercise(app, cli, mode, reachability):
    original = mounted.desktop_icon_preference()
    with mounted.fixture(app, cli) as (home, _):
        image_sha = seed_picture(home, cli) if mode == "picture" else None
        start = mounted.ticks()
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
                reply = c.c_size_t()
                assert mounted.respond(tray, 0, 0, 0, 2, 2000, c.byref(reply))
                usable = round(mounted.milliseconds(start, mounted.ticks()), 2)
                label, icon = view.capture()
                assert len(set(label)) > 4 and len(set(icon)) > 4

                if mode == "startup":
                    time.sleep(.35)
                    memory = mounted.memory(process, guard)
                else:
                    if mode == "text":
                        mounted.close_panel(note)
                    memory = mounted.visible_widgets(process, guard, tray, fence, 5.75,
                                                     restored_note=note if mode == "picture" else None)
                result = dict(mode=mode, memory=memory, usable_ms=usable,
                              label_sha256=sha256(label).hexdigest(), icon_sha256=sha256(icon).hexdigest())
                if not reachability:
                    result.update(image_pages(process, app))
                if mode == "picture":
                    pixels = image.observe_note(note, True)
                    result.update(image_sha256=image_sha, picture_pixels=pixels)
                def coverage_workers_stopped():
                    return all(pid == process.pid or name.casefold() != "deskkit.exe"
                               for pid, name in processes.process_tree(process.pid).items())
                mounted.wait_for(coverage_workers_stopped, "Icon or recent worker remained active")
                assert mounted.post(tray, 0x111, 2, 0) and process.wait(5) == 0
                if reachability:
                    assert not reachability.exists()
                    shutil.copyfile(home / "reach.mprof", reachability)
                status = w.DWORD()
                assert mounted.wait(guard, 6000) == 0 and mounted.exit_code(guard, c.byref(status))
                assert status.value == 0 and mounted.desktop_icon_preference() == original
                return result
            finally:
                if view:
                    view.close()
                if process.poll() is None:
                    process.kill()
                    process.wait()
                if guard:
                    mounted.wait(guard, 6000)
                    mounted.close_handle(guard)


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--app", type=Path, required=True)
    p.add_argument("--cli", type=Path, required=True)
    p.add_argument("--mode", choices=("startup", "text", "picture"), required=True)
    p.add_argument("--reachability", type=Path)
    args = p.parse_args()
    prior = mounted.probe["set_dpi"](w.HANDLE(-4))
    assert prior
    try:
        report = exercise(args.app.resolve(), args.cli.resolve(), args.mode, args.reachability)
        print(json.dumps(dict(app_sha256=sha256(args.app.read_bytes()).hexdigest(), **report)), flush=True)
    finally:
        mounted.probe["set_dpi"](prior)


if __name__ == "__main__":
    main()
