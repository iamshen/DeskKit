import argparse
import ctypes as c
import hashlib
import json
import sys
from collections import Counter
from pathlib import Path
from struct import unpack_from

parser = argparse.ArgumentParser()
parser.add_argument("--smoke", type=Path, required=True)
parser.add_argument("--root", type=Path, required=True)
parser.add_argument("--out", type=Path, required=True)
parser.add_argument("arm", choices=("nuget","o1","o2"), nargs="+")
args=parser.parse_args()
sys.path.insert(0,str(args.smoke))
import importlib.util
spec=importlib.util.spec_from_file_location('mounted_host_performance',args.smoke/'mounted-host-performance.py')
setup=importlib.util.module_from_spec(spec)
spec.loader.exec_module(setup)
import working_set_pages as ws
from ctypes import wintypes as w
import shutil

enum_modules = ws.bind(ws.psapi, "EnumProcessModules", w.BOOL,
                      w.HANDLE, c.POINTER(w.HMODULE), w.DWORD, c.POINTER(w.DWORD))
module_path = ws.bind(ws.psapi, "GetModuleFileNameExW", w.DWORD,
                      w.HANDLE, w.HMODULE, w.LPWSTR, w.DWORD)
base = args.root / "nuget"
original_measure = setup.measure
original_memory = setup.memory
original_visible_widgets = setup.visible_widgets

def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def shape(path):
    b=path.read_bytes()
    pe=unpack_from("<I",b,60)[0]
    n=unpack_from("<H",b,pe+6)[0]
    optional=unpack_from("<H",b,pe+20)[0]
    size=unpack_from("<I",b,pe+24+56)[0]
    sections=[]
    for i in range(n):
        start=pe+24+optional+i*40
        sec=b[start:start+8].rstrip(b"\0").decode()
        vsize,rva,flen,_=unpack_from("<IIII",b,start+8)
        sections.append((sec,rva,rva+max(vsize,flen)))
    return size,sections

def snapshot(handle, path, image_shape):
    modules=(w.HMODULE*1024)()
    count=w.DWORD()
    assert enum_modules(handle,modules,c.sizeof(modules),c.byref(count))
    found=[]
    for module in modules[:count.value//c.sizeof(w.HMODULE)]:
        value=c.create_unicode_buffer(1024)
        assert module_path(handle,module,value,len(value))
        if value.value.lower().endswith("\\e_sqlite3.dll"):
            found.append((module,Path(value.value)))
    [(address,actual_path)]=found
    assert actual_path==path, (actual_path,path)
    size,sections=image_shape
    items=(c.c_size_t*65536)()
    assert ws.query_ws(handle,items,c.sizeof(items))
    offsets=sorted((value>>12)*ws.PAGE_SIZE-address for value in items[1:items[0]+1]
                   if 0 <= (value>>12)*ws.PAGE_SIZE-address < size)
    counts=Counter(next((k for k,lo,hi in sections if lo<=a<hi),"headers") for a in offsets)
    return dict(resident_bytes=len(offsets)*ws.PAGE_SIZE, section_pages=counts,rva=offsets)

assert setup.probe["set_dpi"](w.HANDLE(-4))
for trial,arm in enumerate(args.arm,1):
    source=dict(nuget=base/"e_sqlite3.dll",o1=args.root/"guarded-o1"/"e_sqlite3.dll",o2=args.root/"guarded-o2"/"e_sqlite3.dll")[arm]
    image_shape=shape(source)
    with setup.fixture(base/"DeskKit.exe",base/"deskkit-cli.exe") as (home,files):
        sqlite=home/"e_sqlite3.dll"
        if arm!="nuget":
            shutil.copyfile(source,sqlite)
        hashes={f:digest(home/f) for f in ("DeskKit.exe","DeskKit.Guard.exe","e_sqlite3.dll")}
        points={}
        def record(process,phase):
            points[phase]=snapshot(int(process._handle),sqlite,image_shape)
        def memory(process,guard):
            totals=original_memory(process,guard)
            if "first_idle" not in points:
                record(process,"first_idle")
            return totals
        def visible_widgets(process,guard,tray,fence,settle):
            totals=original_visible_widgets(process,guard,tray,fence,settle,lambda phase:record(process,phase))
            record(process,"four_windows")
            return totals
        setup.memory=memory
        setup.visible_widgets=visible_widgets
        result=original_measure(home,files,base/"deskkit-cli.exe",3,terminate=trial==len(args.arm))
        row=dict(trial=trial,arm=arm,hashes=hashes,measure=result,sqlite=points)
        with args.out.open("a",encoding="utf-8") as stream:
            print(json.dumps(row),file=stream)
        print(arm, result["combined_visible"], {stage: point["resident_bytes"] for stage,point in points.items()},flush=True)
