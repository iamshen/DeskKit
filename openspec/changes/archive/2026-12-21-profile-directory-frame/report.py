"""Reconcile operation, application and observer clocks for the single-fence probe."""
import csv
import json
import sys
from pathlib import Path

out = csv.writer(sys.stdout, lineterminator="\n")
out.writerow("trial item state change watcher timer reader catalog dispatch draw present readback total".split())
for row in map(json.loads, Path(sys.argv[1]).read_text("utf8").splitlines()):
    assert row["guard_exit"] == 0 and row["icons_before"] == row["icons_after"]
    assert len(row["refresh"]) == 4
    for event in row["refresh"]:
        assert event["worker_state_verified"]
        data = event["observations"]
        factor = 1000 / data["qpc_frequency"]
        for key, prefix in (("addition", "add"), ("removal", "delete")):
            start = data[key]["start_qpc"]
            end = data[key]["samples"][-1]["observed_qpc"]
            submitted = event[prefix + "_submit_ms"]
            timeline = [(k,t) for k,t in data["phases"] if start <= t <= end]
            assert sum(k == "timer" for k,t in timeline) == 1, timeline
            ticks = [start]
            for name in ("armed", "timer", "reader", "enqueue", "apply", "drawn"):
                ticks.append(next(t for k,t in timeline if k == name and t >= ticks[-1]))
            phases = [(b-a)*factor for a,b in zip(ticks,ticks[1:])]
            total = (end-start)*factor
            phases.extend([submitted-sum(phases), total-submitted])
            assert min(phases) >= -0.005, phases
            pixel = "icon" if key == "addition" else "delete"
            assert abs(total-event[pixel+"_pixel_upper_ms"]) < .0001
            out.writerow([row["trial"],event["item"],event["state"],key,
                          *(round(t,4) for t in phases),round(total,4)])
