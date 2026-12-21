"""Run from the repo root against AOT diagnostic and product builds."""
import os
import sys
from pathlib import Path
import json
import tempfile
from importlib import import_module

sys.path[:0] = ["tests/smoke", "openspec/changes/archive/2026-12-05-release-recent-worker-streams"]
pipes = import_module("recent-pipes")
snapshot = pipes.pipe_probe()
root = Path(sys.argv[1])
with tempfile.TemporaryDirectory(prefix="DeskKit-临时最近-") as directory, (root/(sys.argv[2]+".jsonl")).open("x",encoding="utf8") as out:
    recent, system, local = pipes.worker.create_fixture(Path(directory))
    for index, name in enumerate((("product",) if sys.argv[2]=="product" else ("default","utf8","utf8","default"))):
        os.environ["RECENT_DEFAULT"] = "1" if name=="default" else "0"
        app = root/("clean" if name=="product" else "diagnostic")/"DeskKit.exe"
        records = list(pipes.exercise(app,recent,system,local,8,snapshot))
        assert all(not record["retained"] for record in records[1:])
        log = recent/"startup.log"
        allocated = []
        if name!="product":
            for line in log.read_text().splitlines():
                count, console = map(int,line.split(","))
                assert console==0
                allocated.append(count)
            assert len(allocated)==9
            log.unlink()
        assert not log.exists()
        print(json.dumps(dict(index=index,name=name,allocated=allocated,records=records)),file=out,flush=True)
        print(index,name,allocated,[len(record["pipes"]) for record in records],flush=True)
