"""Read native STA / EDIT input residency only inside a disposable Windows Sandbox."""
import argparse
import ctypes as c
from ctypes import wintypes as w
from hashlib import sha256
import json
import os
from pathlib import Path
from queue import Queue
import subprocess
from threading import Thread
import time

from working_set_pages import bind, kernel, pages, psapi

user = c.WinDLL("user32", use_last_error=True)
target_modules = (
    "coreuicomponents.dll", "textinputframework.dll", "coremessaging.dll",
    "msctf.dll", "oleacc.dll", "oleaut32.dll"
)
window_rect = bind(user, "GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
pointer_hit = bind(user, "WindowFromPoint", w.HWND, w.POINT)
move_cursor = bind(user, "SetCursorPos", w.BOOL, c.c_int, c.c_int)
foreground = bind(user, "GetForegroundWindow", w.HWND)
post = bind(user, "PostMessageW", w.BOOL, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t)
send = bind(user, "SendMessageTimeoutW", c.c_ssize_t, w.HWND, w.UINT, c.c_size_t, c.c_ssize_t,
            w.UINT, w.UINT, c.POINTER(c.c_size_t))
owner = bind(user, "GetWindowThreadProcessId", w.DWORD, w.HWND, c.POINTER(w.DWORD))
alive_window = bind(user, "IsWindow", w.BOOL, w.HWND)
keyboard_layout = bind(user, "GetKeyboardLayout", w.HANDLE, w.DWORD)
open_thread = bind(kernel, "OpenThread", w.HANDLE, w.DWORD, w.BOOL, w.DWORD)
wait_thread = bind(kernel, "WaitForSingleObject", w.DWORD, w.HANDLE, w.DWORD)
close_handle = bind(kernel, "CloseHandle", w.BOOL, w.HANDLE)


class Gui(c.Structure):
    _fields_ = [("size", w.DWORD), ("flags", w.DWORD)] + [
        (name, w.HWND) for name in ("active", "focus", "capture", "menu", "move", "caret")
    ] + [("rect", w.RECT)]


gui = bind(user, "GetGUIThreadInfo", w.BOOL, w.DWORD, c.POINTER(Gui))


class Mouse(c.Structure):
    _fields_ = [("x", w.LONG), ("y", w.LONG), ("data", w.DWORD), ("flags", w.DWORD),
                ("time", w.DWORD), ("extra", c.c_size_t)]


class Key(c.Structure):
    _fields_ = [("virtual", w.WORD), ("scan", w.WORD), ("flags", w.DWORD),
                ("time", w.DWORD), ("extra", c.c_size_t)]


class InputData(c.Union):
    _fields_ = [("mouse", Mouse), ("key", Key)]


class Input(c.Structure):
    _fields_ = [("kind", w.DWORD), ("data", InputData)]


send_input = bind(user, "SendInput", w.UINT, w.UINT, c.POINTER(Input), c.c_int)


class Memory(c.Structure):
    _fields_ = [("size", w.DWORD), ("faults", w.DWORD)] + [
        (key, c.c_size_t) for key in ("peak", "working", "peak_paged", "paged", "peak_nonpaged", "nonpaged", "pagefile", "peak_pagefile")
    ]


sample_memory = bind(psapi, "GetProcessMemoryInfo", w.BOOL, w.HANDLE, c.POINTER(Memory), w.DWORD)


def command(window, message, wp=0, lp=0):
    result = c.c_size_t()
    if not send(window, message, wp, lp, 2, 5500, c.byref(result)):
        raise c.WinError(c.get_last_error())
    return result.value


def wait_for(check, failure, seconds=5):
    deadline = time.monotonic() + seconds
    while time.monotonic() < deadline:
        if result := check():
            return result
        time.sleep(.025)
    raise AssertionError(failure)


def is_focused(window, edit, thread):
    info = Gui(size=c.sizeof(Gui))
    assert gui(thread, c.byref(info)), c.WinError(c.get_last_error())
    return foreground() == window and info.focus == edit


def click(control):
    box = w.RECT()
    assert window_rect(control, c.byref(box))
    point = w.POINT((box.left + box.right) // 2, (box.top + box.bottom) // 2)
    assert pointer_hit(point) == control, f"Point is not in owned native EDIT {control}."
    assert move_cursor(point.x, point.y)
    inputs = (Input * 2)(Input(0, InputData(mouse=Mouse(flags=0x02))),
                          Input(0, InputData(mouse=Mouse(flags=0x04))))
    assert send_input(2, inputs, c.sizeof(Input)) == 2, c.WinError(c.get_last_error())


def type_z():
    inputs = (Input * 2)(Input(1, InputData(key=Key(0x5A))),
                          Input(1, InputData(key=Key(0x5A, 0, 2))))
    assert send_input(2, inputs, c.sizeof(Input)) == 2, c.WinError(c.get_last_error())


def read_text(edit):
    target = c.create_unicode_buffer(8)
    command(edit, 0xD, len(target), c.addressof(target))  # WM_GETTEXT cross-process marshaling.
    return target.value


def capture(process, phase, worker):
    handle = int(process._handle)
    memory = Memory(size=c.sizeof(Memory))
    if not sample_memory(handle, c.byref(memory), memory.size):
        raise c.WinError(c.get_last_error())
    detailed = pages(handle, detailed=True)
    inputs = {name:detailed["images"].get(name,0) for name in target_modules}
    return dict(phase=phase, working_set_bytes=memory.working, input_images=inputs,
                input_bytes=sum(inputs.values()), worker_exited=bool(worker and wait_thread(worker,0)==0),
                pages=detailed)


def exercise(app, mode):
    with subprocess.Popen([app, mode], stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding="utf-8",
                          creationflags=subprocess.CREATE_NO_WINDOW) as process:
        output = Queue()
        errors = []
        def read():
            for line in process.stdout:
                output.put(line.rstrip())
            output.put(None)
        def read_errors():
            errors.extend(process.stderr.readlines())
        reader = Thread(target=read,daemon=True)
        stderr = Thread(target=read_errors,daemon=True)
        reader.start()
        stderr.start()
        def line(kind):
            record = output.get(timeout=6)
            assert record and record.split()[0]==kind, (record, errors, process.poll())
            return record.split()[1:]
        worker = None
        observations = []
        try:
            main,main_tid = map(int, line("host"))
            assert command(main,0x8003)==1
            time.sleep(.6)
            observations.append(capture(process,"main_ole_ready",worker))
            assert post(main,0x8001,0,0)
            editor, edit, editor_tid = map(int,line("editor"))
            guest_pid = w.DWORD()
            assert owner(edit,c.byref(guest_pid))==editor_tid and guest_pid.value==process.pid
            assert (editor_tid==main_tid)==(mode=="main")
            if mode=="aux":
                worker=open_thread(0x00100000,False,editor_tid)
                assert worker and wait_thread(worker,0)==258
            time.sleep(.25)
            assert not is_focused(editor,edit,editor_tid)
            observations.append(capture(process,"edit_visible_unfocused",worker))
            click(edit)
            wait_for(lambda:is_focused(editor,edit,editor_tid),"Physical guest click did not focus owned EDIT")
            time.sleep(.35)
            observations.append(capture(process,"edit_focused",worker))
            assert read_text(edit)==""
            type_z()
            wait_for(lambda:read_text(edit).casefold()=="z","Native keyboard Z did not reach the focused EDIT")
            time.sleep(.45)
            observations.append(capture(process,"typed_z",worker))
            layout=keyboard_layout(editor_tid)
            assert post(editor,0x10,0,0)
            wait_for(lambda:not alive_window(editor) and not alive_window(edit),"Editor did not close")
            time.sleep(1.15)
            if worker:
                assert wait_thread(worker,0)==258
            observations.append(capture(process,"edit_closed_sta_alive",worker))
            if worker:
                assert command(main,0x8002)==1
                line("auxiliary-ole-uninitialized")
                assert wait_thread(worker,0)==0
            time.sleep(.5)
            observations.append(capture(process,"thread_exit_or_control",worker))
            time.sleep(5)
            observations.append(capture(process,"final_idle",worker))
            # Verify that sampling and auxiliary exit left the original UI loop and OLE registration intact.
            assert command(main,0x8003)==1
            assert post(main,0x10,0,0)
            assert process.wait(6)==0,errors
            return dict(mode=mode, typed="z", keyboard_layout=layout, main_tid=main_tid, editor_tid=editor_tid,
                        restored_main_ole=True, samples=observations)
        finally:
            if worker:
                close_handle(worker)
            if process.poll() is None:
                process.kill()
                process.wait()
            reader.join(1)
            stderr.join(1)


def main():
    assert os.environ.get("USERNAME","").casefold()=="wdagutilityaccount","This probe uses real input only inside Windows Sandbox."
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app",type=Path,required=True)
    parser.add_argument("--out",type=Path,required=True)
    parser.add_argument("--pairs",type=int,default=3)
    args=parser.parse_args()
    binary=sha256(args.app.read_bytes()).hexdigest()
    with args.out.open("x",encoding="utf-8") as stream:
        for pair in range(1,args.pairs+1):
            for mode in (("main","aux") if pair%2 else ("aux","main")):
                print("start",pair,mode,flush=True)
                row=exercise(args.app,mode)
                row.update(pair=pair,app_sha256=binary)
                print(json.dumps(row),file=stream,flush=True)
                print(pair,mode,[(x["phase"],x["input_bytes"],x["working_set_bytes"]) for x in row["samples"]],flush=True)


if __name__=="__main__":
    main()
