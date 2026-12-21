"""Run from the repository root with the release directory as argument."""
import hashlib
import json
import sys
import zipfile
from pathlib import Path

if not __debug__:
    raise RuntimeError("Run without -O")
base = Path(sys.argv[1])
archive = base / "DeskKit-a262f3d-win-x64-portable.zip"
msi = base / "DeskKit-a262f3d-win-x64.msi"
sha = lambda data: hashlib.sha256(data).hexdigest()
assert sha(archive.read_bytes()) == "2022211ad0b09ecf81b9fe640da2879f103c48cfe2019dcc7ae14388fd826e8b"
assert sha(msi.read_bytes()) == "8ebe2abdadc067979dfd75fe0ddca9cfaa96bc671ee91a00815f7cface32f25b"
with zipfile.ZipFile(archive) as package:
    exe = sha(package.read("DeskKit.exe"))
data = Path("openspec/changes/archive/2026-12-21-build-profiled-sqlite/measurements.jsonl")
rows = [json.loads(line) for line in data.read_text("utf8").splitlines()]
assert len(rows) == 6
assert {(r["pair"], r["variant"]) for r in rows} == {(p, v) for p in (1, 2, 3) for v in ("picture", "text")}
assert {r["exit"] for r in rows} == {"normal", "forced"}
for r in rows:
    assert r["exe_sha256"] == exe
    w = r["combined_visible"]
    assert min(w["host"], w["guard"]) > 0 and w["host"] + w["guard"] == w["total"] <= 25_000_000
    assert 0 < r["usable_observed_ms"] < 500
    assert r["guard_exit"] == 0 and r["exit_code"] == int(r["exit"] == "forced")
    assert r["icons_before"] == r["icons_after"] == dict(preference_hidden=False, list_visible=True)
    assert r["icons_during"] == dict(preference_hidden=True, list_visible=False)
    events = r["refresh"]
    assert len(events) == 4 and {(e["item"], e["state"]) for e in events} == {
        (item, state) for item in ("file", "folder") for state in ("cold", "warm")}
    for e in events:
        assert e["worker_state_verified"] and e["pixel_budget_met"]
        assert all(0 < e[k + "_pixel_upper_ms"] <= 200 for k in ("add", "icon", "delete"))
    print(r["variant"], w["total"], r["usable_observed_ms"], r["exit"], r["recovery_observed_ms"])
