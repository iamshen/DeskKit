"""Pair ordinary and large 12,001-row measurements in an actual MSI Sandbox."""
import argparse
from contextlib import closing
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import time
import winreg

busy_probe=import_module("installed-gc-pairs")
installed=busy_probe.installed
images=busy_probe.images
host=busy_probe.host

def msi(action,payload,log):
    exit=subprocess.run(["msiexec.exe",action,str(payload),"/qn","/norestart","/l*v",str(log)],
        capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW,timeout=60)
    assert exit.returncode==0,(action,exit.returncode)


def main():
    program=argparse.ArgumentParser(description=__doc__)
    program.add_argument("--fixtures",type=Path,required=True)
    program.add_argument("--out",type=Path,required=True)
    opts=program.parse_args()
    assert os.environ.get("USERNAME","").casefold()=="wdagutilityaccount"
    local,roaming=(Path(os.environ[name]) for name in ("LOCALAPPDATA","APPDATA"))
    app=local/"Programs/DeskKit/DeskKit.exe"
    data,cache=roaming/"DeskKit",local/"DeskKit"
    cli=app.with_name("deskkit-cli.exe")
    expected=json.loads((opts.fixtures/"payload.json").read_text(encoding="utf-8"))
    resources=("DeskKit.exe","deskkit-cli.exe","DeskKit.Guard.exe","e_sqlite3.dll")
    stage=Path.home()/"DeskKitPairedCalendar"
    stage.mkdir()
    desktop=stage/"RedirectedDesktop"
    installed.redirect_desktop(desktop)
    original={f"z{index:02d}.txt":b"DeskKit responsive calendar test" for index in range(12)}
    for name,value in original.items():
        (desktop/name).write_bytes(value)
    png=stage/"Source.png"
    png.write_bytes(images.fixture_png())
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE,r"SOFTWARE\Microsoft\Windows NT\CurrentVersion") as version:
        guest=".".join(str(winreg.QueryValueEx(version,key)[0]) for key in ("CurrentBuildNumber","UBR"))
    dpi=host.probe["set_dpi"](w.HANDLE(-4))
    assert dpi
    try:
        with opts.out.open("x",encoding="utf-8") as evidence:
            for pair in (1,2):
                for edition in (("base","candidate") if pair==1 else ("candidate","base")):
                    assert not app.exists() and not data.exists() and not cache.exists()
                    package=opts.fixtures/f"{edition}.msi"
                    msi_hash=sha256(package.read_bytes()).hexdigest()
                    print("start",pair,edition,flush=True)
                    msi("/i",package,opts.out.parent/f"{pair}-{edition}-install.log")
                    installed_hashes={name:sha256(app.with_name(name).read_bytes()).hexdigest()
                                      for name in resources}
                    assert installed_hashes==expected[edition] and not app.with_name("portable.flag").exists()
                    installed.seed(cli,data,desktop)
                    use_png=pair==2
                    if use_png:
                        with closing(sqlite3.connect(data/"deskkit.db")) as db:
                            note,=db.execute("SELECT id FROM notes WHERE title='测量启动便签'").fetchone()
                        relative=subprocess.check_output([cli,"--note",data,"attach",note,png],encoding="utf-8").strip()
                    result=installed.measure(app,cli,cache,desktop,terminate=pair==2,capture_pages=busy_probe.capture,
                        capture_window_phases=False,inspect_restored_note=lambda note:images.observe_note(note,use_png),
                        after_refresh=lambda proc,guard,tray,note,todo,calendar:busy_probe.busy(proc,guard,tray,note,todo,calendar,data))
                    if use_png:
                        assert (data/relative).read_bytes()==png.read_bytes()
                    assert {p.name:p.read_bytes() for p in desktop.iterdir()}==original
                    assert result["guard_exit"]==0
                    printed=dict(pair=pair,mode=edition,scenario="image" if use_png else "text",payload=installed_hashes,
                        msi=msi_hash,guest=guest,**result)
                    print(json.dumps(printed,ensure_ascii=False),file=evidence,flush=True)
                    print("pass",pair,edition,result["combined_visible"]["total"],flush=True)
                    data.rename(stage/f"{pair}-{edition}-data")
                    cache.rename(stage/f"{pair}-{edition}-cache")
                    msi("/x",package,opts.out.parent/f"{pair}-{edition}-uninstall.log")
                    assert not app.exists()
                    installed.icon_list_ready(dict(preference_hidden=False,list_visible=True))
    finally:
        host.probe["set_dpi"](dpi)


if __name__=="__main__":
    main()
