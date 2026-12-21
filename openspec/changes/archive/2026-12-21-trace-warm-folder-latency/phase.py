"""Reconcile the QPC sample spans against complete pixel observations."""
import json
import sys
from pathlib import Path

print("trial,item,state,operation,filesystem_ms,submitted_ms,print_ms,complete_ms")
for row in map(json.loads, Path(sys.argv[1]).read_text("utf8").splitlines()):
    assert len(row["refresh"]) == 4 and row["guard_exit"] == 0 and row["icons_before"] == row["icons_after"]
    for event in row["refresh"]:
        assert event["worker_state_verified"]
        data = event["observations"]
        factor = 1000 / data["qpc_frequency"]
        for key, prefix in (("addition", "icon"), ("removal", "delete")):
            phase = data[key]
            samples = phase["samples"]
            assert samples[-1]["full_match" if key == "addition" else "baseline_matched"]
            assert all(s["printed"] for s in samples)
            elapsed = (samples[-1]["observed_qpc"] - phase["start_qpc"]) * factor
            submitted = event[prefix + "_submit_ms"]
            assert abs(elapsed - event[prefix + "_pixel_upper_ms"]) < 0.0001
            filesystem = (phase["fs_end_qpc"] - phase["fs_start_qpc"]) * factor
            printing = sum(s["print_end_qpc"] - s["print_start_qpc"] for s in samples) * factor
            print(row["trial"],event["item"],event["state"],key,round(filesystem,4),submitted,
                  round(printing,4),round(elapsed,4),sep=",")
