"""Compare temporary Recent links and local-history-only searches on isolated hosts."""
from importlib import import_module
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import time

sys.path[:0] = ["tests/smoke", "openspec/changes/archive/2026-12-05-release-recent-worker-streams",
                "openspec/changes/archive/2026-12-05-measure-text-widget-cycles"]
reader = import_module("recent-pipes")
metrics = import_module("text-widget-cycles")
labels = metrics.object_type_names()

def run(app, directory, target, mode, out, rounds):
    with subprocess.Popen([app, "--preview-quick-search", directory]) as process:
        try:
            tray = reader.owned(process, "DeskKit.Tray")
            handle = int(process._handle)
            start = time.monotonic()
            def sample(cycle, idle):
                counts = metrics.handle_types(handle, labels)
                row = dict(mode=mode, cycle=cycle, idle=idle, at=round(time.monotonic()-start,3),
                           total=sum(counts["types"].values()), gdi=metrics.get_gui(handle,0),
                           user=metrics.get_gui(handle,1), **counts)
                print(json.dumps(row),file=out,flush=True)
                if cycle%16==0 or idle:
                    print(mode,cycle,idle,row["total"],counts["types"].get("Event"),flush=True)
            sample(0,0)
            for cycle in range(1,rounds+1):
                reader.query_and_close(process,tray,target)
                time.sleep(.2)
                sample(cycle,0)
            for delay in (1,4,10):
                time.sleep(delay)
                sample(rounds,delay)
            assert reader.worker.post(tray,0x111,2,0) and process.wait(5)==0
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()

with tempfile.TemporaryDirectory(prefix="DeskKit-Recent-trend-") as folder, Path(sys.argv[2]).open("x",encoding="utf8") as out:
    root = Path(folder)
    recent, system, local = reader.worker.create_fixture(root)
    run(sys.argv[1],root,system,"recent",out,64)
    recent.rename(root/"held")
    run(sys.argv[1],root,local,"local",out,64)
