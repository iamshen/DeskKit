import json, runpy, subprocess, sys, time, tempfile
from pathlib import Path
sys.path.insert(0,str(Path('tests/smoke').resolve()))
archive=Path('openspec/changes/archive')
handles=runpy.run_path(str(archive/'2026-12-05-release-idle-icon-reader/icon-worker-handles.py'))['handles']
png=runpy.run_path(str(archive/'2026-12-05-evaluate-async-note-image-decode/large-protocol.py'))['large_png']
app=Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory() as temp:
    folder=Path(temp)
    sample=folder/'图片 源.png'
    png(sample,600,400)
    Path(str(sample)+'.invalid').write_bytes(b'bad image')
    hashes=set()
    for mode in ['default','in','out','both']:
        report=folder/mode
        child=subprocess.Popen([app,'--probe',mode,sample,report],stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            for i in range(16):
                end=time.monotonic()+10
                while not report.exists() or len(report.read_text().splitlines())<=i:
                    assert child.poll() is None and time.monotonic()<end
                    time.sleep(.01)
                _,index,alloc,pid,status=report.read_text().splitlines()[i].split(',')
                h=handles(int(child._handle),int(pid))
                print(json.dumps(dict(mode=mode,index=i,allocated=int(alloc),status=status,**h)),flush=True)
                if i == 0: idle = h['pipes']
                assert not h['child'] and h['pipes'] == idle
                if 8<=i<11: assert status=='io'
                elif 11<=i<14: assert status=='cancel'
                else: hashes.add(status)
                Path(str(report)+'.ack'+str(i)).touch()
            assert child.wait(5)==0
        finally:
            if child.poll() is None: child.kill()
    assert len(hashes)==1
