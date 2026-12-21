"""Reproduce method order from eight isolated App builds and guest working-set snapshots."""
import argparse
from collections import Counter
import json
from pathlib import Path
import runpy


def refine(ordered, diagnostic, snapshots, baseline):
    phases = ("start", "widgets", "settings", "search", "idle")
    votes = [Counter() for _ in phases]
    # The first 3,937 symbols and final 7,131 come from the earlier marker pass.
    candidates = ordered[3937:12017]
    assert len(ordered) == 19148 and len(candidates) == 8080
    for index in range(1, 5):
        name = f"pad{index}"
        addr = json.loads((diagnostic / name / "enum.json").read_text())
        for phase, hits in zip(phases, votes):
            path = snapshots / name / "fresh-portable" / f"residency-{phase}.json"
            pages = set(json.loads(path.read_text(encoding="utf8"))["app_pages"])
            assert pages and all(page % 4096 == 0 for page in pages)
            # A missing diagnostic symbol is inconclusive. Never classify it as cold.
            hits.update(m for m in candidates if m not in addr or (addr[m] & ~4095) in pages)

    def rank(method):
        first = next((i for i, hits in enumerate(votes) if hits[method] == 4), len(phases))
        return first, -votes[-1][method]

    ordered[3937:12017] = sorted(candidates, key=rank)
    result = list(dict.fromkeys([m for m in ordered if m in baseline] + list(baseline)))
    assert set(result) == baseline.keys() and not any("LayoutSpacer" in m for m in result)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("build", "results", "output"):
        parser.add_argument(arg, type=Path)
    parser.add_argument("--refine", nargs=3, type=Path, metavar=("DIAGNOSTIC", "SNAPSHOTS", "BASELINE_MAP"))
    args = parser.parse_args()
    project = args.build / "src/DeskKit.App"
    tools = runpy.run_path(str(Path(__file__).resolve().parents[3] / "tests/smoke/native-layout-order.py"))
    sizes = tools["read_method_sizes"](project / "ordered.xml")
    hot = (project / "NativeLayout/win-x64.order").read_text(encoding="utf8").splitlines()
    prefix = set(hot)
    assert len(prefix) == len(hot) and prefix <= sizes.keys()
    tail = [method for method in sizes if method not in prefix]
    phases = ("start", "widgets", "settings", "search", "idle")
    counts = [Counter() for _ in phases]
    for index in range(1, 9):
        name = f"diag{index}"
        address = json.loads((args.build / name / "enum.json").read_text())
        assert sizes.keys() == address.keys()
        for phase, hits in zip(phases, counts):
            sample = args.results / name / "fresh-portable" / f"residency-{phase}.json"
            resident = set(json.loads(sample.read_text(encoding="utf8"))["app_pages"])
            assert resident and all(page % 4096 == 0 for page in resident)
            hits.update(method for method in tail if (address[method] & ~4095) in resident)

    cold = set(json.loads((args.build / "cold.json").read_text()))

    def tier(method):
        if method in cold:
            return len(phases) + 1
        # Page presence estimates locality. It never proves a given method ran.
        return next((i for i, hits in enumerate(counts) if hits[method] == 8), len(phases))

    ordered = hot + sorted(tail, key=tier)
    assert len(ordered) == len(sizes) and set(ordered) == sizes.keys()
    print("Tier counts", sorted(Counter(map(tier, tail)).items()))
    if args.refine:
        diagnostic, snapshots, baseline = args.refine
        ordered = refine(ordered, diagnostic, snapshots, tools["read_method_sizes"](baseline))
    with args.output.open("x", encoding="utf8", newline="\n") as stream:
        stream.write("\n".join(ordered) + "\n")


if __name__ == "__main__":
    main()
