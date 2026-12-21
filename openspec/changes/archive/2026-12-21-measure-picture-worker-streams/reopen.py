from pathlib import Path
from importlib import import_module
import json, runpy, subprocess, sys, tempfile, time
sys.path.insert(0,str(Path('tests/smoke').resolve()))
from calendar_window import child, owned, send
pic=import_module('installed-image-note-performance')
handles=runpy.run_path('openspec/changes/archive/2026-12-05-release-idle-icon-reader/icon-worker-handles.py')['handles']
with tempfile.TemporaryDirectory() as folder:
    directory=Path(folder)
    source=directory/'图片.png'
    source.write_bytes(pic.fixture_png())
    for run in range(3):
        proc=subprocess.Popen([sys.argv[1],'--preview-notes',directory/'data',source],creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            tray=owned(proc,'DeskKit.Tray')
            if not run: send(tray,0x111,9,0)
            note=owned(proc,'DeskKit.Note')
            if not run: send(child(note,302),0x302,0,0)
            for step in range(9):
                if step: send(child(note,303),0xf5,0,0)
                limit=time.monotonic()+5
                while True:
                    rect,counts=pic.picture_pixels(note)
                    if rect and min(counts)>=64 and (not step or rect!=previous): break
                    assert time.monotonic()<limit,(run,step,rect,counts)
                    time.sleep(.02)
                previous=rect
                time.sleep(.12)
                h=handles(int(proc._handle),0)
                print(json.dumps(dict(run=run,step=step,rect=rect,colors=counts,**h)),flush=True)
                if step==0: initial=len(h['pipes'])
                assert len(h['pipes'])==initial
            send(tray,0x111,2,0)
            assert proc.wait(5)==0
        finally:
            if proc.poll() is None: proc.kill()
