"""Compare matching DeskKit AOT builds across the real mounted search lifecycle."""
import argparse
import ctypes as c
import json
import os
from pathlib import Path
import subprocess
import sys
import time
import uuid
from importlib import import_module

from calendar_window import child, owned, send

mounted = import_module("mounted-host-performance")
pages = import_module("recent-residency")
major_modules = ("shell32.dll", "windows.storage.dll")


def measure(app, sandbox, cache=None):
    if sandbox:
        original = {"preference_hidden": False, "list_visible": True}
        hidden = {"preference_hidden": True, "list_visible": False}
        sandbox.icon_list_ready(original)
        launch = [app]
    else:
        original = mounted.desktop_icon_preference()
        launch = [app, "--measure-mounted-host"]
    process = subprocess.Popen(launch, cwd=app.parent)
    guard = None
    try:
        fence = owned(process, "DeskKit.DesktopFence", "↗ 性能映射格", descendants=True)
        mounted.wait_for(lambda: mounted.visible(fence), "Mapped fence not visible")
        tray = owned(process, "DeskKit.Tray")
        restored = owned(process, "DeskKit.Note", "测量启动便签", descendants=True)
        if sandbox:
            sandbox.icon_list_ready(hidden)
            assert len(list(cache.glob("icon-recovery-*.bin"))) == 1
        guards = mounted.guard_ids(process.pid)
        assert len(guards) == 1, guards
        guard = mounted.open_process(0x00100410, False, guards[0])
        mounted.close_panel(restored)
        for command, caption, cls in ((9, "便签", "DeskKit.Note"), (7, "待办", "#32770"),
                                      (10, "桌面月历", "#32770")):
            mounted.close_panel(mounted.show_panel(process, tray, command, caption, cls))
            time.sleep(1.35)
        before, before_modules = snapshot(process, guard)
        search = mounted.show_panel(process, tray, 11, "DeskKit 快捷搜索", "#32770")
        mounted.show_search_results(search)
        if sandbox:
            lookup(search, "DeskKitUniqueDefaultFile", ".txt")
            lookup(search, "DeskKitUniqueUserApp", "", "应用 · ")
            lookup(search, "DeskKitUniqueCommonApp", "", "应用 · ")
            lookup(search, "DeskKitUniqueRecent", ".txt", "最近 · ")
        mounted.close_panel(search)
        time.sleep(2.5)
        after, after_modules = snapshot(process, guard)
        assert mounted.post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
        assert mounted.wait(guard, 6000) == 0
        status = c.c_ulong()
        assert mounted.exit_code(guard, c.byref(status)) and status.value == 0
        if sandbox:
            sandbox.icon_list_ready(original)
            assert not list(cache.glob("icon-recovery-*.bin"))
        else:
            assert mounted.desktop_icon_preference() == original
        return {"before": before, "after": after, "working_set_delta": after["total"] - before["total"],
                "module_before": before_modules, "module_after": after_modules,
                "module_delta": {name: after_modules[name] - before_modules[name] for name in major_modules},
                "icons_restored": True, "normal_guest_profile": bool(sandbox)}
    finally:
        if process.poll() is None:
            process.kill()
            process.wait()
        if guard:
            mounted.wait(guard, 6000)
            mounted.close_handle(guard)


def snapshot(process, guard):
    memory = mounted.memory(process, guard)
    totals, images = pages.snapshot(process.pid)
    modules = {key.casefold(): value for key, value in images.items()}
    memory["page_classes"] = dict(totals)
    return memory, {name: modules.get(name, 0) for name in major_modules}


def lookup(window, query, suffix, prefix=""):
    listing = child(window, 205)
    value = c.create_unicode_buffer(query)
    assert send(child(window, 202), 0x0C, 0, c.addressof(value))

    def contains_result():
        for index in range(send(listing, 0x18B, 0, 0)):
            name = c.create_unicode_buffer(1024)
            send(listing, 0x189, index, c.addressof(name))
            if name.value.startswith(prefix) and query + suffix in name.value:
                return True
        return False

    mounted.wait_for(contains_result, f"Search did not return {query + suffix}", 10)


def redirect(sandbox, directory, key):
    directory.mkdir()
    identity = (c.c_byte * 16).from_buffer_copy(uuid.UUID(key).bytes_le)
    assert sandbox.change_folder(identity, 0, None, str(directory)) == 0
    found = c.c_void_p()
    assert sandbox.read_folder(identity, 0, None, c.byref(found)) == 0
    try:
        assert Path(c.wstring_at(found)) == directory
    finally:
        sandbox.free(found)
    return directory


def shortcut(destination, target):
    command = ("$s=New-Object -ComObject WScript.Shell; $l=$s.CreateShortcut($env:DeskKitLink); "
               "$l.TargetPath=$env:DeskKitTarget; $l.Save()")
    subprocess.run(["powershell.exe", "-NoProfile", "-Command", command], check=True,
                   env=dict(os.environ, DeskKitLink=str(destination), DeskKitTarget=str(target)), timeout=10)
    assert destination.is_file()


def guest_paths(sandbox):
    fixture = Path.home() / "DeskKitSearchFolderFixture"
    fixture.mkdir()
    desktop = redirect(sandbox, fixture / "Desktop", "b4bfcc3a-db2c-424c-b029-7fe99a87c641")
    documents = redirect(sandbox, fixture / "Documents", "fdd39ad0-238f-46af-adb4-6c85480369c7")
    recent = redirect(sandbox, fixture / "Recent", "ae50c081-ebd2-438a-8655-8a092e34987a")
    programs = redirect(sandbox, fixture / "Programs", "a77f5d77-2e2b-44c3-a6a2-aba601054a51")
    # Validate the user path using the documented Windows redirection API, read the system-wide root as Windows reports it.
    common_id = (c.c_byte * 16).from_buffer_copy(uuid.UUID("0139d44e-6afe-49f2-8690-3dafcae6ffb8").bytes_le)
    common = c.c_void_p()
    assert sandbox.read_folder(common_id, 0, None, c.byref(common)) == 0
    try:
        shared = Path(c.wstring_at(common))
    finally:
        sandbox.free(common)
    for number in range(12):
        (desktop / f"z{number:02d}.txt").write_text("Mapped fixture", encoding="utf-8")
    (documents / "DeskKitUniqueDefaultFile.txt").touch()
    target = fixture / "DeskKitUniqueRecent.txt"
    target.touch()
    notepad = Path(os.environ["WINDIR"]) / "System32" / "notepad.exe"
    shortcut(programs / "DeskKitUniqueUserApp.lnk", notepad)
    shortcut(shared / "DeskKitUniqueCommonApp.lnk", notepad)
    shortcut(recent / "DeskKitUniqueRecent.lnk", target)
    return fixture, desktop, documents, programs, shared


def guest_rounds(args):
    if os.environ.get("USERNAME", "").casefold() != "wdagutilityaccount":
        raise RuntimeError("Known Folder redirection requires an isolated Windows Sandbox profile")
    sandbox = import_module("installed-desktop-performance")
    fixture, desktop, documents, programs, shared = guest_paths(sandbox)
    data = Path(os.environ["APPDATA"]) / "DeskKit"
    cache = Path(os.environ["LOCALAPPDATA"]) / "DeskKit"
    assert not data.exists() and not cache.exists()
    response = subprocess.run([args.candidate, "--read-system-recent"], input="system\n", text=True,
                              encoding="utf-8", capture_output=True, check=True, timeout=6)
    header, recent = map(json.loads, response.stdout.splitlines())
    assert list(map(Path, header["Programs"])) == [programs, shared], header
    assert all(str(path) in header["FileRoots"] for path in (desktop, documents)), header
    assert any(Path(row["Path"]) == fixture / "DeskKitUniqueRecent.txt" for row in recent), recent
    for trial, variants in pairs(args.rounds):
        for variant in variants:
            sandbox.seed(args.cli, data, desktop)
            # Check the real default file fallback as well as applications and Recent.
            (data / "settings.json").write_text('{"search":{"prefer_everything":false}}', encoding="utf-8")
            result = measure(getattr(args, variant), sandbox, cache)
            report(args, variant, trial, result)
            for name, path in (("data", data), ("cache", cache)):
                path.rename(fixture / f"{trial}-{variant}-{name}")


def local_rounds(args):
    for trial, variants in pairs(args.rounds):
        for variant in variants:
            with mounted.fixture(getattr(args, variant), args.cli) as (home, _):
                report(args, variant, trial, measure(home / "DeskKit.exe", None))


def pairs(rounds):
    for trial in range(1, rounds + 1):
        yield trial, ("baseline", "candidate") if trial % 2 else ("candidate", "baseline")


def report(args, variant, trial, result):
    with args.output.open("a", encoding="utf-8") as out:
        row = dict(build=sys.getwindowsversion().build, variant=variant, trial=trial, **result)
        print(json.dumps(row, ensure_ascii=False), file=out, flush=True)
        print(json.dumps(row, ensure_ascii=False), flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("baseline", "candidate", "cli", "output"):
        parser.add_argument(f"--{name}", type=Path, required=True)
    parser.add_argument("--rounds", type=int, default=3)
    parser.add_argument("--sandbox", action="store_true")
    args = parser.parse_args()
    assert args.rounds >= 1 and not args.output.exists()
    prior = mounted.probe["set_dpi"](c.c_void_p(-4))
    assert prior
    try:
        (guest_rounds if args.sandbox else local_rounds)(args)
    finally:
        mounted.probe["set_dpi"](prior)


if __name__ == "__main__":
    main()
