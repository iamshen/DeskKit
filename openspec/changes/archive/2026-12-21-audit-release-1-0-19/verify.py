"""Reconcile the single-fence sample with the exact four portable binaries."""
import hashlib
import json
from pathlib import Path
import sys
import zipfile

if not __debug__:
    raise RuntimeError("Run without -O")
archive = Path(sys.argv[1]) / "DeskKit-75d7707-win-x64-portable.zip"
assert hashlib.sha256(archive.read_bytes()).hexdigest() == "5e3ce503f259c72568dca70c29bf10aaa3e146a57e51d1e5e267b18457d17b32"
with zipfile.ZipFile(archive) as z:
    payload = {name: hashlib.sha256(z.read(name)).hexdigest() for name in z.namelist() if name != "portable.flag"}
rows = [json.loads(line) for line in Path(__file__).with_name("host.jsonl").read_text("utf8").splitlines()]
assert [r["exit"] for r in rows] == ["normal", "forced", "normal"]
for row in rows:
    assert row["scope"] == "host" and row["conflict_scan"] and row["payload"] == payload
    assert row["guard_exit"] == 0 and row["exit_code"] == int(row["exit"] == "forced")
    assert row["icons_before"] == row["icons_after"]
    w = row["working_set"]
    assert min(w["host"], w["guard"]) > 0 and w["host"] + w["guard"] == w["total"] <= 23_000_000
    assert 0 < row["usable_ms"] < 500
    events = row["refresh"]
    assert len(events) == 4 and {(e["item"], e["state"]) for e in events} == {
        (i, s) for i in ("file", "folder") for s in ("cold", "warm")}
    assert all(e["worker_state_verified"] and e["pixel_budget_met"] for e in events)
    times = [e[k + "_pixel_upper_ms"] for e in events for k in ("add", "icon", "delete")]
    assert min(times) > 0 and max(times) <= 200
    print(w["total"], row["usable_ms"], max(times), row["recovery_ms"])
