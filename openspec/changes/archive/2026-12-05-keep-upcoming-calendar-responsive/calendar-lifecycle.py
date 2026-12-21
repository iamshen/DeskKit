"""Verify native accessibility and discard/reload behavior for a very large calendar."""
from contextlib import closing
import argparse
import ctypes as c
from datetime import date, datetime, time, timedelta
import json
from importlib import import_module
import os
from pathlib import Path
import sqlite3
import subprocess
import tempfile
import time as clock

from calendar_window import child, is_window, owned, owner, send, text
shared = import_module("calendar-phase")
harness, host, redraw, wmtext = shared.harness, shared.host, shared.redraw, shared.wmtext

accessibility = r"""
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
Add-Type -ReferencedAssemblies Accessibility -TypeDefinition @'
using System;
using Accessibility;
using System.Runtime.InteropServices;
public static class ReadDeskKitList {
    [DllImport("oleacc.dll")]
    static extern int AccessibleObjectFromWindow(IntPtr window, uint objectId, ref Guid id,
        [MarshalAs(UnmanagedType.Interface)] out IAccessible value);
    public static string[] Read(long hwnd) {
        var iid = typeof(IAccessible).GUID;
        IAccessible list;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(new IntPtr(hwnd), unchecked((uint)-4), ref iid, out list));
        try {
            return new[] {list.get_accName(0), list.get_accRole(0).ToString(),
                list.accChildCount.ToString(), list.get_accName(1), list.get_accName(list.accChildCount)};
        } finally { Marshal.FinalReleaseComObject(list); }
    }
}
'@
[ReadDeskKitList]::Read([long]$env:DESKKIT_TEST_LIST) | ConvertTo-Json -Compress
"""

def accessible(list):
    result = subprocess.check_output(["powershell.exe","-NoProfile","-NonInteractive","-Command",accessibility],
        encoding="utf-8",env=dict(os.environ,DESKKIT_TEST_LIST=str(list)))
    return json.loads(result)

class GuiThread(c.Structure):
    _fields_=[("size",host.w.DWORD),("flags",host.w.DWORD)]+[(field,host.w.HWND)
        for field in ("active","focus","capture","menu","move","caret")]+[("caret_rect",host.w.RECT)]
gui=host.api("GetGUIThreadInfo",host.w.BOOL,host.w.DWORD,c.POINTER(GuiThread))
def focus(window):
    pid=host.w.DWORD()
    thread=owner(window,c.byref(pid))
    state=GuiThread(size=c.sizeof(GuiThread))
    assert gui(thread,c.byref(state))
    return state.focus

def read_line(list,index):
    size=send(list,0x18A,index,0)
    assert size>=0
    target=c.create_unicode_buffer(size+1)
    assert send(list,0x189,index,c.addressof(target))==size
    return target.value

def stamp(day,hour,minute):
    return int(datetime.combine(day,time(hour,minute)).timestamp())

def main():
    args=argparse.ArgumentParser(description=__doc__)
    args.add_argument("--app",type=Path,required=True)
    args.add_argument("--cli",type=Path,required=True)
    args.add_argument("--out",type=Path,required=True)
    opts=args.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-rapid-") as path:
        data=Path(path)
        labels,tomorrow,_,_=harness["seed"](data,opts.cli,6000)
        subprocess.run([opts.cli,"--note",data,"add","输入回执","原生等待核对"],check=True,capture_output=True)
        long_title="长标题"+("甲乙丙"*110)+"abc"
        modified=long_title[:-3]+"ABC"
        busy=date.today()+timedelta(days=2)
        across_day=busy+timedelta(days=1)
        cross_begin=stamp(across_day,23,45)
        cross_end=stamp(across_day+timedelta(days=1),0,22)
        with closing(sqlite3.connect(data/"deskkit.db")) as db,db:
            db.execute("UPDATE calendar_events SET title=? WHERE id='00001'",(long_title,))
            db.execute("INSERT INTO calendar_events(id,title,start_at,end_at,created_at) VALUES(?,?,?,?,?)",
                ("cross-midnight","跨午夜",cross_begin,cross_end,cross_begin))
        labels=[row.replace("日程-00001",long_title) if row.endswith("日程-00001") else row for row in labels]
        index=next(i for i,row in enumerate(labels) if row.endswith(long_title))
        labels.append(f"日程  {across_day.month}月{across_day.day}日 23:45  跨午夜")
        with subprocess.Popen([opts.app,"--preview-widget-sync-live",data]) as proc:
            try:
                tray=owned(proc,"DeskKit.Tray")
                note=owned(proc,"DeskKit.Note","输入回执")
                edit=child(note,302)
                def open_calendar():
                    return host.show_panel(proc,tray,10,"桌面月历")
                calendar=open_calendar()
                def select(day):
                    index=next(i for i in range(100,142) if text(child(calendar,i)).startswith(day))
                    send(calendar,0x111,index,0)
                def refresh():
                    select(tomorrow)
                def toggle():
                    send(calendar,0x111,8,child(calendar,8))
                def wait_ready(expect):
                    listing=child(calendar,10)
                    host.wait_for(lambda:send(listing,0x18b,0,0)==len(expect)
                        and "更新" not in text(child(calendar,9)), "not all upcoming rows were produced",20)
                    return listing
                toggle()
                listing=wait_ready(labels)
                harness["assert_labels"](listing,labels)
                assert redraw(listing,None,None,0x101)
                msaa=accessible(listing)
                assert msaa[0]=="未来七天的日程与待办" and msaa[1]=="33",msaa
                assert int(msaa[2])==len(labels) and msaa[3]==labels[0] and msaa[4]==labels[-1],msaa
                send(child(calendar,11),0x100,9,0)
                assert focus(calendar)==listing
                send(listing,0x100,0x23,0) # End selects the final real row.
                selected=send(listing,0x188,0,0)
                assert selected==len(labels)-1,selected
                scroll=send(listing,0x18e,0,0)
                refresh()
                assert send(listing,0x188,0,0)==selected
                assert send(listing,0x18e,0,0)==scroll
                assert focus(calendar)==listing

                with closing(sqlite3.connect(data/"deskkit.db")) as db,db:
                    db.execute("UPDATE calendar_events SET title=? WHERE id='00001'",(modified,))
                labels[index]=labels[index].removesuffix(long_title)+modified
                refresh()
                wait_ready(labels)
                assert read_line(listing,index)==labels[index]
                assert len(read_line(listing,index))>256

                select(across_day.isoformat())
                daily=child(calendar,6)
                assert f"{across_day.month}/{across_day.day} 23:45 – {(across_day+timedelta(days=1)).month}/{(across_day+timedelta(days=1)).day} 00:22  跨午夜" in read_line(daily,0)
                cross=read_line(daily,0)

                # Queued daily work must not refill a different selected day.
                select(busy.isoformat())
                assert "更新" in text(child(calendar,5))
                refresh()
                clock.sleep(.16)
                assert send(daily,0x18B,0,0)==0 and "更新" not in text(child(calendar,5))

                # An external change during a load gets its own refresh while the control stays visible.
                toggle()
                toggle()
                assert host.visible(listing) and "更新" in text(child(calendar,9))
                queued_title=modified[:-3]+"XYZ"
                with closing(sqlite3.connect(data/"deskkit.db")) as db,db:
                    db.execute("UPDATE calendar_events SET title=? WHERE id='00001'",(queued_title,))
                labels[index]=labels[index].removesuffix(modified)+queued_title
                refresh()
                host.wait_for(lambda: send(listing,0x18b,0,0)==len(labels)
                    and "更新" not in text(child(calendar,9)) and read_line(listing,index)==labels[index],
                    "Latest pending refresh was not applied without collapsing",20)
                assert host.visible(listing)
                harness["assert_labels"](listing,labels)

                # A collapsed list stays empty even when it previously had a queued refill.
                toggle()
                assert not host.visible(listing) and send(listing,0x18B,0,0)==0
                toggle()
                assert "更新" in text(child(calendar,9))
                with closing(sqlite3.connect(data/"deskkit.db")) as db,db:
                    now=int(datetime.now().timestamp())
                    db.execute("UPDATE todos SET due_date=? WHERE id='00003'",(now-3600,))
                labels=[row for row in labels if not row.endswith("任务-00003")]
                refresh()
                toggle()
                clock.sleep(.18)
                assert not host.visible(listing) and send(listing,0x18B,0,0)==0
                toggle()
                wait_ready(labels)
                harness["assert_labels"](listing,labels)

                toggle()
                toggle()
                assert "更新" in text(child(calendar,9))
                send(calendar,0x10,0,0)
                assert not is_window(calendar)
                original=wmtext(edit)
                send(edit,0x102,ord("z"),1)
                assert len(wmtext(edit))==len(original)+1
                calendar=open_calendar()
                listing=child(calendar,10)
                assert not host.visible(listing) and send(listing,0x18B,0,0)==0
                toggle()
                wait_ready(labels)
                harness["assert_labels"](listing,labels)
                assert host.post(tray,0x111,2,0) and proc.wait(5)==0
                evidence=dict(rows=len(labels),long_title_chars=len(modified),edited_long_row=labels[index],
                    accessible=msaa,keyboard_end_index=selected,top_index_unchanged=scroll,across_midnight=cross,
                    new_calendar_populated=True,collapsed_zero=True,expired_todo_removed=True,
                    refreshed_while_still_expanded=True)
                opts.out.write_text(json.dumps(evidence,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
                print("PASS: complete order; long exact compare; MSAA; focus/keyboard; cross-midnight; retrieval after reopen")
            finally:
                if proc.poll() is None:
                    proc.kill()
                    proc.wait()

if __name__=="__main__":
    main()
