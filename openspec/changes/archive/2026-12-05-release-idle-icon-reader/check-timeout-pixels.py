"""Run existing visual fault fixtures against the isolated Native AOT candidate."""
import argparse
import json
from importlib import import_module
from pathlib import Path

probe = import_module("fence-icon-recovery")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--healthy", type=Path, required=True)
    parser.add_argument("--injected", type=Path, required=True)
    args = parser.parse_args()

    old = probe.fence.set_dpi(probe.fence.w.HANDLE(-4))
    assert old
    try:
        healthy = probe.sample(args.healthy)
        print(json.dumps(healthy), flush=True)
        for refresh in (False, True):
            sample = probe.sample(args.injected, "first", refresh=refresh, wait_after_first=3.6)
            print(json.dumps(sample), flush=True)
            assert sample["requests"] == ["delay", "first"]
            assert sample["frames"][0][1] == 0 and sample["frames"][-1][1] == 1
            assert sample["icon"] == healthy["icon"] and sample["label"] == healthy["label"]
        for mode, requests in (("missing", ["missing"]), ("always", ["delay", "delay"])):
            sample = probe.sample(args.injected, mode, wait_after_first=4)
            print(json.dumps(sample), flush=True)
            assert sample["requests"] == requests
            assert all(count == 0 for _, count in sample["frames"])
            assert sample["icon"] != healthy["icon"] and sample["label"] == healthy["label"]
    finally:
        probe.fence.set_dpi(old)


if __name__ == "__main__":
    main()
