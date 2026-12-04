"""Exercise the Native AOT Alt+X search using a disposable production database."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
import json
import os
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile
import time


parser = argparse.ArgumentParser()
parser.add_argument("--desktop-input", action="store_true", help="Send the real system-wide Alt+X chord")
parser.add_argument("--mounted", action="store_true", help="Use the real portable desktop host with an empty fence layout")
parser.add_argument("--files", action="store_true", help="Also verify file search and Shell operations on a disposable directory")
parser.add_argument("--apps", action="store_true", help="Verify application shortcuts from the preview's two isolated Programs roots")
parser.add_argument("--recent", action="store_true", help="Verify isolated Recent shortcuts and DeskKit's disposable cache")
args = parser.parse_args()
if (args.apps or args.recent) and args.mounted:
    parser.error("Use the isolated preview for shortcut and Recent fixtures.")
root = Path(__file__).resolve().parents[2]
publish = "bin/Release/net11.0-windows/win-x64/publish"
exe = root / "src/DeskKit.App" / publish / "DeskKit.exe"
cli = root / "src/DeskKit.Cli" / publish / "deskkit-cli.exe"
user = c.WinDLL("user32", use_last_error=True)
gdi = c.WinDLL("gdi32", use_last_error=True)
lresult = c.c_ssize_t
uintptr = c.c_size_t


def signature(name, result, *arguments, dll=user):
    fn = getattr(dll, name)
    fn.restype, fn.argtypes = result, arguments
    return fn


find_window = signature("FindWindowExW", w.HWND, w.HWND, w.HWND, w.LPCWSTR, w.LPCWSTR)
thread_process = signature("GetWindowThreadProcessId", w.DWORD, w.HWND, c.POINTER(w.DWORD))
get_item = signature("GetDlgItem", w.HWND, w.HWND, c.c_int)
send = signature("SendMessageW", lresult, w.HWND, w.UINT, uintptr, lresult)
post = signature("PostMessageW", w.BOOL, w.HWND, w.UINT, uintptr, lresult)
alive = signature("IsWindow", w.BOOL, w.HWND)
visible = signature("IsWindowVisible", w.BOOL, w.HWND)
window_rect = signature("GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
get_dpi = signature("GetDpiForWindow", w.UINT, w.HWND)
foreground = signature("SetForegroundWindow", w.BOOL, w.HWND)
get_foreground = signature("GetForegroundWindow", w.HWND)
register = signature("RegisterHotKey", w.BOOL, w.HWND, c.c_int, w.UINT, w.UINT)
unregister = signature("UnregisterHotKey", w.BOOL, w.HWND, c.c_int)
window_region = signature("GetWindowRgn", c.c_int, w.HWND, w.HRGN)
get_dc = signature("GetDC", w.HDC, w.HWND)
release_dc = signature("ReleaseDC", c.c_int, w.HWND, w.HDC)
print_window = signature("PrintWindow", w.BOOL, w.HWND, w.HDC, w.UINT)
create_region = signature("CreateRectRgn", w.HRGN, c.c_int, c.c_int, c.c_int, c.c_int, dll=gdi)
region_contains = signature("PtInRegion", w.BOOL, w.HRGN, c.c_int, c.c_int, dll=gdi)
create_dc = signature("CreateCompatibleDC", w.HDC, w.HDC, dll=gdi)
create_bitmap = signature("CreateCompatibleBitmap", w.HBITMAP, w.HDC, c.c_int, c.c_int, dll=gdi)
select_object = signature("SelectObject", w.HGDIOBJ, w.HDC, w.HGDIOBJ, dll=gdi)
pixel = signature("GetPixel", w.DWORD, w.HDC, c.c_int, c.c_int, dll=gdi)
delete_dc = signature("DeleteDC", w.BOOL, w.HDC, dll=gdi)
delete_object = signature("DeleteObject", w.BOOL, w.HGDIOBJ, dll=gdi)


class KeyInput(c.Structure):
    _fields_ = [("virtual_key", w.WORD), ("scan", w.WORD), ("flags", w.DWORD), ("time", w.DWORD), ("extra", uintptr)]


class MouseInput(c.Structure):  # Keep the input union's native size and alignment.
    _fields_ = [("x", w.LONG), ("y", w.LONG), ("data", w.DWORD), ("flags", w.DWORD), ("time", w.DWORD), ("extra", uintptr)]


class InputData(c.Union):
    _fields_ = [("keyboard", KeyInput), ("mouse", MouseInput)]


class Input(c.Structure):
    _fields_ = [("type", w.DWORD), ("data", InputData)]


send_input = signature("SendInput", w.UINT, w.UINT, c.POINTER(Input), c.c_int)


def alt_x():
    events = (Input * 4)(*[Input(1, InputData(keyboard=KeyInput(key, 0, flags, 0, 0)))
                           for key, flags in [(0x12, 0), (0x58, 0), (0x58, 2), (0x12, 2)]])
    if send_input(len(events), events, c.sizeof(Input)) != len(events):
        raise c.WinError(c.get_last_error())


def owned(pid, classname, title=None):
    following = None
    while following := find_window(None, following, classname, title):
        owner = w.DWORD()
        thread_process(following, c.byref(owner))
        if owner.value == pid:
            return following
    return None


def wait_for(check, description):
    until = time.monotonic() + 5
    while time.monotonic() < until:
        if result := check():
            return result
        time.sleep(0.025)
    raise AssertionError(description)


def text(hwnd, message, index=0):
    buffer = c.create_unicode_buffer(1024)
    send(hwnd, message, index or (len(buffer) if message == 0x0D else 0), c.addressof(buffer))
    return buffer.value


def set_text(hwnd, value):
    buffer = c.create_unicode_buffer(value)
    assert send(hwnd, 0x0C, 0, c.addressof(buffer))


def rows(hwnd):
    return [text(hwnd, 0x189, i) for i in range(send(hwnd, 0x18B, 0, 0))]


def key(hwnd, value):
    assert post(hwnd, 0x100, value, 0)


def verify_rendered_list(panel, listing, dpi):
    bounds, list_bounds = w.RECT(), w.RECT()
    assert window_rect(panel, c.byref(bounds)) and window_rect(listing, c.byref(list_bounds))
    width, height = bounds.right - bounds.left, bounds.bottom - bounds.top
    screen = get_dc(panel)
    device = create_dc(screen)
    bitmap = create_bitmap(screen, width, height)
    previous = select_object(device, bitmap)
    try:
        assert screen and device and bitmap and previous, "Could not allocate the search capture bitmap"
        assert print_window(panel, device, 0), "PrintWindow did not capture the search panel"
        x = list_bounds.right - bounds.left - round(36 * dpi / 96)
        top = list_bounds.top - bounds.top
        selected = pixel(device, x, top + round(16 * dpi / 96))
        ordinary = pixel(device, x, top + round(48 * dpi / 96))
        assert selected != ordinary and 0xFFFFFFFF not in (selected, ordinary), "The drawn rows do not distinguish selection"
    finally:
        if previous:
            select_object(device, previous)
        if bitmap:
            delete_object(bitmap)
        if device:
            delete_dc(device)
        if screen:
            release_dc(panel, screen)


def shell_script(code, **values):
    settings = dict(os.environ, **{name: str(value) for name, value in values.items()})
    return subprocess.check_output(["powershell.exe", "-NoProfile", "-Command", code], env=settings,
                                   text=True, errors="replace", timeout=5).strip()


def explorer_item(folder, selected=None):
    return shell_script(r"""
        $s=New-Object -ComObject Shell.Application
        foreach($w in @($s.Windows())) {
          try {
            if ($w.Document.Folder.Self.Path -ne $env:DeskKitFolder) { continue }
            if ($env:DeskKitSelected -and $w.Document.SelectedItems().Item(0).Path -ne $env:DeskKitSelected) { continue }
            $w.HWND
            break
          } catch {}
        }
        """, DeskKitFolder=folder, DeskKitSelected=selected or "")


def explorer_windows():
    windows = set()
    following = None
    while following := find_window(None, following, "CabinetWClass", None):
        windows.add(following)
    return windows


def make_shortcut(path, target, arguments=""):
    path.parent.mkdir(parents=True, exist_ok=True)
    shell_script("$s=New-Object -ComObject WScript.Shell; $l=$s.CreateShortcut($env:DeskKitLink); "
                 "$l.TargetPath=$env:DeskKitTarget; $l.Arguments=$env:DeskKitArguments; $l.Save()",
                 DeskKitLink=path, DeskKitTarget=target, DeskKitArguments=arguments)


def verify_apps(search_dialog, tray, personal_programs, marker, shadow_marker):
    assert post(tray, 0x111, 11, 0)
    panel = wait_for(search_dialog, "Could not reopen application search")
    edit, listing = get_item(panel, 202), get_item(panel, 205)
    set_text(edit, "检索应用")
    wait_for(lambda: len(rows(listing)) == 2, "Application shortcuts did not appear under All")
    for _ in range(4):
        key(edit, 9)
    wait_for(lambda: text(get_item(panel, 203), 0x0D) == "应用", "Applications category missing")
    wait_for(lambda: len(rows(listing)) == 2 and all(row.startswith("应用") for row in rows(listing)),
             "Applications should filter and deduplicate relative shortcuts")
    set_text(edit, "个人检索应用")
    wait_for(lambda: len(rows(listing)) == 1 and str(personal_programs) in rows(listing)[0],
             "The user's shortcut did not take priority")
    key(edit, 13)
    wait_for(lambda: not alive(panel), "Opening an app should close search")
    wait_for(lambda: marker.is_file(), "Windows did not open the selected application shortcut")
    assert marker.read_text(encoding="utf-8") == "launched" and not shadow_marker.exists()
    print("Application shortcuts in All and Apps, precedence, extension filter and native launch passed")


def verify_recent(search_dialog, tray, app_history, system_history):
    assert post(tray, 0x111, 11, 0)
    panel = wait_for(search_dialog, "Could not open Recent search")
    edit, listing = get_item(panel, 202), get_item(panel, 205)
    for _ in range(5):
        key(edit, 9)
    wait_for(lambda: text(get_item(panel, 203), 0x0D) == "最近文档", "Recent category missing")
    wait_for(lambda: len(rows(listing)) == 2, "Recent source merge, stale filtering or deduplication failed")
    recent_rows = rows(listing)
    assert recent_rows[0].startswith(f"最近 · {app_history.name}")
    assert recent_rows[1].startswith(f"最近 · {system_history.name}")
    set_text(edit, "系统文档")
    wait_for(lambda: len(rows(listing)) == 1 and system_history.name in rows(listing)[0], "Recent FTS filter did not match the document's name")
    existing = explorer_windows()
    assert post(panel, 0x8064, 1, 0)
    wait_for(lambda: not alive(panel), "Recent path reveal did not close search")
    located = int(wait_for(lambda: explorer_item(system_history.parent, system_history), "Windows did not select the original document"))
    if located not in existing:
        post(located, 0x10, 0, 0)
    print("Recent Shell links and DeskKit history, recency, deduplication, empty/filter search and original path passed")


def verify_file_actions(search_dialog, tray, cache, source_file, shortcut, target):
    def open_query(query):
        assert post(tray, 0x111, 11, 0)
        panel = wait_for(search_dialog, "Could not reopen file search")
        edit, listing = get_item(panel, 202), get_item(panel, 205)
        set_text(edit, query)
        for _ in range(3):
            key(edit, 9)
        wait_for(lambda: text(get_item(panel, 203), 0x0D) == "文件", "Files category missing")
        return panel, edit, listing

    panel, edit, listing = open_query("隔离路径")
    wait_for(lambda: len(rows(listing)) == 2, "File source or configured boundary is incorrect")
    assert any(row.startswith(source_file.name) for row in rows(listing))
    assert any(row.startswith(shortcut.name) for row in rows(listing))
    with closing(sqlite3.connect((cache / "search-files.db").as_uri() + "?mode=ro", uri=True)) as db:
        before, = db.execute("SELECT rowid FROM indexed_files WHERE file_path=?", (str(shortcut),)).fetchone()
    key(edit, 27)
    wait_for(lambda: not alive(panel), "File panel did not close")
    renamed = source_file.with_name("隔离路径更新.txt")
    source_file.rename(renamed)
    panel, edit, listing = open_query("路径更新")
    wait_for(lambda: len(rows(listing)) == 1 and rows(listing)[0].startswith(renamed.name), "Incremental rename was not found")
    with closing(sqlite3.connect((cache / "search-files.db").as_uri() + "?mode=ro", uri=True)) as db:
        after, = db.execute("SELECT rowid FROM indexed_files WHERE file_path=?", (str(shortcut),)).fetchone()
        assert before == after, "The unchanged shortcut was rebuilt"
        assert not db.execute("SELECT 1 FROM indexed_files WHERE file_path=?", (str(source_file),)).fetchone()

    existing = explorer_windows()
    opened = set()
    try:
        assert post(panel, 0x8064, 1, 0)  # Ctrl+Enter's accept message. No synthetic global keys.
        wait_for(lambda: not alive(panel), "Reveal did not close search")
        opened.add(int(wait_for(lambda: explorer_item(renamed.parent, renamed), "Explorer did not select the searched file")))
        panel, edit, listing = open_query("路径入口")
        wait_for(lambda: len(rows(listing)) == 1 and rows(listing)[0].startswith(shortcut.name), "Shortcut file was not found")
        key(edit, 13)
        wait_for(lambda: not alive(panel), "Opening a file did not close search")
        opened.add(int(wait_for(lambda: explorer_item(target), "Windows did not open the selected shortcut")))
    finally:
        for window in opened - existing:
            post(window, 0x10, 0, 0)

    renamed.unlink()
    panel, edit, listing = open_query("路径更新")
    wait_for(lambda: text(get_item(panel, 204), 0x0D) == "没有匹配结果", "Deleted file still appeared in the next scan")
    key(edit, 27)
    wait_for(lambda: not alive(panel), "Empty file search did not close")
    print("Configured file roots, Unicode names, stable unchanged row, rename/delete, native Explorer selection and file open passed")


with tempfile.TemporaryDirectory(prefix="DeskKit-search-") as path:
    data = Path(path) / "data"

    def run(domain, *arguments):
        return subprocess.check_output([cli, domain, data, *arguments], encoding="utf-8").strip()

    note = run("--note", "add", "出发记录", "上午核对部署 'quote' \"yes\" 明早出发")
    removed = run("--note", "add", "删除记录", "核对部署")
    run("--note", "trash", removed)
    run("--todo", "add", "default", "核对部署 北区")
    run("--todo", "add", "default", "核对部署 南区")
    run("--todo", "add", "other", "核对部署 排除项")
    root_folder = Path(path) / "scoped files"
    source_file = root_folder / "子目录" / "隔离路径原件.txt"
    shortcut = root_folder / "隔离路径入口.lnk"
    target = Path(path) / "Shell 打开目标"
    if args.files:
        source_file.parent.mkdir(parents=True)
        source_file.write_text("DeskKit search fixture", encoding="utf-8")
        target.mkdir()
        (target / "隔离路径越界.txt").touch()
        make_shortcut(shortcut, target)
    personal_programs = data / "Programs" / "套件"
    app_marker, shadow_marker = Path(path) / "app-launched.txt", Path(path) / "shadow-app-launched.txt"
    if args.apps:
        common_programs = data / "CommonPrograms" / "套件"
        executable = Path(os.environ["SystemRoot"]) / "System32/WindowsPowerShell/v1.0/powershell.exe"

        def marker_args(marker):
            quoted = str(marker).replace("'", "''")
            return f'-NoProfile -NonInteractive -WindowStyle Hidden -Command "[IO.File]::WriteAllText(\'{quoted}\',\'launched\')"'

        make_shortcut(personal_programs / "个人检索应用.lnk", executable, marker_args(app_marker))
        make_shortcut(common_programs / "个人检索应用.lnk", executable, marker_args(shadow_marker))
        make_shortcut(common_programs / "公用检索应用.lnk", executable, marker_args(app_marker))
        (personal_programs / "检索应用排除.txt").touch()
    app_history = Path(path) / "桌匣文档.md"
    system_history = Path(path) / "系统文档.txt"
    if args.recent:
        app_history.touch()
        system_history.touch()
        shortcuts = data / "Recent"
        make_shortcut(shortcuts / "不同的系统链接标题.lnk", system_history)
        make_shortcut(shortcuts / "与桌匣重复.lnk", app_history)
        make_shortcut(shortcuts / "不存在.lnk", Path(path) / "失效文档.docx")
        cache = data / "cache"
        cache.mkdir()
        current_ms = int(time.time() * 1000) + 5000
        (cache / "recent-search.json").write_text(
            json.dumps([{"Path": str(app_history), "UnixMilliseconds": current_ms}]), encoding="utf-8")
    (data / "settings.json").write_text(json.dumps({"search": {"index_roots": [str(root_folder)] if args.files else []}}), encoding="utf-8")
    database = data / "deskkit.db"

    def search_source():
        if not args.mounted:
            return database.read_bytes()
        # The mounted reminder timer may initialize its own tables independently.
        with closing(sqlite3.connect(database.as_uri() + "?mode=ro", uri=True)) as connection:
            return (connection.execute("SELECT * FROM notes ORDER BY id").fetchall(),
                    connection.execute("SELECT * FROM todos ORDER BY id").fetchall())

    before = search_source()
    verify_registration = bool(register(None, 77, 0x4001, 0x58))
    if verify_registration:
        assert unregister(None, 77)
    elif args.desktop_input:
        raise c.WinError(c.get_last_error())
    launch = [exe, "--preview-quick-search", data]
    if args.mounted:
        portable = Path(path)
        for name in ("DeskKit.exe", "DeskKit.Guard.exe", "e_sqlite3.dll"):
            shutil.copy2(exe.with_name(name), portable / name)
        (portable / "portable.flag").touch()
        (data / "layout.json").write_text(
            r'{"version":2,"displays":[{"device_id":"\\\\.\\DISPLAY1","resolution":{"width":1920,"height":1080},"fences":[]}]}',
            encoding="utf-8",
        )
        launch = [portable / "DeskKit.exe"]
    process = subprocess.Popen(launch)
    try:
        tray = wait_for(lambda: owned(process.pid, "DeskKit.Tray"), "The preview tray did not start")
        if verify_registration:
            def app_owns_hotkey():
                if register(None, 77, 0x4001, 0x58):
                    assert unregister(None, 77)
                    return False
                return c.get_last_error() == 1409  # ERROR_HOTKEY_ALREADY_REGISTERED

            wait_for(app_owns_hotkey, "DeskKit did not reserve Alt+X")
            print("Windows confirmed DeskKit owns Alt+X")
        assert not owned(process.pid, "#32770", "桌匣快捷搜索"), "Search opened eagerly"
        if args.desktop_input:
            alt_x()
        else:
            assert post(tray, 0x0312, 1, 0x00580001)  # WM_HOTKEY, Alt+X
        def current_search():
            window = owned(process.pid, "#32770", "桌匣快捷搜索")
            return window if window and visible(window) else None
        panel = wait_for(current_search, "Alt+X did not open search")
        bounds = w.RECT()
        assert window_rect(panel, c.byref(bounds))
        dpi = get_dpi(panel)
        assert bounds.right - bounds.left == round(640 * dpi / 96)
        assert bounds.bottom - bounds.top == round(460 * dpi / 96)
        region = create_region(0, 0, 0, 0)
        try:
            radius = round(12 * dpi / 96)
            wait_for(lambda: window_region(panel, region) and not region_contains(region, 0, 0),
                     "Search window did not apply its rounded region")
            assert region_contains(region, radius, 1) and region_contains(region, 1, radius)
        finally:
            delete_object(region)
        edit = get_item(panel, 202)
        listing = get_item(panel, 205)
        set_text(edit, "核对部署")
        wait_for(lambda: len(rows(listing)) == 3, "FTS did not include both stores or retained a hidden record")
        verify_rendered_list(panel, listing, dpi)
        set_text(edit, "核对")
        wait_for(lambda: len(rows(listing)) == 3, "Two-character Chinese query failed")
        set_text(edit, '"yes"')
        wait_for(lambda: rows(listing) == ["便签 · 出发记录"], "Literal quote query or body indexing failed")
        set_text(edit, "核对部署")
        key(edit, 9)
        wait_for(lambda: rows(listing) == ["便签 · 出发记录"], "Tab did not select notes")
        key(edit, 9)
        wait_for(lambda: len(rows(listing)) == 2 and all(row.startswith("待办") for row in rows(listing)), "Tab did not select todos")
        key(edit, 40)
        wait_for(lambda: send(listing, 0x188, 0, 0) == 1, "Arrow Down did not select the second result")
        selected = rows(listing)[1].split(" · ", 1)[1]
        assert search_source() == before, "Searching changed the source database"
        key(edit, 13)
        todo = wait_for(lambda: owned(process.pid, "#32770", "待办"), "Enter did not open the todo panel")
        assert not alive(panel)
        def selected_todo():
            todos = get_item(todo, 104)
            selected_index = send(todos, 0x188, 0, 0) if todos else -1
            return selected_index >= 0 and text(todos, 0x189, selected_index).endswith(selected)

        wait_for(selected_todo, "Opening a result did not focus its todo")

        if args.mounted:
            restored = wait_for(lambda: owned(process.pid, "DeskKit.Note", "出发记录"), "Host did not restore the fixture note")
            assert post(restored, 0x10, 0, 0)
            wait_for(lambda: not alive(restored), "The restored fixture note did not close")
        assert post(tray, 0x111, 11, 0)
        panel = wait_for(current_search, "Tray command did not open note search")
        edit, listing = get_item(panel, 202), get_item(panel, 205)
        set_text(edit, '"yes"')
        wait_for(lambda: rows(listing) == ["便签 · 出发记录"], "The fixture note was not found")
        key(edit, 13)
        note_window = wait_for(lambda: owned(process.pid, "DeskKit.Note", "出发记录"), "Enter did not open the selected note")
        assert '"yes"' in text(get_item(note_window, 302), 0x0D)
        assert not alive(panel)
        assert post(note_window, 0x10, 0, 0)
        wait_for(lambda: not alive(note_window), "The selected note did not close")

        run("--note", "edit", note, "更新的便签", "新关键词")
        assert post(tray, 0x111, 11, 0)  # the normal tray search command
        panel = wait_for(current_search, "Tray command did not reopen search")
        edit, listing = get_item(panel, 202), get_item(panel, 205)
        set_text(edit, "新关键词")
        wait_for(lambda: rows(listing) == ["便签 · 更新的便签"], "Reopening retained a stale index")
        key(edit, 27)
        wait_for(lambda: not alive(panel), "Escape did not destroy the panel")
        if args.mounted:
            subprocess.run([launch[0], "--desktop-menu-action", "search"], timeout=5, check=True)
        else:
            assert post(tray, 0x111, 11, 0)
        panel = wait_for(current_search, "Search did not reopen after Escape")
        if get_foreground() == panel:
            assert foreground(todo), "Could not foreground the todo panel"
        else:
            assert post(panel, 0x0006, 1, 0)  # A non-input session cannot foreground this panel.
            assert post(panel, 0x0006, 0, todo)  # WM_ACTIVATE / WA_INACTIVE
        wait_for(lambda: not alive(panel), "Deactivation did not destroy the panel")
        changed = search_source()
        assert post(tray, 0x111, 11, 0)
        panel = wait_for(current_search, "Search did not reopen after deactivation")
        set_text(get_item(panel, 202), "关键词")
        wait_for(lambda: len(rows(get_item(panel, 205))) == 1, "Final search did not finish")
        key(get_item(panel, 202), 27)
        wait_for(lambda: not alive(panel), "Final panel did not close")
        assert search_source() == changed, "Searching changed the source database"
        if args.files:
            cache = (Path(path) if args.mounted else data) / "cache"
            verify_file_actions(current_search, tray, cache, source_file, shortcut, target)
        if args.apps:
            verify_apps(current_search, tray, personal_programs, app_marker, shadow_marker)
        if args.recent:
            verify_recent(current_search, tray, app_history, system_history)
        assert post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
        if verify_registration:
            assert register(None, 77, 0x4001, 0x58) and unregister(None, 77), "Alt+X was not released"
    finally:
        if process.poll() is None:
            process.kill()
            process.wait(timeout=5)

print(f"{'mounted host and desktop command' if args.mounted else 'isolated preview'}; "
      f"{'system Alt+X' if args.desktop_input else 'WM_HOTKEY'}; FTS5 literal/Chinese/body; categories; "
      "Enter opens selected note and todo; Escape/deactivate; fresh index; read-only search passed")
