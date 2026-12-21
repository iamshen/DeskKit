"""Validate the native pair probe CSV without rounding boundary observations."""
import csv
from pathlib import Path
import sys

if not __debug__:
    raise RuntimeError("Run without -O")
with Path(sys.argv[1]).open(encoding="utf-8-sig", newline="") as stream:
    rows = list(csv.DictReader(stream))
assert [int(r["delay_ms"]) for r in rows] == [50, 150] + [98] * 40
for line, row in enumerate(rows, 2):
    assert 100_000_000 <= int(row["first_ns"]) <= 200_000_000, (line, row)
    if row["delay_ms"] == "150":
        assert int(row["batches"]) == 2 and row["first_names"] == "a", (line, row)
    else:
        assert int(row["elapsed_ns"]) < 100_000_000, ("outside test window", line, row)
        assert int(row["batches"]) == 1 and row["first_names"] == "ab", (line, row)
print("PASS 40 boundary pairs and both controls")
