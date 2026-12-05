"""Same-image-process diagnostic of native preview and safe-host note decoding."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import re
import sqlite3
import struct
import subprocess
import tempfile
from threading import Lock, Thread
import time
import zlib

from calendar_window import api, child, is_window, owned, send, text
from working_set_pages import pages

mount = import_module("mounted-host-performance")
installed = import_module("installed-image-note-performance")
dpi = api("GetDpiForWindow", w.UINT, w.HWND)
redraw = api("RedrawWindow", w.BOOL, w.HWND, c.c_void_p, w.HANDLE, w.UINT)
decode_line = re.compile(r"note_decode start=(\d+) end=(\d+) width=(\d+) height=(\d+) worker=(\d+) peak=(\d+)")
reply = struct.Struct("<iiQQ")
PALETTES = (installed.COLORS, ((88,152,241),(205,48,150)))


def pictures(root):
    a = root / "原图 A.png"
    b = root / "原图 B.png"
    source = installed.fixture_png()
    a.write_bytes(source)
    original=installed.COLORS
    try:
        installed.COLORS=PALETTES[1]
        b.write_bytes(installed.fixture_png())
    finally:
        installed.COLORS=original
    # Two legacy fixture originals plus the real alpha channel and a square high-DPI transfer bound.
    alpha = root / "透明.png"
    square = root / "方形.png"
    write_rgba(alpha, 640, 480)
    write_rgba(square, 2200, 2200)
    formats = dict(png=alpha, square=square)
    script = r"""
Add-Type -AssemblyName System.Drawing
$img = [Drawing.Bitmap]::new(128, 96)
$g = [Drawing.Graphics]::FromImage($img)
try {
    $g.Clear([Drawing.Color]::SteelBlue)
    $g.FillRectangle([Drawing.Brushes]::DarkOrange, 28, 20, 80, 50)
    $img.Save((Join-Path $env:DESKKIT_NOTE_FORMAT_ROOT 'image.bmp'), [Drawing.Imaging.ImageFormat]::Bmp)
    $img.Save((Join-Path $env:DESKKIT_NOTE_FORMAT_ROOT 'image.jpg'), [Drawing.Imaging.ImageFormat]::Jpeg)
    $img.Save((Join-Path $env:DESKKIT_NOTE_FORMAT_ROOT 'image.gif'), [Drawing.Imaging.ImageFormat]::Gif)
    $img.Save((Join-Path $env:DESKKIT_NOTE_FORMAT_ROOT 'image.tiff'), [Drawing.Imaging.ImageFormat]::Tiff)
} finally {
    $g.Dispose()
    $img.Dispose()
}
"""
    subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", script],
                   env=dict(os.environ, DESKKIT_NOTE_FORMAT_ROOT=str(root)), check=True, capture_output=True)
    for extension in ("bmp", "jpg", "gif", "tiff"):
        formats[extension] = root / f"image.{extension}"
    return a,b,formats


def write_rgba(path, width, height):
    def chunk(tag, data):
        return struct.pack(">I",len(data)) + tag + data + struct.pack(">I",zlib.crc32(tag + data))
    row = (bytes((46,80,193,0))*(width//3) + bytes((21,183,92,136))*(width//3) +
           bytes((224,86,45,255))*(width-2*(width//3)))
    png = chunk(b"IHDR",struct.pack(">2I5B",width,height,8,6,0,0,0))
    png += chunk(b"IDAT",zlib.compress((b"\0"+row)*height))
    png += chunk(b"IEND",b"")
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+png)


def check_protocol(binary, formats):
    rows=[]
    for key, path in formats.items():
        cases = ((288,80),(576,160),(576,340)) if key=="png" else ((4096,4096),) if key=="square" else ((287,123),)
        for width,height in cases:
            values=[]
            for flag in ("worker","proxy"):
                start=time.perf_counter_ns()
                proc=subprocess.run([binary,f"--diagnostic-note-image-{flag}",path,str(width),str(height)],
                                    check=True,capture_output=True,timeout=8,creationflags=subprocess.CREATE_NO_WINDOW)
                elapsed=(time.perf_counter_ns()-start)/1e6
                w2,h2,working,peak=reply.unpack_from(proc.stdout)
                pixels=proc.stdout[reply.size:]
                assert len(pixels)==w2*h2*4 and w2<=min(width,2048) and h2<=min(height,2048)
                values.append((w2,h2,pixels,elapsed,working,peak))
            direct,proxy=values
            assert direct[:3]==proxy[:3],(key,width,height)
            alpha = set(direct[2][3::4])
            if key in ("png","square"):
                assert {0,136,255} <= alpha, alpha
            rows.append(dict(format=key, fit=[width,height], actual=direct[:2], bgra_bytes=len(direct[2]),
                             sha=sha256(direct[2]).hexdigest(), alpha_levels=len(alpha),
                             direct_ms=direct[3], proxy_ms=proxy[3], reported_worker_working=proxy[4],
                             reported_worker_peak=proxy[5]))
    return rows


class Trace:
    def __init__(self, process):
        self.rows=[]
        self.lock=Lock()
        self.reader=Thread(target=self.read,args=(process,),daemon=True)
        self.reader.start()

    def read(self, process):
        for line in process.stdout:
            if m:=decode_line.fullmatch(line.strip()):
                start,end,width,height,working,peak=map(int,m.groups())
                with self.lock:
                    self.rows.append(dict(ms=mount.milliseconds(start,end), tick=end, width=width,height=height,
                                          bytes=width*height*4,worker_working=working,worker_peak=peak))

    def n(self):
        with self.lock:
            return len(self.rows)


def capture(process, guard=None):
    handle=int(process._handle)
    total=mount.memory(process,guard) if guard else dict(host=mount.working_set(handle))
    product_children=mount.child_ids(process.pid,"deskkit.exe")
    host_pages=pages(handle,detailed=True)
    assert not product_children, product_children  # The short-lived worker is gone when this stage is called.
    return dict(working=total,codec=host_pages["images"].get("windowscodecs.dll",0),pages=host_pages)


def pixels(note, variant=0):
    original=installed.COLORS
    try:
        installed.COLORS=PALETTES[variant]
        rect,counts=installed.picture_pixels(note)
    finally:
        installed.COLORS=original
    assert rect and min(counts)>30, (variant,rect,counts)
    x,y,right,bottom=mount.bounds(child(note,303))
    assert x<=rect[0]<rect[2]<=right and y<=rect[1]<rect[3]<=bottom,(rect,(x,y,right,bottom))
    return {"picture_size":[rect[2]-rect[0],rect[3]-rect[1]],"colors":counts}


def preview(binary, root, first, second, mode):
    source=root/"clipboard.png"
    source.write_bytes(first.read_bytes())
    with subprocess.Popen([binary,"--preview-notes",root,source],
                          env=dict(os.environ,DESKKIT_NOTE_DECODE_PROBE=mode),
                          stdout=subprocess.PIPE,text=True,encoding="utf-8") as process:
        trace=Trace(process)
        try:
            tray=owned(process,"DeskKit.Tray")
            send(tray,0x111,9,0)
            note=owned(process,"DeskKit.Note")
            editor,image=child(note,302),child(note,303)
            node=dpi(note)
            events={}
            samples={"blank":capture(process)}

            def act(label, callback, expect_decode=True, variant=0):
                previous=trace.n()
                start=mount.ticks()
                callback()
                returned=mount.ticks()
                if expect_decode:
                    mount.wait_for(lambda:trace.n()>previous,f"No decode recorded for {label}")
                pixel_report=pixels(note, variant)
                observed=mount.ticks()
                events[label]=dict(action_ms=mount.milliseconds(start,returned),
                                   pixels_ms=mount.milliseconds(start,observed), pixel=pixel_report)

            act("paste", lambda:send(editor,0x302,0,0))
            assert text(image)=="查看图片 1/1"
            time.sleep(2.1)
            samples["first_idle"]=capture(process)

            act("enlarge",lambda:send(image,0xF5,0,0))
            assert text(image)=="返回正文"
            act("restore_thumb",lambda:send(image,0xF5,0,0))
            source.write_bytes(second.read_bytes())
            act("second_paste",lambda:send(editor,0x302,0,0),variant=1)
            assert text(image)=="查看图片 2/2"
            for i in range(4):
                button=child(note,304 if i%2==0 else 305)
                act(f"switch_{i}",lambda:send(button,0xF5,0,0),variant=i%2)
            left,top,right,bottom=mount.bounds(note)
            assert mount.probe["set_position"](note,0,left,top,right-left+72,bottom-top+40,0x14)
            act("resize",lambda:send(note,0x232,0,0),variant=1)
            time.sleep(2.1)
            samples["resize_idle"]=capture(process)
            act("same_bounds",lambda:send(note,0x232,0,0),expect_decode=False,variant=1)
            current=trace.n()
            assert redraw(image,None,None,0x101)
            pixels(note,1)
            assert trace.n()==current
            send(note,0x10,0,0)
            assert not is_window(note)
            time.sleep(1.1)
            samples["closed"]=capture(process)
            send(tray,0x111,2,0)
            assert process.wait(5)==0
            return dict(mode=mode,dpi=node,events=events,samples=samples,decodes=trace.rows)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
            trace.reader.join(1)


def mounted(binary, cli, fixture, mode, forced):
    with mount.fixture(binary,cli) as (home, files):
        data=home/"data"
        before=mount.desktop_icon_preference()
        with closing(sqlite3.connect(data/"deskkit.db")) as db:
            identifier,=db.execute("SELECT id FROM notes WHERE title='测量启动便签'").fetchone()
        saved=subprocess.check_output([cli,"--note",data,"attach",identifier,fixture],encoding="utf-8").strip()
        assert (data/saved).read_bytes()==fixture.read_bytes()
        started=mount.ticks()
        with subprocess.Popen([home/"DeskKit.exe","--measure-mounted-host"],cwd=home,
                              env=dict(os.environ,DESKKIT_NOTE_DECODE_PROBE=mode),
                              stdout=subprocess.PIPE,text=True,encoding="utf-8") as process:
            guard=view=None
            try:
                # Use the established frame/QPC reader for mounted time as well as raw note decode telemetry.
                original=mount.Preview.read_frames
                def read_frames(self):
                    self.decodes=[]
                    for line in self.process.stdout:
                        with self.ready:
                            if match:=mounted_frame.fullmatch(line.strip()):
                                self.records.append(tuple(map(int,match.groups())))
                            elif line.startswith("mounted tick="):
                                self.mounted_tick=int(line.strip().removeprefix("mounted tick="))
                            elif match:=decode_line.fullmatch(line.strip()):
                                self.decodes.append(tuple(map(int,match.groups())))
                            self.ready.notify_all()
                mount.Preview.read_frames=read_frames
                try:
                    fence=owned(process,"DeskKit.DesktopFence","↗ 性能映射格",descendants=True)
                    mount.wait_for(lambda:mount.visible(fence),"The real mapped fence was not visible")
                    view=mount.Preview(process,fence)
                finally:
                    mount.Preview.read_frames=original
                frame=view.submitted(started,12,12)
                initialized=mount.wait_for(lambda:view.mounted_tick,"Initial mount did not finish")
                tray=owned(process,"DeskKit.Tray")
                note=owned(process,"DeskKit.Note","测量启动便签",descendants=True)
                mount.wait_for(lambda:mount.visible(note),"Saved image note did not become visible")
                resp=c.c_size_t()
                assert mount.respond(tray,0,0,0,2,2000,c.byref(resp))
                usable=mount.ticks()
                assert mount.milliseconds(started,usable)<500
                guard_pid,=mount.wait_for(lambda:mount.guard_ids(process.pid),"Guard was not running")
                guard=mount.open_process(0x00100410,False,guard_pid)
                assert guard
                time.sleep(5)
                first_idle=capture(process,guard)
                picture=pixels(note)
                fence_labels,fence_icons=view.capture()
                assert len(set(fence_labels))>5 and len(set(fence_icons))>5
                info=json.loads(subprocess.check_output([cli,"--ping-host"],encoding="utf-8"))
                assert info["isWindow"] and info["bottomLayer"]
                four=mount.visible_widgets(process,guard,tray,fence,5,restored_note=note)
                four_idle=capture(process,guard)
                assert picture==pixels(note) and (data/saved).read_bytes()==fixture.read_bytes()
                decodes=list(view.decodes)
                assert decodes
                if forced:
                    process.kill()
                    assert process.wait(5)!=0
                else:
                    assert mount.post(tray,0x111,2,0) and process.wait(5)==0
                status=w.DWORD()
                assert mount.wait(guard,6000)==0 and mount.exit_code(guard,c.byref(status)) and status.value==0
                assert mount.desktop_icon_preference()==before
                return dict(mode=mode,forced=forced,usable_ms=mount.milliseconds(started,usable),
                            frame_ms=mount.milliseconds(started,frame),mounted_ms=mount.milliseconds(started,initialized),
                            first_idle=first_idle,four=four,four_idle=four_idle,decodes=decodes,picture=picture,guard_exit=0)
            finally:
                if view:
                    view.close()
                if process.poll() is None:
                    process.kill()
                    process.wait()
                if guard:
                    mount.wait(guard,6000)
                    mount.close_handle(guard)


mounted_frame = re.compile(r"frame tick=(\d+) items=(\d+) icons=(\d+)")


def main():
    args=argparse.ArgumentParser(description=__doc__)
    args.add_argument("--app",type=Path,required=True)
    args.add_argument("--cli",type=Path)
    args.add_argument("--mode", choices=("protocol","preview","mounted"), required=True)
    args.add_argument("--pairs",type=int,default=3)
    args.add_argument("--out",type=Path,required=True)
    opts=args.parse_args()
    if opts.mode=="mounted" and not opts.cli:
        args.error("The normal safety mount requires a published CLI.")
    prior=mount.probe["set_dpi"](-4)
    assert prior
    try:
        with tempfile.TemporaryDirectory(prefix="DeskKit-note-decode-") as temp, opts.out.open("x",encoding="utf-8") as output:
            root=Path(temp)
            first,second,formats=pictures(root)
            if opts.mode=="protocol":
                print(json.dumps(check_protocol(opts.app,formats)),file=output)
                return
            for i in range(opts.pairs):
                for mode in (("direct","worker") if i%2==0 else ("worker","direct")):
                    print("start",i+1,mode,flush=True)
                    if opts.mode=="preview":
                        directory=root/f"{i}-{mode}"
                        directory.mkdir()
                        observed=preview(opts.app,directory,first,second,mode)
                    else:
                        observed=mounted(opts.app,opts.cli,first,mode,i%2!=0)
                    observed.update(pair=i+1,app_sha=sha256(opts.app.read_bytes()).hexdigest())
                    print(json.dumps(observed),file=output,flush=True)
                    print("pass",i+1,mode,flush=True)
    finally:
        mount.probe["set_dpi"](prior)


if __name__=="__main__":
    main()
