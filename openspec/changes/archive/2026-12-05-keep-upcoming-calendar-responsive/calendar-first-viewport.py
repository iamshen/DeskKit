"""Compare the actual native ListBox first-screen pixels with its final contents."""
import argparse
from hashlib import sha256
from importlib import import_module
import json
from pathlib import Path
import subprocess
import tempfile
from calendar_window import child,owned,send,text

shared=import_module("calendar-phase")
material=import_module("fence-material")
pixels=material.pixels
original=material.capture.print_window
material.capture.print_window=lambda hwnd,dc,flags:original(hwnd,dc,0)
host=shared.host

def content(listing,calendar):
    import ctypes as c
    from ctypes.wintypes import RECT
    r,t=RECT(),RECT()
    assert material.capture.window_rect(listing,c.byref(r)) and material.capture.window_rect(calendar,c.byref(t))
    x,y=r.left-t.left,r.top-t.top
    stride,_,full=pixels(calendar)
    width,height=r.right-r.left,r.bottom-r.top
    bgra=b"".join(full[((y+i)*stride+x)*4:((y+i)*stride+x+width)*4] for i in range(height))
    assert width>40 and height>40
    # Exclude the border and scroll bar thumb, which changes when the total count grows.
    lo,hi=4,(width-32)*4
    output=b"".join(bgra[y*width*4+lo:y*width*4+hi] for y in range(2,height-3))
    assert sum(v<128 for v in output[::4]) > 100 and sum(v>200 for v in output[::4]) > 100
    return sha256(output).hexdigest()

def read(app,cli,work,mode):
    labels,*_=shared.harness["seed"](work,cli,6000)
    with subprocess.Popen([app,"--preview-calendar",work]) as process:
        try:
            tray=owned(process,"DeskKit.Tray")
            calendar=host.show_panel(process,tray,10,"桌面月历")
            listing=child(calendar,10)
            start=host.ticks()
            assert host.post(calendar,0x111,8,child(calendar,8))
            def ready():
                if not host.visible(listing):
                    return None
                lines=send(listing,0x18b,0,0)
                return lines if lines>=32 else None
            count=host.wait_for(ready,"first viewport did not become available",20)
            assert shared.redraw(listing,None,None,0x101)
            first=content(listing,calendar)
            first_ms=host.milliseconds(start,host.ticks())
            host.wait_for(lambda:send(listing,0x18b,0,0)==len(labels) and "更新" not in text(child(calendar,9)),
                          "incomplete native list",20)
            complete_ms=host.milliseconds(start,host.ticks())
            assert shared.redraw(listing,None,None,0x101)
            final=content(listing,calendar)
            assert first==final,(first,final,count)
            if mode=="candidate":
                assert count<len(labels),(count,len(labels))
            assert host.post(tray,0x111,2,0) and process.wait(5)==0
            return dict(mode=mode,first_viewport_ms=first_ms,complete_ms=complete_ms,
                        first_count=count,final_count=len(labels),matched_full_sha256=final)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--baseline",type=Path,required=True)
    p.add_argument("--candidate",type=Path,required=True)
    p.add_argument("--cli",type=Path,required=True)
    p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-visible-") as work, a.out.open("x",encoding="utf-8") as out:
        root=Path(work)
        for idx,mode in enumerate(("baseline","candidate","candidate","baseline")):
            folder=root/str(idx)
            folder.mkdir()
            info=read(a.baseline if mode=="baseline" else a.candidate,a.cli,folder,mode)
            print(json.dumps(info),file=out,flush=True)
            print(info,flush=True)
if __name__=="__main__":
    main()
