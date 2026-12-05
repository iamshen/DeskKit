"""Compare executed ILC methods against the historical and deployed normal orders."""
import argparse
from collections import Counter
from importlib import import_module
import json
from pathlib import Path

symbols = import_module("aot-image-layout")
order = import_module("native-layout-order")
PAGE = 4096


def spans(rva, length):
    return range(rva // PAGE * PAGE, (rva + length - 1) // PAGE * PAGE + PAGE, PAGE)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", required=True, type=Path)
    parser.add_argument("--normal-map", required=True, type=Path)
    parser.add_argument("--trainer-map", required=True, type=Path)
    parser.add_argument("--object", required=True, type=Path)
    parser.add_argument("--old-tested", required=True, type=Path)
    parser.add_argument("--deployed", required=True, type=Path)
    parser.add_argument("--captures", required=True, type=Path)
    parser.add_argument("--candidate-order", type=Path)
    args = parser.parse_args()

    normal = order.read_method_sizes(args.normal_map)
    mappings, coff = order.method_markers(args.object, order.read_method_sizes(args.trainer_map))
    historical = args.old_tested.read_text(encoding="utf-8").splitlines()
    deployed = args.deployed.read_text(encoding="utf-8").splitlines()
    effective = [name for name in deployed if name in normal]
    assert len(deployed) == len(set(deployed)) and list(normal)[:len(effective)] == effective

    observed = {}
    summary = {}
    for mode in ("startup", "text", "picture"):
        hits = set(order.hit_markers(args.captures / f"{mode}.mprof"))
        known = {next(iter(mappings[h])) for h in hits if len(mappings.get(h, ())) == 1}
        observed[mode] = known & normal.keys()
        summary[mode] = dict(bitmap_hits=len(hits), unambiguous=len(known), normal_mapped=len(observed[mode]),
                             outside_2e5ae3c=len(observed[mode] - set(historical)),
                             outside_deployed=len(observed[mode] - set(deployed)))
    union = set.union(*observed.values())
    new_names = union - set(deployed)
    rvas = symbols.symbol_addresses(args.app.resolve(), sorted(union | set(effective)))
    assert rvas, "A matching .pdb is required"
    ranges = {name: set(spans(rva, normal[name])) for name, rva in rvas.items()}
    old_pages = set.union(*(ranges[name] for name in effective if name in ranges))
    full_summary = dict(current_map_methods=len(normal), historical_total=len(historical),
                        historical_missing=sorted(set(historical)-normal.keys()),
                        deployed_total=len(deployed), deployed_missing=sorted(set(deployed)-normal.keys()),
                        effective_prefix_verified=True, coff=coff, observed=summary,
                        matched_symbols=len(rvas), unresolved_symbols=sorted((union | set(effective)) - rvas.keys()),
                        union_mapped=len(union), union_outside_deployed=len(new_names),
                        union_outside_bytes=sum(normal[n] for n in new_names))

    for stage in ("startup", "text", "picture"):
        names = observed[stage] - set(deployed)
        assert all(name in ranges for name in (observed[stage] | set(effective)))
        report = summary[stage]
        report["outside_deployed_bytes"] = sum(normal[name] for name in names)
        report["outside_product_names"] = sorted(name for name in names if name.startswith("DeskKit_"))
        report["coverages"] = []
        for capture in sorted(args.captures.glob(f"{stage}-normal*.json")):
            sample = json.loads(capture.read_text(encoding="utf-8"))
            assert sample["mode"] == stage
            resident = set(sample["text_pages"])
            new_pages = set.union(*(ranges[name] for name in names)) if names else set()
            exclusive = (resident & new_pages) - old_pages
            touching = {name for name in names if ranges[name] & exclusive}
            bytes_to_pack = sum(normal[name] for name in touching)
            packing_pages = (bytes_to_pack + PAGE - 1) // PAGE
            report["coverages"].append(dict(sample=capture.name, resident_text_pages=len(resident),
                                            new_method_resident_pages=len(resident & new_pages),
                                            exclusive_old_order_free_pages=len(exclusive),
                                            bytes_in_new_exclusive_method_bodies=bytes_to_pack,
                                            packed_minimum_pages=packing_pages,
                                            modeled_saved_pages=max(0, len(exclusive)-packing_pages),
                                            exclusive_rvas=sorted(exclusive)))
    if args.candidate_order:
        replacement = [n for n in normal if n in observed["startup"]]
        replacement += [n for n in normal if n in union and n not in observed["startup"]]
        with args.candidate_order.open("x", encoding="utf-8", newline="\n") as out:
            out.write("\n".join(replacement)+"\n")
    print(json.dumps(full_summary, ensure_ascii=False, sort_keys=True))


if __name__ == "__main__":
    main()
