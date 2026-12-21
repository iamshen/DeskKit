"""Link only the current reader into the archived failure harness."""
from importlib import import_module
import json
from pathlib import Path
import sys
import tempfile

sys.path[:0]=["tests/smoke", "openspec/changes/archive/2026-12-05-release-recent-worker-streams"]
edge=import_module("write-edge-probe")
snapshot=edge.pipe_probe()
with tempfile.TemporaryDirectory(prefix="DeskKit-error-pipe-") as root, Path(sys.argv[1]).open("x",encoding="utf8") as stream:
    app=edge.build(Path(root)/"candidate",Path(edge.source_path).read_text(encoding="utf8"))
    for mode in ("early-exit","cancel"):
        records=list(edge.exercise(app,mode,snapshot))
        counts=[len(record["pipes"]) for record in records]
        assert len(set(counts))==1,counts
        for record in records:
            print(json.dumps(record),file=stream,flush=True)
        print(mode,counts)
