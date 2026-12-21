"""Offline acceptance against actual MSI and portable executables in Windows Sandbox."""
import argparse
import faulthandler
from contextlib import closing, contextmanager
import ctypes as c
from ctypes import wintypes as w
from datetime import date, timedelta
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import time
from zipfile import ZipFile

from working_set_pages import pages
from calendar_window import api, child, is_window, owned, process_windows, text

picture = import_module("installed-image-note-performance")
installed = picture.installed
probe = installed.probe
upgrade = import_module("verify-upgrade")
wait = probe.wait_for
original = dict(preference_hidden=False, list_visible=True)
hidden = dict(preference_hidden=True, list_visible=False)
desktop = Path.home() / "DeskKitOfflineDesktop"
base = Path.home() / "DeskKitOffline"
data_installed = Path(os.environ["APPDATA"]) / "DeskKit"
cache_installed = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
app_installed = Path(os.environ["LOCALAPPDATA"]) / "Programs/DeskKit/DeskKit.exe"
note_body, todo_body, event_title = "离线便签正文", "离线待办内容", "离线日程标题"


def send(window, message, wp, lp):
    result = c.c_size_t()
    if not probe.respond(window, message, wp, lp, 2, 5000, c.byref(result)):
        raise TimeoutError(f"Window {window}, message {message:#x} did not respond")
    return c.c_ssize_t(result.value).value


def save_json(path, payload):
    path.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def set_text(control, value):
    assert control
    string = c.create_unicode_buffer(value)
    assert send(control, 0xC, 0, c.addressof(string))


def contents(control):
    buffer = c.create_unicode_buffer(4096)
    assert control
    send(control, 0xD, len(buffer), c.addressof(buffer))
    return buffer.value


def rows(control):
    count = send(control, 0x18B, 0, 0)
    assert count >= 0
    result = []
    for index in range(count):
        size = send(control, 0x18A, index, 0)
        value = c.create_unicode_buffer(max(1, size + 1))
        assert send(control, 0x189, index, c.addressof(value)) >= 0
        result.append(value.value)
    return result


def shot(path, window=None):
    # Use the real screen pixels including layered windows. Settings screenshots
    # crop the visible screen to the native dialog bounds.
    script = r"""
Add-Type -AssemblyName System.Drawing,System.Windows.Forms
$bounds=[Windows.Forms.SystemInformation]::VirtualScreen
if ($env:DKShotBounds) {
    $v=$env:DKShotBounds.Split(',') | ForEach-Object {[int]$_}
    $bounds=[Drawing.Rectangle]::FromLTRB($v[0],$v[1],$v[2],$v[3])
}
$b=[Drawing.Bitmap]::new($bounds.Width,$bounds.Height)
$g=[Drawing.Graphics]::FromImage($b)
try {
    $g.CopyFromScreen($bounds.Location,[Drawing.Point]::Empty,$bounds.Size)
    $b.Save($env:DKShotPath,[Drawing.Imaging.ImageFormat]::Png)
} finally { $g.Dispose(); $b.Dispose() }
"""
    env = dict(os.environ, DKShotPath=str(path),
               DKShotBounds=",".join(map(str, probe.bounds(window))) if window else "")
    time.sleep(.35)
    subprocess.run(["powershell.exe", "-NoProfile", "-Command", script], env=env, check=True, timeout=20)
    assert path.stat().st_size > 1024


def page(dialog, index):
    nav = child(dialog, 112)
    assert nav and send(nav, 0x186, index, 0) == index
    send(dialog, 0x111, 0x10070, nav)


def settings(process, tray, share, output):
    dialog = probe.show_panel(process, tray, 12, "设置中心")
    nav = child(dialog, 112)
    assert rows(nav) == ["常用", "桌面整理", "快捷搜索", "关于"], rows(nav)
    for index, name in enumerate(("general", "organize", "search", "about")):
        page(dialog, index)
        shot(output / f"{name}.png", dialog)
        if index == 2:
            set_text(child(dialog, 108), str(desktop))
    for command, name in ((391, "appearance"), (392, "widgets")):
        page(dialog, 0)
        assert child(dialog, command)
        assert probe.post(child(dialog, command), 0xF5, 0, 0)
        field = 241 if command == 391 else 201
        wait(lambda: probe.visible(child(dialog, field)), f"Missing {name} advanced setting")
        shot(output / f"{name}.png", dialog)
        if command == 392:
            set_text(child(dialog, 201), str(share))
            send(dialog, 0x111, 203, 0)
            assert text(child(dialog, 204)) in ("已发布本机快照。", "本机和同步目录已一致。")
        page(dialog, 0)
    assert probe.post(child(dialog, 1), 0xF5, 0, 0)
    wait(lambda: not is_window(dialog), "Settings did not close after save")
    assert list((share / "DeskKit-Widgets").glob("snapshot-*.zip"))


@contextmanager
def session(app, cache, forced=False):
    installed.icon_list_ready(original)
    start = probe.ticks()
    process = subprocess.Popen([app], cwd=app.parent)
    guard = None
    try:
        tray = owned(process, "DeskKit.Tray")
        result = c.c_size_t()
        assert probe.respond(tray, 0, 0, 0, 2, 2000, c.byref(result))
        fence = wait(lambda: next(iter(process_windows(process.pid, "DeskKit.DesktopFence")), None),
                     "Fresh native desktop did not show a fence")
        pids = wait(lambda: probe.guard_ids(process.pid), "No recovery watchdog")
        assert len(pids) == 1
        guard = probe.open_process(0x00100410, False, pids[0])
        assert guard
        installed.icon_list_ready(hidden)
        assert probe.respond(tray, 0, 0, 0, 2, 2000, c.byref(result))
        ready = probe.ticks()
        result = dict(usable_observed_ms=round(probe.milliseconds(start, ready), 2),
                      icons_before=original, icons_during=hidden)
        yield process, tray, fence, guard, result
        if forced:
            process.kill()
            assert process.wait(timeout=5) != 0
        else:
            assert probe.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
        assert probe.wait(guard, 6000) == 0
        code = w.DWORD()
        assert probe.exit_code(guard, c.byref(code)) and code.value == 0
        installed.icon_list_ready(original)
        assert not list(cache.glob("icon-recovery-*.bin"))
        result.update(exit_code=process.returncode, guard_exit=code.value, icons_after=installed.icon_state())
    finally:
        if process.poll() is None:
            process.kill()
            process.wait(timeout=5)
        if guard:
            probe.wait(guard, 6000)
            probe.close_handle(guard)


def fresh(app, data, cache, output):
    assert not data.exists() and not cache.exists()
    share = output.parent.parent / f"sync-{output.name}"
    # Use guest-local disk, never depend on a mapped share for the product's sync.
    share = base / share.name
    share.mkdir()
    initial_files = upgrade.fingerprints(desktop)
    with session(app, cache) as (process, tray, fence, guard, result):
        def residency(stage):
            sample = pages(int(process._handle), detailed=True)
            save_json(output / f"residency-{stage}.json", sample)
        residency("start")
        shot(output / "first-desktop.png")
        note = probe.show_panel(process, tray, 9, "便签", "DeskKit.Note")
        editor = child(note, 302)
        value = c.create_unicode_buffer(note_body)
        send(editor, 0xC2, 1, c.addressof(value))
        assert contents(editor) == note_body
        todo = probe.show_panel(process, tray, 7, "待办")
        field = child(todo, 102)
        set_text(field, todo_body)
        send(field, 0x102, 13, 0)
        wait(lambda: any(todo_body in item for item in rows(child(todo, 104))), "Todo UI save missing")
        calendar = probe.show_panel(process, tray, 10, "桌面月历")
        assert probe.post(calendar, 0x111, 7, 0)
        dialog = owned(process, "#32770", "新建日程")
        tomorrow = date.today() + timedelta(days=1)
        for field, value in ((200, event_title), (201, f"{tomorrow} 13:00"), (202, f"{tomorrow} 14:00")):
            set_text(child(dialog, field), value)
        assert probe.post(child(dialog, 1), 0xF5, 0, 0)
        wait(lambda: not is_window(dialog), "Calendar UI save missing")
        wait(lambda: any(note_body in row for row in upgrade.read_records(data)["notes"]), "Note UI save missing")
        residency("widgets")
        settings(process, tray, share, output)
        residency("settings")
        search = probe.show_panel(process, tray, 11, "桌匣快捷搜索")
        shot(output / "search-empty.png")
        for query, expected in ((note_body, "便签 · 便签"), (todo_body, todo_body), ("offline-document", "offline-document")):
            set_text(child(search, 202), query)
            wait(lambda: any(expected in row for row in rows(child(search, 205))), f"Search returned no {query}", 10)
            shot(output / f"search-{query}.png")
        probe.close_panel(search)
        residency("search")
        # Exercise normal tray organization and undo on the guest desktop.
        layout_path = data / "layout.json"
        before = json.loads(layout_path.read_text(encoding="utf-8-sig")) if layout_path.exists() else {"version": 2, "displays": []}
        assert probe.post(tray, 0x111, 6, 0)

        def read_layout():
            try:
                return json.loads(layout_path.read_text(encoding="utf-8-sig"))
            except (PermissionError, FileNotFoundError):
                # During replacement neither a locked nor a missing file proves undo.
                return {}
        wait(lambda: "undo_organization" in read_layout(), "Organization did not commit a categorized layout")
        shot(output / "organized-desktop.png")
        assert upgrade.fingerprints(desktop) == initial_files
        assert probe.post(tray, 0x111, 60, 0)
        wait(lambda: read_layout() == before, "Organization undo did not restore the previous layout")
        result["organization_changed_layout"] = True
        fence = wait(lambda: next(iter(process_windows(process.pid, "DeskKit.DesktopFence")), None),
                     "Restored desktop fence missing")
        probe.place_visible(fence, [note, todo, calendar])
        time.sleep(5)
        result["idle"] = probe.memory(process, guard)
        residency("idle")
        shot(output / "widgets-desktop.png")
        # Exercise a minute tick independently of the wall clock, after the idle sample.
        minute = time.strftime("%H:%M")
        send(calendar, 0x113, 0xD403, 0)
        result["clock_after_tick"] = text(child(calendar, 19))
        assert result["clock_after_tick"] in (minute, time.strftime("%H:%M"))
        residency("clock-tick")
        shot(output / "clock-tick.png")
    records = upgrade.read_records(data)
    assert any(note_body in row for row in records["notes"])
    assert any(todo_body in row for row in records["todos"])
    assert any(event_title in row for row in records["events"])
    result["files"] = upgrade.fingerprints(data)
    result["records"] = records
    result["snapshots"] = upgrade.fingerprints(share)
    result["desktop"] = initial_files
    save_json(output / "fresh.json", result)
    with session(app, cache, forced=True) as (process, tray, fence, guard, reopened):
        assert upgrade.read_records(data) == records
        note = owned(process, "DeskKit.Note", descendants=True)
        editor = wait(lambda: child(note, 302), "Restored note editor missing")
        wait(lambda: contents(editor) == note_body, "Restored note text differs from saved text")
        todo = probe.show_panel(process, tray, 7, "待办")
        assert any(todo_body in row for row in rows(child(todo, 104)))
        calendar = probe.show_panel(process, tray, 10, "桌面月历")
        # Select tomorrow by keyboard without expanding into occupied desktop space.
        send(calendar, 0x111, 3, child(calendar, 3))
        send(child(calendar, 100), 0x100, 0x27, 0)
        wait(lambda: any(event_title in row for row in rows(child(calendar, 6))), "Missing persisted event")
        assert upgrade.fingerprints(desktop) == initial_files
        time.sleep(5)
        reopened["idle"] = probe.memory(process, guard)
    save_json(output / "restarted.json", reopened)


def extract(archive, folder):
    with ZipFile(archive) as bundle:
        assert bundle.testzip() is None
        assert set(bundle.namelist()) == {"DeskKit.exe", "DeskKit.Guard.exe", "deskkit-cli.exe", "e_sqlite3.dll", "portable.flag"}
        bundle.extractall(folder)


def prepare_old(app, data, cache, output):
    cli = app.with_name("deskkit-cli.exe")
    installed.seed(cli, data, desktop)
    layout = data / "layout.json"
    doc = json.loads(layout.read_text(encoding="utf-8"))
    doc["theme"].update(mode="dark", global_opacity=.54, search_hotkey="Ctrl+Alt+Shift+X")
    doc["displays"][0]["fences"][0].update(opacity=.72, theme_override=dict(mode="light"))
    save_json(layout, doc)
    configuration = json.loads((data / "settings.json").read_text(encoding="utf-8"))
    configuration.update(widgets=dict(todo_auto_collapse=True),
                         shortcuts=dict(new_note="Ctrl+Alt+Shift+N", toggle_fences="Ctrl+Alt+Shift+V"))
    save_json(data / "settings.json", configuration)
    (data / "upgrade-user-data.txt").write_text("保留旧用户资料", encoding="utf-8")
    image = base / f"{output.name}-original.png"
    image.write_bytes(picture.fixture_png())
    note_id, = (note[0] for note in upgrade.read_records(data)["notes"])
    upgrade.native_cli(cli, data, "--note", "attach", note_id, image)
    task = upgrade.native_cli(cli, data, "--todo", "add", "旧版清单", "旧版已完成待办")
    upgrade.native_cli(cli, data, "--todo", "done", task)
    reopened = picture.reopen_picture(app, cache)
    picture.require_reopened_picture(reopened)
    attachment, = picture.stored_images(data)
    assert upgrade.digest(attachment) == upgrade.digest(image)
    save_json(output / "before.json", dict(files=upgrade.fingerprints(data),
              records=upgrade.read_records(data), desktop=upgrade.fingerprints(desktop),
              layout=json.loads(layout.read_text(encoding="utf-8")),
              settings=json.loads((data / "settings.json").read_text(encoding="utf-8")),
              image=upgrade.digest(attachment), exe=upgrade.digest(app), reopen=reopened))


def check_upgrade(app, data, cache, output):
    before = json.loads((output / "before.json").read_text(encoding="utf-8"))
    assert upgrade.digest(app) != before["exe"]
    assert upgrade.fingerprints(data) == before["files"], "Upgrade changed user files before starting the new host"
    records = {name: [tuple(row) for row in value] for name, value in before["records"].items()}
    attachment, = picture.stored_images(data)
    assert upgrade.digest(attachment) == before["image"]
    result = installed.measure(app, app.with_name("deskkit-cli.exe"), cache, desktop, terminate=False, capture_pages=pages, capture_window_phases=False,
                               inspect_restored_note=lambda note: picture.observe_note(note, True))
    assert result["restored_note"]["combined_visible"]["center_hits_note"]
    assert upgrade.read_records(data) == records
    forced = installed.measure(app, app.with_name("deskkit-cli.exe"), cache, desktop, terminate=True,
                               inspect_restored_note=lambda note: picture.observe_note(note, True))
    assert upgrade.read_records(data) == records
    assert upgrade.digest(attachment) == before["image"]
    assert upgrade.fingerprints(desktop) == before["desktop"]
    layout = json.loads((data / "layout.json").read_text(encoding="utf-8"))
    assert layout["theme"] == before["layout"]["theme"]
    old_fence, = [f for display in before["layout"]["displays"] for f in display["fences"] if f["id"] == "files"]
    new_fence, = [f for display in layout["displays"] for f in display["fences"] if f["id"] == "files"]
    assert new_fence == old_fence, (old_fence, new_fence)
    assert json.loads((data / "settings.json").read_text(encoding="utf-8")) == before["settings"]
    save_json(output / "after.json", dict(files=upgrade.fingerprints(data), records=records,
              desktop=before["desktop"], layout=layout, settings=before["settings"], image=before["image"],
              normal=result, forced=forced, exe=upgrade.digest(app)))


def performance_summary(results):
    report = {}
    for mode in ("installed", "portable"):
        for stage in ("fresh", "restarted"):
            value = json.loads((results / f"fresh-{mode}" / f"{stage}.json").read_text(encoding="utf-8"))
            report[f"{mode}-{stage}"] = dict(
                startup_ms=value["usable_observed_ms"], idle_bytes=value["idle"]["total"],
                startup_pass=value["usable_observed_ms"] < 500, memory_pass=value["idle"]["total"] <= 25000000)
        upgrade_result = json.loads((results / f"upgrade-{mode}" / "after.json").read_text(encoding="utf-8"))
        for exit_mode in ("normal", "forced"):
            value = upgrade_result[exit_mode]
            report[f"{mode}-upgraded-{exit_mode}"] = dict(
                startup_ms=value["usable_observed_ms"], idle_bytes=value["combined_visible"]["total"],
                startup_pass=value["usable_observed_ms"] < 500, memory_pass=value["combined_visible"]["total"] <= 25000000,
                pixel_pass=bool(value["refresh"]) and all(row.get("pixel_budget_met") for row in value["refresh"]))
    save_json(results / "performance-summary.json", report)
    assert all(value for row in report.values() for key, value in row.items() if key.endswith("_pass")), report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("phase", choices=("fresh-installed", "fresh-portable", "old-installed",
                                         "new-installed", "old-portable", "new-portable", "initialize", "performance-summary"))
    parser.add_argument("--fixture", type=Path, required=True)
    parser.add_argument("--results", type=Path, required=True)
    args = parser.parse_args()
    assert os.environ.get("USERNAME", "").casefold() == "wdagutilityaccount"
    assert args.results.is_dir()
    trace = (args.results / f"{args.phase}-trace.txt").open("w")
    faulthandler.dump_traceback_later(35, repeat=True, file=trace)
    previous = probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous
    try:
        if args.phase == "performance-summary":
            performance_summary(args.results)
            return
        if args.phase == "initialize":
            base.mkdir()
            installed.redirect_desktop(desktop)
            for index in range(12):
                (desktop / f"z{index:02d}.txt").write_text("离线桌面资料", encoding="utf-8")
            (desktop / "offline-document.txt").write_text("本地查找及整理", encoding="utf-8")
            return
        mode = args.phase.rsplit("-", 1)[-1]
        output = args.results / (args.phase if args.phase.startswith("fresh") else f"upgrade-{mode}")
        output.mkdir(exist_ok=args.phase.startswith("new"))
        if mode == "installed":
            app, data, cache = app_installed, data_installed, cache_installed
            registration = upgrade.user_install()
            if args.phase.startswith("old"):
                assert registration["version"] == "1.0.21"
            if args.phase.startswith("new"):
                old = json.loads((output / "registration.json").read_text(encoding="utf-8"))
                assert old["product"] != registration["product"]
                assert old["version"] != registration["version"]
            save_json(output / f"{args.phase}-registration.json", registration)
            if args.phase.startswith("old"):
                save_json(output / "registration.json", registration)
        else:
            folder = base / ("fresh-portable" if args.phase.startswith("fresh") else "upgrade-portable")
            archive = args.fixture / ("old.zip" if args.phase.startswith("old") else "new.zip")
            extract(archive, folder)
            app, data, cache = folder / "DeskKit.exe", folder / "data", folder / "cache"
        assert app.is_file()
        expected = "old.zip" if args.phase.startswith("old") else "new.zip"
        with ZipFile(args.fixture / expected) as bundle:
            assert upgrade.digest(app) == sha256(bundle.read("DeskKit.exe")).hexdigest(), "Executable/package mismatch"
        if args.phase.startswith("fresh"):
            fresh(app, data, cache, output)
        elif args.phase.startswith("old"):
            prepare_old(app, data, cache, output)
        else:
            check_upgrade(app, data, cache, output)
        print(f"PASS {args.phase}", flush=True)
    finally:
        faulthandler.cancel_dump_traceback_later()
        trace.close()
        probe.probe["set_dpi"](previous)


if __name__ == "__main__":
    main()
