import importlib, json, sys
from pathlib import Path
sys.path.insert(0, "tests/smoke")
probe = importlib.import_module("fence-icon-recovery")
binary = Path(sys.argv[1])
assert probe.fence.set_dpi(probe.fence.w.HANDLE(-4))
healthy = probe.sample(binary)
assert healthy["frames"][0][1] == 1
print(json.dumps(healthy))
for refresh in (False, True):
    row = probe.sample(binary, "first", refresh, wait_after_first=3.6)
    print(json.dumps(row))
    assert row["requests"] == ["delay", "first"]
    assert row["frames"][0][1] == 0 and row["frames"][-1][1] == 1
    assert row["icon"] == healthy["icon"] and row["label"] == healthy["label"]
