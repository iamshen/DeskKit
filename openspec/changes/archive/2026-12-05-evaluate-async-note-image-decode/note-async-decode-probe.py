
from calendar_window import child, is_window, owned, send, text
from contextlib import closing
import ctypes as c
from hashlib import sha256
import argparse
import json
import os
from pathlib import Path
import re
import sqlite3
import struct
import subprocess
import tempfile
import time

old_path = Path(__file__).resolve().parent.parent / "2026-12-05-evaluate-note-image-decoder" / "note-decode-probe.py"
if not old_path.exists():
    old_path = Path(__file__).resolve().parent.parent / "archive" / "2026-12-05-evaluate-note-image-decoder" / "note-decode-probe.py"
from importlib.util import module_from_spec, spec_from_file_location
spec = spec_from_file_location("synchronous_note_decode", old_path)
old = module_from_spec(spec)
spec.loader.exec_module(old)

mount = old.mount
pictures = old.pictures
pixels = old.pixels
old.decode_line = re.compile(r"note_picture tick=(\d+) width=(\d+) height=(\d+)")

def trace_reader(self, process):
    self.workers=[]
    for line in process.stdout:
        if line.startswith("note_picture_worker pid="):
            self.workers.append(int(line.strip().split("=")[1]))
        if m := old.decode_line.fullmatch(line.strip()):
            when, width, height = map(int, m.groups())
            with self.lock:
                self.rows.append(dict(tick=when, width=width, height=height))
old.Trace.read = trace_reader

def env(mode, pause=0):
    return dict(os.environ, DESKKIT_NOTE_DECODE_ASYNC=str(int(mode=="async")),
        DESKKIT_NOTE_DECODE_TRACE="1", DESKKIT_NOTE_DECODE_DELAY_MS=str(pause))

def protocol(binary, expected, formats):
    result=[]
    for item in expected:
        fit = item["fit"]
        with subprocess.Popen([binary,"--read-note-picture",formats[item["format"]],*map(str,fit)],
                              stdin=subprocess.PIPE,stdout=subprocess.PIPE,
                              creationflags=subprocess.CREATE_NO_WINDOW) as read:
            # Keep the owner's writable endpoint alive until the worker has finished.
            reply=read.stdout.read()
            assert read.wait(8)==0
        width,height=struct.unpack_from("<ii",reply)
        bgra=reply[8:]
        digest=sha256(bgra).hexdigest()
        assert [width,height]==item["actual"] and len(bgra)==item["bgra_bytes"] and digest==item["sha"],item
        result.append(dict(format=item["format"], fit=fit, actual=[width,height], bytes=len(bgra), sha=digest))
    return result

def edit_text(hwnd):
    target=c.create_unicode_buffer(500)
    send(hwnd,0xD,len(target),c.addressof(target))
    return target.value

def run(binary, root, first, second, mode, lifecycle=False):
    source=root/"clipboard.png"
    source.write_bytes(first.read_bytes())
    delay=360 if lifecycle else 0
    events={}
    with subprocess.Popen([binary,"--preview-notes",root,source],env=env(mode,delay),
            stdout=subprocess.PIPE,text=True,encoding="utf-8") as process:
        trace=old.Trace(process)
        try:
            tray=owned(process,"DeskKit.Tray")
            send(tray,0x111,9,0)
            note=owned(process,"DeskKit.Note")
            editor=child(note,302)
            image=child(note,303)
            assert editor and image
            mount.wait_for(lambda:mount.visible(note) and mount.visible(editor), 'window did not become visible')
            note_dpi=old.dpi(note)
            def ids():
                running=[]
                for pid in trace.workers:
                    handle=mount.open_process(0x00100000,False,pid)
                    if handle:
                        try:
                            if mount.wait(handle,0)==258:
                                running.append(pid)
                        finally:
                            mount.close_handle(handle)
                return running
            def decoded(variant):
                try:
                    return pixels(note,variant)
                except AssertionError:
                    return False
            def act(name, operation, variant=0):
                prev=trace.n()
                start=mount.ticks()
                operation()
                end=mount.ticks()
                mount.wait_for(lambda: trace.n()>prev, "missing decode "+name)
                current=trace.rows[-1]
                result=mount.wait_for(lambda:decoded(variant), "wrong pixels "+name)
                observed=mount.ticks()
                events[name]=dict(action_ms=mount.milliseconds(start,end),
                    applied_ms=mount.milliseconds(start,current["tick"]),readback_ms=mount.milliseconds(start,observed),
                    width=current["width"],height=current["height"],pixels=result)
                return current
            paste=lambda:send(editor,0x302,0,0)
            flip=lambda:send(image,0xF5,0,0)
            if not lifecycle:
                act("paste",paste)
                assert text(image)=="查看图片 1/1"
                act("enlarge",flip)
                assert text(image)=="返回正文"
                act("restore",flip)
                source.write_bytes(second.read_bytes())
                act("second",paste,1)
                assert text(image)=="查看图片 2/2"
                act("previous",lambda:send(child(note,304),0xF5,0,0))
                act("next",lambda:send(child(note,305),0xF5,0,0),1)
                before=trace.n()
                assert old.redraw(image,None,None,0x101)
                pixels(note,1)
                assert trace.n()==before
            else:
                start=mount.ticks()
                paste()
                try:
                    observed=mount.wait_for(ids,"delayed decoder never started")
                except AssertionError:
                    print(f"missing pid={process.pid} alive={process.poll()} trace={trace.rows} workers={trace.workers} caption={text(image)} paste_ms={mount.milliseconds(start,mount.ticks())}",flush=True)
                    raise
                assert trace.n()==0
                key_start=mount.ticks()
                send(editor,0x102,ord("z"),1)
                assert edit_text(editor)=="z",repr(edit_text(editor))
                key_end=mount.ticks()
                assert trace.n()==0 and ids()==observed
                events["live_input"]={"first_worker_pid":observed,"paste_to_key_return_ms":mount.milliseconds(start,key_end),
                    "key_roundtrip_ms":mount.milliseconds(key_start,key_end),"native_text":"z","decoder_still_running":True}
                source.write_bytes(second.read_bytes())
                paste()
                send(child(note,304),0xF5,0,0)
                send(child(note,305),0xF5,0,0)
                left,top,right,bottom=mount.bounds(note)
                bounds=lambda extra:mount.probe["set_position"](note,0,left,top,right-left+extra,bottom-top+extra,0x14)
                assert bounds(120)
                send(note,0x232,0,0)
                mount.wait_for(lambda:trace.n()>0,"latest dimensions did not resolve")
                assert trace.n()==1,trace.rows
                result=mount.wait_for(lambda:decoded(1),"stale color after rapid replace")
                report=trace.rows[-1]
                assert result["picture_size"]==[report["width"],report["height"]]
                assert report["height"]>60
                events["latest"]={"pixels":result,"decode":report,"requests_applied":trace.n()}
                mount.wait_for(lambda:not ids(),"decoder never completed")
                flip()
                child_pid,=mount.wait_for(ids,"enlarge worker did not start")
                send(note,0x10,0,0)
                assert not is_window(note)
                mount.wait_for(lambda:not ids(),"closed note left a worker")
                time.sleep(.4)
                assert trace.n()==1,trace.rows
                send(tray,0x111,9,0)
                note=owned(process,"DeskKit.Note")
                assert is_window(note)
                events["destroyed"]={"worker_pid":child_pid,"late_result":False}
                dbfile=root/"deskkit.db"
                with closing(sqlite3.connect(dbfile)) as db:
                    content={body:json.loads(attachment or "[]") for body,attachment in db.execute("SELECT content_markdown,image_paths FROM notes")}
                assert "z" in content and len(content["z"])==2,content
                assert [ (root/path).read_bytes() for path in content["z"] ] == [first.read_bytes(),second.read_bytes()]
            if lifecycle:
                editor=child(note,302)
                send(editor,0x302,0,0)
                pid,=mount.wait_for(ids,"no decoder to verify host hard-stop")
                active=mount.open_process(0x00100000,False,pid)
                assert active and mount.wait(active,0)==258
                stopped=mount.ticks()
                try:
                    process.kill()
                    assert process.wait(2)!=0
                    assert mount.wait(active,2400)==0
                    events["host_killed"]={"worker_pid":pid,"worker_after_host_kill_ms":mount.milliseconds(stopped,mount.ticks())}
                finally:
                    mount.close_handle(active)
            else:
                send(tray,0x111,2,0)
                assert process.wait(5)==0
            return dict(mode=mode,dpi=note_dpi,events=events,decodes=trace.rows)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
            trace.reader.join(1)

def replacement(binary, root, first, second, remove=False, corrupt=False):
    root.mkdir()
    source=root/"source.png"
    source.write_bytes(first.read_bytes())
    with subprocess.Popen([binary,"--preview-notes",root,source],env=env("async",360),
            stdout=subprocess.PIPE,text=True,encoding="utf-8") as process:
        trace=old.Trace(process)
        try:
            tray=owned(process,"DeskKit.Tray")
            send(tray,0x111,9,0)
            note=owned(process,"DeskKit.Note")
            editor=child(note,302)
            image=child(note,303)
            send(editor,0x302,0,0)
            mount.wait_for(lambda:trace.workers,"original decoder did not start")
            attached,=(root/"images").iterdir()
            original=attached.read_bytes()
            assert original==first.read_bytes() and trace.n()==0
            if remove:
                attached.unlink()
            else:
                replacement=attached.with_suffix(".replacement")
                replacement.write_bytes(b"not an image" if corrupt else second.read_bytes())
                os.utime(replacement,(time.time()+5,time.time()+5))
                replacement.replace(attached)
            time.sleep(1.2)
            caption=text(image)
            observed=None
            if trace.n():
                observed=pixels(note,1)
            worker_ids=trace.workers.copy()
            # Give any erroneous retry loop time to spawn and check without interacting with the window.
            time.sleep(.8)
            assert trace.workers==worker_ids,trace.workers
            send(tray,0x111,2,0)
            assert process.wait(5)==0
            return dict(caption=caption,workers=worker_ids,pixels=observed,applied=trace.n(),mode="removed" if remove else "corrupt" if corrupt else "replaced")
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
            trace.reader.join(1)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--app",type=Path,required=True)
    parser.add_argument("--out",type=Path,required=True)
    parser.add_argument("--protocol",type=Path)
    parser.add_argument("--replacement",action="store_true")
    args=parser.parse_args()
    prior=mount.probe["set_dpi"](-4)
    assert prior
    try:
        with tempfile.TemporaryDirectory(prefix="DeskKit-async-note-") as temp,args.out.open("x",encoding="utf-8") as out:
            root=Path(temp)
            first,second,formats=pictures(root)
            if args.replacement:
                for num,opts in enumerate(({},{"remove":True},{"corrupt":True})):
                    row=replacement(args.app,root/f"replace-{num}",first,second,**opts)
                    print(json.dumps(row,ensure_ascii=False),file=out,flush=True)
                return
            if args.protocol:
                result=protocol(args.app,json.loads(args.protocol.read_text(encoding="utf-8")),formats)
                print(json.dumps(dict(protocol=result)),file=out,flush=True)
            for index,mode in enumerate(("direct","async","async","direct","async-lifecycle")):
                work=root/str(index)
                work.mkdir()
                print(mode,flush=True)
                row=run(args.app,work,first,second,"async" if mode.startswith("async") else mode,
                        lifecycle=mode.endswith("lifecycle"))
                row.update(mode=mode,app_sha=sha256(args.app.read_bytes()).hexdigest())
                print(json.dumps(row,ensure_ascii=False),file=out,flush=True)
    finally:
        mount.probe["set_dpi"](prior)

if __name__=="__main__":
    main()
