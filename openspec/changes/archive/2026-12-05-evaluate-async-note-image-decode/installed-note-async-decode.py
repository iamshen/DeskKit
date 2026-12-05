"""Interleave the same installed diagnostic image note, saved before normal launch."""
import argparse
from contextlib import closing
from ctypes import wintypes as w
from hashlib import sha256
from importlib import import_module
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import winreg

from working_set_pages import bind, kernel, pages

installed = import_module("installed-desktop-performance")
images = import_module("installed-image-note-performance")
probe = installed.probe
get_pid = bind(kernel,"GetProcessId",w.DWORD,w.HANDLE)


def sample_stage(handle, detailed=False):
    result=pages(handle,detailed=detailed)
    pid=get_pid(handle)
    assert pid
    product_helpers=probe.child_ids(pid,"DeskKit.exe")
    assert not product_helpers, product_helpers
    result["active_product_helpers"]=product_helpers
    return result


def observe_initial(note, start, ready):
    def capture():
        area, color = images.picture_pixels(note)
        return (area,color) if area and min(color)>30 else None
    area,color=probe.wait_for(capture, "restored image never produced the expected pixels")
    now=probe.ticks()
    return dict(process_start_to_pixel_readback_ms=probe.milliseconds(start,now),
                usable_to_pixel_readback_ms=probe.milliseconds(ready,now), rect=area, colors=color)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out",type=Path,required=True)
    parser.add_argument("--sha256",required=True)
    parser.add_argument("--product",action="store_true",help="Use the final App without diagnostics")
    args=parser.parse_args()
    assert os.environ.get("USERNAME","").casefold()=="wdagutilityaccount"
    local,roaming=(Path(os.environ[key]) for key in ("LOCALAPPDATA","APPDATA"))
    app=local/"Programs/DeskKit/DeskKit.exe"
    cache=local/"DeskKit"
    data=roaming/"DeskKit"
    cli=app.with_name("deskkit-cli.exe")
    payload={name:sha256(app.with_name(name).read_bytes()).hexdigest()
             for name in ("DeskKit.exe","deskkit-cli.exe","DeskKit.Guard.exe","e_sqlite3.dll")}
    assert payload["DeskKit.exe"]==args.sha256.lower() and not app.with_name("portable.flag").exists()
    workspace=Path.home()/"DeskKitInstalledWicWorkers"
    workspace.mkdir()
    desktop=workspace/"RedirectedDesktop"
    installed.redirect_desktop(desktop)
    for number in range(12):
        (desktop/f"z{number:02d}.txt").write_text("DeskKit Sandbox WIC fixture",encoding="utf-8")
    original_files={p.name:p.read_bytes() for p in desktop.iterdir()}
    image=images.fixture_png()
    fixture=workspace/"Saved fixture.png"
    fixture.write_bytes(image)
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE,r"SOFTWARE\Microsoft\Windows NT\CurrentVersion") as version:
        guest=".".join(str(winreg.QueryValueEx(version,key)[0]) for key in ("CurrentBuildNumber","UBR"))
    previous=probe.probe["set_dpi"](w.HANDLE(-4))
    assert previous
    try:
        with args.out.open("x",encoding="utf-8") as out:
            for pair in range(1,3):
                modes=("product",) if args.product else ("direct","async") if pair%2 else ("async","direct")
                for mode in modes:
                    print("start",pair,mode,flush=True)
                    assert not data.exists() and not cache.exists()
                    installed.seed(cli,data,desktop)
                    with closing(sqlite3.connect(data/"deskkit.db")) as database:
                        identifier,=database.execute("SELECT id FROM notes WHERE title='测量启动便签'").fetchone()
                    relative=subprocess.check_output([cli,"--note",data,"attach",identifier,fixture],encoding="utf-8").strip()
                    assert (data/relative).read_bytes()==image
                    if args.product:
                        assert not any(key.startswith("DESKKIT_NOTE_DECODE_") for key in os.environ)
                    else:
                        os.environ["DESKKIT_NOTE_DECODE_ASYNC"]=str(int(mode=="async"))
                    row=installed.measure(app,cli,cache,desktop,terminate=pair%2==0,
                                          capture_pages=sample_stage,capture_window_phases=False, initial_picture=observe_initial,
                                          inspect_restored_note=lambda note:images.observe_note(note,True))
                    assert sha256((data/relative).read_bytes()).hexdigest()==sha256(image).hexdigest()
                    assert original_files=={p.name:p.read_bytes() for p in desktop.iterdir()}
                    assert row["restored_note"]["combined_visible"]["center_hits_note"]
                    codec=row["page_samples"]["combined_visible"]["host"]["images"].get("windowscodecs.dll",0)
                    assert (codec==0)==(mode in ("async","product")),codec
                    assert row["guard_exit"]==0
                    row["usable_under_500"] = row["usable_observed_ms"] < 500
                    row["refresh_all_under_200"] = len(row["refresh"]) == 4 and all(
                        item.get("worker_state_verified") and item.get("pixel_budget_met") for item in row["refresh"])
                    row.update(pair=pair,mode=mode,payload=payload,guest=guest,
                               original_png_sha256=sha256(image).hexdigest())
                    print(json.dumps(row,ensure_ascii=False),file=out,flush=True)
                    print("pass",pair,mode,row["combined_visible"]["total"],flush=True)
                    data.rename(workspace/f"{pair}-{mode}-data")
                    cache.rename(workspace/f"{pair}-{mode}-cache")
    finally:
        probe.probe["set_dpi"](previous)


if __name__=="__main__":
    main()
