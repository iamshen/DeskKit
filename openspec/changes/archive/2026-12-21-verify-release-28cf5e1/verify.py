"""Run from the repository root with the release directory as argument."""
import hashlib
import json
import sys
import zipfile
from pathlib import Path

if not __debug__:
    raise RuntimeError("Run without -O")
base = Path(sys.argv[1])
archive = base / "DeskKit-28cf5e1-win-x64-portable.zip"
msi = base / "DeskKit-28cf5e1-win-x64.msi"
sha = lambda data: hashlib.sha256(data).hexdigest()
assert sha(archive.read_bytes()) == "379a54882427562665a1af293c20ff4542e8418550017738974f12a098f9d746"
assert sha(msi.read_bytes()) == "afe5773206fdbe6f23a09d07f376b34b34a736157be7bb5d8df511a18d302fb2"
with zipfile.ZipFile(archive) as package:
    exe = sha(package.read("DeskKit.exe"))
data = Path(__file__).with_name("measurements.jsonl")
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
