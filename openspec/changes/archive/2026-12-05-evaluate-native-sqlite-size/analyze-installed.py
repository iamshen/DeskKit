import json
import sys
from pathlib import Path
samples = {}
for line in Path(sys.argv[1]).read_text(encoding="utf-8-sig").splitlines():
    row = json.loads(line)
    module = row["page_samples"]["combined_visible"]["host"]["images"]["e_sqlite3.dll"]
    startup = row["usable_observed_ms"]
    host, guard, total = (row["combined_visible"][key] for key in ("host", "guard", "total"))
    assert host + guard == total, row["combined_visible"]
    peak = max(value for change in row["refresh"] for key, value in change.items()
               if key.endswith("_ms") and isinstance(value, (float, int)))
    refresh = len(row["refresh"]) == 4 and all(change.get("pixel_budget_met") and
              change.get("worker_state_verified") for change in row["refresh"])
    print(row["pair"], row["variant"], startup, module, host, guard, total, peak,
          refresh, row["exit"], row["recovery_observed_ms"])
    samples[row["pair"], row["variant"]] = (module, host, guard, total)
for pair in sorted({p for p,_ in samples}):
    if (pair,"baseline") in samples and (pair,"candidate") in samples:
        print("Pair difference (SQLite, host, guard, combined)", pair,
              [x-y for x,y in zip(samples[pair,"candidate"],samples[pair,"baseline"])])
