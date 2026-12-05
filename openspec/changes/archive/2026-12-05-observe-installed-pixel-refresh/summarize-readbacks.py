"""Recompute the existing upper bounds from raw QPC and describe neighboring calls."""
import argparse
import json
from pathlib import Path


def describe(operation, frequency, match_key):
    start, before, after = (operation[n] for n in ("start_qpc", "fs_start_qpc", "fs_end_qpc"))
    ms = lambda qpc: (qpc - start) * 1000 / frequency
    assert start <= before <= after
    calls = operation["samples"]
    previous = after
    for call in calls:
        points = [call[n] for n in ("print_start_qpc", "print_end_qpc", "copy_start_qpc",
                                    "copy_end_qpc", "observed_qpc")]
        assert previous <= points[0] and points == sorted(points) and call["printed"]
        previous = points[-1]
    matched_at = next(index for index, call in enumerate(calls) if call[match_key])
    assert matched_at == len(calls) - 1
    last = calls[matched_at]
    prior = calls[matched_at - 1] if matched_at else None
    return dict(fs_ms=(after - before) * 1000 / frequency, readbacks=len(calls),
                prior_mismatch_print_ms=[ms(prior[k]) for k in ("print_start_qpc", "print_end_qpc")] if prior else None,
                prior_mismatch_observed_ms=ms(prior["observed_qpc"]) if prior else None,
                matching_print_ms=[ms(last[k]) for k in ("print_start_qpc", "print_end_qpc")],
                matching_copy_ms=[ms(last[k]) for k in ("copy_start_qpc", "copy_end_qpc")],
                upper_ms=ms(last["observed_qpc"]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path)
    args = parser.parse_args()
    for line in args.input.read_text(encoding="utf-8").splitlines():
        row = json.loads(line)
        for update in row["refresh"]:
            observations = update["observations"]
            frequency = observations["qpc_frequency"]
            added = describe(observations["addition"], frequency, "full_match")
            removed = describe(observations["removal"], frequency, "baseline_matched")
            elapsed = (next(probe["observed_qpc"] for probe in observations["addition"]["samples"]
                            if probe["name_matched"]) - observations["addition"]["start_qpc"]) * 1000 / frequency
            assert added["upper_ms"] == update["icon_pixel_upper_ms"]
            assert removed["upper_ms"] == update["delete_pixel_upper_ms"]
            assert elapsed == update["add_pixel_upper_ms"]
            assert (max(elapsed, added["upper_ms"], removed["upper_ms"]) <= 200) == update["pixel_budget_met"]
            print(json.dumps(dict(pair=row["pair"], mode=row["mode"], kind=update["item"], state=update["state"],
                                  add=added, remove=removed, passed=update["pixel_budget_met"])), flush=True)


if __name__ == "__main__":
    main()
