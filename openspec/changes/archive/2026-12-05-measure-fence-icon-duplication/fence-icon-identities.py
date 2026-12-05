"""Measure byte-equal Shell outputs and actual viewports through an existing AOT release."""
import argparse
from collections import Counter
from hashlib import sha256
from importlib import import_module
import io
import json
import os
from pathlib import Path
import struct
import subprocess
import tempfile
import time
import zlib

from calendar_window import owned, send
from working_set_pages import pages

native = import_module("mounted-host-performance")
FILE_HEADER = struct.Struct("<II")


def write_icon(path, color):
    b, g, r = color
    side = 32
    bgra = bytes((b, g, r, 255)) * (side * side)
    bgra += bytes((255 - b, 255 - g, 255 - r, 255)) * side
    bgra = bgra[:side * side * 4 - side * 4] + bgra[-side * 4:]
    mask = bytes(side * 4)
    header = struct.pack("<IiiHHIIiiII", 40, side, side * 2, 1, 32, 0, len(bgra), 0, 0, 0, 0)
    icon = header + bgra + mask
    path.write_bytes(struct.pack("<HHHBBBBHHII", 0, 1, 1, side, side, 0, 0, 1, 32, len(icon), 22) + icon)


def write_png(path):
    def chunk(name, payload):
        return struct.pack(">I",len(payload)) + name + payload + struct.pack(">I",zlib.crc32(name + payload))
    header = struct.pack(">2I5B", 2, 2, 8, 2, 0, 0, 0)
    pixels = b"\x00\x17\x4d\xd5\xd6\x13\x3a" * 2
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR",header) + chunk(b"IDAT",zlib.compress(pixels)) + chunk(b"IEND",b""))


def shortcuts(fixtures, red, blue, update):
    script = r"""
$w = New-Object -ComObject WScript.Shell
foreach ($entry in ($env:DESKKIT_ICON_FIXTURES | ConvertFrom-Json)) {
    $link=$w.CreateShortcut($entry.path)
    $link.TargetPath = Join-Path $env:WINDIR 'System32\notepad.exe'
    $link.IconLocation = $entry.icon + ',0'
    $link.Save()
}
"""
    plans = [{"path": str(path), "icon": str(blue if color else red)} for path, color in fixtures]
    plans.append({"path": str(update), "icon": str(blue)})
    subprocess.run(["powershell.exe","-NoProfile","-NonInteractive","-Command",script],
                   env=dict(os.environ,DESKKIT_ICON_FIXTURES=json.dumps(plans)),
                   check=True,capture_output=True)


def prefix(number):
    result=bytearray()
    while number >= 128:
        result.append((number & 127) | 128)
        number >>= 7
    result.append(number)
    return bytes(result)


def shell_pixels(app, paths):
    if not paths:
        return []
    if len(paths)>256:
        raise ValueError("icon request limit is 256")
    strings=[str(p).encode("utf-8") for p in paths]
    request=struct.pack("<i",len(strings)) + b"".join(prefix(len(string))+string for string in strings)
    run=subprocess.run([app,"--read-fence-icons"], input=request, capture_output=True, check=True, timeout=5,
                       creationflags=subprocess.CREATE_NO_WINDOW)
    reply=io.BytesIO(run.stdout)
    icons=[]
    for path in paths:
        width,height=FILE_HEADER.unpack(reply.read(FILE_HEADER.size))
        assert 1<=width<=256 and 1<=height<=256, (path,width,height,run.stderr)
        bgra=reply.read(width*height*4)
        assert len(bgra)==width*height*4
        icons.append((width,height,bgra))
    assert not reply.read(1)
    return icons


def summarize(paths, icons):
    counts=Counter(icons)  # Tuple equality includes exact BGRA equality.
    total=sum(len(icon[2]) for icon in icons)
    unique=sum(len(icon[2]) for icon in counts)
    sizes=Counter((w,h) for w,h,_ in icons)
    by_icon=[dict(width=width,height=height,bgra_sha256=sha256(data).hexdigest(),
                  multiplicity=count,files=[p.name for p, icon in zip(paths,icons) if icon==(width,height,data)])
             for (width,height,data),count in counts.most_common()]
    return dict(paths=len(paths), raw_bgra=total,unique_bgra=unique,duplicate_bgra=total-unique,
                dimensions={f"{w}x{h}": count for (w,h),count in sizes.items()},groups=by_icon)


def fill(root):
    ordinary=root/"ordinary"
    mixed=root/"mixed"
    custom=root/"custom"
    for folder in (ordinary,mixed,custom):
        folder.mkdir()
    for i in range(80):
        (ordinary/f"file-{i:02d}.txt").write_text("Isolated native Shell fixture.\n",encoding="utf-8")
    for i in range(4):
        (mixed/f"{i}-01.txt").write_text("Ordinary Windows text\n",encoding="utf-8")
        (mixed/f"{i}-02.csv").write_text("folder,name\nisolated,fixture\n",encoding="utf-8")
        (mixed/f"{i}-03.py").write_text("print('DeskKit icon fixture')\n",encoding="utf-8")
        write_png(mixed/f"{i}-04.png")

    red, blue = root/"warm.ico",root/"cool.ico"
    write_icon(red,(22,60,240))
    write_icon(blue,(240,60,22))
    names=["a-r0.lnk","b-r1.lnk","c-b0.lnk","d-b1.lnk"]
    update=root/"update.lnk"
    shortcuts([(custom/name,i>=2) for i,name in enumerate(names)],red,blue,update)
    return ordinary,mixed,custom,update


def preview(app, target, geometry, work, changed=None):
    width,height,list_view=geometry
    data=work/f"data-{width}-{height}-{int(list_view)}"
    data.mkdir()
    fence=dict(id="files", title="图标身份实验", rect=dict(x=80,y=80,width=width,height=height),
               tabs=[dict(tab_id="files", target_path=str(target), is_mapped_folder=True)])
    if list_view:
        fence["view_mode"]="list"
    layout=dict(version=2,theme=dict(mode="light",global_opacity=1),
                displays=[dict(device_id="fixture",resolution=dict(width=1920,height=1200),fences=[fence])])
    (data/"layout.json").write_text(json.dumps(layout),encoding="utf-8")
    items=len(list(target.iterdir()))
    cells=(max(1,(width-16)//76) if not list_view else 1) * max(0,-(-(height-48)//(40 if list_view else 84)))
    start=native.ticks()
    with subprocess.Popen([app,"--preview-fences",data,"--trace-frames"],cwd=data,
                          stdout=subprocess.PIPE,text=True,encoding="utf-8") as process:
        view=None
        try:
            window=owned(process,"DeskKit.DesktopFence","↗ 图标身份实验")
            tray=owned(process,"DeskKit.Tray")
            view=native.Preview(process,window)
            actual=native.bounds(window)
            assert (actual[2]-actual[0],actual[3]-actual[1])==(width,height)
            view.submitted(start,items,min(cells,items))
            time.sleep(2.25)
            summary=pages(int(process._handle),detailed=True)
            assert not any(summary["images"].get(name) for name in ("dwrite.dll","d2d1.dll")), summary["images"]
            result=dict(width=width,height=height,list_view=list_view,total_input_items=items,
                        visible_shell_icons=min(cells,items),counts_from_frames=view.records,settled_page_images=summary["images"])
            if changed is not None:
                before=view.capture()
                target_path=target/"a-r0.lnk"
                old_stamp=target_path.stat().st_mtime_ns
                start=native.ticks()
                os.replace(changed,target_path)
                os.utime(target_path, ns=(old_stamp+2_000_000_000,old_stamp+2_000_000_000))
                view.submitted(start,items,min(cells,items))
                view.changed(before,lambda actual,reference: actual[1]!=reference[1] and actual[0]==reference[0])
                after=view.capture()
                assert before[0]==after[0] and before[1]!=after[1]
                result["same_path_icon_update"]={"before_sha256":sha256(before[1]).hexdigest(),
                                                 "after_sha256":sha256(after[1]).hexdigest()}
            send(tray,0x111,2,0)
            assert process.wait(5)==0
            return result
        finally:
            if view:
                view.close()
            if process.poll() is None:
                process.kill()
                process.wait()


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app",required=True,type=Path)
    parser.add_argument("--output",required=True,type=Path)
    parser.add_argument("--skip-preview",action="store_true")
    args=parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-icon-identities-") as temporary:
        root=Path(temporary)
        ordinary,mixed,custom,update=fill(root)
        case_paths={"ordinary":sorted(ordinary.iterdir()),"mixed":sorted(mixed.iterdir()),
                    "custom":sorted(custom.iterdir())}
        all_icons={key: shell_pixels(args.app,paths) for key,paths in case_paths.items()}
        controls=all_icons["custom"]
        assert controls[0]==controls[1] and controls[2]==controls[3] and controls[0]!=controls[2]
        assert shell_pixels(args.app,[update])[0]==controls[2]
        report={key:summarize(paths,all_icons[key]) for key,paths in case_paths.items()}
        report["app_sha256"]=sha256(args.app.read_bytes()).hexdigest()
        report["prefix_capacities"]={n:summarize(case_paths["ordinary"][:n],all_icons["ordinary"][:n])
                                     for n in (12,20,24,72,80)}
        if not args.skip_preview:
            prior=native.probe["set_dpi"](-4)
            assert prior
            try:
                report["real_previews"]=[preview(args.app,ordinary,geometry,root)
                                         for geometry in ((320,450,False),(720,640,False),(320,450,True))]
                report["real_previews"].append(preview(args.app,custom,(320,400,False),root,changed=update))
                replaced=shell_pixels(args.app,[custom/"a-r0.lnk"])[0]
                assert replaced == controls[2]
                report["after_update_matches_custom_blue"]=True
            finally:
                native.probe["set_dpi"](prior)
        with args.output.open("x",encoding="utf-8") as out:
            json.dump(report,out,indent=2,ensure_ascii=False)


if __name__=="__main__":
    main()
