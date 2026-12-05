
"""Same installed Native AOT binary, isolated GC environment and real windows."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from datetime import date, datetime, time, timedelta
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import time as clock
import winreg

from calendar_window import child, is_window, text
from working_set_pages import pages

installed = import_module("installed-desktop-performance")
images = import_module("installed-image-note-performance")
host = installed.probe
kernel = host.kernel
open_thread = host.native(kernel, "OpenThread", w.HANDLE, w.DWORD, w.BOOL, w.DWORD)
thread_description = host.native(kernel, "GetThreadDescription", c.c_long, w.HANDLE, c.POINTER(c.c_void_p))
free = host.native(kernel, "LocalFree", w.HANDLE, w.HANDLE)


class ThreadEntry(c.Structure):
    _fields_ = [(key,w.DWORD) for key in ("size","usage","ident","owner","base","delta","flags")]


thread_first = host.native(kernel, "Thread32First", w.BOOL, w.HANDLE, c.POINTER(ThreadEntry))
thread_next = host.native(kernel, "Thread32Next", w.BOOL, w.HANDLE, c.POINTER(ThreadEntry))
get_pid = host.native(kernel, "GetProcessId", w.DWORD, w.HANDLE)


def named_threads(pid):
    snapshot = host.snapshot(4,0)
    assert snapshot != w.HANDLE(-1).value
    names=[]
    try:
        current=ThreadEntry(size=c.sizeof(ThreadEntry))
        exists=thread_first(snapshot,c.byref(current))
        while exists:
            if current.owner==pid:
                thread=open_thread(0x0800,False,current.ident)
                if thread:
                    try:
                        name=c.c_void_p()
                        if thread_description(thread,c.byref(name))>=0:
                            try:
                                value=c.wstring_at(name)
                                if value:
                                    names.append(value)
                            finally:
                                free(name)
                    finally:
                        host.close_handle(thread)
            exists=thread_next(snapshot,c.byref(current))
        return sorted(names)
    finally:
        host.close_handle(snapshot)


def capture(handle, detailed=False):
    record=pages(handle,detailed=detailed)
    record["named_threads"]=named_threads(get_pid(handle))
    return record


def selection(label):
    for key in tuple(os.environ):
        if key.casefold() in ("dotnet_gcconcurrent","complus_gcconcurrent"):
            del os.environ[key]
    if label=="blocking":
        os.environ["DOTNET_gcConcurrent"]="0"


def editor_text(hwnd):
    value=c.create_unicode_buffer(512)
    host.send(hwnd,0xD,len(value),c.addressof(value))
    return value.value


def list_text(hwnd,index):
    size=host.send(hwnd,0x18a,index,0)
    assert size>0
    value=c.create_unicode_buffer(size+1)
    assert host.send(hwnd,0x189,index,c.addressof(value))==size
    return value.value


def elapsed(start):
    return round(host.milliseconds(start,host.ticks()),4)


def add_busy_data(data):
    soon = datetime.combine(date.today()+timedelta(days=2), time(12))
    stamp=int(soon.timestamp())
    with closing(sqlite3.connect(data/"deskkit.db",timeout=6)) as db, db:
        tasks=[(f"gc-task-{i:05}",f"压力待办-{i:05}",stamp+(i%37)*60,1+i%3,stamp) for i in range(6000)]
        events=[(f"gc-date-{i:05}",f"压力日程-{i:05}",stamp+(i%37)*60,stamp+(i%37)*60+5,stamp) for i in range(6000)]
        db.executemany("INSERT INTO calendar_events(id,title,start_at,end_at,created_at) VALUES(?,?,?,?,?)",events)
        db.executemany("INSERT INTO todos(id,content,due_date,priority,created_at) VALUES(?,?,?,?,?)",tasks)
        context="本地搜索索引 垃圾收集测试 混合文字 "+("耐用查询 数据量 图片源  " * 32)
        db.executemany("""INSERT INTO notes(id,title,content_markdown,pos_x,pos_y,width,height,
                    created_at,updated_at) VALUES(?,?,?,?,?,?,?,?,?)""",
                    ((f"gc-note-{i:05}",f"压力搜索-{i:05}",f"{i:05} {context}",0,0,320,240,stamp,stamp)
                     for i in range(6000)))


def busy(process,guard,tray,note,todo,calendar,data):
    add_busy_data(data)
    calendar_rows=child(calendar,10)
    edit=child(note,302)
    wanted=(date.today()+timedelta(days=1)).isoformat()
    day=next(i for i in range(100,142) if text(child(calendar,i)).startswith(wanted))
    assert host.visible(edit) and host.visible(calendar_rows)
    metrics=[]
    previous=editor_text(edit)
    for index in range(4):
        start=host.ticks()
        # The real month-by-date refresh and input go through the same native UI queue.
        assert host.post(calendar,0x111,day,0)
        assert host.post(edit,0x102,ord(str(index+1)),1)
        expected=previous+str(index+1)
        def entered():
            value=editor_text(edit)
            # Do not assume the restored EDIT's caret began at the end.
            if len(value)==len(previous)+1 and str(index+1) in value:
                return value
        after=host.wait_for(entered,"The native edit did not handle a queued character",12)
        note_time=elapsed(start)
        assert len(after)==len(expected)
        count=host.send(calendar_rows,0x18B,0,0)
        assert count==12001,count
        assert "压力" in list_text(calendar_rows,count-1)
        metrics.append(dict(operation="calendar_and_edit", index=index+1, rows=count,
                            note_message_to_ack_ms=note_time, label_complete_ms=elapsed(start)))
        previous=after

    for index in range(4):
        start=host.ticks()
        search=host.show_panel(process,tray,11,"桌匣快捷搜索")
        editor,results=child(search,202),child(search,205)
        assert editor and results
        term=f"压力搜索-{5900+index:05}"
        query=c.create_unicode_buffer(term)
        query_start=host.ticks()
        assert host.send(editor,0xC,0,c.addressof(query))
        # Native EDIT input in the note is submitted while widget indexing/filtering is in progress.
        token=chr(ord("u")+index)
        send_at=host.ticks()
        assert host.post(edit,0x102,ord(token),1)
        previous=host.wait_for(lambda:(actual if token in (actual:=editor_text(edit)) else None),
                               "Note input did not return while searching",12)
        note_time=elapsed(send_at)
        def hit():
            return any(term in list_text(results,i) for i in range(host.send(results,0x18B,0,0)))
        host.wait_for(hit,"The large stored note was not returned by search",15)
        metrics.append(dict(operation="search_and_edit",index=index+1,docs=6000,content=term,
                            note_message_to_ack_ms=note_time,query_to_result_ms=elapsed(query_start),
                            open_to_result_ms=elapsed(start)))
        host.close_panel(search)

    def saved():
        with closing(sqlite3.connect(data/"deskkit.db")) as db:
            value,=db.execute("SELECT content_markdown FROM notes WHERE title='测量启动便签'").fetchone()
            return value==previous
    host.wait_for(saved,"Queued real EDIT text was not persisted",5)
    after=dict(working=host.memory(process,guard),
               snapshot=capture(int(process._handle),detailed=True))
    clock.sleep(1.35)
    settled=dict(working=host.memory(process,guard),snapshot=capture(int(process._handle),detailed=True))
    return dict(samples=metrics,saved_text=previous,after=after,settled=settled)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out",type=Path,required=True)
    parser.add_argument("--sha256",required=True)
    args=parser.parse_args()
    assert os.environ.get("USERNAME","").casefold()=="wdagutilityaccount"
    local,roaming=(Path(os.environ[key]) for key in ("LOCALAPPDATA","APPDATA"))
    app=local/"Programs/DeskKit/DeskKit.exe"
    data,cache=roaming/"DeskKit",local/"DeskKit"
    cli=app.with_name("deskkit-cli.exe")
    names=("DeskKit.exe","deskkit-cli.exe","DeskKit.Guard.exe","e_sqlite3.dll")
    payload={name:sha256(app.with_name(name).read_bytes()).hexdigest() for name in names}
    assert payload["DeskKit.exe"]==args.sha256.lower() and not app.with_name("portable.flag").exists()
    root=Path.home()/"DeskKitGcProof"
    root.mkdir()
    desktop=root/"RedirectedDesktop"
    installed.redirect_desktop(desktop)
    original={f"z{index:02d}.txt":b"DeskKit GC test" for index in range(12)}
    for name,value in original.items():
        (desktop/name).write_bytes(value)
    png=root/"Source.png"
    png.write_bytes(images.fixture_png())
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE,r"SOFTWARE\Microsoft\Windows NT\CurrentVersion") as version:
        guest=".".join(str(winreg.QueryValueEx(version,key)[0]) for key in ("CurrentBuildNumber","UBR"))
    dpi=host.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    try:
        with args.out.open("x",encoding="utf-8") as results:
            for pair in (1,2):
                for mode in (("default","blocking") if pair==1 else ("blocking","default")):
                    print("start",pair,mode,flush=True)
                    assert not data.exists() and not cache.exists()
                    selection("default")
                    installed.seed(cli,data,desktop)
                    image=pair==2
                    if image:
                        with closing(sqlite3.connect(data/"deskkit.db")) as db:
                            note,=db.execute("SELECT id FROM notes WHERE title='测量启动便签'").fetchone()
                        rel=subprocess.check_output([cli,"--note",data,"attach",note,png],encoding="utf-8").strip()
                    selection(mode)
                    result=installed.measure(app,cli,cache,desktop,terminate=pair==2,capture_pages=capture,
                        capture_window_phases=False, inspect_restored_note=lambda note:images.observe_note(note,image),
                        after_refresh=lambda proc,guard,tray,note,todo,cal:busy(proc,guard,tray,note,todo,cal,data))
                    if image:
                        assert (data/rel).read_bytes()==png.read_bytes()
                    assert {p.name:p.read_bytes() for p in desktop.iterdir()}==original
                    assert result["guard_exit"]==0
                    print(json.dumps(dict(pair=pair,mode=mode,scenario="image" if image else "text",
                        old_payload=payload,guest=guest,**result),ensure_ascii=False),file=results,flush=True)
                    print("pass",pair,mode,result["combined_visible"]["total"],flush=True)
                    data.rename(root/f"{pair}-{mode}-data")
                    cache.rename(root/f"{pair}-{mode}-cache")
    finally:
        host.probe["set_dpi"](dpi)


if __name__=="__main__":
    main()
