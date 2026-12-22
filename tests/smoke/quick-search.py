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
import sys
import tempfile
from threading import Event, Thread
import time
import uuid

from msaa_probe import msaa_names
from calendar_window import process_windows


parser = argparse.ArgumentParser()
parser.add_argument("--desktop-input", action="store_true", help="Send the real system-wide Alt+X chord")
parser.add_argument("--mounted", action="store_true", help="Use the real portable desktop host with an empty fence layout")
parser.add_argument("--files", action="store_true", help="Also verify file search and Shell operations on a disposable directory")
parser.add_argument("--apps", action="store_true", help="Verify application shortcuts from the preview's two isolated Programs roots")
parser.add_argument("--recent", action="store_true", help="Verify isolated Recent shortcuts and DeskKit's disposable cache")
parser.add_argument("--everything", action="store_true", help="Query the running Everything database for a unique disposable fixture")
parser.add_argument("--fallback", action="store_true", help="Enable Everything but use an isolated nonexistent instance; requires --files")
parser.add_argument("--timeout", action="store_true", help="Verify fallback from an isolated provider that accepts queries and never replies")
parser.add_argument("--measure-rendering", action="store_true", help="Measure a populated search panel and its host after close")
parser.add_argument("--published-app", type=Path, help="Use the given published DeskKit.exe for a comparison run")
args = parser.parse_args()
args.fallback |= args.timeout
if (args.apps or args.recent or args.fallback) and args.mounted:
    parser.error("Use the isolated preview for shortcut, Recent and fallback fixtures.")
if args.fallback and not args.files:
    parser.error("--fallback needs the --files fixture.")
if args.everything and (args.fallback or args.files):
    parser.error("Test real Everything with an empty local file scope.")
root = Path(__file__).resolve().parents[2]
publish = "bin/Release/net11.0-windows/win-x64/publish"
exe = args.published_app or root / "src/DeskKit.App" / publish / "DeskKit.exe"
cli = root / "src/DeskKit.Cli" / publish / "deskkit-cli.exe"
if args.published_app and (exe.parent / "deskkit-cli.exe").is_file():
    cli = exe.parent / "deskkit-cli.exe"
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


def capture_panel(panel, state):
    if os.environ.get("USERNAME") != "WDAGUtilityAccount" or not os.environ.get("DESKKIT_SEARCH_SHOTS"):
        return
    bounds = w.RECT()
    assert window_rect(panel, c.byref(bounds))
    time.sleep(.3)
    target = Path(os.environ["DESKKIT_SEARCH_SHOTS"]) / f"{state}.png"
    command = f"""
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new({bounds.right - bounds.left},{bounds.bottom - bounds.top})
$g=[Drawing.Graphics]::FromImage($b)
try {{
    $g.CopyFromScreen({bounds.left},{bounds.top},0,0,$b.Size)
    $b.Save($env:DKShotPath,[Drawing.Imaging.ImageFormat]::Png)
}} finally {{ $g.Dispose(); $b.Dispose() }}
"""
    subprocess.run(["powershell.exe", "-NoProfile", "-Command", command], timeout=15,
                   env=dict(os.environ, DKShotPath=str(target)), check=True)


def verify_recent(search_dialog, tray, app_history, system_history):
    assert post(tray, 0x111, 11, 0)
    panel = wait_for(search_dialog, "Could not open Recent search")
    edit, listing = get_item(panel, 202), get_item(panel, 205)
    set_text(edit, "系统文档")
    wait_for(lambda: any(system_history.name in row for row in rows(listing)), "All results lost the system Recent entry")
    set_text(edit, "")
    for _ in range(5):
        key(edit, 9)
    wait_for(lambda: text(get_item(panel, 203), 0x0D) == "最近文档", "Recent category missing")
    wait_for(lambda: len(rows(listing)) == 2, "Recent source merge, stale filtering or deduplication failed")
    capture_panel(panel, "recent")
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


def verify_everything(search_dialog, fixture, cache):
    panel = wait_for(search_dialog, "Could not open Everything search")
    edit, listing = get_item(panel, 202), get_item(panel, 205)
    # Two real queries into Everything, both contain only a unique disposable filename.
    set_text(edit, fixture.stem + "missing")
    for _ in range(3):
        key(edit, 9)
    wait_for(lambda: text(get_item(panel, 203), 0x0D) == "文件", "Files category missing")
    wait_for(lambda: text(get_item(panel, 204), 0x0D) == "没有匹配结果", "Everything did not return a valid empty result")
    # The running index may ingest a newly created fixture after the first query.
    found = False
    for attempt in range(24):
        set_text(edit, fixture.stem if attempt % 2 == 0 else fixture.name)
        time.sleep(0.25)
        matches = rows(listing)
        if len(matches) == 1 and matches[0].startswith(fixture.name):
            found = True
            break
    assert found, f"Everything did not index the disposable fixture; rows={rows(listing)!r}, fallback={(cache / 'search-files.db').exists()}"
    assert not args.mounted or cache.is_dir(), "Missing portable cache root"
    assert not (cache / "search-files.db").exists(), "Usable Everything unexpectedly started the fallback scanner"
    key(edit, 27)
    wait_for(lambda: not alive(panel), "Everything result window did not close")
    print("Running Everything answered isolated queries; result and valid empty reply, no fallback database")


def stalled_everything(instance):
    ready = Event()
    requests, windows = [], []
    module = signature("GetModuleHandleW", w.HINSTANCE, w.LPCWSTR, dll=c.WinDLL("kernel32"))(None)
    callback_type = c.WINFUNCTYPE(lresult, w.HWND, w.UINT, uintptr, lresult)
    default = signature("DefWindowProcW", lresult, w.HWND, w.UINT, uintptr, lresult)
    destroy = signature("DestroyWindow", w.BOOL, w.HWND)
    quit_message = signature("PostQuitMessage", None, c.c_int)

    @callback_type
    def handle(hwnd, message, wparam, lparam):
        if message == 0x0400 and wparam == 401:
            return 1  # Report the database loaded.
        if message == 0x004A:
            requests.append(wparam)
            return 1  # Accept, then deliberately omit the response.
        if message == 0x0010:
            destroy(hwnd)
            quit_message(0)
            return 0
        return default(hwnd, message, wparam, lparam)

    class WindowClass(c.Structure):
        _fields_ = [("style", w.UINT), ("procedure", callback_type), ("class_extra", c.c_int),
                    ("extra", c.c_int), ("module", w.HINSTANCE), ("icon", w.HICON), ("cursor", w.HANDLE),
                    ("brush", w.HBRUSH), ("menu", w.LPCWSTR), ("name", w.LPCWSTR)]

    name = f"EVERYTHING_TASKBAR_NOTIFICATION_({instance})"
    window_class = WindowClass(0, handle, 0, 0, module, None, None, None, None, name)
    register_class = signature("RegisterClassW", w.ATOM, c.POINTER(WindowClass))
    unregister_class = signature("UnregisterClassW", w.BOOL, w.LPCWSTR, w.HINSTANCE)
    create = signature("CreateWindowExW", w.HWND, w.DWORD, w.LPCWSTR, w.LPCWSTR, w.DWORD,
                       c.c_int, c.c_int, c.c_int, c.c_int, w.HWND, w.HMENU, w.HINSTANCE, w.LPVOID)
    get_message = signature("GetMessageW", c.c_int, c.POINTER(w.MSG), w.HWND, w.UINT, w.UINT)
    dispatch = signature("DispatchMessageW", lresult, c.POINTER(w.MSG))

    def run():
        if register_class(c.byref(window_class)):
            windows.append(create(0, name, None, 0, 0, 0, 0, 0, None, None, module, None))
        ready.set()
        if windows and windows[0]:
            message = w.MSG()
            while get_message(c.byref(message), None, 0, 0) > 0:
                dispatch(c.byref(message))
        unregister_class(name, module)

    worker = Thread(target=run, daemon=True)
    worker.start()
    assert ready.wait(3) and windows and windows[0], "Could not start the isolated IPC fixture"
    return windows[0], worker, requests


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
    expected = rows(listing)
    set_text(edit, "无匹配文件")
    wait_for(lambda: not rows(listing), "Previous file results did not clear")
    set_text(edit, "路径")
    wait_for(lambda: rows(listing) == expected, "Two-character query lost a file or changed its order")
    with closing(sqlite3.connect((cache / "search-files.db").as_uri() + "?mode=ro", uri=True)) as db:
        before, = db.execute("SELECT rowid FROM indexed_files WHERE file_path=?", (str(shortcut),)).fetchone()
    key(edit, 27)
    wait_for(lambda: not alive(panel), "File panel did not close")
    renamed = source_file.with_name("隔离路径更新.txt")
    source_file.rename(renamed)
    panel, edit, listing = open_query("更新")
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


with tempfile.TemporaryDirectory(prefix="DeskKit-search-", dir=root if args.everything else None) as path:
    path = Path(path).resolve()
    data = Path(path) / "data"

    def run(domain, *arguments):
        return subprocess.check_output([cli, domain, data, *arguments], encoding="utf-8").strip()

    note = run("--note", "add", "出发记录", "上午核对部署 'quote' \"yes\" 明早出发")
    removed = run("--note", "add", "删除记录", "核对部署")
    run("--note", "trash", removed)
    for task in ["核对部署 北区", "核对部署 南区"]:
        run("--todo", "done", run("--todo", "add", "default", task))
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
    app_history = Path(path) / "示例文档.md"
    system_history = Path(path) / "系统文档.txt"
    if args.recent:
        app_history.touch()
        system_history.touch()
        shortcuts = data / "Recent"
        make_shortcut(shortcuts / "不同的系统链接标题.lnk", system_history)
        make_shortcut(shortcuts / "与示例重复.lnk", app_history)
        make_shortcut(shortcuts / "不存在.lnk", Path(path) / "失效文档.docx")
        cache = data / "cache"
        cache.mkdir()
        current_ms = int(time.time() * 1000) + 5000
        (cache / "recent-search.json").write_text(
            json.dumps([{"Path": str(app_history), "UnixMilliseconds": current_ms}]), encoding="utf-8")
    everything_fixture = Path(path) / f"DeskKit-Everything-{uuid.uuid4().hex}.txt"
    if args.everything:
        everything_fixture.touch()
    (data / "settings.json").write_text(json.dumps({"search": {
        "index_roots": [str(root_folder)] if args.files else [],
        "prefer_everything": args.everything or args.fallback,
    }, "widgets": {"todo_auto_collapse": True}}), encoding="utf-8")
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
    stalled = None
    if args.fallback:
        instance = "DeskKitIsolated" + uuid.uuid4().hex
        launch.append(instance)
        if args.timeout:
            stalled = stalled_everything(instance)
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
        assert not owned(process.pid, "#32770", "DeskKit 快捷搜索"), "Search opened eagerly"
        if args.measure_rendering or not verify_registration:
            if not verify_registration:
                print("Alt+X occupied: using preview tray command; hotkey not tested")
            assert post(tray, 0x111, 11, 0)
        elif args.desktop_input:
            alt_x()
        else:
            assert post(tray, 0x0312, 1, 0x00580001)  # WM_HOTKEY, Alt+X
        def current_search():
            window = owned(process.pid, "#32770", "DeskKit 快捷搜索")
            return window if window and visible(window) else None

        if args.everything:
            verify_everything(current_search, everything_fixture, (path if args.mounted else data) / "cache")
            assert post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            if verify_registration:
                assert register(None, 77, 0x4001, 0x58) and unregister(None, 77), "Alt+X was not released"
            sys.exit(0)
        panel = wait_for(current_search, "Alt+X did not open search")
        bounds = w.RECT()
        assert window_rect(panel, c.byref(bounds))
        dpi = get_dpi(panel)
        assert bounds.right - bounds.left == round(640 * dpi / 96)
        assert bounds.bottom - bounds.top == round(48 * dpi / 96)
        anchor = (bounds.left, bounds.top)
        capture_panel(panel, "empty")
        region = create_region(0, 0, 0, 0)
        try:
            radius = round(12 * dpi / 96)
            wait_for(lambda: window_region(panel, region) and not region_contains(region, 0, 0),
                     "Search window did not apply its rounded region")
            assert region_contains(region, radius, 1) and region_contains(region, 1, radius)
        finally:
            delete_object(region)
        edit = get_item(panel, 202)
        assert msaa_names(edit) == "搜索 DeskKit 与文件", "Missing accessible search input name"
        listing = get_item(panel, 205)
        if not (args.recent or args.mounted or args.apps or args.files):
            for _ in range(5):
                key(edit, 9)
            status = get_item(panel, 204)
            wait_for(lambda: visible(status) and text(status, 0x0D) == "暂无最近文档", "Empty history was blank")
            capture_panel(panel, "no-history")
            set_text(edit, "no-such-document")
            wait_for(lambda: text(status, 0x0D) == "没有匹配结果", "Filtering was confused with empty history")
            set_text(edit, "")
            key(edit, 9)
            wait_for(lambda: window_rect(panel, c.byref(bounds)) and bounds.bottom - bounds.top == round(48 * dpi / 96),
                     "Leaving empty history did not restore the compact bar")
        set_text(edit, "核对部署")
        wait_for(lambda: len(rows(listing)) == 3, "FTS did not include both stores or retained a hidden record")
        assert window_rect(panel, c.byref(bounds)) and (bounds.left, bounds.top) == anchor
        assert bounds.bottom - bounds.top == round(160 * dpi / 96)
        set_text(edit, "")
        wait_for(lambda: window_rect(panel, c.byref(bounds)) and bounds.bottom - bounds.top == round(48 * dpi / 96),
                 "Clearing the query did not collapse the panel")
        set_text(edit, "核对部署")
        wait_for(lambda: len(rows(listing)) == 3, "Reopening search results lost records")
        verify_rendered_list(panel, listing, dpi)
        if args.measure_rendering:
            def working_set():
                result = subprocess.check_output(["pwsh", "-NoProfile", "-Command", f"(Get-Process -Id {process.pid}).WorkingSet64"])
                return int(result.strip())
            time.sleep(1)
            opened = working_set()
            assert post(panel, 0x10, 0, 0)
            wait_for(lambda: not alive(panel), "Search window remained open")
            time.sleep(5)
            print(f"Populated search open={opened} closed={working_set()} bytes")
            assert post(tray, 0x111, 2, 0) and process.wait(timeout=5) == 0
            sys.exit(0)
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
        todo = wait_for(lambda: next(iter(process_windows(process.pid, "#32770", "待办")), None), "Enter did not open the todo panel")
        assert not alive(panel)
        def selected_todo():
            todos = get_item(todo, 104)
            selected_index = send(todos, 0x188, 0, 0) if todos else -1
            return selected_index >= 0 and text(todos, 0x189, selected_index) == f"已完成：{selected}"

        wait_for(selected_todo, "Opening a result did not focus its todo")

        if args.mounted:
            restored = wait_for(lambda: next(iter(process_windows(process.pid, "DeskKit.Note", "出发记录")), None), "Host did not restore the fixture note")
            assert post(restored, 0x10, 0, 0)
            wait_for(lambda: not alive(restored), "The restored fixture note did not close")
        assert post(tray, 0x111, 11, 0)
        panel = wait_for(current_search, "Tray command did not open note search")
        edit, listing = get_item(panel, 202), get_item(panel, 205)
        set_text(edit, '"yes"')
        wait_for(lambda: rows(listing) == ["便签 · 出发记录"], "The fixture note was not found")
        key(edit, 13)
        note_window = wait_for(lambda: next(iter(process_windows(process.pid, "DeskKit.Note", "出发记录")), None), "Enter did not open the selected note")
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
        if stalled:
            window, worker, requests = stalled
            assert post(window, 0x10, 0, 0)
            worker.join(3)
            assert not worker.is_alive() and requests, "The timeout fixture never received a native query"

if args.fallback:
    print(f"Everything {'reply timeout' if args.timeout else 'absent'}; configured FTS5 files remained available")

print(f"{'mounted host and desktop command' if args.mounted else 'isolated preview'}; "
      f"{'system Alt+X' if args.desktop_input else 'WM_HOTKEY' if verify_registration else 'tray command'}; FTS5 literal/Chinese/body; categories; "
      "Enter opens selected note and todo; Escape/deactivate; fresh index; read-only search passed")
