"""Profile the actual CalendarPanel on a shared native window thread."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from datetime import date,timedelta
from importlib import import_module
import json
import os
from pathlib import Path
import runpy
import subprocess
import tempfile
from threading import Thread
import time

from calendar_window import api,child,is_window,owned,send,text
host=import_module("mounted-host-performance")
harness=runpy.run_path(str(Path("openspec/changes/archive/2026-12-05-merge-calendar-upcoming/upcoming-window-probe.py")))
redraw=api("RedrawWindow",w.BOOL,w.HWND,c.c_void_p,w.HANDLE,w.UINT)

def wmtext(window):
    buffer=c.create_unicode_buffer(128)
    send(window,0XD,len(buffer),c.addressof(buffer))
    return buffer.value

def trial(app,cli,root,mode,n,duration=True):
    labels,tomorrow,duedate,newlabel=harness["seed"](root,cli,n)
    subprocess.run([cli,"--note",root,"add","输入回执","原生等待核对"],check=True,capture_output=True)
    phases=[]
    with subprocess.Popen([app,"--preview-widget-sync-live",root],
                          stdout=subprocess.PIPE,text=True,encoding="utf-8",
                          env=os.environ.copy()) as process:
        reader=Thread(target=lambda:phases.extend(line.strip() for line in process.stdout),daemon=True)
        # list.extend appends as the iterator yields each line.
        reader.start()
        try:
            tray=owned(process,"DeskKit.Tray")
            note=owned(process,"DeskKit.Note","输入回执")
            edit=child(note,302)
            calendar=host.show_panel(process,tray,10,"桌面月历")
            recent=child(calendar,10)
            select=next(i for i in range(100,142) if text(child(calendar,i)).startswith(tomorrow))
            busy=(date.today()+timedelta(days=2)).isoformat()
            busy_day=next(i for i in range(100,142) if text(child(calendar,i)).startswith(busy))
            timer=lambda started:round(host.milliseconds(started,host.ticks()),4)
            begin=host.ticks()
            send(calendar,0x111,8,child(calendar,8))
            expanded=timer(begin)
            host.wait_for(lambda:send(recent,0x18b,0,0)==len(labels) and "更新" not in text(child(calendar,9)), "initial list incomplete",20)
            complete_expand=timer(begin)
            assert redraw(recent,None,None,0x101)
            results=[dict(stage="expand",rows=len(labels),expand_ms=expanded,complete_expand_ms=complete_expand)]
            content=wmtext(edit)
            for seq,day in enumerate([select,select,busy_day,select],1):
                mark=host.ticks()
                assert host.post(calendar,0x111,day,0)
                assert host.post(edit,0x102,ord(str(seq)),1)
                changed=host.wait_for(lambda:(value if len(value:=wmtext(edit)) == len(content)+1 else None),
                                      "Calendar kept EDIT from replying",9)
                results.append(dict(stage="key",selection="busy" if day==busy_day else "quiet",
                                    ms=timer(mark),digit=str(seq),rows=send(recent,0x18b,0,0)))
                if day==busy_day:
                    host.wait_for(lambda:send(child(calendar,6),0x18b,0,0)==6001 and
                        "更新" not in text(child(calendar,5)), "native day rows missing",20) if n==6000 else None
                results[-1]["complete_ms"]=timer(mark)
                content=changed
            harness["assert_labels"](recent,labels)
            assert redraw(recent,None,None,0x101)
            assert host.post(tray,0x111,2,0) and process.wait(5)==0
            reader.join(2)
            return dict(mode=mode,rows=len(labels),operations=results,phases=phases)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
            reader.join(2)
def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--app",type=Path,required=True)
    parser.add_argument("--baseline",type=Path,required=True)
    parser.add_argument("--cli",type=Path,required=True)
    parser.add_argument("--out",type=Path,required=True)
    args=parser.parse_args()
    dpi=host.probe["set_dpi"](-4)
    assert dpi
    try:
        with args.out.open("x",encoding="utf-8") as out:
            for n in (3,6000):
                for i,mode in enumerate(("baseline","candidate","candidate","baseline")):
                    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-phase-") as root:
                        result=trial(args.app if mode=="candidate" else args.baseline,args.cli,Path(root),mode,n)
                        print(json.dumps(result,ensure_ascii=False),file=out,flush=True)
                        print(n,mode,result["operations"],flush=True)
    finally:
        host.probe["set_dpi"](dpi)
if __name__=="__main__":
    main()
