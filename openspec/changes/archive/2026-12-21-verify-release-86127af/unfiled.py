import ctypes as c, os, sys, time, subprocess, json, hashlib
from ctypes import wintypes as w
from pathlib import Path
assert os.environ["USERNAME"].lower()=="wdagutilityaccount"
u=c.windll.user32
u.SetProcessDPIAware()
print(sys.getwindowsversion())
root=Path("C:/DeskKit")
data=root/"data"
data.mkdir()
desktop=Path.home()/"Desktop"
rules={"version":2,"auto_organize_new_files":False,"excluded_patterns":["ignore*"],"rules":[]}
def save():
    (data/"rules.json").write_text(json.dumps(rules))
save()
a=desktop/"ignore.cmd"
b=desktop/"later.cmd"
def fixture(file):
    file.write_text("@echo ok>C:\\DeskKit\\"+file.stem+".ok\n")
fixture(a)
def windows():
    items={}
    @c.WINFUNCTYPE(w.BOOL,w.HWND,w.LPARAM)
    def visit(hwnd,_):
        pid=w.DWORD()
        u.GetWindowThreadProcessId(hwnd,c.byref(pid))
        if pid.value==proc.pid:
            kind=c.create_unicode_buffer(256)
            title=c.create_unicode_buffer(256)
            u.GetClassNameW(hwnd,kind,256)
            u.GetWindowTextW(hwnd,title,256)
            items[kind.value,title.value]=hwnd
        return True
    u.EnumWindows(visit,0)
    u.EnumChildWindows(0,visit,0)
    @c.WINFUNCTYPE(w.BOOL,w.HWND,w.LPARAM)
    def children(hwnd,_):
        u.EnumChildWindows(hwnd,visit,0)
        return True
    u.EnumWindows(children,0)
    return items
def wait(check):
    end=time.monotonic()+8
    while time.monotonic()<end:
        if result:=check(): return result
        time.sleep(.08)
    raise RuntimeError((proc.poll(),windows()))
def start():
    global proc,tray
    proc=subprocess.Popen([root/"DeskKit.exe"])
    tray=wait(lambda:windows().get(("DeskKit.Tray","桌匣")))
    time.sleep(.7)
def stop():
    u.PostMessageW(tray,273,2,0)
    assert proc.wait(8)==0
def loose():
    return windows().get(("DeskKit.DesktopFence","格外桌面图标"))
def click(file,index):
    hwnd=wait(loose)
    dpi=u.GetDpiForWindow(hwnd)
    point=w.POINT(32*dpi//96,(60+84*index)*dpi//96)
    u.ClientToScreen(hwnd,c.byref(point))
    print("hit",hwnd,point.x,point.y,u.WindowFromPoint(point))
    assert u.WindowFromPoint(point)==hwnd
    u.SetCursorPos(point.x,point.y)
    for _ in range(2):
        u.mouse_event(2,0,0,0,0); u.mouse_event(4,0,0,0,0); time.sleep(.06)
    marker=root/(file.stem+".ok")
    wait(marker.exists)
    marker.unlink()
    print("opened",file.name)
start()
u.SendMessageW(tray,273,6,0)
wait(loose)
fixture(b)
time.sleep(.8)
original=[file.read_bytes() for file in (a,b)]
click(a,0)
click(b,1)
stop()
start()
click(a,0)
click(b,1)
u.SendMessageW(tray,273,60,0)
wait(lambda:not loose())
print("undo",bool(windows().get(("DeskKit.DesktopFence","桌面"))))
assert windows().get(("DeskKit.DesktopFence","桌面"))
stop()
assert original==[file.read_bytes() for file in (a,b)]
start()
u.SendMessageW(tray,273,6,0)
wait(loose)
stop()
layout=data/"layout.json"
doc=json.loads(layout.read_text(encoding="utf-8-sig"))
display=doc["displays"][0]
fences=display["fences"]
width=display["resolution"]["width"]
for i,item in enumerate(fences):
    item["rect"].update(x=i*width/len(fences),width=width/len(fences))
layout.write_text(json.dumps(doc),encoding="utf8")
rules["excluded_patterns"]=[]
rules["rules"]=[{"id":"commands","target_fence_id":"missing","priority":1,
                "conditions":{"match_type":"extension","extensions":[".cmd"]}}]
save()
start()
hwnd=wait(loose)
rect=w.RECT()
u.GetWindowRect(hwnd,c.byref(rect))
for (kind,title),other in windows().items():
    if kind=="DeskKit.DesktopFence" and other!=hwnd:
        bounds=w.RECT()
        u.GetWindowRect(other,c.byref(bounds))
        print("bounds",bounds.left,bounds.right,rect.left)
        assert bounds.right<=rect.left+1
def doc_bounds():
    handle=windows().get(("DeskKit.DesktopFence","文档"))
    bounds=w.RECT()
    if handle and u.GetWindowRect(handle,c.byref(bounds)):
        return bounds
initial=wait(doc_bounds)
for _ in range(2):
    before=wait(doc_bounds)
    x,y=before.left+60,before.top+16
    u.SetCursorPos(x,y)
    u.mouse_event(2,0,0,0,0)
    for dy in range(1,41):
        u.SetCursorPos(x,y+dy)
        time.sleep(.01)
    u.mouse_event(4,0,0,0,0)
    time.sleep(.8)
    after=wait(doc_bounds)
    print("move",before.top,after.top,before.right-before.left,after.right-after.left)
    assert after.top>before.top and abs((after.right-after.left)-(initial.right-initial.left))<=1
stop()
start()
hwnd=wait(loose)
u.GetWindowRect(hwnd,c.byref(rect))
after=wait(doc_bounds)
print("restart width",after.right-after.left)
assert abs((after.right-after.left)-(initial.right-initial.left))<=1
assert u.WindowFromPoint(w.POINT(rect.left+116,rect.top+60))!=hwnd
click(a,0)
click(b,1)
u.SetCursorPos(rect.left+32,rect.top+60)
u.mouse_event(8,0,0,0,0)
u.mouse_event(16,0,0,0,0)
wait(lambda:any(kind=="#32768" for kind,title in windows()))
u.keybd_event(27,0,0,0)
u.keybd_event(27,0,2,0)
wait(lambda:not any(kind=="#32768" for kind,title in windows()))
print("menu opened and dismissed")
target=root/"drop"
target.mkdir()
os.startfile(target)
explorer=wait(lambda:u.FindWindowW("CabinetWClass",None))
u.ShowWindow(explorer,9)
u.MoveWindow(explorer,50,60,850,600,True)
time.sleep(1)
x,y=rect.left+32,rect.top+60
assert u.WindowFromPoint(w.POINT(x,y))==hwnd
u.SetCursorPos(x,y)
u.keybd_event(17,0,0,0)
u.mouse_event(2,0,0,0,0)
time.sleep(.2)
for step in range(1,41):
    u.SetCursorPos(x+(560-x)*step//40,y+(400-y)*step//40)
    time.sleep(.025)
time.sleep(.3)
u.mouse_event(4,0,0,0,0)
time.sleep(.4)
u.keybd_event(17,0,2,0)
wait(lambda:(target/a.name).exists())
assert (target/a.name).read_bytes()==original[0] and a.read_bytes()==original[0]
print("Ctrl copy into Explorer, source and destination identical")
stop()
assert original==[file.read_bytes() for file in (a,b)]
print("PASS")
