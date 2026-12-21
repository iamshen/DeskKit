from importlib import import_module
from pathlib import Path
from ctypes import wintypes as w
import ctypes as c
import json, os, time
from working_set_pages import pages
installed = import_module("installed-desktop-performance")
probe = installed.probe
menu_module = import_module("installed-shell-menu")
MenuBar = menu_module.MenuBar
user = c.windll.user32
assert os.environ["USERNAME"].lower()=="wdagutilityaccount"
report = Path(r"C:\results\events.jsonl")
def log(**row):
    with report.open("a",encoding="utf8") as stream:
        print(json.dumps(dict(mode=mode, **row),ensure_ascii=False),file=stream)

def exercise(probe, process, fence, note, dpi):
    get_menu = probe.api("GetMenuBarInfo", w.BOOL, w.HWND, c.c_int, c.c_int, c.POINTER(MenuBar))
    label = probe.api("GetMenuStringW", c.c_int, w.HMENU, w.UINT, w.LPWSTR, c.c_int, w.UINT)
    item_rect = probe.api("GetMenuItemRect", w.BOOL, w.HWND,w.HMENU,w.UINT,c.POINTER(w.RECT))
    left, top, _, _ = probe.bounds(fence)
    x,y=left+round(28*dpi/96),top+round(54*dpi/96)
    def sample():
        result={}
        for pid in [process.pid]+probe.guard_ids(process.pid)+probe.child_ids(process.pid,"deskkit.exe"):
            handle=probe.open_process(0x410,False,pid)
            if handle:
                try: result[pid]=probe.working_set(handle)
                finally: probe.close_handle(handle)
        return dict(pids=result,total=sum(result.values()))
    def popup():
        window=user.FindWindowW("#32768",None)
        info=MenuBar(size=c.sizeof(MenuBar))
        if window and probe.visible(window) and get_menu(window,-4,0,c.byref(info)) and info.menu:
            return window,info.menu
    for command in ["cancel","复制","剪切","属性"]:
        if command in ("复制","剪切"):
            assert user.OpenClipboard(None)
            assert user.EmptyClipboard()
            user.CloseClipboard()
        started=probe.ticks()
        assert probe.post(fence,0x7b,fence,(x&65535)|((y&65535)<<16))
        window,menu=probe.wait_for(popup,"no popup",10)
        elapsed=probe.milliseconds(started,probe.ticks())
        labels={}
        for i in range(probe.api("GetMenuItemCount",c.c_int,w.HMENU)(menu)):
            buf=c.create_unicode_buffer(512)
            if label(menu,i,buf,len(buf),0x400):
                labels[buf.value.replace("&","")]=i
        time.sleep(.3)
        log(command=command,ms=elapsed,opened=sample(),labels=labels,foreground=user.GetForegroundWindow())
        if command=="cancel":
            user.keybd_event(27,0,0,0)
            user.keybd_event(27,0,2,0)
        else:
            index=next(i for name,i in labels.items() if name.startswith(command+"("))
            rect=w.RECT()
            assert item_rect(0,menu,index,c.byref(rect))
            user.SetCursorPos((rect.left+rect.right)//2,(rect.top+rect.bottom)//2)
            time.sleep(.12)
            user.mouse_event(2,0,0,0,0)
            user.mouse_event(4,0,0,0,0)
        probe.wait_for(lambda:not popup(),"menu not dismissed")
        time.sleep(5 if command=="cancel" else 1.2)
        dialog=user.FindWindowW("#32770",None)
        file_path=c.create_unicode_buffer(512)
        if command in ("复制","剪切") and user.OpenClipboard(None):
            try:
                get_data=probe.api("GetClipboardData",w.HANDLE,w.UINT)
                hdrop=get_data(15)
                if hdrop:
                    query=probe.native(c.windll.shell32,"DragQueryFileW",w.UINT,w.HANDLE,w.UINT,w.LPWSTR,w.UINT)
                    query(hdrop,0,file_path,512)
            finally:
                user.CloseClipboard()
        log(command=command,path=file_path.value,closed=sample(),hdrop=user.IsClipboardFormatAvailable(15),
            dialog=installed.text(dialog) if dialog else None,foreground=user.GetForegroundWindow())
        if dialog: probe.post(dialog,0x10,0,0)
    return True
menu_module.exercise=exercise
probe.probe["set_dpi"](w.HANDLE(-4))
app=Path(r"C:\app\DeskKit.exe")
cli=app.with_name("deskkit-cli.exe")
desktop=Path(r"C:\TestDesktop")
installed.redirect_desktop(desktop)
for i in range(12):
    (desktop/f"z{i:02d}.txt").write_text("DeskKit Windows Sandbox fixture",encoding="utf8")
for mode in ("host","worker"):
    os.environ["PROBE_MODE"]=mode
    data=Path(os.environ["APPDATA"])/"DeskKit"
    cache=Path(os.environ["LOCALAPPDATA"])/"DeskKit"
    installed.seed(cli,data,desktop)
    row=installed.measure(app,cli,cache,desktop,terminate=False,capture_pages=pages,
                          capture_window_phases=False,verify_shell_menu=True)
    log(visible=row["combined_visible"],guard=row["guard_exit"],icons=row["icons_after"])
    data.rename(data.with_name(mode+"-data"))
    cache.rename(cache.with_name(mode+"-cache"))
