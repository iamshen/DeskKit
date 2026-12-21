"""Run from the repository root with the release directory as argument."""
import hashlib
import json
import sys
import zipfile
from pathlib import Path

if not __debug__:
    raise RuntimeError("Run without -O")
base = Path(sys.argv[1])
archive = base / "DeskKit-7026d0e-win-x64-portable.zip"
msi = base / "DeskKit-7026d0e-win-x64.msi"
sha = lambda data: hashlib.sha256(data).hexdigest()
assert sha(archive.read_bytes()) == "7ccb92a5bbfe9dfdd08187df7eb71258d5c9913d1aa7eec77d1e4d02f8c48b15"
assert sha(msi.read_bytes()) == "37f0dc8c0faecac5d7517bd11d202c6ee502dd52fad0fcb360bae41dc3d03512"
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

def evidence(name):
    return json.loads(data.with_name(name).read_text("utf8"))


image = evidence("image-reopen.json")
assert not image["dialogs"] and not image["timed_out"] and image["exit_before_cleanup"] == 0
assert image["note"]["picture_visible"] and image["note"]["center_hits_note"]
assert image["icons_restored"] == rows[0]["icons_before"]
assert 0 < image["milestones_ms"]["usable"] < 500
before, after = evidence("before-upgrade.json"), evidence("after-upgrade.json")
assert before["registration"]["version"] == "1.0.20" and after["registration"]["version"] == "1.0.21"
assert before["registration"]["product"] != after["registration"]["product"]
assert before["shortcut"] == after["shortcut"] and after["executable_sha256"] == exe
assert after["files_unchanged_by_msi"] and after["records_preserved"]
assert before["attachment_sha256"] == after["attachment_sha256"]
host = after["windows"]
memory = host["combined_visible"]
assert memory["host"] + memory["guard"] == memory["total"] <= 25_000_000
assert 0 < host["usable_observed_ms"] < 500 and host["exit_code"] == host["guard_exit"] == 0
assert host["icons_before"] == host["icons_after"] == image["icons_restored"]
assert len(host["refresh"]) == 4 and all(e["pixel_budget_met"] for e in host["refresh"])
print("upgrade", memory["total"], host["usable_observed_ms"], host["recovery_observed_ms"])
