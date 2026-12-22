"""Verify the native settings backup workflow against disposable data."""
import argparse
import ctypes as c
import json
import shutil
import subprocess
import tempfile
from ctypes import wintypes as w
from pathlib import Path

from calendar_window import api, child, is_window, owned, publish, root, send
from importlib import import_module
from portable_fixture import prepare_empty_layout

policy = import_module("rules-policy")
post = policy.post
exe = root / "DeskKit.App" / publish / "DeskKit.exe"
close_handle = c.windll.kernel32.CloseHandle
close_handle.argtypes = [w.HANDLE]
create_file = c.windll.kernel32.CreateFileW
create_file.argtypes = [w.LPCWSTR, w.DWORD, w.DWORD, w.LPVOID, w.DWORD, w.DWORD, w.HANDLE]
create_file.restype = w.HANDLE


def dialog_button(dialog, identifier):
    button = policy.wait_for(lambda: child(dialog, identifier))
    assert post(button, 0xf5, 0, 0)
    policy.wait_for(lambda: not is_window(dialog))


def select_filename(process, parent, command, title, path=None):
    assert post(parent, 0x111, command, 0)
    dialog = owned(process, "#32770", title)
    if path is not None:
        edits = []
        enum = c.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
        get_class = api("GetClassNameW", c.c_int, w.HWND, w.LPWSTR, c.c_int)

        visible = api("IsWindowVisible", w.BOOL, w.HWND)
        enabled = api("IsWindowEnabled", w.BOOL, w.HWND)

        @enum
        def inspect(hwnd, _):
            kind = c.create_unicode_buffer(128)
            get_class(hwnd, kind, len(kind))
            if kind.value == "Edit" and visible(hwnd) and enabled(hwnd):
                edits.append(hwnd)
            return True

        enumerate_children = api("EnumChildWindows", w.BOOL, w.HWND, enum, w.LPARAM)
        policy.wait_for(lambda: (enumerate_children(dialog, inspect, 0), edits)[1])
        name = c.create_unicode_buffer(str(path))
        assert send(edits[0], 0xc, 0, c.addressof(name)), edits
    dialog_button(dialog, 1 if path else 2)


def write(path, content):
    path.write_text(json.dumps(content, ensure_ascii=False), encoding="utf-8")


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def exercise(process, tray, profile, workspace, mounted):
    layout_path, rules_path = profile / "layout.json", profile / "rules.json"
    layout_original, rules_original = layout_path.read_bytes(), rules_path.read_bytes()
    export = workspace / "示例备份 #1.json"
    assert post(tray, 0x111, 12, 0)
    dialog = owned(process, "#32770", "设置中心")
    select_filename(process, dialog, 140, "导出布局与规则备份")
    assert not export.exists()
    select_filename(process, dialog, 140, "导出布局与规则备份", export)
    policy.wait_for(export.exists)
    backup = read(export)
    assert backup == {"format": "DeskKit.LayoutRules", "version": 1, "layout": read(layout_path), "rules": read(rules_path)}

    backup["layout"]["theme"]["global_opacity"] = 0.62
    if not mounted:
        backup["layout"]["displays"][0]["fences"][0]["title"] = "恢复后的格子"
    backup["rules"]["auto_organize_new_files"] = False
    update = workspace / "导入测试.json"
    write(update, backup)
    original_settings = (profile / "settings.json").read_bytes()

    if not mounted:
        select_filename(process, dialog, 141, "导入布局与规则备份", update)
        confirm = owned(process, "#32770", "恢复布局与规则")
        dialog_button(confirm, 7)  # IDNO
        assert layout_path.read_bytes() == layout_original and rules_path.read_bytes() == rules_original

        invalid = workspace / "规则无效.json"
        write(invalid, {**backup, "rules": {"version": 0, "rules": []}})
        select_filename(process, dialog, 141, "导入布局与规则备份", invalid)
        dialog_button(owned(process, "#32770", "无法导入备份"), 2)
        assert layout_path.read_bytes() == layout_original and rules_path.read_bytes() == rules_original

        select_filename(process, dialog, 141, "导入布局与规则备份", update)
        confirm = owned(process, "#32770", "恢复布局与规则")
        blocker = create_file(str(rules_path), 0x80000000, 3, None, 3, 0x80, None)
        assert blocker and blocker != w.HANDLE(-1).value
        try:
            dialog_button(confirm, 6)  # IDYES
            dialog_button(owned(process, "#32770", "无法导入备份"), 2)
            assert layout_path.read_bytes() == layout_original and rules_path.read_bytes() == rules_original
        finally:
            close_handle(blocker)
        assert not list(profile.glob("*.tmp"))

    select_filename(process, dialog, 141, "导入布局与规则备份", update)
    dialog_button(owned(process, "#32770", "恢复布局与规则"), 6)
    policy.wait_for(lambda: not is_window(dialog))
    if mounted:
        new_tray = policy.wait_for(lambda: (other if (other := policy.windows(process.pid).get(("DeskKit.Tray", "DeskKit"))) and other != tray else None))
        assert process.poll() is None
    else:
        owned(process, "DeskKit.DesktopFence", "恢复后的格子")
        assert ("DeskKit.DesktopFence", "备份前格子") not in policy.windows(process.pid)
        new_tray = tray
    assert read(layout_path) == backup["layout"] and read(rules_path) == backup["rules"]
    assert (profile / "settings.json").read_bytes() == original_settings
    return new_tray


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mounted", action="store_true")
    mounted = parser.parse_args().mounted
    with tempfile.TemporaryDirectory(prefix="DeskKit-backup-") as temp:
        workspace = Path(temp)
        bundle_path = workspace / "sandbox"
        bundle_path.mkdir()
        prepare_empty_layout(bundle_path)
        profile = bundle_path / "data"
        layout = read(profile / "layout.json")
        layout["theme"] = {"global_opacity": 0.9}
        layout["layout_future"] = {"keep": 1}
        if not mounted:
            layout["displays"][0]["fences"] = [{
                "id": "source", "title": "备份前格子", "rect": {"x": 10, "y": 20, "width": 280, "height": 220},
            }]
        write(profile / "layout.json", layout)
        write(profile / "rules.json", {"version": 2, "rules": [], "rules_future": "keep"})
        write(profile / "settings.json", {"search": {"index_roots": []}, "settings_future": "keep"})
        (workspace / "desktop").mkdir()

        if mounted:
            (bundle_path / "portable.flag").touch()
            shutil.copyfile(exe, bundle_path / "DeskKit.exe")
            for dll in exe.parent.glob("*.dll"):
                shutil.copyfile(dll, bundle_path / dll.name)
            proc = subprocess.Popen([bundle_path / "DeskKit.exe"])
        else:
            proc = subprocess.Popen([exe, "--preview-fences", profile, workspace / "desktop"])
        try:
            tray = owned(proc, "DeskKit.Tray")
            tray = exercise(proc, tray, profile, workspace, mounted)
            assert post(tray, 0x111, 2, 0)
            assert proc.wait(5) == 0
        finally:
            if proc.poll() is None:
                proc.terminate()
                proc.wait()
    print("native_backup=True preserved_unknown_fields=True immediate_apply=True " +
          ("mounted_remount=True" if mounted else "cancel=True invalid_rejected=True rollback=True"))


if __name__ == "__main__":
    main()
