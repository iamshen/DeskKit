
"""Phase startup for the two effective GC modes using one Native AOT product."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import subprocess

measure = import_module("mounted-first-frame-trace")
installed = import_module("installed-desktop-performance")
host = installed.probe
title = "测量启动便签"


def select(mode):
    for key in tuple(os.environ):
        if key.casefold() in ("dotnet_gcconcurrent","complus_gcconcurrent"):
            del os.environ[key]
    if mode == "blocking":
        os.environ["DOTNET_gcConcurrent"]="0"


def installed_trial(app,cache):
    original = dict(preference_hidden=False,list_visible=True)
    takeover = dict(preference_hidden=True,list_visible=False)
    installed.icon_list_ready(original)
    start=host.ticks()
    mark=lambda:round(host.milliseconds(start,host.ticks()),2)
    with subprocess.Popen([app],cwd=app.parent,stdout=subprocess.DEVNULL) as process:
        times={"create_process":mark()}
        guard=None
        try:
            fence=host.owned(process,"DeskKit.DesktopFence","↗ 性能映射格",descendants=True)
            host.wait_for(lambda:host.visible(fence),"Mounted file fence was not visible")
            times["fence_visible"]=mark()
            tray=host.owned(process,"DeskKit.Tray")
            times["tray_hwnd"]=mark()
            note=host.owned(process,"DeskKit.Note",title,descendants=True)
            host.wait_for(lambda:host.visible(note),"Startup note was not restored")
            times["note_visible"]=mark()
            installed.icon_list_ready(takeover)
            times["icons_hidden"]=mark()
            answer=c.c_size_t()
            assert host.respond(tray,0,0,0,2,2500,c.byref(answer))
            times["usable_observed_ms"]=mark()
            guardian,=host.guard_ids(process.pid)
            guard=host.open_process(0x00100410,False,guardian)
            assert guard and len(list(cache.glob("icon-recovery-*.bin")))==1
            assert host.post(tray,0x111,2,0) and process.wait(5)==0
            status=w.DWORD()
            assert host.wait(guard,6000)==0 and host.exit_code(guard,c.byref(status)) and status.value==0
            installed.icon_list_ready(original)
            assert not list(cache.glob("icon-recovery-*.bin"))
            return dict(**times,guard_exit=status.value)
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()
            if guard:
                host.wait(guard,6000)
                host.close_handle(guard)


def main():
    pars=argparse.ArgumentParser(description=__doc__)
    pars.add_argument("--app",type=Path)
    pars.add_argument("--cli",type=Path)
    pars.add_argument("--sha256")
    pars.add_argument("--out",type=Path,required=True)
    pars.add_argument("--pairs",type=int,default=2)
    opt=pars.parse_args()
    installed_mode=not opt.app
    if installed_mode:
        assert os.environ.get("USERNAME","").casefold()=="wdagutilityaccount"
        local,roaming=(Path(os.environ[k]) for k in ("LOCALAPPDATA","APPDATA"))
        app=local/"Programs/DeskKit/DeskKit.exe"
        cli=app.with_name("deskkit-cli.exe")
        data,cache=roaming/"DeskKit",local/"DeskKit"
        work=Path.home()/"DeskKitGcStartup"
        work.mkdir()
        target=work/"RedirectedDesktop"
        installed.redirect_desktop(target)
        for i in range(12):
            (target/f"z{i:02d}.txt").write_bytes(b"DeskKit GC fixture")
    else:
        app,cli=opt.app.resolve(),opt.cli.resolve()
    binary=sha256(app.read_bytes()).hexdigest()
    assert opt.sha256 is None or binary==opt.sha256
    previous=host.probe["set_dpi"](w.HANDLE(-4))
    assert previous
    try:
        with opt.out.open("x",encoding="utf-8") as out:
            for pair in range(1,opt.pairs+1):
                for mode in (("default","blocking") if pair%2 else ("blocking","default")):
                    select("default")
                    if installed_mode:
                        assert not data.exists() and not cache.exists()
                        installed.seed(cli,data,target)
                        select(mode)
                        row=installed_trial(app,cache)
                        data.rename(work/f"{pair}-{mode}-data")
                        cache.rename(work/f"{pair}-{mode}-cache")
                    else:
                        with measure.mounted.fixture(app,cli) as (home,_):
                            select(mode)
                            row=measure.sample(home,cli,False)
                    row.update(mode=mode,pair=pair,installed=installed_mode,sha256=binary)
                    print(json.dumps(row,ensure_ascii=False),file=out,flush=True)
                    print("pass",pair,mode,row["usable_observed_ms"],flush=True)
    finally:
        select("default")
        host.probe["set_dpi"](previous)


if __name__=="__main__":
    main()
