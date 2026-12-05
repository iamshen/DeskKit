"""Observe four real windows and OS resource release in the safe mounted host."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from importlib import import_module
import json
from pathlib import Path
import subprocess
import time

from calendar_window import api, child, is_window, owned, process_windows, send
from working_set_pages import bind, kernel, pages
resident = import_module("widget-private-page-attribution").resident

host = import_module("mounted-host-performance")
get_gui = api("GetGuiResources", w.DWORD, w.HANDLE, w.DWORD)
get_handles = bind(kernel, "GetProcessHandleCount", w.BOOL, w.HANDLE, c.POINTER(w.DWORD))

class Io(c.Structure):
    _fields_ = [(name,c.c_ulonglong) for name in ("read_ops","write_ops","other_ops","read_bytes","write_bytes","other_bytes")]

get_io = bind(kernel, "GetProcessIoCounters", w.BOOL, w.HANDLE, c.POINTER(Io))

def resources(proc, guard, started, detailed):
    pid = proc.pid
    handle = int(proc._handle)
    data = Io()
    handles = w.DWORD()
    value = {
        "elapsed_ms":round(host.milliseconds(started,host.ticks()),3),
        "memory":host.memory(proc,guard),
        "user":get_gui(handle,1),
        "gdi":get_gui(handle,0)
    }
    assert get_io(handle,c.byref(data)) and get_handles(handle,c.byref(handles))
    value.update(io={name:getattr(data,name) for name,_ in data._fields_}, handles=handles.value)
    if detailed:
        value["pages"] = pages(handle,detailed=True)
        value["private_ranges"] = {f"{region:x}":len(addresses)*4096
                                   for region,addresses in resident(handle).items()}
        value["child_processes"] = host.child_ids(pid,"deskkit.exe")
    return value

def exercise(app, cli, stream, seconds, reverse, forced):
    with host.fixture(app,cli) as (home, files):
        original = host.desktop_icon_preference()
        with subprocess.Popen([home / "DeskKit.exe", "--measure-mounted-host"],cwd=home,
                              stdout=subprocess.PIPE,text=True,encoding="utf-8") as proc:
            guard = None
            view = None
            try:
                begin = host.ticks()
                tray = owned(proc,"DeskKit.Tray")
                fence = owned(proc,"DeskKit.DesktopFence","↗ 性能映射格", descendants=True)
                host.wait_for(lambda:host.visible(fence),"Initial fence was not visible")
                note = owned(proc,"DeskKit.Note","测量启动便签",descendants=True)
                host.wait_for(lambda:host.visible(note),"Restored note was not visible")
                pid, = host.wait_for(lambda:host.guard_ids(proc.pid),"Recovery guard did not start")
                guard = host.open_process(0x00100410,False,pid)
                assert guard
                view = host.Preview(proc,fence)
                view.submitted(begin, 12,12)
                assert host.wait_for(lambda:view.mounted_tick,"Normal initialisation did not finish")
                time.sleep(5)

                def row(stage, origin=begin, detail=True):
                    value=resources(proc,guard,origin,detail)
                    value.update(stage=stage,reverse=reverse,forced=forced)
                    print(json.dumps(value,ensure_ascii=False),file=stream,flush=True)
                    if detail:
                        print(stage,value["memory"]["total"],value["pages"]["totals"]["private"],
                              value["user"],value["gdi"],value["handles"],flush=True)

                row("first_idle")
                # Write genuine text through the normal native edit control, as in the installation test.
                editor=child(note,302)
                content=c.create_unicode_buffer("四窗自然静置归因")
                send(editor,0xB1,0,-1)
                send(editor,0xC2,1,c.addressof(content))
                assert send(editor,0xE,0,0)==len(content.value)
                todo=host.show_panel(proc,tray,7,"待办")
                assert send(child(todo,104),0x18B,0,0)>0
                calendar=host.show_panel(proc,tray,10,"桌面月历")
                upcoming=child(calendar,8)
                reply=c.c_size_t()
                assert upcoming and host.respond(calendar,0x111,8,upcoming,2,2000,c.byref(reply))
                assert send(child(calendar,10),0x18B,0,0)>0
                live=[(name,window) for name,window in (("calendar",calendar),("todos",todo),("note",note))]
                host.place_visible(fence,[window for _,window in live])
                search=host.show_panel(proc,tray,11,"桌匣快捷搜索")
                host.show_search_results(search)
                host.close_panel(search)
                settings=host.show_panel(proc,tray,12,"设置中心")
                host.close_panel(settings)

                quiet=host.ticks()
                start=time.monotonic()
                for sec in range(1,seconds+1):
                    time.sleep(max(0,start+sec-time.monotonic()))
                    row(f"idle_{sec}",quiet,sec==1 or sec%5==0 or sec==seconds)
                assert all(host.visible(window) for window in [fence,*[x[1] for x in live]])

                for name,window in (reversed(live) if reverse else live):
                    host.close_panel(window)
                    time.sleep(1.4)
                    row(f"closed_{name}",quiet)
                time.sleep(5)
                row("fence_only_after",quiet)
                assert host.desktop_icon_preference()==original
                if forced:
                    proc.kill()
                    assert proc.wait(5)!=0
                else:
                    assert host.post(tray,0x111,2,0) and proc.wait(5)==0
                status=w.DWORD()
                assert host.wait(guard,6000)==0 and host.exit_code(guard,c.byref(status)) and status.value==0
                assert host.desktop_icon_preference()==original
                print(json.dumps(dict(stage="exit",reverse=reverse,forced=forced,guard_exit=status.value)),
                      file=stream,flush=True)
            finally:
                if view:
                    view.close()
                if proc.poll() is None:
                    proc.kill()
                    proc.wait()
                if guard:
                    host.wait(guard,6000)
                    host.close_handle(guard)

def main():
    p=argparse.ArgumentParser(description=__doc__)
    for option in ("app","cli","out"):
        p.add_argument(f"--{option}",required=True,type=Path)
    p.add_argument("--seconds",default=35,type=int)
    p.add_argument("--rounds",default=2,type=int)
    args=p.parse_args()
    dpi=host.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    try:
        with args.out.open("x",encoding="utf-8") as output:
            for i in range(args.rounds):
                exercise(args.app,args.cli,output,args.seconds,i%2!=0,i%2!=0)
    finally:
        host.probe["set_dpi"](dpi)

if __name__=="__main__":
    main()
